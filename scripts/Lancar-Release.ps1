# LibreHardwareHub - lanca uma nova versao em 1 passo.
#
#   Duplo clique em scripts\Lancar-Release.bat   (ou .\scripts\Lancar-Release.ps1)
#
# Antes: escreva as notas da versao no CHANGELOG.md (titulo "## v0.14.0 - AAAA-MM-DD" seguido de linhas "- ...") e
# faca commit. A versao a lancar e a do primeiro titulo do CHANGELOG.md.
# O script valida tudo (ramo, GitHub, tag, notas, compilacao sem avisos e os pacotes), pede uma confirmacao e so entao
# faz o commit "release: vX.Y.Z", cria a tag anotada e envia. O workflow .github/workflows/release.yml publica a Release;
# quem tem a aplicacao instalada recebe depois o aviso de atualizacao.
#
# Opcoes:
#   -Version X.Y.Z       lanca esta versao em vez da do CHANGELOG.md
#   -IncluirAlteracoes   inclui no commit da release as alteracoes ainda nao comitadas (sem perguntar)
#   -Simular             faz todas as validacoes, incluindo os pacotes, e nao comita nem envia nada
#   -Sim                 nao pede a confirmacao final

[CmdletBinding()]
param(
    [Parameter(Position = 0)][string]$Version,
    [switch]$IncluirAlteracoes,
    [switch]$Simular,
    [switch]$Sim
)

$ErrorActionPreference = "Stop"

$Root = Split-Path $PSScriptRoot -Parent
Set-Location -Path $Root
. (Join-Path $PSScriptRoot "Notas-Versao.ps1")

$Repo = "hukapa/LibreHardwareHub"
$PropsPath = Join-Path $Root "Directory.Build.props"
$ChangelogPath = Join-Path $Root "CHANGELOG.md"

function Stop-Release([string]$Message) {
    Write-Host ""
    Write-Host "[ERRO] $Message" -ForegroundColor Red
    exit 1
}

# Corre o git e para se falhar (o PowerShell 5.1 nao trata o codigo de saida de programas externos).
function Invoke-Git {
    param([Parameter(ValueFromRemainingArguments = $true)][string[]]$GitArgs)
    & git @GitArgs
    if ($LASTEXITCODE -ne 0) {
        Stop-Release "git $($GitArgs -join ' ') falhou (codigo $LASTEXITCODE)."
    }
}

# 1. Versao (por omissao, a do CHANGELOG.md) e formato
if (-not $Version) {
    $Version = Get-ChangelogVersion -Path $ChangelogPath
    if (-not $Version) {
        Stop-Release "O CHANGELOG.md nao tem nenhum titulo '## vX.Y.Z'."
    }
}
if ($Version -notmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$') {
    Stop-Release "Versao invalida '$Version': use o formato X.Y.Z (ex.: 0.13.0)."
}
$Tag = "v$Version"

if (-not (Get-Command "git" -ErrorAction SilentlyContinue)) {
    # Sem git no PATH: usa o que vem com o GitHub Desktop (a versao mais recente instalada), so nesta sessao.
    $DesktopGit = Get-ChildItem (Join-Path $env:LOCALAPPDATA "GitHubDesktop") -Directory -Filter "app-*" -ErrorAction SilentlyContinue |
        Sort-Object { [version]($_.Name -replace '^app-', '') } -Descending |
        ForEach-Object { Join-Path $_.FullName "resources\app\git\cmd" } |
        Where-Object { Test-Path (Join-Path $_ "git.exe") } |
        Select-Object -First 1
    if ($DesktopGit) {
        $env:PATH = "$DesktopGit;$env:PATH"
        Write-Host "A usar o git do GitHub Desktop: $DesktopGit" -ForegroundColor DarkGray
    }
    else {
        Stop-Release "git nao encontrado. Instale o Git for Windows ou o GitHub Desktop."
    }
}

# 2. Ramo e versao atual
$Branch = (& git rev-parse --abbrev-ref HEAD).Trim()
if ($Branch -ne "main") {
    Stop-Release "O ramo atual e '$Branch'. As releases saem do ramo main."
}

[xml]$Props = Get-Content $PropsPath
$Current = "$($Props.Project.PropertyGroup.Version)".Trim()
$CurrentBase = ($Current -split '[-+]')[0]
if ([version]$Version -le [version]$CurrentBase) {
    Stop-Release "A versao $Version nao e superior a atual ($Current)."
}

# 3. A tag ainda nao existe (local nem no GitHub)
if (& git tag -l $Tag) {
    Stop-Release "A tag $Tag ja existe localmente."
}
$RemoteTag = & git ls-remote --tags origin "refs/tags/$Tag"
if ($LASTEXITCODE -ne 0) {
    Stop-Release "Nao foi possivel consultar o GitHub (git ls-remote). Verifique a ligacao e as credenciais."
}
if ($RemoteTag) {
    Stop-Release "A tag $Tag ja existe no GitHub."
}

# O ramo local tem de incluir tudo o que esta no GitHub, senao o envio final falha depois de a tag estar criada.
Invoke-Git fetch --quiet origin main
if ([int](& git rev-list --count "HEAD..origin/main") -gt 0) {
    Stop-Release "O ramo main do GitHub tem commits que nao tem aqui. Corra 'git pull' e volte a tentar."
}

# 4. Notas de versao (o corpo da Release e as Patch Notes da aplicacao)
$Notes = Get-ReleaseNotesSection -Version $Version -Path $ChangelogPath
if (-not $Notes) {
    Stop-Release "O CHANGELOG.md nao tem notas para a versao $Version. Acrescente '## v$Version - $(Get-Date -Format 'yyyy-MM-dd')' e as alteracoes, e volte a correr."
}

Write-Host "== LibreHardwareHub $Current -> $Version ==" -ForegroundColor Cyan
Write-Host "Notas desta versao:" -ForegroundColor Green
Write-Host $Notes
Write-Host ""

# 5. Arvore de trabalho
$Dirty = & git status --porcelain
$IncludeDirty = $false
if ($Dirty) {
    Write-Host "Ha alteracoes ainda nao comitadas:" -ForegroundColor Yellow
    $Dirty | ForEach-Object { Write-Host "  $_" }
    if ($IncluirAlteracoes) {
        $IncludeDirty = $true
    }
    elseif ($Simular) {
        Write-Host "(Simulacao: numa execucao real seria perguntado se as inclui.)" -ForegroundColor Yellow
    }
    else {
        $Answer = Read-Host "Incluir estas alteracoes no commit da release? (s/N)"
        if ($Answer -notmatch '^(s|sim|y|yes)$') {
            Stop-Release "Faca commit ou guarde as alteracoes e volte a correr."
        }
        $IncludeDirty = $true
    }
}

# 6. Versao em Directory.Build.props, compilacao e pacotes. Ate ao commit, qualquer falha (ou desistencia) repoe o ficheiro.
# O instalador (installer\LibreHardware.iss) recebe a versao por parametro de Publicar-Release.ps1: nada a alterar.
$Utf8 = New-Object System.Text.UTF8Encoding($false)
$OriginalProps = [System.IO.File]::ReadAllText($PropsPath)
$NewProps = $OriginalProps -replace '<Version>[^<]*</Version>', "<Version>$Version</Version>"
$NewProps = $NewProps -replace '<AssemblyVersion>[^<]*</AssemblyVersion>', "<AssemblyVersion>$Version.0</AssemblyVersion>"
$NewProps = $NewProps -replace '<FileVersion>[^<]*</FileVersion>', "<FileVersion>$Version.0</FileVersion>"
$Committed = $false

try {
    [System.IO.File]::WriteAllText($PropsPath, $NewProps, $Utf8)

    Write-Host "A verificar as traducoes..." -ForegroundColor Green
    & dotnet run --project (Join-Path $Root "tools\Traducoes") -- (Join-Path $Root "LibreHardwareMonitor.Windows.Forms")
    if ($LASTEXITCODE -ne 0) {
        Stop-Release "Ha textos por traduzir ou sem uso em Resources\Languages. Nada foi enviado."
    }

    Write-Host "A compilar (sem avisos)..." -ForegroundColor Green
    & dotnet build (Join-Path $Root "LibreHardwareMonitor.sln") -c Release -p:Platform=x64 -warnaserror -nologo -v q
    if ($LASTEXITCODE -ne 0) {
        Stop-Release "A compilacao falhou ou tem avisos. Nada foi enviado."
    }

    Write-Host "A gerar os pacotes..." -ForegroundColor Green
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot "Publicar-Release.ps1")
    if ($LASTEXITCODE -ne 0) {
        Stop-Release "Falha ao gerar os pacotes. Nada foi enviado."
    }
    foreach ($Suffix in "Portable", "Lite") {
        if (-not (Test-Path (Join-Path $Root "dist\LibreHardwareHub-v$Version-$Suffix.zip"))) {
            Stop-Release "Falta o pacote $Suffix em dist. Nada foi enviado."
        }
    }

    Write-Host ""
    if ($Simular) {
        Write-Host "Simulacao concluida: tudo pronto para lancar $Tag. Nada foi comitado nem enviado." -ForegroundColor Green
        exit 0
    }

    Write-Host "Tudo validado. Pode experimentar os pacotes em dist antes de responder." -ForegroundColor Green
    if (-not $Sim -and (Read-Host "Publicar $Tag no GitHub? (s/N)") -notmatch '^(s|sim|y|yes)$') {
        Stop-Release "Publicacao cancelada. Nada foi enviado."
    }

    # 7. Commit, tag anotada e envio
    if ($IncludeDirty) {
        Invoke-Git add -A
    }
    else {
        Invoke-Git add Directory.Build.props
    }
    Invoke-Git commit -m "release: $Tag"
    $Committed = $true
    Invoke-Git tag -a $Tag -m "LibreHardwareHub $Tag"
    Invoke-Git push --atomic origin main "refs/tags/$Tag"
}
finally {
    if (-not $Committed) {
        [System.IO.File]::WriteAllText($PropsPath, $OriginalProps, $Utf8)
    }
}

Write-Host ""
Write-Host "Versao $Tag enviada. O GitHub esta a compilar (cerca de 5 minutos)." -ForegroundColor Green
Write-Host "  Compilacao: https://github.com/$Repo/actions"

# 8. Esperar que a Release apareca com o pacote que o atualizador procura
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$Deadline = (Get-Date).AddMinutes(15)
while ((Get-Date) -lt $Deadline) {
    Start-Sleep -Seconds 30
    try {
        $Release = Invoke-RestMethod "https://api.github.com/repos/$Repo/releases/tags/$Tag" -Headers @{ "User-Agent" = "LibreHardwareHub-release" }
        if ($Release.assets | Where-Object { $_.name -like "*-Portable.zip" }) {
            Write-Host "Publicada: https://github.com/$Repo/releases/tag/$Tag" -ForegroundColor Green
            exit 0
        }
    }
    catch {
        # Ainda nao existe (404) ou a rede falhou: tenta outra vez.
    }
}
Write-Warning "A Release ainda nao apareceu. Veja o estado da compilacao em https://github.com/$Repo/actions"
exit 1
