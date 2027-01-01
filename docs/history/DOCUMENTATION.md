# Historico de Engenharia — Cronologia de Evolucao Tecnica

> **Projeto:** LibreHardwareMonitor (Fork hukapa)  
> **Regra Fundamental:** Zero Emojis  

---

## 1. Fase 1: Criacao do Fork e Configuracao do Ambiente

* **Objetivo:** Estabelecer o repositorio fork em `hukapa/LibreHardwareMonitor` e configurar os remotos Git locais.
* **Acoes Efetuadas:**
  - Clonagem para o diretorio de desenvolvimento: `C:\Users\tiago\Documents\GitHub\CrystalStudio-AI\LibreHardwareMonitor`.
  - Configuracao dos remotos:
    - `origin`: `https://github.com/hukapa/LibreHardwareMonitor.git`
    - `upstream`: `https://github.com/LibreHardwareMonitor/LibreHardwareMonitor.git`
  - Definicao do fluxo de trabalho no GitHub Desktop para "For my own purposes", garantindo commits e publicacao direta no fork.

---

## 2. Fase 2: Modernizacao para .NET 8.0 LTS

* **Problema Identificado:**  
  O repositorio upstream havia saltado para versoes experimentais do .NET 10 (`net10.0`), que nao estao disponiveis no ambiente de producao do utilizador (equipado com .NET 8.0.427). Por outro lado, manter o projeto em .NET Framework 4.7.2 representava manter divida tecnica com bibliotecas e runtime obsoletos de 2018.
* **Acoes Efetuadas:**
  - Atualizacao de `LibreHardwareMonitorLib.csproj`, `Aga.Controls.csproj` e `LibreHardwareMonitor.Windows.Forms.csproj` para suportar `net8.0-windows` e `net8.0`.
  - Correcao do gerador de codigo nativo CsWin32 adicionando `<PlatformTarget>x64</PlatformTarget>` e `<CsWin32PlatformTarget>x64</CsWin32PlatformTarget>`.
  - Retrocesso de sintaxe C# 13 preview (`field` keyword em `Sensor.cs` e atribuicao null-condicional de l-value em `ArcticFanController.cs`) para padroes estaveis do C# 12 / .NET 8.
  - Alinhamento de versoes do pacote NuGet `System.Resources.Extensions` para eliminar avisos `NU1605`.

---

## 3. Fase 3: Funcionalidade Minimizar para a Bandeja no 'X'

* **Objetivo:** Fazer com que o encerramento da janela principal coloque a aplicacao em segundo plano no System Tray em vez de terminar o processo.
* **Acoes Efetuadas:**
  - Criacao da opcao persistente `_minimizeOnClose` com valor padrao `true`.
  - Sobrescrita de `OnFormClosing` para detetar `CloseReason.UserClosing`, aplicando `e.Cancel = true`, ocultando o formulario com `Visible = false` e mantendo o icone da bandeja ativo.
  - Intercepcao da mensagem de sistema `SC_CLOSE` em `WndProc` para direcionamento imediato para `SysTrayHideShow()`.
  - Restauracao automatica do estado da janela para `FormWindowState.Normal` ao clicar no icone da bandeja do sistema quando a aplicacao se encontra minimizada.

---

## 4. Fase 4: Modernizacao Completa do Servidor Web

* **Objetivo:** Substituir o dashboard web antigo de 2012 por uma solucao moderna e responsiva.
* **Acoes Efetuadas:**
  - Substituicao de jQuery 1.7 e Knockout.js por JavaScript ES2022 nativo sem dependencias.
  - Criacao de folha de estilos contemporanea com suporte automatico a tema claro e escuro (`light-dark()`, `color-scheme: light dark`).
  - Layout em cartoes responsivos por dispositivo de hardware com atualizacao automatica a cada 1.5s via endpoint REST `/data.json`.
  - Adicao de barra de pesquisa instantanea para filtragem de sensores em tempo real.

---

## 5. Fase 5: Diagnostico e Blindagem do Smart App Control (Windows 11)

* **Problema Identificado:**  
  O Controlo de Aplicacoes Inteligente do Windows 11 bloqueava `RAMSPDToolkit-NDD.dll` com erro `0x800711C7`, provocando encerramento silencioso no arranque. Adicionalmente, o manifest com `requireAdministrator` gerava erro 740 ("O pedido nao e suportado") ao ser chamado sem elevacao explicita.
* **Acoes Efetuadas:**
  - Isolamento com `[MethodImpl(MethodImplOptions.NoInlining)]` e `try/catch` no `MemoryGroup.cs`.
  - Protecao global em `Computer.cs` para adicao resiliente de grupos de hardware.
  - Adicao de captura global de falhas em `Program.cs` com registo em `crash.log`.
  - Alteracao do manifest para `asInvoker` e atualizacao do script `Iniciar-LibreHardwareMonitor.bat` com `-WorkingDirectory`.
  - Suporte a empacotamento standalone em ficheiro unico (`PublishSingleFile=true`).

---

## 6. Fase 6: Decomposicao Modular de `MainForm.cs` e Hub `docs/`

* **Objetivo:** Eliminar a classe monolitica de 1.479 linhas, modularizar por SRP e criar o registo de documentacao do projeto no padrao CrystalStudio AI.
* **Acoes Efetuadas:**
  - Criacao da pasta `docs/` com os modulos `INDEX.md`, `FILE_TREE.md`, `RELATORIO_ESTADO_E_MELHORIAS.md`, `DOCUMENTATION.md` e `AGENTS.md`.
  - Decomposicao de `MainForm.cs` em 5 classes parciais (`MainForm.cs`, `MainForm.Tray.cs`, `MainForm.WebServer.cs`, `MainForm.Plot.cs`, `MainForm.Tree.cs`), respeitando limites rigorosos de linhas e o principio da responsabilidade unica.
  - Validacao de compilacao: 0 erros e 0 avisos bloqueantes.

---

## 7. Fase 7: Resolucao de Assemblies Embutidos no Modo Single-File

* **Problema Identificado:**  
  Ao iniciar a versao compilada em ficheiro unico (`bin\Publish-SingleFile\LibreHardwareMonitor.Windows.Forms.exe`), surgia a caixa de dialogo `"Error: The following file could not be found: Aga.Controls.dll. Please extract all files from the archive."`. A verificacao legada em `Program.cs` utilizava `File.Exists(path + fileName)` buscando ficheiros `.dll` soltos em disco, ignorando que no modo Single-File todos os assemblies geridos estao embutidos em memoria no proprio binario executavel.
* **Acoes Efetuadas:**
  - Substituicao de `IsFileAvailable(string fileName)` por `IsAssemblyAvailable(string assemblyName)`.
  - Resolucao de assemblies atraves de `AppDomain.CurrentDomain.GetAssemblies()` e `Assembly.Load(new AssemblyName(assemblyName))` com fallback seguro para verificacao de ficheiro fisico em disco.
  - Re-publicacao do executavel standalone com sucesso e validacao de arranque sem erros em ambiente de producao.

---

## 8. Fase 8: Correcao de Roteamento HTTP `/data.json` e Otimizacao de Arranque

* **Problemas Identificados:**  
  1. O endpoint REST `http://localhost:8085/data.json?t=...` retornava erro HTTP 404. Em `HttpServer.cs`, a rota comparava `requestedFile == "data.json"` extraindo a string de `request.RawUrl.Substring(1)`, que continha os parametros de query de cache busting (`?t=...`), falhando a correspondencia exata e caindo na pesquisa de recursos estaticos inexistentes.
  2. O script de arranque `Iniciar-LibreHardwareMonitor.bat` mantinha a janela da consola aberta durante varios segundos enquanto aguardava a elevacao sincrona via PowerShell, e solicitava confirmacao de UAC a cada execucao.
* **Acoes Efetuadas:**
  - Em `HttpServer.cs`, refatoracao da deteção de rotas para `request.Url.AbsolutePath.TrimStart('/')`, isolando o caminho do recurso dos parametros de query (`?t=...`) e garantindo correspondencia para `data.json`, `images_icon/`, `metrics`, `Sensor` e `ResetAllMinMax`.
  - Otimizacao de `Iniciar-LibreHardwareMonitor.bat` para verificar inicialmente o Agendador de Tarefas do Windows (`schtasks /query /tn "LibreHardwareMonitor"`). Se a tarefa estiver presente, arranca de imediato em ~40ms sem caixa de confirmacao UAC.
  - Criacao de `launch.vbs` executado de forma assincrona via `wscript //nologo`, eliminando atrasos de inicializacao do PowerShell e permitindo fecho instantaneo da consola CMD (< 50ms).
  - Criacao do utilitario `Configurar-Arranque-Rapido-Sem-UAC.bat` para registar a tarefa de alta prioridade no Agendador de Tarefas do Windows com um unico clique.

---

## 9. Fase 9: Eliminacao de Congelamento de 5s no Servidor Web e Desambiguacao de Tarefas

* **Problemas Identificados:**  
  1. Ao desmarcar a opcao "Run Web Server" ou ao encerrar a aplicacao, a interface congelava durante exatamente 5 segundos antes de responder.
  2. O utilizador visualizou inesperadamente o design web legado de 2012 e sem atualizacao de dados, devido a colisao com uma tarefa pre-existente no Agendador de Tarefas do Windows apontando para uma instalacao antiga (`Desktop\stuff 231\LibreHardwareMonitor\LibreHardwareMonitor.exe`).
* **Causas Raiz e Solucoes:**
  - **Bloqueio de 5s:** Em `HttpServer.cs`, `StopHttpListener()` invocava `_listenerTask?.Wait(TimeSpan.FromSeconds(5))` antes de chamar `_listener?.Stop()`. Como `GetContextAsync()` bloqueia de forma sincrona ate receber um novo socket HTTP ou ser explicitamente abortado, a thread de interface aguardava 5 segundos inteiros ate ao timeout. A ordem foi invertida: `_listener?.Stop()` e chamado em primeiro lugar com tratamento dedicado de `HttpListenerException`, libertando o socket em 0ms.
  - **Desambiguacao de Tarefas:** O script `Iniciar-LibreHardwareMonitor.bat` agora pesquisa especificamente pela tarefa dedicada `LibreHardwareMonitor-CrystalStudio` e executa a limpeza prévia de processos antigos (`taskkill /F /IM LibreHardwareMonitor.Windows.Forms.exe` e `LibreHardwareMonitor.exe`), assegurando que apenas o binario do fork e executado.

---

## 10. Fase 10: Redesenho do Dashboard Web com Iconografia SVG, Zero Emojis e Maxima Performance

* **Objetivo:** Refazer a interface web completa em conformidade com as diretrizes `modern-web-guidance`, `debug-optimize-lcp` e `redesign-screen`, eliminando totalmente emojis e aplicando icones vetoriais SVG, seccao Hero de metricas vitais e isolamento de layout CSS.
* **Acoes Efetuadas:**
  - **Zero Emojis & Iconografia SVG:** Substituicao de qualquer representacao em emoji por icones SVG vetoriais leves integrados em `currentColor` para CPU, GPU, RAM, Motherboard, Discos, Ventiladores, Rede e controlo de temas.
  - **Hero Highlights:** Adicao de 4 cartoes de topo com metricas imediatas de CPU (temperatura de pacote e carga total com barra), GPU (temperatura de nucleo e carga 3D), RAM (utilizacao e percentagem) e Armazenamento (temperatura maxima e unidades ativas).
  - **Performance e LCP:** Implementacao de `content-visibility: auto` com `contain-intrinsic-size` em cada cartao para isolar o trabalho de renderizacao e garantir 60 FPS com consumo minimo de CPU.
  - **Modern Web Guidance:** Suporte nativo a `<meta name="color-scheme" content="light dark">`, prevencao de FOUC via inline script, alternador tri-state (Auto, Claro, Escuro) persistente em `localStorage`, e comutador fluido entre Vista em Cartões e Vista em Tabela Técnica.


---

## 11. Fase 11: Limpeza da Solucao, Polling Adaptativo por Tiers e Modo de Baixo Consumo na System Tray

* **Objetivo:** Executar a Fase 1 da transformacao em Master Hardware Hub, eliminando codigo legado obsoleto, estancando fugas de memoria e implementando polling adaptativo diferenciado com supressao de redesenho em segundo plano.
* **Acoes Efetuadas:**
  - **Poda de Projetos Avalonia:** Remocao dos 5 projetos Avalonia (`LibreHardwareMonitor.Avalonia.*`) e pasta de solucao de `LibreHardwareMonitor.sln`, concentrando o pipeline exclusivamente em `LibreHardwareMonitor.Windows.Forms`, `LibreHardwareMonitorLib` e `Aga.Controls`.
  - **Eliminacao de Ativos Web Obsoletos:** Remocao fisica de ficheiros jQuery 1.7, Knockout 2.1 e estilos de 2012 em `Resources/Web/` (`js/`, `css/`, `images/`), reduzindo centenas de kilobytes de ativos mortos.
  - **Extirpacao do Subsistema Gadget:** Remocao de `Gadget.cs`, `GadgetWindow.cs`, `SensorGadget.cs`, `ShowDesktop.cs`, `gadget.png` e `gadget.xcf`, eliminando hooks de janelas GDI+ e referencias de menus em `MainForm.cs`, `MainForm.Designer.cs` e `MainForm.Tree.cs`.
  - **Desacoplamento de `PawnIO_setup.exe`:** Realocacao do instalador binario de 3.22 MB de dentro dos recursos compilados para a pasta externa `tools/`, reduzindo o tamanho de `LibreHardwareMonitor.Windows.Forms.dll` de 4.56 MB para 472 KB (~90% de reducao).
  - **Consolidacao de Scripts:** Remocao de ficheiros redundantes na raiz (`Configurar-Arranque-Rapido-Sem-UAC.bat`, `Fechar-LibreHardwareMonitor.bat`, `Iniciar-Elevado.cmd`, `launch.vbs`) e integracao direta de gestao de instancia unica via `Mutex`, argumentos de encerramento (`--exit`) e elevacao (`--elevate`) em `Program.cs`.
  - **Polling Adaptativo por Tiers:** Refatoracao de `UpdateVisitor.cs` para segmentar o ciclo de leitura de hardware em 3 cadencias temporais (Tier Lento a 30s para Storage SMART e Bateria; Tier Normal a 2-5s para Memoria, Rede e PSU; Tier Critico a 800ms-2500ms para CPU, GPU e Ventoinhas).
  - **Modo Baixo Consumo na System Tray e Supressao de UI:**
    - Em `MainForm.cs` e `MainForm.Tray.cs`, suspensao total de `treeView.Invalidate()`, `UpdateShell()` e `_plotPanel.InvalidatePlot()` quando a janela esta oculta ou minimizada.
    - Comutacao automatica do timer de leitura para 3000ms-5000ms quando minimizado na bandeja.
    - Invocacao da API Win32 `EmptyWorkingSet` via `psapi.dll` associada a `GC.Collect()` na transicao para a bandeja do sistema, libertando memoria fisica nao utilizada.
  - **Otimizacao de Alocacao de Historico de Sensores:** Em `MainForm.Plot.cs` e `MainForm.cs`, desativacao automatica de `ValuesTimeWindow` (`TimeSpan.Zero`) para todos os sensores quando o painel de graficos se encontra inativo, suprimindo alocacoes contínuas de series temporais.
  - **Cache de Afinidade de Thread em MSRs:** Em `ThreadAffinity.cs`, introducao de cache local `[ThreadStatic]` para evitar chamadas de sistema `SetThreadGroupAffinity` redundantes para o mesmo grupo e mascara.


---

## 12. Fase 12: Motor de Controlo de Ventoinhas (Fan Control), Fail-Safes e UI Integrada

* **Objetivo:** Implementar a Fase 2 da transformacao em Master Hardware Hub, introduzindo controlo ativo de ventilacao seguro e de baixo overhead sobre as primitivas `IControl` (`Control.cs`) e sensores `SensorType.Control` / `SensorType.Fan` existentes em `LibreHardwareMonitorLib`.
* **Acoes Efetuadas:**
  - **Resolucao Cirurgica de Detalhes da Fase 1:**
    - Frequencia do timer em background com Fan Control ativo: `UpdateVisitor.ActiveFanControl` faz com que o Tier Critico e o PWM sejam avaliados a cada 1000ms mesmo quando minimizado, mantendo a pintura de UI GDI+ 100% suspensa.
    - Gatilho unico para `TrimWorkingSet()`: Introduzidos `TryTrimWorkingSetOnce()` e `ResetWorkingSetTrimmed()` para garantir que `GC.Collect()` e `EmptyWorkingSet` ocorrem exclusivamente na transicao para o estado minimizado/oculto, evitando hard page faults continuos no kernel.
    - Blindagem de `ThreadAffinity.cs`: Garantido que se `SetThreadGroupAffinity` falhar, a cache `_isAffinityCached` e invalidada; ao saltar syscalls redundantes por o nucleo ja corresponder a afinidade pretendida, o metodo devolve a afinidade valida para restauracao segura nos blocos finally.
  - **Subsistema Nuclear de Fan Control (`UI/FanControl/`):**
    - `FanControlTypes.cs`: Enumeracoes `FanChannelMode` (`DefaultBios`, `Fixed`, `Curve`) e `GlobalFanPreset` (`DefaultBios`, `Silent`, `Balanced`, `Performance`, `Custom`).
    - `FanCurvePoint.cs`: Estrutura imutavel com clamping de PWM (0-100%) compativel com .NET 8 e .NET Framework 4.7.2.
    - `FanCurve.cs`: Interpolacao linear entre pontos com clamping de extremos, serializacao compacta para texto e definicao de curvas de fabrica (Silent, Balanced, Performance).
    - `FanChannelConfig.cs`: Configuracao por canal persistida em `PersistentSettings` com selecao de fontes termicas (`CPU Package`, `GPU Core`, `Max(CPU, GPU)` ou sensor individual), histerese assimetrica e suavizacao temporal.
    - `FanChannelRuntime.cs`: Motor de runtime por canal com media movel (`ResponseTimeSeconds`), histerese assimetrica (+1.5 C para acelerar, -3.0 C para desacelerar), limitadores de taxa de variacao (`MaxStepUpPercent`, `MaxStepDownPercent`) e Hard Thermal Override (>= 90 C forca 100% PWM com histerese de retorno ate 82 C).
    - `FanControlEngine.cs`: Orquestrador central que descobre canais atraves de `IControl`, associa sensores RPM correspondentes, resolve temperaturas compostas, aplica perfis globais e gere a persistencia.
  - **Fail-Safes de Seguranca de Hardware:**
    - Hard Thermal Override: Alerta visual de emergencia e bloqueio automatico em 100% PWM perante temperatura do sensor alvo >= 90 C com histerese de desbloqueio aos 82 C.
    - Dead-Man's Switch: Registo estatico global que devolve todos os canais de controlo ao padrao do BIOS (`IControl.SetDefault()`) nos eventos `AppDomain.ProcessExit`, `AppDomain.UnhandledException`, `Application.ThreadException`, encerramento da aplicacao (`CloseApplication`) e termino de sessao do Windows (`SessionEnded`).
  - **Interface Fluent e Acesso Rapido:**
    - Cartao de canal `FanChannelCard.cs`: Controlo visual com selecao de modo, slider de percentagem fixa, atalhos de curvas e indicador de alerta de emergencia.
    - Painel integrado `FanControlPanel.cs`: Seletor de perfil global, telemetria termica em tempo real e lista dinamica de canais.
    - Integracao com a barra lateral Fluent (`SidebarPanel.cs`): Item dedicado "Fan Control" com iconografia vetorial `FluentIcons.ForSensorType(SensorType.Fan)`.
    - Menu de contexto na System Tray: Submenu "Perfil de Ventoinhas" para troca instantanea de perfis sem abrir a janela principal.


---

## 13. Fase 13: Subfases 3A e 3B — Hardware Tuning (GPU/CPU), Fail-Safes Rigorosos e Design System Fluent

* **Objetivo:** Implementar a Fase 3 da transformacao em Master Hardware Hub, introduzindo afinacao ativa de placas graficas (GPU Tuning) e processadores (CPU Tuning) com isolamento estrito contra BSoDs/bricking, seguidos da modernizacao visual dos componentes Fluent e eliminacao de alocacoes redundantes.
* **Acoes Efetuadas:**
  - **Otimizacoes de Performance e Refinamentos de Codigo (KISS, DRY e Zero-Allocation):**
    - `ThreadAffinity.cs`: Eliminado o bypass estatico com cache; `SetThreadGroupAffinity` gere nativamente a afinidade e preenche `previousGroupAffinity`, assegurando que os blocos `finally` restauram 100% dos nucleos sem reter a thread num unico core logico.
    - `UpdateVisitor.cs`: Leitura de timestamp concentrada uma unica vez no inicio de `VisitComputer` com `Environment.TickCount64` em .NET 8, evitando chamadas repetidas a `DateTime.UtcNow`.
    - `FanChannelRuntime.cs`: Eliminadas alocacoes LINQ (`RemoveAll`, `Average`) no calculo da media movel, substituindo-as por iteracao imperativa sem alocacoes no Heap.
    - `FanControlEngine.cs`: Criada indexacao O(1) de sensores de temperatura (`_tempSensorsById`) e cache direta dos sensores primarios de CPU e GPU.
    - `FanControlEngine.RegisterDeadManSwitch()`: Integrada subscricao automatica de `SystemEvents.SessionEnded` para restauro de emergencia da BIOS em encerramentos de sessao.
    - Suporte Multi-Runtime: Inclusao de `<RollForward>Major</RollForward>` em `Windows.Forms.csproj` e `<CsWin32PlatformTarget>x64</CsWin32PlatformTarget>` em `LibreHardwareMonitorLib.csproj`.
    - Higienizacao: Remocao fisica definitiva do diretorio `LibreHardwareMonitor.Avalonia/`.
  - **Subfase 3A — Modulo de GPU Tuning (`UI/Tuning/`):**
    - Contratos `IGpuTuningDevice` e implementacao generica `GenericGpuTuningDevice.cs` com deteccao passiva de GPUs integradas.
    - Especializacoes `NvidiaGpuTuningDevice.cs` (NVML nativo, clamping estrito) e `AmdGpuTuningDevice.cs` (AMD Overdrive).
    - `GpuTuningEngine.cs`: Orquestrador central com duplo watchdog:
      - *15s Test Watchdog:* Reverte automaticamente qualquer alteracao caso o utilizador nao confirme a estabilidade do ajuste no ecra.
      - *120s Dirty-Boot Watchdog:* Cria marca de arranque e restaura imediatamente os valores de fabrica se o sistema reiniciar ou falhar no espaco de 120 segundos.
    - `GpuTuningPanel.cs`: Interface Fluent com seletor de GPU, 4 cartoes KPI de telemetria em tempo real, sliders com duplo buffer e faixa animada de teste.
  - **Subfase 3B — Modulo de CPU Tuning (`UI/Tuning/`):**
    - `WindowsPowerPolicy.cs`: Camada universal compativel com todos os processadores (Intel, AMD Zen 1 a 5, Snapdragon ARM64) manipulando `ProcessorPerformanceBoostMode` e limites de estado de desempenho via `powrprof.dll`.
    - `IntelRaplControl.cs`: Controlo direto de limites de potencia PL1 (Long Duration) e PL2 (Short Duration) via MSR `0x610` utilizando o driver PawnIO.
    - `CpuTuningEngine.cs`: Motor central com deteccao automatica de suporte, aplicacao de perfis predefinidos (*Eco/Silencioso*, *Equilibrado Stock*, *Desempenho Maximo*) e integracao com Dirty-Boot Watchdog.
    - `CpuTuningPanel.cs`: Painel Fluent com seletor de politicas, limites de TDP e faixas de telemetria.
  - **Design System Fluent Unificado (`UI/Controls/`):**
    - `FluentMetricCard.cs`: Cartao KPI de alta performance desenhado com GDI+ e duplo buffer para visualizacao sem cintilacao de temperaturas, frequencias, potencias e cargas.
    - `FluentBadge.cs`: Indicador em pilula arredondada com temas semanticos (`Success`, `Warning`, `Danger`, `Accent`, `Neutral`).
    - `FluentSectionCard.cs`: Painel de agrupamento com cantos arredondados e borda sutil.
    - `FluentComboBox.cs`: Caixa de combinacao estilizada com cantos curvos e chevron vetorial.
    - Atualizacao de `FanControlPanel.cs` e `FanChannelCard.cs` para utilizacao integral dos novos componentes Fluent.

---

## 14. Fase 14: Unificacao Exclusiva em .NET 8.0 LTS e Blindagem de Dependencias

* **Objetivo:** Eliminar a sobrecarga de compilacao multi-target legada (.NET Framework 4.7.2 e .NET Standard 2.0), blindar o Dependabot contra versoes instaveis do ecossistema .NET 11 e unificar toda a solucao exclusivamente em .NET 8.0 LTS.
* **Acoes Efetuadas:**
  - **Tratamento de Dependencias e Dependabot (PR #4 e PR #5):**
    - Identificada duplicacao identica entre PR #4 e PR #5, bem como a tentativa de atualizacao dos pacotes `System.*` (`System.IO.Ports`, `System.Management`, `System.Resources.Extensions`, `System.Text.Json`, `System.Threading.AccessControl`) para `11.0.0`, que geravam 29 avisos de incompatibilidade e conflitos de resolucao de tipos (`MSB3277`).
    - Mantidos todos os pacotes `System.*` na versao estavel `10.0.14`.
    - Atualizado isoladamente o gerador de codigo nativo `Microsoft.Windows.CsWin32` de `0.3.367` para `0.3.371` em `LibreHardwareMonitorLib.csproj`.
    - Blindado o `.github/dependabot.yml` com regra `ignore` para versoes `>= 11.0.0` e `semver-major` nos pacotes `System.*`.
  - **Unificacao de TargetFramework em .NET 8.0:**
    - `LibreHardwareMonitorLib.csproj`: Unificado em `<TargetFramework>net8.0</TargetFramework>`, removendo `net472`, `netstandard2.0`, condicoes `Condition="'$(TargetFramework)' == 'net472'"` (como `System.Memory` 4.6.3), `<GeneratePackageOnBuild>` e `<Import Project="main.nuget.target">`.
    - `Aga.Controls.csproj`: Unificado em `<TargetFramework>net8.0-windows</TargetFramework>`, eliminadas referencias legadas a `System.Design` e adicionada supressao pontual de avisos obsoletos de 2009 (`SYSLIB0003`, `SYSLIB0006`, `SYSLIB0050`).
    - `LibreHardwareMonitor.Windows.Forms.csproj`: Migrado o SDK para `Microsoft.NET.Sdk` com `<TargetFramework>net8.0-windows</TargetFramework>`, eliminando o aviso `NETSDK1137` e removendo referencias legadas a `System.Configuration.Install` e `System.Web`.
  - **Limpeza de Diretivas Condicionais (#if Legadas):**
    - `UpdateVisitor.cs`: Removida diretiva `#if NETCOREAPP || NET8_0_OR_GREATER`, passando a invocar diretamente `Environment.TickCount64`.
    - `Mutexes.cs`: Removida compilacao condicional `#if NETFRAMEWORK`, mantendo uso direto de `MutexAcl.Create`.
    - `OpCode.cs`: Removidas diretivas e metodos de reflexao de fallback para Mono.Posix em .NET Framework, utilizando diretamente `Syscall.mmap` e `Syscall.munmap`.
    - `ByteExtensions.cs`: Removida diretiva redundante `#if NET8_0_OR_GREATER`.
  - **Ajuste de Pipelines CI (`.github/workflows/`):**
    - Atualizados `master.yml` e `pull requests.yml` para disparar em `branches: [main]` com `dotnet-version: '8.0.x'`, removendo artefatos e passos legados de `net472`, `net10.0` e Avalonia.
  - **Validacao:**
    - Compilacao de toda a solucao `LibreHardwareMonitor.sln` em Release x64 concluida com **0 Warnings e 0 Errors** em ~4 segundos.

---

## 15. Fase 15: Cartoes Bento de Telemetria e Estudio de Overlay In-Game (HUD)

* **Objetivo:** Substituir a vista por defeito de tabelas extensas no TreeViewAdv por uma grelha de cartoes Bento inteligentes de alta densidade e introduzir um sistema de sobreposicao in-game (HUD) com atalhos globais, zero input lag e personalizacao total.
* **Acoes Efetuadas:**
  - **Grelha de Cartoes Bento Inteligentes (`UI/Dashboard/`):**
    - `BentoCardBase.cs`: Classe base abstrata com desenho GDI+ arredondado, anti-aliasing, cabecalho dinamico com icones vetoriais Fluent e gestao eficiente de hover e buffers.
    - `CpuBentoCard.cs`: 4 KPIs principais (Temp Package, Carga Total %, Consumo W, Clock Pico) e matriz compacta de nucleos individuais (Core Matrix) com mini-barras horizontais.
    - `GpuBentoCard.cs`: Termica Core e HotSpot, carga %, consumo, rotacao de ventoinhas e barra visual segmentada de VRAM ocupada vs total.
    - `MemoryBentoCard.cs`: Barra visual de ocupacao de RAM fisica (Usada vs Livre em GB e %), memoria virtual swap e temperatura de modulos DIMM.
    - `StorageBentoCard.cs`: Cartoes compactos por disco com temperatura, percentagem de saude/vida util SMART, barra de ocupacao e taxas de leitura/escrita em tempo real.
    - `SystemBentoCard.cs`: Tensoes de alimentacao vitais (+12V, +5V, +3.3V, Vcore), pilulas termicas da motherboard, lista de ventoinhas ativas e debito de rede.
    - `HardwareBentoPanel.cs`: Painel responsivo que acomoda os cartoes em 1 ou 2 colunas, com sincronizacao automatica ao escopo da barra lateral e filtragem por pesquisa.
    - Integracao de seletor segmentado na barra de ferramentas: `[Vista Visual (Cartoes)]` (predefinida) vs `[Tabela Completa (Sensores Brutos)]`.
  - **Sistema de In-Game Overlay HUD (`UI/Overlay/`):**
    - `GlobalHotkeyManager.cs`: Utilizacao estrita da API nativa `RegisterHotKey` / `UnregisterHotKey` (`user32.dll`) via mensagem `WM_HOTKEY` no `WndProc`, eliminando hooks de baixo nivel (`WH_KEYBOARD_LL`) para evitar input lag e conflitos com anti-cheats.
    - `OverlayConfig.cs`: Modelo de dados com suporte a ancoras (`TopLeft`, `TopCenter`, etc.), layouts (Vertical, Horizontal, Grelha), 4 presets de estilo (`Fluent Dark`, `Minimalista Puro`, `Cyber Matrix`, `Classico RTSS`), cores personalizadas, opacidade e ordenacao de metricas.
    - `OverlayForm.cs`: Janela HUD com estilos `WS_EX_LAYERED`, `WS_EX_TOOLWINDOW`, `WS_EX_NOACTIVATE` (nunca rouba foco do jogo) e `WS_EX_TRANSPARENT` dinamico (modo click-through). Renderizacao GDI+ com numeros monoespacados (`Consolas` / `Cascadia Mono`), sombras de texto e consumo zero de CPU quando oculta.
    - `OverlayEditorPanel.cs`: Estudio de configuracao integrado na barra lateral sob o item "Overlay HUD", com gravador de atalhos e janela de pre-visualizacao ao vivo (Live Preview).
    - Opcao de contexto na arvore de sensores: "Mostrar no Overlay" para fixar qualquer sensor arbitrario no HUD.
    - Polling adaptativo inteligente: se a janela principal estiver minimizada na bandeja mas o HUD estiver visivel, o ciclo de atualizacao de 1000ms mantem-se ativo para os sensores do Overlay sem redesenhar a janela principal.
  - **Validacao:**
    - Toda a solucao compila em Release x64 com **0 Warnings e 0 Errors**.
    - Publicacao standalone Single-File validada sem avisos.

---

## 16. Fase 16: Resolucao de Excecoes em Tempo de Execucao (CreateParams e GDI+ OnPaint)

* **Objetivo:** Corrigir as excecoes reportadas em `crash.log` durante o arranque da aplicacao e a pintura dos novos cartoes Bento (`NullReferenceException` e `ArgumentException: Parameter is not valid`).
* **Acoes Efetuadas:**
  - **Blindagem do Ciclo de Vida em `OverlayForm.CreateParams`:**
    - Identificado que o construtor da classe base `Form` invoca `CreateParams` antes da atribuicao do campo `_config` no construtor derivado.
    - Adicionada verificacao de nulidade `if (_config != null && _config.ClickThrough)`, prevenindo a excecao `NullReferenceException`.
    - Adicionada verificacao em `ApplyClickThrough()` e metodo `SetOverlayForm()` em `OverlayEditorPanel` para sincronizacao correta da instancia do formulario.
  - **Resolucao do Erro GDI+ `Parameter is not valid` nos Cartoes Bento:**
    - Identificado que `BentoCardBase.DrawHeader` realizava `using (Font tf = FluentStyle.UiFontSemibold)`. Sendo uma propriedade estatica partilhada, a saida do bloco eliminava o handle GDI+ da fonte (`tf.Dispose()`), corrompendo a pintura de todos os cartoes seguintes e despoletando cruzes vermelhas de erro no WinForms.
    - Criacao de fontes e formatos de texto cacheados em `FluentStyle.cs` (`UiFontSmall`, `UiFontSmallBold`, `UiFontMini`, `MonoFont`, `MonoFontSmall`, `MonoFontKpi`, `FormatEllipsisNoWrap`, `FormatCenter`, `FormatFar`, `FormatNearCenter`, `FormatFarCenter`).
    - Atualizacao de todos os cartoes (`CpuBentoCard`, `GpuBentoCard`, `MemoryBentoCard`, `StorageBentoCard`, `SystemBentoCard`) e da janela `OverlayForm` para consumo exclusivo dessas propriedades partilhadas sem efetuar `new Font(...)` ou `using Font` no ciclo de pintura.
    - Protecao contra dimensoes nulas ou negativas em retangulos de recorte e verificacao de largura minima de celulas na matriz de nucleos de CPU.
  - **Validacao:**
    - Compilacao da solucao com **0 Warnings e 0 Errors** em 3.7 segundos.
    - Publicacao Single-File atualizada em `bin\Publish-SingleFile\`.

---

## 17. Fase 17: Redesenho Visual dos Cartoes Bento, Estudio de Overlay e Correcao de Escala de Dados

* **Objetivo:** Refinar substancialmente o design visual dos cartoes Bento e do painel de configuracao do Overlay, resolver anomalias de formatacao de dados em bytes nos sensores de memoria RAM e armazenamento, e assegurar proporcoes fluidas e densas em eMulti-Monitores.
* **Acoes Efetuadas:**
  - **Correcao da Escala de Dados (Bytes para Gigabytes):**
    - Identificado que os sensores `SensorType.Data` em `TotalMemory`, `VirtualMemory` e `StorageDevice` reportam valores brutos em bytes (ex: `12326649856.0`), resultando na apresentacao incorreta de "12326649856,0 GB".
    - Aplicada conversao por `1024^3` (`UnitManager.BytesToGigaBytes`) em `MemoryBentoCard.cs`, `StorageBentoCard.cs` e `OverlayForm.cs`.
    - Apresentacao correta de memoria fisica (ex: `11.5 GB de 16.0 GB (73%)`) e de armazenamento com espaco ocupado em relacao a capacidade total do disco.
  - **Evolucao Visual dos Cartoes Bento (`UI/Dashboard/`):**
    - `BentoCardBase.cs`: Redesenho dos KPI boxes em mini-cartoes com superficie arredondada (6px), borda suave, rotulo em maiusculas e valor em destaque com unidade e mini-barra de progresso. Icone de cabecalho emoldurado em caixa com fundo translucido.
    - `HardwareBentoPanel.cs`: Redefinicao da grelha fluida baseada em largura ideal de ~380px, gerando de 1 a 4 colunas proporcionadas conforme a resolucao do monitor, eliminando o esticamento horizontal excessivo.
    - `CpuBentoCard.cs`: Reorganizacao da matriz de nucleos (Core Matrix) com espacamento adequado para 14 a 20 threads e 4 KPIs destacados.
    - `GpuBentoCard.cs`: 4 KPIs individuais (Temp Core com HotSpot, Carga, Consumo e Clock), barra de VRAM e estado de ventilacao.
    - `SystemBentoCard.cs`: Implementada travessia recursiva de `SubHardware` no Motherboard para descoberta dos sensores do chip Super I/O (tensoes +12V, +5V, +3.3V, Vcore e temperaturas de VRM/Motherboard), com adaptacao inteligente para evitar areas vazias.
  - **Modernizacao do Estudio de Overlay (`OverlayEditorPanel.cs`):**
    - Substituicao de caixas de texto com fundo branco por inputs com tema escuro e cantos limpos.
    - Substituicao de botoes de reordenacao por setas estilizadas em flat mode.
    - Adicao de mostradores visuais de cor (color swatches) de 16x16 ao lado dos botoes de cor.
    - Pre-visualizacao ao vivo (Live Preview) enriquecida com simulacao de tela de jogo, posicionamento real por ancora, sombras e barras de progresso.
  - **Validacao:**
    - Compilacao da solucao com **0 Warnings e 0 Errors**.
    - Executavel Single-File validado e atualizado em `bin\Publish-SingleFile\`.

---

## 18. Fase 18: Otimizacao de Responsividade da Navegacao e Correcao da Faixa de Sensores de Topo

* **Objetivo:** Resolver a anomalia de congelamento e falta de atualizacao dos sensores de topo em "All devices", eliminar a latencia extrema/bloqueio na alternancia de paginas na barra lateral, e proteger o motor de renderizacao GDI+ contra excecoes de limites.
* **Acoes Efetuadas:**
  - **Correcao da Faixa de Sensores de Topo (`SummaryPanel.cs` e `SummaryMetrics.cs`):**
    - Identificada a causa raiz de excecoes GDI+ (`Parameter is not valid` e `ArgumentOutOfRangeException`): no redimensionamento ou em larguras reduzidas, coordenadas com valor NaN ou dimensoes negativas geravam excecoes no pipeline WinForms. Adicionado controlo estrito de limites, clamp de raios e protecao try/catch no metodo `OnPaint`.
    - Eliminado o bloqueio de contagem decrescente estatica (`_summaryResolveCountdown` que parava ao atingir 0). Implementada resolucao dinamica periodica e re-resolucao quando metricas estao pendentes ou hardware e adicionado.
    - Implementada enumeracao recursiva de sensores em `SummaryMetrics.cs`, percorrendo `hardware.SubHardware` e garantindo descoberta de CPU Package, VCore na Super I/O da Motherboard, e metricas de GPU e RAM sem depender de igualdades literais rigidas.
  - **Eliminacao da Latencia de Navegacao (Troca Instantanea de Paginas):**
    - Identificado que em cada clique da `SidebarPanel`, o metodo `ApplyScope` executava `RestoreExpandedState()` iterando sincronicamente por `treeView.AllNodes.ToList()` (mais de 500 nos), mesmo com a arvore oculta no modo de Cartoes Bento.
    - Otimizada a navegacao para desacoplar a manipulacao da arvore do modo visual: no modo Bento, a navegacao e direta e instantanea (0 ms de latencia), executando a expansao da arvore apenas quando o utilizador comuta expressamente para a vista de Tabela.
    - Otimizado o `FanControlPanel.cs` para evitar a destruicao e recriacao de dezenas de controlos WinForms em cada clique de navegacao; a reconstrucao estrutural ocorre apenas no arranque ou por mudanca real de canais.
    - Centralizado o controlo de visibilidade de paginas (`NavigateView`) garantindo que apenas o painel ativo permanece visivel e consome ciclos de atualizacao.
  - **Calibracao do Polling no `UpdateVisitor.cs`:**
    - Ajustado o limiar de amostragem em foreground para evitar que pequenas variacoes de jitter de timer no Windows descartassem ciclos de atualizacao a 500 ms / 1000 ms.
  - **Validacao e Conformidade:**
    - Compilacao e publicacao da solucao com **0 Warnings e 0 Errors**.
    - Rigorosa conformidade com a politica de Zero Emojis.

---

## 19. Fase 19: Reformulacao Arquitetural do Estudio de Overlay, Transparencia Win32 Nativa e Padronizacao Fluent dos Cartoes Bento

* **Objetivo:** Resolver as 5 falhas criticas identificadas na integracao dos controlos de design system no estúdio de Overlay e nos cartoes Bento, eliminando controlo legado Win32, corrigindo a transparencia do HUD em jogos via API nativa do Windows, e assegurando total coerencia visual e de escala de telemetria.
* **Acoes Efetuadas:**
  - **Reconstrucao Integral do `OverlayEditorPanel.cs`:**
    - Eliminacao de todos os controlos legados Win32 dos anos 90 (`TrackBar`, `TextBox` nativo, `TableLayoutPanel` e posicionamento manual por `Point`).
    - Adocao estrita da arquitetura Fluent comprovada no `CpuTuningPanel.cs`: viewport com `ScrollHost` e `StackPanel` vertical, cartoes estruturados com `FluentSectionCard` utilizando as propriedades `.Title` e `.Subtitle` (restaurando os cabecalhos de seccao e a linha divisoria subtil).
    - Configuracoes parametrizadas via `SettingRow` em conjunto com `FluentSlider` (para opacidade, tamanho de fonte e raio de cantos) e `FluentTextBox` (para edicao de rotulos personalizados de metricas com sublinhado accent).
    - Barra de ferramentas de topo (`ToolbarRow`) com botao accent de ativacao do HUD, botao de captura de atalho global (`GlobalHotkeyManager`) e `FluentBadge` de estado sincronizado.
    - Card dedicado de simulacao ao vivo (`PreviewCanvas`) que desenha a geometria exata do HUD sobre uma grelha escura de jogo.
  - **Transparencia Nativa Per-Pixel Alpha no `OverlayForm.cs`:**
    - Implementado motor de composicao de janela layered via Win32 P/Invoke `UpdateLayeredWindow` com Bitmap 32-bpp PARGB (`PixelFormat.Format32bppPArgb`), GDI Memory DC (`CreateCompatibleDC`, `SelectObject`) e estrutura `BLENDFUNCTION` (`AC_SRC_OVER`, `AC_SRC_ALPHA`).
    - Eliminadas caixas cinzentas opacas e bordas serrilhadas: os jogos em Borderless/Windowed recebem composicao translucida suave com anti-aliasing puro e texto razor-sharp.
    - Modo arrastavel fluido quando `ClickThrough == false`, permitindo mover o HUD livremente com o rato e gravando a posicao como ancora personalizada.
    - Resolucao de sensores corrigida: filtragem do clock de barramento ("Bus Speed" de 100 MHz) no CPU para captura do pico real de frequencia dos nucleos; travessia recursiva de `SubHardware` para deteção de ventoinhas no Super I/O; e normalizacao universal de VRAM e RAM com `ToGigabytes`.
  - **Modernizacao e Padronizacao da Grelha Bento (`HardwareBentoPanel.cs`):**
    - Substituicao do `FlowLayoutPanel` e barra de scroll nativa por `ScrollHost` + `WrapGrid` (`MinColumnWidth = 380`, `Gap = PageMetrics.Gap`), garantindo colunas com larguras iguais e linhas niveladas sem efeito de degraus tortos.
    - Sincronizacao dinamica de novos cartoes de armazenamento (`StorageBentoCard`) sem quebras de layout nem repeticao de instancias.
    - Pesquisa avancada em tempo real inspecionando titulos, subtitulos e palavras-chave de categoria de hardware.
  - **Refinamento dos Cartoes Bento (`UI/Dashboard/`):**
    - `BentoCardBase.cs`: Eliminado o efeito de hover global e contorno azul que causava cintilacao ao mover o cursor sobre os cartoes; adicionada linha divisoria hairline no cabecalho; e migracao exclusiva para `TextRenderer.DrawText` no metodo `DrawKpiBox`, prevenindo sobreposicoes de texto decorrentes de `g.MeasureString`.
    - `CpuBentoCard.cs`: Altura dinamica calculada pelo numero de linhas da matriz de nucleos (`Math.Ceiling(_cores.Count / cols)`); nome do nucleo fixado a esquerda e percentagem fixada a direita em cada celula.
    - `GpuBentoCard.cs`: Simplificacao do rotulo para "TEMP. CORE", normalizacao de VRAM e altura padronizada em 260px.
    - `SystemBentoCard.cs`: Grelha 2x2 estruturada para tensoes e arrefecimento (CPU Vcore, Linha +12V/+5V, Temp. Placa-Mae, Ventoinha Principal) acompanhada de seccao dedicada para trafego de rede (Download/Upload) e resumo de ventoinhas ativas.
    - `MemoryBentoCard.cs` e `StorageBentoCard.cs`: Metodo universal `ToGigabytes` implementado na classe base, tratando corretamente dados em bytes, megabytes e gigabytes e eliminando os valores anormais de "13213213 GB".
  - **Validacao e Conformidade:**
    - Compilacao da solucao com **0 Warnings e 0 Errors**.
    - Publicacao Single-File atualizada em `bin\Release\net8.0-windows\win-x64\publish\`.
    - Rigorosa observancia da regra de Zero Emojis.

---

## 20. Fase 20: Correcao do Topo Cortado, Atualizacao em Tempo Real sem Latencia e Cartoes Bento Expansiveis

* **Objetivo:** Corrigir o corte geometrico dos botoes de topo da barra de ferramentas, eliminar a latencia na atualizacao dos sensores nos cartoes Bento comparativamente a tabela, alinhar as casas decimais de telemetria, corrigir a resolucao de memoria virtual e dotar todos os cartoes Bento de suporte a expansao interativa ao clique (`IsExpanded`).
* **Acoes Efetuadas:**
  - **Resolucao do Topo Cortado (`PageLayout.cs` e `MainForm.Layout.cs`):**
    - Identificada causa raiz em `PageMetrics.ArrangeRow`: a propriedade `container.DisplayRectangle` do WinForms ja inclui o desconto do `Padding`. O codigo subtraia o `Padding` uma segunda vez, reduzindo a altura util e posicionando os botoes em `Y = -6px`.
    - Substituido o calculo por coordenadas limpas baseadas em `container.ClientSize` e `container.Padding`.
    - Ajustado `_toolbar` para `Height = 40px` com `Padding(0, 4px, 0, 4px)`, `_content` com `Padding(0, 8px, gutter, gutter)` e `_hardwareBentoPanel` com `Padding(0, 8px, 0, 0)`, eliminando qualquer corte no topo de `SearchBox`, `Vista Visual` e `Tabela Completa`.
  - **Eliminacao do Atraso de Atualizacao dos Sensores:**
    - `UpdateVisitor.cs`: Removido o throttling artificial de 2s a 15s em primeiro plano (`LowPowerMode == false`). Todos os componentes de hardware sao agora atualizados a cada ciclo. Os intervalos de poupanca energetica aplicam-se exclusivamente quando minimizado na System Tray (`LowPowerMode == true`).
    - `MainForm.cs`: Subscrito o evento `backgroundUpdater.RunWorkerCompleted` para atualizar de imediato a UI (`_hardwareBentoPanel`, `treeView`, `UpdateShell`, paineis de tuning e ventoinhas) assim que a leitura assincrona termina. O `Timer_Tick` dispara de forma limpa o proximo ciclo de background, eliminando o atraso de 1 tick na interface.
    - Chamada explicita de `ApplyAdaptivePolling()` e disparo do primeiro ciclo de atualizacao logo no final do construtor de `MainForm`.
  - **Alinhamento de Precisao Decimal com a Tabela:**
    - Temperaturas formatadas com 1 casa decimal (`:F1`, ex: `31,4 °C`).
    - Cargas de CPU/GPU e percentagens formatadas com 1 casa decimal (`:F1`, ex: `1,4 %`).
    - Potencia formatada com 1 casa decimal (`:F1`, ex: `4,2 W`).
    - Tensao Vcore formatada com 3 casas decimais (`:F3`, ex: `0,732 V`) e linhas de tensao +12V/+5V com 2 casas decimais (`:F2`, ex: `12,04 V`).
  - **Resolucao Visual e Dados de Memoria Virtual:**
    - `MemoryBentoCard.cs`: Titulo da seccao alterado para `"MEMÓRIA FÍSICA"`, prevenindo colisao de texto. Atualizada a assinatura para receber a lista completa de hardwares, pesquisando sensores de memoria virtual no objeto correspondente (`Virtual Memory`) e exibindo a ocupacao real em GB (ex: `14,2 GB`) em vez de `-- GB`.
    - `CpuBentoCard.cs`: Folga inferior de 28px na matriz de nucleos para impedir o encosto da ultima linha (`C15..C19`) a borda do cartao.
  - **Cartoes Bento Interativos e Expansiveis (`IsExpanded`):**
    - `BentoCardBase.cs`: Adicionadas as propriedades `IsExpanded`, evento `ExpansionChanged`, cursor `Hand`, realce suave da borda no hover (`1.5f`) sem piscar o fundo, indicacao discreta `"Clique para recolher [^] / mais detalhes [v]"` e metodo `DrawExpandedSensorList` para desenho de grelha em 2 colunas com efeito zebrado.
    - `CpuBentoCard.cs`: Expandivel para apresentar temperaturas individuais de todos os nucleos, frequencias por nucleo, VIDs e potencias por plano.
    - `GpuBentoCard.cs`: Expandivel para apresentar HotSpot, memoria de video, frequencias de shader/video, motores D3D (3D, Copy, Video Decode), controlo de ventilador e VRAM livre/total.
    - `MemoryBentoCard.cs`: Expandivel para detalhe completo de memoria fisica e virtual, cargas e temporizacoes SPD.
    - `StorageBentoCard.cs`: Expandivel com taxas de transferencia, total de bytes lidos/escritos e lista de atributos S.M.A.R.T.
    - `SystemBentoCard.cs`: Expandivel com todas as temperaturas da motherboard/superio, todas as tensoes secundarias, todas as ventoinhas em RPM e % e throughput de adaptadores de rede.
    - `HardwareBentoPanel.cs`: Auto-expansao imediata do cartao correspondente quando o utilizador seleciona um dispositivo individual na barra lateral.
  - **Validacao e Sincronizacao de Ficheiros:**
    - Compilacao com `dotnet build` concluida com **0 Warnings e 0 Errors**.
    - Binario Single-File compilado com sucesso em `bin\Publish-Release\`.
    - Todos os ficheiros `.cs` e executavel sincronizados na pasta `C:\Users\tiago\Desktop\yea\LHH`.

---

## 21. Fase 21: Estudio de HUD Interativo com Drag-and-Drop, Renderizacao Zero-Allocation e Blindagem GDI+

* **Objetivo:** Implementar o estudio de HUD interativo com posicionamento livre de sensores por arrasto do rato (`FreeCanvas`), personalizacao de cores por sensor, modo de cores termicas dinamicas, formatos selecionaveis de memoria RAM, eliminacao definitiva de quebras de linha em textos de telemetria, renderizacao sem alocacoes GC por tick no `OverlayForm.cs` e blindagem completa contra excecoes GDI+ (`Parameter is not valid` e `NullReferenceException`).
* **Acoes Efetuadas:**
  - **Blindagem GDI+ e Prevencao de Erros de Execucao:**
    - `FluentStyle.RoundedRectangle`: Adicionada protecao explicita contra dimensoes nulas ou negativas (`bounds.Width <= 0 || bounds.Height <= 0`), eliminando a excecao nativa `Parameter is not valid` do GDI+ que causava o "X vermelho" nos cartoes WinForms.
    - `BentoCardBase.cs`: Adicionada guarda em `OnPaint` (`Width <= 1 || Height <= 1`) e substituidos simbolos unicode remanescentes por `[^]` e `[v]`.
    - `FluentStyle.cs`: Configuradas as flags `FormatFlags = StringFormatFlags.NoWrap` e `Trimming = StringTrimming.None` em todos os formatos centrais e alinhados (`FormatCenter`, `FormatFar`, `FormatNearCenter`, `FormatFarCenter`), impedindo que textos longos sofram quebra de linha ou colisao vertical.
    - `UpdateVisitor.cs`: Verificacao defensiva de `hardware.SubHardware != null` e `hardware != null` antes da iteracao, prevenindo `NullReferenceException`.
    - `MainForm.cs`: Transferida a invalidacao de graficos (`_plotPanel.InvalidatePlot()`) para `BackgroundUpdater_RunWorkerCompleted`, garantindo execucao estrita na thread de UI e prevenindo operacoes cross-thread.
    - `Program.cs`: Mecanismo robusto `LogCrash` com escrita concorrente em `BaseDirectory\crash.log` e `%LOCALAPPDATA%\LibreHardwareHub\crash.log`.
  - **Estudio HUD e Posicionamento Drag-and-Drop (`FreeCanvas`):**
    - `OverlayConfig.cs`:
      - Introduzido o novo modo de layout `OverlayLayout.FreeCanvas`.
      - Expandida a classe `OverlayMetricItem` com `CustomLabelColor`, `CustomValueColor`, `UseDynamicColor`, `ShowBar`, `GridX`, `GridY` e `DisplayFormat`.
      - Adicionado o assistente `ApplyAutoLayout(OverlayLayout layout)` para recalcular coordenadas em grelha, horizontal ou vertical.
      - Configuraveis os limiares termicos (`TempWarnC`, `TempCritC`, `CoolColor`, `WarmColor`, `HotColor`).
      - Serializacao e desserializacao completas com compatibilidade retroativa em `Save()` e `Load()`.
    - `OverlayEditorPanel.cs`:
      - `PreviewCanvas`: Suporte completo a arrasto interativo com o rato (`MouseDown`, `MouseMove`, `MouseUp`), grelha magnetica com passo de 8px e linhas-guia tracejadas de alinhamento em tempo real.
      - Barra de alinhamento rapido no topo do cartao de preview: `[Empilhar na Vertical]`, `[Fila Horizontal]` e `[Grelha 2 Colunas]`.
      - Linhas de configuracao de metricas em `RebuildMetricsList`: seletor de visibilidade, edicao de titulo personalizado, seletor de cor do rotulo, seletor de cor do valor, alternador dinamico de cor termica, seletor de formato de RAM cíclico (`[GB + %]`, `[So GB]`, `[Usado / Total]`), alternador de barra de progresso e ordenacao `[^]` / `[v]`.
      - Valores simulados contextualizados no preview por tipo de sensor, corrigindo a exibicao de "Hora" para relogio real `HH:mm:ss`.
  - **Renderizacao Zero-Allocation no `OverlayForm.cs`:**
    - Implementado cache persistente de bitmap 32bpp (`_cachedBitmap`) e contexto grafico (`_cachedGraphics`), realocados apenas quando as dimensoes uteis mudam e limpos a cada ciclo com `Clear(Color.Transparent)`.
    - Pinceis e canetas GDI+ reutilizaveis (`_paintBrush`, `_paintPen`), zerando a pressao no Garbage Collector durante jogos.
    - Medicao dimensional precisa com `probeG.MeasureString` para ajuste dinamico das dimensoes da janela layered a geometria exata do texto sem cortes.
    - Suporte a `FreeCanvas`, cores customizadas por item e modos de cores por severidade termica configuraveis.
  - **Validacao e Sincronizacao de Ficheiros:**
    - Compilacao da solucao com **0 Warnings e 0 Errors**.
    - Executavel Single-File gerado em `bin\Publish-Release\LibreHardwareMonitor.Windows.Forms.exe`.
    - Todos os ficheiros modificados e executavel sincronizados na pasta `C:\Users\tiago\Desktop\yea\LHH`.
    - Conformidade integral com a regra de Zero Emojis.

---

## 22. Fase 22: Correcao de Colunas e Ajuste de Altura na Lista Expandida dos Cartoes Bento

* **Objetivo:** Resolver a discrepancia de calculo de colunas em `BentoCardBase.DrawExpandedSensorList()` que provocava o corte de sensores detalhados na expansao dos cartoes Bento e sincronizar a altura de linha da `WrapGrid` quando `Height` e alterado via `UpdateSensors`.
* **Acoes Efetuadas:**
  - **Ajuste do Limiar de Colunas em `BentoCardBase.cs`:**
    - Alterada a condicao de deteccao de 2 colunas para `int cols = availWidth > LogicalToDeviceUnits(300) ? 2 : 1;` (anteriormente `> 480`). Com larguras tipicas de cartao de 380px a 420px na grelha, a lista detalhada e agora renderizada com consistencia em 2 colunas compactas.
  - **Sincronizacao de Altura e Re-layout Imediato em `UpdateSensors`:**
    - Em `CpuBentoCard.cs`, `GpuBentoCard.cs`, `MemoryBentoCard.cs`, `StorageBentoCard.cs` e `SystemBentoCard.cs`:
      - Guardada a altura anterior `prevHeight = Height` antes de chamar `RecalculateCardHeight()`.
      - Se a altura do cartao mudar durante o ciclo de telemetria, e invocado `Parent?.PerformLayout();`, forcando a `WrapGrid` a ajustar de imediato o espacamento e a altura da linha correspondente sem sobreposicoes.
      - Alinhado o calculo de `extraRows` em `RecalculateCardHeight()` para usar a mesma regra de deteccao de colunas (`detCols`), garantindo proporcao matematica exata entre o espaco alocado e o numero de linhas desenhadas.
  - **Validacao e Sincronizacao de Ficheiros:**
    - Compilacao com `dotnet build` concluida com **0 Warnings e 0 Errors**.
    - Binario Single-File atualizado em `bin\Publish-Release\LibreHardwareMonitor.Windows.Forms.exe`.
    - Todos os ficheiros `.cs` atualizados e executavel sincronizados em `C:\Users\tiago\Desktop\yea\LHH`.
    - Rigorosa observancia da regra de Zero Emojis.

---

## 23. Fase 23: Estudio de Overlay Simplificado, Cartoes Bento em Linha Inteira e Navegacao por Seccoes

* **Objetivo:** Dar mais controlo sobre o HUD com menos passos, corrigir a carga de GPU que nao atualizava no overlay, tornar legiveis os cartoes Bento expandidos, facilitar a navegacao e reduzir o trabalho feito a cada ciclo de sensores.
* **Correcao da Carga de GPU no Overlay:**
  - **Causa raiz:** `OverlayForm.UpdateTelemetry` percorria todas as GPUs e escrevia as mesmas chaves (`gpu_load`, `gpu_temp`, ...). Num PC com placa dedicada e grafica integrada, a integrada (parada) era lida por ultimo e substituia os valores da placa em uso.
  - **Correcao:** `OverlayTelemetry` le apenas a GPU principal, escolhida por `SensorLookup.PrimaryGpu` (NVIDIA/AMD antes de Intel), a mesma regra dos cartoes e do resumo KPI. O mesmo defeito existia na leitura "Rede D/U" (o ultimo adaptador ganhava); passou a somar todos os adaptadores.
* **Overlay (`UI/Overlay/`):**
  - `OverlayRenderer` e o unico codigo de layout e pintura; a janela real e a pre-visualizacao usam-no, pelo que a pre-visualizacao e identica ao HUD e mostra leituras reais em vez de valores ficticios.
  - `OverlayTelemetry` guarda os sensores em cache (reavaliados a cada 10 ciclos ou quando o hardware/lista de leituras muda) e indica se algum texto mudou; sem alteracoes nao ha repintura.
  - `OverlayForm` pinta numa seccao DIB persistente selecionada num DC de memoria (deixou de copiar o bitmap com `GetHbitmap` em cada frame), volta a afirmar o topmost em cada frame, limita a posicao personalizada ao ecra e grava a posicao ao terminar o arrasto. Medido: cerca de 100 bytes alocados e 1,6 ms por frame.
  - Novas opcoes: disposicao em grelha com 2 a 4 colunas, ocultar rotulos, espacamento, espessura da borda, margem ao ecra, escolha de ecra, ancora centro inferior, limites de temperatura de aviso/critica, leitura "GPU Ventoinha", botao "Repor aspeto" e atalho configuravel para bloquear/mover.
  - "Adicionar sensor..." abre um menu Hardware > Tipo > Sensor com qualquer sensor do PC; leituras personalizadas mostram unidade e podem ser removidas.
  - A ordem das leituras passou a ser a ordem da lista e e persistida (antes perdia-se ao reiniciar).
  - Arrastar uma leitura na pre-visualizacao passa a disposicao livre a partir das posicoes atuais, sem saltos.
  - `FluentColorPicker.cs`: botoes de cor com amostra visivel e flyout com quadrado saturacao/brilho, barra de matiz, paleta, campo hexadecimal e aplicacao imediata; as cores por leitura podem ser repostas para seguir a cor geral.
  - Corrigida a sobreposicao dos botoes de alinhamento sobre o titulo do cartao de pre-visualizacao.
* **Cartoes Bento (`UI/Dashboard/`):**
  - Os cartoes de uma linha tem sempre a mesma altura (`IWrapGridItem` em `WrapGrid`).
  - Um cartao expandido ocupa a largura total, mantem a posicao vertical onde foi clicado e lista todos os sensores agrupados por tipo (ou por dispositivo, em memoria e rede); grupos pequenos ficam lado a lado e grupos grandes distribuem-se por varias colunas.
  - Chevron no cabecalho em vez do texto "Clique para...". Voltar a "Visao geral" recolhe os cartoes.
  - Os sensores detalhados so sao recolhidos enquanto o cartao esta expandido; as pesquisas deixaram de usar LINQ.
* **Navegacao (`UI/Controls/SidebarPanel*.cs`, `MainForm.Layout.cs`):** seccoes recolhiveis com estado persistido (Rede recolhida por omissao), botao de modo compacto (`navigation.sidebar`), setas/Home/End, `Ctrl+1` a `Ctrl+5`, indicador de scroll e tooltips apenas quando o texto nao cabe.
* **DRY:** `UI/SensorLookup.cs` substitui a logica duplicada de escolha de sensores e de formatacao em `SummaryMetrics`, nos cinco cartoes e no overlay. `FluentStyle` guarda em cache a lista de fontes instaladas.
* **Validacao:** `dotnet build -c Release -p:Platform=x64` com 0 avisos e 0 erros; paginas renderizadas para imagem e HUD real capturado do ecra num harness externo ao repositorio, sem privilegios de administrador (sensores de motherboard e temperaturas de CPU nao disponiveis nesse modo, pelo que nao foram verificados visualmente).

---

## 24. Fase 24: Aplicacao Instalavel "Libre Hardware" (Executavel Proprio, Dados em AppData e Instalador)

* **Objetivo:** Deixar de depender de um `.bat` e de uma pasta de build: a aplicacao passa a ter nome e executavel proprios, instalador, atalhos e desinstalador.
* **Identidade:**
  - Executavel `LibreHardware.exe` (antes `LibreHardwareMonitor.Windows.Forms.exe`), com produto, descricao e versao nas propriedades do ficheiro. Nome visivel "Libre Hardware" no titulo, bandeja e "Sobre".
  - Mantido o icone existente (`Resources\icon.ico`). Nota: o maior tamanho do ficheiro e 48x48, pelo que aparece pouco nitido em vistas de icones grandes. (Substituido na Fase 36 por um icone novo de 16 a 256 px.)
  - Namespaces, nome do projeto e nome do mutex de instancia unica nao foram alterados (uma build antiga e uma nova nunca correm em simultaneo).
* **Dados do utilizador (`Utilities/AppInfo.cs`):** definicoes, registos CSV e `crash.log` passam para `%AppData%\Libre Hardware\`; modo portatil com `portable.txt`; migracao automatica do `.config` antigo na primeira execucao.
* **Fecho limpo por linha de comandos:** `--exit` terminava o processo a forca, deixando as ventoinhas na ultima velocidade. Agora sinaliza um evento nomeado; a instancia em execucao fecha pelo caminho normal (ventoinhas devolvidas a BIOS, definicoes gravadas). So ha terminacao forcada apos 10 s sem resposta.
* **PawnIO:** a extracao do instalador do driver truncava para 0 bytes o `PawnIO_setup.exe` existente na pasta quando o recurso embutido nao existia. Passa a usar a copia ao lado do executavel (ou o recurso), sempre a partir da pasta temporaria.
* **Distribuicao:** `scripts\Publicar-Release.ps1` publica o executavel autonomo (com o .NET incluido, comprimido) e gera `dist\LibreHardware-<versao>-Setup.exe` e `dist\LibreHardware-<versao>-portable.zip`. `installer\LibreHardware.iss` instala em Program Files, cria atalhos, oferece arranque com o Windows (tarefa agendada criada pela propria aplicacao com `--register-startup`) e instalacao do PawnIO, e fecha a instancia em execucao antes de atualizar.
* **Validacao:** build Release com 0 avisos; os dois pacotes foram gerados (cerca de 62 MB cada) e as propriedades e o icone do executavel confirmados. O instalador, a desinstalacao, a migracao de definicoes e o arranque do executavel autonomo nao foram executados nesta sessao (requerem elevacao UAC); a opcao silenciosa do PawnIO (`-install -silent`) tambem nao foi exercitada.
* **Sem assinatura digital:** o Windows SmartScreen mostra um aviso ao executar o instalador.

---

## 25. Fase 25: Rebranding Oficial para "LibreHardwareHub", Executavel Self-Contained e Instalacao Resiliente do PawnIO

* **Objetivo:** Concluir o lancamento oficial com o nome definitivo "LibreHardwareHub" em toda a interface e sistema operativo, criar pacote ZIP portatil 100% autonomo (sem dependencia do .NET 8 na maquina de destino) e blindar a instalacao inicial do driver PawnIO para utilizadores em computadores recem-formatados.
* **Rebranding Integral para "LibreHardwareHub":**
  - `LibreHardwareMonitor.Windows.Forms.csproj` e `Directory.Build.props`: configurados `<AssemblyName>LibreHardwareHub</AssemblyName>`, `<AssemblyTitle>LibreHardwareHub</AssemblyTitle>`, `<Product>LibreHardwareHub</Product>` e `<Copyright>LibreHardwareHub Contributors</Copyright>`. O executavel compilado e gerado como `LibreHardwareHub.exe`.
  - `Utilities/AppInfo.cs`: atualizados `Name = "LibreHardwareHub"`, `Id = "LibreHardwareHub"`, `ExitEventName = "Global\\LibreHardwareHub_Exit_Event"` e directoria de dados para `%AppData%\LibreHardwareHub\`.
  - `MigrateLegacyConfig()`: suporte a migracao automatica de ficheiros legados a partir de `%AppData%\Libre Hardware\`, `%AppData%\LibreHardware\` e da directoria local do executavel.
  - `Program.cs`: atualizados `SingleInstanceMutexName` para `"Global\\LibreHardwareHub_SingleInstance_Mutex"`, evento de fecho limpo com suporte retrocompativel a instancias anteriores e todas as caixas de dialogo.
  - `MainForm.cs` e `MainForm.Designer.cs`: titulo dinamico com versao e timestamp de build (`LibreHardwareHub v0.9.6 [Build: yyyy-MM-dd HH:mm]`), nome predefinido do relatorio `"LibreHardwareHub.Report.txt"` e titulos informativos em portugues.
  - `AboutBox.cs` e `AboutBox.Designer.cs`: titulo e rotulos atualizados para `LibreHardwareHub` com apontador para o repositorio oficial `https://github.com/hukapa/LibreHardwareHub`.
  - `SystemTray.cs`: texto do icone principal na bandeja definido como `LibreHardwareHub`.
  - `Utilities/Logger.cs`: formato do ficheiro CSV atualizado para `"LibreHardwareHubLog-{0:yyyy-MM-dd}{1}.csv"`.
  - `UI/StartupManager.cs`: tarefa do Agendador de Tarefas do Windows e chaves de registo atualizadas para `"LibreHardwareHub"` com remocao automatica de tarefas legadas residuais.
  - `Utilities/HttpServer.cs` e `Resources/Web/index.html`: Realm HTTP e titulos HTML atualizados para `"LibreHardwareHub"`.
* **Correcao Resiliente do Driver PawnIO para Novos Utilizadores:**
  - `MainForm.cs`: `InstallPawnIO()` verifica em primeiro lugar se o instalador `PawnIO_setup.exe` ja se encontra presente na pasta da aplicacao (como distribuido no pacote ZIP portatil). Se existir, executa-o diretamente com `-install` e elevacao UAC sem apagar o binario no bloco `finally`.
  - Ficheiros extraidos temporariamente para `Path.GetTempPath()` mantem a limpeza automatica no bloco `finally`.
  - Mensagens das caixas de confirmacao traduzidas para portugues claro e cordial.
* **Pipeline de Publicacao do ZIP Portatil Autonomo:**
  - `scripts/Publicar-Release.ps1`: publicacao em modo `Self-Contained` (`--self-contained true`, `PublishSingleFile=true`, `IncludeNativeLibrariesForSelfExtract=true`, `EnableCompressionInSingleFile=true`), gerando binario autonomo comprimido.
  - Criacao automatica da pasta `dist\LibreHardwareHub-Portable\` e arquivo comprimido `dist\LibreHardwareHub-v0.9.6-Portable.zip` contendo:
    1. `LibreHardwareHub.exe` (executavel unico autonomo).
    2. `PawnIO_setup.exe` (instalador do driver Ring-0).
    3. `portable.txt` (marcador para armazenamento local das definicoes).
    4. `LEIAME.txt` (guia rapido de arranque em portugues).
    5. `LICENSE.txt` (termos de licenca MPL 2.0).
  - Atualizado o script `installer/LibreHardware.iss` para produzir `dist\LibreHardwareHub-v0.9.6-Setup.exe`.
* **Validacao:**
  - Compilacao da solucao com `dotnet build` concluida com 0 avisos e 0 erros.
  - Pacote `dist\LibreHardwareHub-v0.9.6-Portable.zip` gerado com sucesso (62.1 MB) e verificado.
  - Sincronizacao integral dos binarios e fontes com a pasta `C:\Users\tiago\Desktop\yea\LHH`.
  - Conformidade estrita com a regra de Zero Emojis.

---

## 26. Fase 26: Pagina "Saude dos Discos" (Avaliador S.M.A.R.T./NVMe e Cartoes por Disco)
* **Objetivo:** Verificar a vida dos discos de forma minimalista, numa aba propria, sem custo enquanto nao estiver aberta.
* **Avaliador (`UI/DiskHealth/DiskHealthEvaluator.cs`):** Logica pura sobre o `DiskInfoToolkit.Devices.StorageDevice` ja lido pelo poller. O veredicto do proprio disco (`HealthStatus`, mesmo metodo do CrystalDiskInfo) e a base; as regras so o agravam e explicam o motivo.
  - ATA: setores realocados (05), pendentes (C5), incorrigiveis (C6, BB), repeticoes de arranque (0A) e qualquer atributo no limite do fabricante (Mau). Erros CRC (C7) aparecem so como informacao, porque normalmente sao o cabo.
  - NVMe (log SMART 0x02): bits de aviso critico, reserva disponivel no limite e erros de integridade de dados.
  - Vida <= 10%, temperatura no limite critico, disco sem dados SMART (USB/RAID) e disco em repouso.
  - HDD identificado pelos atributos 03 (tempo de arranque) e 0A (tentativas de arranque). Como os HDD nao reportam desgaste, mostra "Saude (estimada)" de 0 a 100: penalizacoes com teto por contador (realocados 0,5/setor ate 40, pendentes e incorrigiveis 2/setor ate 40, erros reportados 0,1/erro ate 30, repeticoes de arranque 5 ate 20) e maximo de 50% com algum atributo no limite do fabricante. Erros CRC nao contam (cabo). Estimativa no espirito do Hard Disk Sentinel, nao a mesma formula.
  - Dados escritos/lidos: valores do toolkit; nos HDD sem esses valores usa os atributos F1/F2 (Total LBAs Written/Read, setores de 512 bytes, 48 bits), mantidos por exemplo pelos Seagate. HDD sem estes contadores mostram "Dados escritos (estimados)" com "~": bytes escritos desde o arranque do Windows (`StorageDevice.BytesWrittenSinceBoot`, IOCTL_DISK_PERFORMANCE) a dividir pelo tempo desde o arranque, a multiplicar pelas horas ligado do disco. So com pelo menos 2 h de Windows ligado; uma nota no cartao explica a conta e avisa que pode variar muito.
  - Etiquetas distinguem a origem: "Vida (reportada pelo disco)" nos SSD/NVMe e "Saude (estimada)" nos HDD.
  - Descricao com numero do disco do Windows e letras das unidades com etiqueta (ex.: "Disco 0 · SATA HDD · 1 TB · G: Games"); cartoes ordenados pelo numero do disco.
  - NVMe: a vida e lida diretamente do "Percentage Used" do log de saude. Nos SSD, uma nota explica o desgaste reportado e estima o tempo de uso restante ao ritmo atual (horas ligado / desgaste).
* **Pagina (`UI/DiskHealth/DiskHealthPanel.cs`, `DiskHealthCard.cs`):** Resumo numa linha com selo global, um cartao por disco (nome, interface, capacidade, firmware, selo, vida com barra, tempo ligado, dados escritos, temperatura, motivos com ponto colorido) e nota de rodape a explicar que nao ha testes nem escrita.
* **Cartoes de Armazenamento unificados (`Dashboard/StorageBentoCard.cs`):** o selo e o mostrador de saude passam a usar o mesmo `DiskHealthEvaluator` (Bom/Atencao/Mau/Sem dados SMART, "Vida (reportada)" ou "Saude (estimada)"), com o motivo principal numa linha. Antes o selo dos HDD dependia so da temperatura e marcava como "Saudavel" um disco com setores danificados. Avaliacao guardada 5 s por cartao e limpa quando o cartao passa a mostrar outro disco.
* **Integracao (`MainForm.Layout.cs`, `MainForm.cs`):** Entrada "Saude dos discos" em Ferramentas (`disk_health`, `Ctrl+6`). O painel e criado no primeiro clique e reavaliado no maximo a cada 5 s enquanto visivel.
* **Valores S.M.A.R.T. (`UI/DiskHealth/DiskSmartTable.cs`):** cada cartao tem "Ver valores SMART (N)", fechado por defeito. Aberto, mostra uma tabela com o mesmo snapshot da avaliacao (sem leituras extra ao disco) e "Copiar" poe a tabela em texto alinhado na area de transferencia.
  - ATA: ID, nome, Atual, Pior, Limite, bruto em hex (48 bits) e valor descodificado (32 bits baixos; temperatura C2/BE so o byte atual; F1/F2 com 48 bits). Ponto vermelho com Atual <= Limite, amarelo nos contadores do veredicto acima de 0 (05, 0A, BB, C5, C6) e cinzento nos erros CRC (C7).
  - NVMe: campos do log 0x02 descodificados (avisos criticos, temperatura, reserva e limite, percentagem usada, dados lidos/escritos em unidades de 512 000 bytes, comandos, tempo ocupado, ciclos de energia, horas ligado, desligamentos inseguros, erros de integridade, entradas no registo de erros, tempos acima das temperaturas de aviso/critica e sensores de temperatura).
  - A negrito ficam as linhas usadas no veredicto; uma nota explica como ler os valores normalizados.
* **Release v0.10.0:** versao em `Directory.Build.props` passa de 0.9.6 para 0.10.0 (nova aba de ferramenta). Pacotes gerados com `scripts\Publicar-Release.ps1`: `dist\LibreHardwareHub-v0.10.0-Setup.exe` e `dist\LibreHardwareHub-v0.10.0-Portable.zip`.

---

## 27. Fase 27: Blindagem de Foco do Overlay, Refactor Visual Minimalista e Auditoria de Recursos
* **Problema reportado:** em jogos como Roblox, o atalho global do HUD (`Alt + R`) retirava o foco do teclado ao jogo (a tecla premida deixava de contar ate novo clique). Em jogos em ecra inteiro exclusivo (ex.: League of Legends) o HUD ficava por tras do jogo.
* **Overlay (`Overlay/OverlayForm.cs`, `MainForm.Overlay.cs`):**
  - `CreateParams` passa a incluir explicitamente `WS_EX_LAYERED`, `WS_EX_TOOLWINDOW`, `WS_EX_NOACTIVATE`, `WS_EX_TOPMOST` e, com `ClickThrough`, `WS_EX_TRANSPARENT`. `ShowWithoutActivation` mantem-se verdadeiro.
  - `WndProc` interceta `WM_MOUSEACTIVATE` e responde `MA_NOACTIVATE`: mesmo no modo de arrasto, clicar no HUD nunca ativa a janela nem rouba o foco ao jogo.
  - Novo `ShowNoActivate()` (cria o handle se preciso, `ShowWindow(SW_SHOWNOACTIVATE)` e `SetWindowPos(HWND_TOPMOST, ... SWP_SHOWWINDOW | SWP_NOACTIVATE)`) e `EnsureTopMostNoActivate()` (reforco leve de Z-order sem `SWP_SHOWWINDOW`), chamado apos cada `UpdateLayeredWindow`.
  - `MainForm.Overlay.cs` liga o HUD exclusivamente por `ShowNoActivate()`: nunca `Show()`, `Show(this)` nem `BringToFront()`, quer pelo atalho, pelo botao do estudio ou no arranque.
  - Continua sem injecao de DLLs, sem hooks de DirectX/Vulkan e sem `WH_KEYBOARD_LL`: seguro com anti-cheats.
* **Estudio de HUD (`OverlayEditorPanel.cs`, `OverlayGameNote.cs`):** `ClickThrough = true` continua o estado por defeito. Com o HUD desbloqueado aparece um selo de aviso (`BadgeStyle.Warning`: "Modo Arrasto Ativo - Bloqueie antes de jogar"). O cartao de interacao ganhou uma nota discreta: para o HUD aparecer sobre jogos em ecra inteiro exclusivo, usar o modo Sem Bordas (Borderless) nas definicoes de video. Limitacao tecnica de qualquer janela Win32 sem injecao.
* **Tokens de tema (`Theme.cs`, `Themes/`):** novos `SidebarColor`, `ToolbarColor` e `SubtleSurfaceColor`. Paletas reescritas com hairlines ultra-subtis:
  - Escuro: canvas `#121316`, barra lateral `#16181C`, cartoes `#1B1D23`, tiles `#20232B`, bordas `#282B34`, texto `#EEF0F4`, secundario `#8A909E`, acento `#4C9AFF`.
  - Preto (OLED): canvas `#08090B`, cartoes `#101216`, bordas `#1E2128`, acento `#4C9AFF`.
  - Claro: canvas `#F5F6F8`, cartoes `#FFFFFF`, bordas `#E4E7EC`, texto `#16181D`, secundario `#667085`.
* **Cartoes Bento (`BentoCardBase.cs`, `BentoCardBase.Drawing.cs`, `CpuBentoCard.cs`):**
  - Mini-tiles KPI planos (`Blend(Surface, SubtleSurface, 0.55)`, hairline a 35%), espacamento `KpiGap = 10`, unidade em tom mais claro a seguir ao numero.
  - Todas as barras de progresso com 3 px e trilho a cerca de 12% de opacidade.
  - Selos de estado como "soft pills" (cerca de 14% de preenchimento, borda a 25%), tambem em `FluentBadge.cs`; cores dos selos dos cartoes passam a vir do tema (`StateCool/Warm/HotColor`).
  - `CardPad = 18`, icone do cabecalho sobre tile a cerca de 6%; o texto longo do rodape foi substituido por "Detalhes"/"Recolher" com seta vetorial de 1,25 px, em acento so no hover.
  - Matriz de nucleos sem contorno, com mini-barra de 2 px apenas quando a carga e superior a 1%.
* **Navegacao e controlos:** item ativo da barra lateral com acento a 12% e indicador de 3 px; barra lateral sobre `SidebarColor`; pesquisa e botoes da barra de topo com 32 px e raio de 6 px (`FluentStyle.ControlCornerLogical` de 8 para 6).
* **Auditoria de recursos (`UI/`):**
  - `OverlayForm`: DIB, DC de memoria e bitmap selecionado libertados em `ReleaseSurface()`, chamado ao redimensionar e em `Dispose`. Nao ha `GetDC`, logo nao ha `ReleaseDC` a fazer.
  - `GlobalHotkeyManager.Dispose` passa a desregistar sempre os dois IDs.
  - Nenhum `OnPaint` cria `Font`, `StringFormat` ou `Bitmap`; os objetos estaticos de `FluentStyle` nao sao libertados por ninguem; pinceis e canetas temporarios usam `using`. Retangulos com dimensao nula sao protegidos (`SearchBox`, `DrawFooter`, `DrawKpiBox`).
  - Eventos estaticos: nao existe `Theme.Changed`; `ScrollHost` regista e remove o `IMessageFilter` com o handle; `MainForm.PowerModeChanged` passa a ser removido em `CloseApplication`. Os ganchos `SessionEnded`/`ProcessExit` dos motores de ventoinhas e de tuning mantem-se de proposito, por serem a rede de seguranca que repoe o estado de origem depois de a janela fechar.
  - Repouso: com a janela na bandeja os paineis nao sao atualizados (`isFormVisible`); so corre o ciclo de 1000 ms do HUD, ou, sem HUD nem curvas ativas, o modo de poupanca profunda (`LowPowerMode`) com `EmptyWorkingSet`.

---

## 28. Fase 28A: Polimento Visual, Pagina Definicoes (Ctrl+7), Notas de Versao e Atualizador Nativo
* **Ajustes visuais:** `_content` passa a ter o mesmo gutter dos dois lados (a pesquisa e os cartoes ja nao encostam a barra lateral). `Directory.Build.props` define `IncludeSourceRevisionInInformationalVersion=false`, por isso o titulo mostra `v0.10.1` sem o hash do Git. O cartao de armazenamento passa a medir as duas linhas de KPI com o espacamento real (106 px), afasta a linha de diagnostico SMART dos KPI e ganha 12 px de margem na base, para a linha nunca ser cortada.
* **Atualizador (`Utilities/AppUpdater.cs`, `UpdateApplier.cs`, `ReleaseNotes.cs`):** apenas `HttpClient` e `System.Text.Json`, sem dependencias novas.
  - Um unico `HttpClient` estatico (15 s, `User-Agent: LibreHardwareHub`) consulta `releases/latest` e `releases?per_page=8` de `hukapa/LibreHardwareHub`. A etiqueta e normalizada (`v`, `+` e `-` removidos) e comparada com `Version.TryParse`; o ativo e o `*-Portable.zip`. So se descarrega de `https` em `github.com` ou `*.githubusercontent.com`.
  - `DownloadUpdateAsync` grava o ZIP em `%TEMP%\LibreHardwareHub_Update\<versao>\`, extrai para `pkg\`, exige `LibreHardwareHub.exe` com mais de 1 MB e escreve `ready.txt`; um pacote ja pronto nao e descarregado outra vez.
  - Troca do executavel: a instancia atual lanca o executavel novo com `--apply-update <pid> "<pasta>"` e fecha-se limpa (ventoinhas devolvidas a BIOS, definicoes gravadas). O novo processo, antes de qualquer outra coisa em `Main`, espera pelo PID (15 s; depois sinaliza `Global\LibreHardwareHub_Exit_Event` e espera mais 10 s; nunca mata a instancia), copia-se para `<pasta>\LibreHardwareHub.exe` por ficheiro `.new` e `File.Move` (e `PawnIO_setup.exe` se existir), nunca toca em `portable.txt`, `LibreHardwareHub.config` nem registos, e arranca a versao nova com `--cleanup-update`. Esta apaga `%TEMP%\LibreHardwareHub_Update` (so aceita exatamente essa pasta). Se a copia falhar, avisa e volta a abrir a versao antiga.
* **Servico e dialogo (`UI/Updates/`):** `UpdateService` guarda `updates.checkOnStartup` (por defeito ligado) e `updates.autoDownload` (por defeito desligado). Um temporizador de interface de 6 s (`MainForm.Updates.cs`) faz uma unica verificacao; com descarga automatica descarrega em silencio. O dialogo (`UpdateDialog`) so aparece com a janela visivel (o arranque na bandeja adia-o). `UpdateDialog` mostra `vX -> vY`, as notas com scroll e a explicacao; sem pacote local oferece "Descarregar e Atualizar" (barra de progresso, "Cancelar") e com pacote pronto "Reiniciar Agora" ou "Depois".
* **Pagina Definicoes (`UI/Settings/`, `MainForm.Updates.cs`):** entrada "Definicoes" em Ferramentas, `Ctrl+7`, criada so no primeiro clique. Ligada aos mesmos `UserOption` do menu (arranque com o Windows sem UAC, iniciar minimizado, minimizar ao fechar), ao tema (mesmo caminho do menu Tema: Escuro, Preto OLED, Claro) e a unidade de temperatura. O cartao de atualizacoes mostra versao e modo (portatil ou instalado), estado da ultima verificacao, os dois interruptores e "Procurar Atualizacoes Agora". O cartao de notas le o historico das Releases e, sem ligacao, usa o `CHANGELOG.md` embutido (`ReleaseNotes` converte o Markdown em linhas simples).
* **Ficheiros novos:** `CHANGELOG.md` na raiz (v0.10.1, v0.10.0 e v0.9.6), embutido por `EmbeddedResource`; controlo `NoteLabel` (nota com quebra de linha, antes `OverlayGameNote`) e icone de definicoes em `FluentIcons`.
* **Verificacao:** compilacao com 0 avisos e 0 erros; `ParseVersion`, o changelog embutido e a conversao de Markdown testados com um programa descartavel; a troca do executavel testada numa pasta de teste (copia, `portable.txt` e configuracao intactos, relancamento). Com o repositorio ainda privado a consulta a `hukapa/LibreHardwareHub` devolvia 404 (tratado como "sem atualizacoes"); depois de publico (Fase 28B) devolve a Release v0.9.6 e as suas notas, lidas corretamente. A atualizacao de ponta a ponta com uma Release mais recente e a interface das novas paginas ainda nao foram experimentadas.
---

## 29. Fase 28B: Pipeline de Release em 1 Passo (GitHub Actions e Lancar-Release.ps1)
* **Contexto:** o repositorio passou a publico, por isso o atualizador da aplicacao (Fase 28A) ja pode consultar as Releases. Faltava quem as publicasse sem compilar nem subir ficheiros a mao.
* **Workflow (`.github/workflows/release.yml`):** dispara em `push` de tags `v*` e, opcionalmente, por `workflow_dispatch` (campo `version`); `permissions: contents: write`; `windows-latest`.
  1. Determina a versao (a tag, ou `v<input>`), valida o formato e **exige que coincida com `<Version>` de `Directory.Build.props`**, para que o nome do ZIP e a versao do executavel nunca divirjam. Tags com sufixo sao pre-lancamentos.
  2. Compila a solucao (`-c Release -p:Platform=x64`) como verificacao.
  3. Garante o Inno Setup (`choco install innosetup`, com `continue-on-error`); `scripts\Publicar-Release.ps1` gera o ZIP portatil e, se o `ISCC.exe` existir, o instalador.
  4. Extrai do `CHANGELOG.md` a seccao da versao (`scripts/Notas-Versao.ps1`) para o corpo da Release; sem seccao usa `--generate-notes`.
  5. Publica com `gh release create` (ja incluido no runner), anexando `*-Portable.zip` e `*-Setup.exe`; numa reexecucao atualiza os ficheiros (`--clobber`) e as notas da Release existente. Falha se o ZIP portatil nao existir.
  - As entradas de utilizador (tag, versao) chegam aos scripts por variaveis de ambiente e nunca interpoladas no codigo. `checkout` e `setup-dotnet` usam os mesmos hashes fixados que `master.yml` (cobertos pelo Dependabot), em vez de `@v4`.
* **Script (`scripts/Lancar-Release.ps1 -Version X.Y.Z`):** valida o formato `X.Y.Z`, o ramo `main`, que a versao e superior a atual e que a tag nao existe (local e `git ls-remote`); **exige notas no `CHANGELOG.md`** (para e diz o titulo a escrever); pergunta se inclui alteracoes por comitar (ou `-IncluirAlteracoes`); atualiza `<Version>` (e `<AssemblyVersion>` e `<FileVersion>` se existirem; hoje derivam de `<Version>`); compila antes de qualquer tag (se falhar, repoe `Directory.Build.props`); `git commit -m "release: vX.Y.Z"`, `git tag -a`, `git push origin main --follow-tags`; mostra as ligacoes das Actions e da Release. `-Simular` valida tudo sem alterar nada. O instalador (`installer\LibreHardware.iss`) recebe a versao por parametro, por isso nao e editado.
* **Titulo das seccoes do changelog:** `## vX.Y.Z - AAAA-MM-DD` (formato do `CHANGELOG.md` embutido na aplicacao); o script e o workflow aceitam tambem `## [X.Y.Z]` e `## X.Y.Z`.
* **Verificacao:** sintaxe dos dois scripts e estrutura do YAML verificadas; extracao das notas, recusa de versoes invalidas, nao superiores e sem notas, e o caminho feliz com `-Simular` testados localmente; a logica do passo de versao do workflow reproduzida localmente (aceita `v0.10.1`; recusa tag diferente de `Directory.Build.props`, com sufixo sem correspondencia e invalida). O workflow so corre no GitHub: a primeira execucao real e a primeira Release ainda nao foram feitas.
* **Procedimento de release:** documentado em `docs/INDEX.md` (3 passos).
* **Integridade do pacote:** o GitHub publica o SHA-256 de cada ficheiro da Release (digest). AppUpdater guarda-o (AssetSha256) e, depois de descarregar, compara-o com o do ZIP antes de o extrair; se nao coincidir apaga o ZIP e falha. Releases antigas sem digest continuam a funcionar sem esta verificacao. Metadados da Release v0.9.6 lidos com sucesso (versao, tamanho, digest, notas); o descarregamento do pacote nao foi repetido nesta fase.

---

## 30. Fase 29A: Auditoria de Sensores nos Cartoes e Barra Lateral com Definicoes Fixo no Fundo
* **Problema:** no ecra Ventoinhas o cartao "Temperatura GPU" mostrava 47 C com o subtitulo "GPU Core", mas era o sensor GPU Hot Spot (o cartao da GPU mostrava `34,0 (HS 47)`). O cartao "Velocidade media" dizia "PWM dos canais em uso" ao lado de "0 sob controlo da app".
* **Causa:** o `FanControlEngine` escolhia o sensor da GPU deixando ganhar o ultimo cujo nome contivesse "Core" ou "GPU" (nas placas NVIDIA e AMD, o Hot Spot), e os paineis escreviam o subtitulo a mao.
* **`SensorLookup` como fonte unica (`UI/SensorLookup.cs`):** `CpuTemperature` (Package, Tctl/Tdie, Core Max, Core Average; nunca "Distance to TjMax"), `GpuCoreTemperature` ("GPU Core"; exclui Hot Spot, Memory, Junction, VR e Limit antes de qualquer alternativa), `GpuHotSpotTemperature` (metodo proprio, nunca substitui o core), `GpuCoreLoad` (sem motores secundarios), `GpuCoreClock` (sem memoria nem shader), `IsBusClock`/`CpuPeakClock` (o bus de 100 MHz nao e clock de nucleo), `IsVirtualMemory` (memoria fisica separada da virtual) e `NameContains`. Ordem de preferencia: palavras-chave por prioridade sem excluidos, qualquer sensor do tipo sem excluidos e, so em ultimo caso, um excluido (legendado com o nome real). Sem LINQ nem alocacoes.
* **Inconsistencias reais corrigidas:**
  - `FanControlEngine`: sensor primario da GPU acabava no Hot Spot; o da CPU podia ser qualquer sensor (incluindo Distance to TjMax) e ignorava Tctl/Tdie. Agora usa os seletores partilhados, com a GPU principal. Consequencia a ter presente: as curvas e a emergencia (85 C) leem o core; o Hot Spot continua disponivel como fonte de um canal.
  - `FanControlPanel`: alternativo lia o primeiro sensor de temperatura; legendas fixas. Agora a legenda e o nome real (`CpuTempSensorName`/`GpuTempSensorName` do motor). "Velocidade media": "PWM atual (controlo BIOS)" sem canais da app e "PWM dos canais sob controlo" (media so desses) com canais ativos. LINQ substituido por ciclos.
  - `GenericGpuTuningDevice` e `GpuTuningPanel`: regras proprias (a ultima carga com "Core" ganhava; o clock de memoria podia ser lido como clock do nucleo) e legendas "GPU Core" fixas; agora seletores partilhados e legendas com o nome do sensor (`GpuTuningTelemetry.*Source`).
  - `CpuTuningEngine` e `CpuTuningPanel`: um Distance to TjMax antes do Core Max dava temperatura errada; o clock era o pico dos nucleos legendado "Media dos nucleos" (agora "Pico dos nucleos"); potencia e tensao legendam o sensor real (`CpuTuningTelemetry.*Source`).
  - `SummaryMetrics`: temperatura e carga da GPU podiam cair em Hot Spot ou num motor secundario sem o dizer; o detalhe do cartao inclui o sensor quando nao e o esperado.
  - `GpuBentoCard`, `CpuBentoCard`, `OverlayTelemetry`, `MemoryBentoCard`: seletores e deteccao de memoria virtual partilhados; o HS so aparece se diferir do core.
  - `SensorSeverity`: "GPU Core" contem "Core" e recebia os limites da CPU (80/90 C) em vez dos da GPU (78/85 C); a GPU e verificada primeiro.
  - Sem alteracao: `StorageBentoCard` e `SystemBentoCard` (temperaturas do disco e da placa-mae ja usam palavras-chave proprias).
* **Barra lateral (`SidebarPanel*.cs`, `SidebarItem.cs`, `MainForm.Layout.cs`):**
  - "Definicoes" passa a rodape fixo (`SidebarItem.Footer`), por baixo da area rolavel e separado por uma linha de 1 px. A lista termina estritamente acima do rodape: clip, scroll, indicador e hit-test usam a mesma `ViewHeight`. Modo compacto com icone centrado, barra ativa de 3 px e tooltip "Definicoes (Ctrl+7)" (`SidebarItem.Shortcut`); rato e teclado (Cima, Baixo, Home, End) incluem o rodape no fim da lista. A entrada continua a ser a 7.a, por isso `Ctrl+7` nao mudou.
  - Cabecalhos das seccoes: hover com retangulo arredondado de 6 px e `Cursor.Hand` (separadores do modo compacto deixam de ser clicaveis), chevron vetorial de 1,25 px a direita (para baixo aberta, para a direita recolhida), contador de itens ocultos a esquerda do chevron nas seccoes recolhidas (formatado uma vez em `BuildRows`) e espaco vertical igual (6 px) acima de cada seccao. Sem `Font` nem `StringFormat` novos no `OnPaint`.
* **Verificacao:** compilacao com 0 avisos e 0 erros. A barra lateral foi desenhada para PNG com um programa descartavel (modo largo e compacto, seccoes recolhidas com contador, cabecalho em hover, rodape fixo com a lista a rolar por tras): sem problemas visuais. A escolha de sensores nao foi testada com hardware NVIDIA/AMD real nesta fase; as correcoes decorrem da leitura do codigo e dos nomes de sensores da biblioteca.

---

## 31. Fase 29B: FPS, 1% Low e Frametime no Overlay HUD por ETW Nativo
* **Objetivo:** medir o frame rate real do jogo em primeiro plano sem injetar DLLs e sem intercetar DirectX, OpenGL ou Vulkan (seguro com VAC, Vanguard e EAC), sem pacotes novos (so P/Invoke de `advapi32.dll` e `user32.dll`) e sem custo quando nao e preciso.
* **Motor (`UI/Overlay/Fps/`):**
  - `EtwNative.cs`: `StartTraceW`, `ControlTraceW`, `EnableTraceEx2`, `OpenTraceW`, `ProcessTrace`, `CloseTrace`, `GetForegroundWindow` e `GetWindowThreadProcessId`. As estruturas x64 (`EVENT_TRACE_PROPERTIES` de 120 bytes, `EVENT_TRACE_LOGFILEW` de 448, parametros e filtro de `EnableTraceEx2`, `EVENT_RECORD`) sao escritas campo a campo em offsets documentados, sem depender do marshaller. Sessao em tempo real `LibreHardwareHub_FPS_ETW`, timestamps QPC.
  - `FrameTimeBuffer.cs`: buffer circular pre-alocado (4096 frames) e array de ordenacao reutilizavel; gravar e calcular nao alocam (0 bytes em 20000 chamadas). Descarta intervalos <= 0,1 ms (o mesmo present duas vezes) e > 2000 ms (Alt-Tab, loading); sem frames ha mais de 1,5 s nao ha dados. FPS e frametime sobre 1 s; 1% Low sobre 5 s: media dos `ceil(n/100)` frames mais lentos, em FPS, nunca acima do FPS atual.
  - `FpsMonitorService.cs`: DXGI (evento 42, DirectX 10/11/12) e DxgKrnl (evento 184, OpenGL, Vulkan e DirectX 9), com filtro por id de evento no kernel (so chegam presents). Sem dupla contagem: um processo que emite DXGI so conta por DXGI; o DxgKrnl so conta sem DXGI e com guarda de 0,25 ms. O processo em primeiro plano e consultado no maximo a cada 250 ms; uma mudanca reinicia a medicao; `dwm`, `explorer`, o shell do Windows e a propria aplicacao sao ignorados. Se o filtro do DxgKrnl for recusado, esse fornecedor fica desligado (sem filtro teria milhares de eventos por segundo) e so se mede DirectX 10/11/12.
  - Ciclo de vida: `Start`/`Stop` idempotentes e thread-safe; antes de iniciar para qualquer sessao orfa com o mesmo nome; `Stop` para a sessao, fecha o trace, espera a thread (2 s) e so liberta a memoria nao gerida se ela ja saiu; `Dispose` e `ProcessExit` limpam tambem. Sem privilegios ou sem ETW devolve `false` sem excecoes nem registos (`LastError`).
* **Integracao (`OverlayConfig`, `OverlayTelemetry`, `MainForm.Overlay.cs`):**
  - Leituras `fps_avg` (ligada numa configuracao nova), `fps_1low` e `frametime_ms` (desligadas), no topo. Formatos `144`, `112` e `6,9 ms`; `--` sem jogo. Migracao: as leituras integradas que uma configuracao existente nunca viu sao acrescentadas no fim e desligadas, sem mexer na ordem, nos nomes, nas cores nem nos formatos ja guardados.
  - Cores invertidas: >= 60 FPS (<= 16,7 ms) Normal, 30 a 59 FPS (16,8 a 33,3 ms) aviso, < 30 FPS (> 33,3 ms) critico; sem barra.
  - On-demand: `UpdateFpsMonitor` liga a sessao so com o HUD visivel e pelo menos uma leitura de FPS ativa (`HasAnyEnabledFpsMetric`), a cada vez que a configuracao do overlay e aplicada (`Alt + R`, estudio, interruptores, menu do sensor); caso contrario para-a na hora. O servico e criado so na primeira necessidade e libertado em `CloseApplication`.
  - Estudio: a pre-visualizacao (`OverlayRenderer` com `preview`) mostra 144, 112 e 6,9 ms enquanto nao ha jogo medido; as leituras sao ordenaveis, renomeaveis e com cores proprias, com interruptor de severidade (sem o da barra).
* **Verificado:** matematica do buffer com 8 testes (60 FPS constantes; 99 frames a 10 ms + um de 50 ms = 1% Low de 20; janela de 1,5 s; pausa e duplicado descartados; volta do buffer; 1% Low de 200 frames; zero alocacoes), caminho de falha sem elevacao (erro 5, nada fica a correr, 0 threads novas), migracao e ida e volta da configuracao e desenho da pre-visualizacao em imagem.
* **Nao verificado:** a sessao ETW real e a leitura com um jogo, porque exigem administrador, que o ambiente de desenvolvimento nao tinha. Os ids de evento (DXGI 42, DxgKrnl 184) e as estruturas seguem a documentacao da Microsoft; a primeira execucao no PC do utilizador, com a aplicacao elevada, e o teste que falta (ver a leitura FPS no HUD com um jogo DirectX 11/12 e com um OpenGL ou Vulkan).

---

## 32. Fase 30: Redesenho da Seccao "Leituras" do Estudio de Overlay (Ativos no Topo, Chips e Arrasto)
* **Problema:** a lista de leituras misturava 17 ou mais linhas iguais, com caixa de texto, cores e setas tambem nas leituras desligadas; o botao dizia sempre "Visivel"; as duas cores nao diziam qual era qual; levar o FPS do fundo para o topo exigia cliques repetidos nas setas.
* **Ordem na configuracao (`OverlayConfig`):** `MetricItems` tem sempre dois blocos, os ativos primeiro (pela ordem do HUD) e os ocultos a seguir. `NormalizeMetricOrder` e uma particao estavel que corre no fim de `Load` (configuracoes antigas intercaladas ficam organizadas sem perder nomes, cores nem opcoes) e ao repor as leituras. `SetMetricEnabled` poe a leitura ativada no fim do bloco ativo e a desativada no inicio do bloco oculto, guardando as suas opcoes. `MoveActiveMetric(item, indice)` move dentro do bloco ativo (indice limitado, falso se nada muda ou a leitura esta oculta); `Move` usa-o, por isso as setas nao atravessam a fronteira. `RemoveMetric` so apaga leituras personalizadas.
* **Interface (`OverlayEditorPanel.Metrics.cs`, `OverlayMetricRow.cs`, `OverlayMetricChip.cs`, `OverlayIconButton.cs`):**
  - Cabecalho "ATIVOS NO HUD (n)" com o botao "+ Adicionar sensor...". Cada leitura ativa e uma linha de 36 px (fundo subtil, hover, raio 6 px): pega de 6 pontos, nome editavel, cores "Nome" e "Valor", so as pills que se aplicam, setas compactas e um X vetorial "Ocultar do HUD" (o botao "Visivel" desapareceu). Estado vazio com mensagem propria.
  - "Cor auto" (antes "Severidade"): so em leituras que o suportam (frame rates incluidos, com limites invertidos); com ela ativa a cor do valor aparece esbatida e escolher uma cor desliga a cor automatica, para a cor fixa se ver. "Barra" so onde ha percentagem (nunca em Hora, FPS, 1% Low, Frametime). Formato ciclico "GB + %", "So GB", "Usado / Total" em RAM e VRAM (a VRAM ganha os tres formatos, a barra e a cor automatica quando o driver indica o total).
  - "DISPONIVEIS (n) - clique para ativar": as leituras ocultas sao chips "+ nome" numa grelha que quebra linha. Um clique ativa (sobe para os ativos e atualiza preview, HUD e a sessao de FPS); os sensores personalizados trazem um x que os apaga.
  - A lista so e reconstruida quando muda a estrutura (mostrar, ocultar, mover, adicionar, apagar), nunca ao escrever um nome; as linhas e os chips antigos sao libertados.
* **Arrasto (`OverlayMetricRow.cs`, `OverlayMetricList.cs`):** com a captura de rato nativa do WinForms (nao `DoDragDrop` OLE, que bloquearia a thread de interface). Comeca na pega ou em espaco livre da linha apos 4 px de movimento; a linha arrastada fica com um tom e um contorno de acento. A lista calcula o indice de insercao, desenha uma guia de 2 px com terminais redondos entre as duas linhas, faz scroll automatico perto do topo e do fundo (temporizador de 30 ms) e, ao largar, chama `MoveActiveMetric`; Esc, ou perder a captura, cancela sem alterar a ordem. O temporizador e o filtro de teclado so existem durante o arrasto. Todos os layouts do HUD seguem a nova ordem; no layout Livre cada leitura mantem a sua posicao.
* **Corrigido durante a verificacao:** a primeira disposicao de uma linha corria antes de ela estar no ecra, quando `Control.Visible` e falso para todos os controlos, pelo que as pills e as cores ficavam fora do sitio (o nome ficava por baixo das cores); a disposicao passou a usar indicadores proprios.
* **Verificado:** desenho do estudio para imagem (linhas, pills so onde se aplicam, cor do valor esbatida, chips com x, setas desativadas nos extremos e a guia de arrasto); operacoes de ordem com 21 verificacoes (incluindo uma configuracao antiga intercalada); a logica do arrasto disparando os eventos no estudio real (largar entre linhas, no proprio sitio, depois da ultima, cancelar, libertacao do temporizador e do filtro, bloco ativo contiguo em todos os layouts).
* **Nao verificado:** o arrasto com o rato real, incluindo o scroll automatico perto das bordas, e o contorno da linha arrastada, que dependem de rato e ecra reais; fica por experimentar na aplicacao.
---

## 33. Fase 31: Auditoria Pre-Release (Seguranca, Recursos, DRY e KISS)
* **Ambito:** codigo das fases 23 a 30 em `LibreHardwareMonitor.Windows.Forms/`, `scripts/` e `release.yml`. Tres commits: `fix(security)`, `perf` e `refactor`.
* **Seguranca (atualizador):** como a aplicacao corre elevada e `%TEMP%` e gravavel pelo utilizador, o atualizador deixou de confiar em ficheiros la deixados. O executavel extraido e hasheado em memoria e registado; antes de lancar, `VerifiedFile.OpenVerified` volta a calcular o SHA-256 e mantem o ficheiro aberto (somente leitura, `FileShare.Read`) ate o processo arrancar, fechando a janela de substituicao (TOCTOU). Transferencias so de `github.com` e `*.githubusercontent.com` por HTTPS, com redirecionamentos seguidos manualmente (maximo 5) e cada destino validado; limites de tamanho (descarga 300 MB, descompactado 400 MB, 200 entradas); extracao segura contra zip-slip, nomes ADS e entradas fora da pasta; zip em cache so reutilizado se o hash coincidir com o digest publicado; qualquer falha apaga a pasta da versao. `--apply-update` e `--cleanup-update` validam os argumentos (pasta filha direta de `%TEMP%` com prefixo `LibreHardwareHub_Update`, sem reparse point); a limpeza nao segue juncoes.
* **Seguranca (restante):** o instalador do PawnIO e extraido para uma pasta aleatoria criada com `CreateNew`, com o ficheiro verificado e retido durante o `runas`; `HttpServer` com autenticacao em tempo constante, so `.png` em `images_icon`, tratamento de excecoes por pedido e sem expor detalhes internos; ligacoes externas com excecoes especificas; `release.yml` com `permissions: {}` global, `contents: write` so no job e `persist-credentials: false`.
* **Recursos:** o `ToolTip` do WinForms retinha as linhas e chips descartados ao reconstruir as leituras (medido: GDI 95 para 785 em 60 reconstrucoes); `ReleaseToolTips` liberta-os antes do `Dispose` e o GDI ficou plano (94 de 94 controlos recolhidos). Sessao ETW: arranque parcial falhado fecha a sessao (`AbortStart`) e a paragem fixa o delegate nativo e anula os ponteiros se a thread nao terminar. Menu de sensores e `ToolTip` do estudio libertados no `Dispose`; fontes proprias de cartoes e do emblema trocadas por fontes partilhadas ou libertadas.
* **DRY e KISS:** pesquisa de sensores por nome centralizada em `SensorLookup.NameContains` e `NameContainsAny`, com listas estaticas em vez de arrays por atualizacao; removidos 11 `using` nao utilizados. Os `catch {}` restantes sao de encerramento do listener e de persistencia de definicoes, mantidos de proposito.
* **Verificado:** 50 verificacoes de seguranca em harness, medicao de GDI/USER e recolha por `WeakReference` nas reconstrucoes, compilacao com 0 avisos e 0 erros.
* **Nao verificado e riscos residuais:** FPS por ETW com jogo real e aplicacao elevada, arrasto com rato real, atualizacao ponta a ponta contra uma release publicada e instalacao do PawnIO. Pacotes sem digest publicado pelo GitHub ficam sem verificacao de hash; `choco install innosetup` no pipeline nao esta fixado a uma versao.

---

## 34. Fase 33: Historico de Telemetria ("Caixa Negra") e Seccao nas Definicoes
* **Objetivo:** guardar o que o PC fez enquanto a aplicacao esteve aberta (tambem na bandeja) para explicar picos, aquecimento e consumo em idle, sem pacotes novos, sem temporizadores e sem custo quando desligado.
* **Gravador passivo (`Utilities/History/TelemetryHistoryService.cs`, `MainForm.History.cs`):** chamado no fim de `BackgroundUpdater_DoWork`, logo apos `_computer.Accept` e o motor de ventoinhas; segue a cadencia do momento (1 s, 3 a 5 s na bandeja). Sensores resolvidos pelo `SensorLookup` (`TelemetrySampler`, rebind a cada 60 amostras ou quando o hardware muda). Desligado devolve logo: 0 buffers, 0 escritas, 0 consultas de processos; ligar de novo marca o minuto com `Start`.
* **Dados por minuto (`HistoryBucketBuilder`, `HistoryFormat`):** 18 canais em float (CPU temperatura/carga/potencia/clock pico; GPU core, hot spot, carga, potencia, clock e VRAM em MB; RAM e commit em %; disco temperatura e atividade; ventoinhas minimo e media; FPS e 1% Low), cada um com min, media e max, NaN quando nao ha leitura (comparacoes explicitas, um NaN nunca contamina o minuto). Segundos reais acima de 80 C (CPU), 80 C (GPU core) e 95 C (hot spot), limitados a 60 e sem creditar pausas acima de 15 s. Tambem: numero de amostras, idle minimo (`GetLastInputInfo`), corrente/bateria, ecra inteiro, indice da app em primeiro plano (tabela diaria de nomes) e marcas `Start`, `Suspend` e `Resume`.
* **Ficheiros (`HistoryStore`):** `history/AAAA-MM-DD.bin` em UTC, cabecalho de 64 bytes (magic, versao, tamanhos, numero de canais, limiares e limites termicos) e registos fixos de 240 bytes (cerca de 112 KB por dia a 8 h, 338 KB a 24 h). Nomes em `.names` (um por linha; uma linha cortada e fechada antes de acrescentar). Cauda incompleta descartada na leitura e cortada na escrita seguinte. Escrita em lotes de 5 minutos e em `PowerModes.Suspend`, `SessionEnded` e `CloseApplication`. Retencao de 7, 14 ou 30 dias (14 por omissao), que abrange tambem os `.jsonl`; so ficheiros com nome de data sao tocados. Anel de 5 minutos em RAM para resumos recentes.
* **Definicoes (`SettingsPanel.History.cs`, `FluentConfirmDialog.cs`):** cartao "Historico e diagnostico" com interruptor (`history.enabled`, ligado), retencao (`history.retentionDays`), nomes de processos em picos (`history.includeProcessNames`, esbatido com o historico desligado), local dos dados (AppData ou pasta portatil), espaco real e estimativa para 8 a 24 h por dia, botao "Apagar historico" com confirmacao Fluent (Cancelar por omissao) e nota de privacidade: so o nome do executavel, nunca titulos de janelas nem linhas de comando, nada com a aplicacao fechada, nada sai do PC.
* **Verificado:** 16 testes em harness (min/max/media ignoram NaN, canal sem leituras fica NaN, segundos acima com amostras de 2,5 s e limite de 60, ficheiro com cabecalho e 3 registos, cauda truncada a meio do 3.o registo descartada e cortada no append, nome truncado sem deslocar indices, retencao de 7 dias e "apagar" sem tocar em ficheiros alheios) e desenho do cartao em imagem nos temas escuro e claro.

---

## 35. Fase 34: ProcessSnapshot Nativo, Catalogo Unico de Regras, Incidentes e Export para IA
* **ProcessSnapshot (`Utilities/ProcessSnapshot.cs`):** uma chamada `NtQuerySystemInformation(SystemProcessInformation)` devolve todos os processos com PID, CreateTime, tempo de CPU (kernel + utilizador), working set privado e bytes de I/O, sem `OpenProcess` nem handles (jogos e anti-cheats nunca veem a aplicacao tocar-lhes). Buffer nativo reutilizado que cresce em `STATUS_INFO_LENGTH_MISMATCH` (limite 32 MB) e e libertado no `Dispose`; exclui PID 0, PID 4 e Memory Compression. Offsets x64 confirmados contra `Process` no proprio processo. `FpsMonitorService.IsIgnored` deixou de usar `Process.GetProcessById` e usa o snapshot sob lock (thread ETW e UI), sem cache especulativa.
* **Regras (`TelemetryRuleCatalog.cs`, `RuleEvaluator.cs`):** contam segundos reais, nao amostras, por isso funcionam a 1 s, a 5 s na bandeja e a 60 s sobre o historico. Cada regra tem condicao de inicio, condicao de permanencia mais larga (histerese), tempo de confirmacao, libertacao de 10 s e arrefecimento de 5 min. Regras: CPU perto do limite (TjMax - 10 C pela "Distance to TjMax", entre 75 e 95, ou 85 C; 30 s), GPU >= 83 C (30 s), throttling de CPU e GPU (carga alta, quente e clock abaixo de 85% do clock de referencia aprendido com a mesma carga a frio), delta Core/Hot Spot >= 30 C com GPU >= 70% (60 s), CPU >= 20%, GPU >= 50% ou disco >= 80% com o utilizador ausente (idle >= 30 s e fora de ecra inteiro; 120 a 180 s), commit >= 90% (30 s) e ventoinha da motherboard parada depois de ter rodado com a CPU >= 70 C (30 s). O pico diario por componente vem dos minutos gravados.
* **Incidentes (`TelemetryHistoryService.Incidents.cs`, `IncidentLog.cs`):** quando uma regra comeca a valer tira-se a fotografia A dos processos; na confirmacao a B, e grava-se o top 3 da dimensao da regra (CPU entre A e B normalizado por `ProcessorCount`, memoria privada ou I/O) e a app em primeiro plano, respeitando `includeProcessNames`. Linhas de inicio e fim em `AAAA-MM-DD.jsonl`; uma linha cortada e ignorada. Suspender e fechar a aplicacao fecham os incidentes abertos; desligar o historico descarta-os sem escrever.
* **Analise e export (`HistoryAnalysis.cs`, `AiDiagnosticsExporter.cs`, `UI/Statistics/AiExportPreviewDialog.cs`):** a mesma analise serve a pagina Estatisticas e o export: cobertura, interrupcoes, min/media (pesada por amostras)/max, tempo acima do limiar, achados do catalogo (reiniciado em cada falha) e picos diarios. O Markdown (ate 4 KB, reduz incidentes e picos ate caber) tem versao, data local e fuso, periodo, cobertura, hardware, tabela com unidades e tempo acima do limiar (sem P95), achados com conselho, ate 10 incidentes agrupados por regra e processo e os picos; sem nomes de processos com a privacidade ligada. O dialogo mostra o texto exato, o contador de bytes e "Copiar para Area de Transferencia"; nada e enviado. Botao temporario nas Definicoes (ultimos 7 dias).
* **Verificado:** ProcessSnapshot com 12 verificacoes (218 processos, exclusoes, nome, CreateTime, tempo de CPU e memoria contra `Process`, delta de CPU de um nucleo a 5,0% em 20 logicos, 0 handles novos em 200 consultas, 1,6 ms por consulta). Regras e export com 14: 30 min de jogo simulado (GPU 99%, utilizador ativo, picos de 8 s a 88 C, comando com idle congelado em ecra inteiro) dao 0 incidentes; CPU a 25% durante 3 min com o utilizador ausente da 1 incidente confirmado aos 120 s e fechado com 180 s (tambem a 5 s por amostra); oscilacao abaixo do limiar ou utilizador presente dao 0; ponta a ponta pelo servico com processos reais (o proprio harness no topo do CPU) e sem nomes com a privacidade ligada; Markdown de pior caso (30 dias, 400 incidentes) com 3929 bytes e 3085 sem nomes.

---

## 36. Fase 35: Pagina Estatisticas (Ctrl+7)
* **Navegacao:** "Estatisticas" em Ferramentas com `Ctrl+7` e icone de tendencia (`FluentIconShapes.Trend`, indigo); "Definicoes" passa a `Ctrl+8`, incluindo a dica, e `ProcessCmdKey` aceita `Ctrl+1` a `Ctrl+8`.
* **Pagina (`UI/Statistics/StatisticsPanel*.cs`):** criada no primeiro clique. Ao abrir e ao mudar de periodo le e analisa o historico no thread pool e devolve o resultado a UI por `BeginInvoke` (resultados antigos sao ignorados por numero de versao); nao ha temporizador. Periodos Ultima hora, Hoje, 7, 14 e 30 dias, limitados pela retencao. Barra com periodo, cobertura ("Cobertura 28% - 2 807 de 10 080 min - 24 interrupcoes") e "Copiar diagnostico para IA...". Estados proprios para historico desligado (botao "Ativar historico") e sem dados, com a nota de que so se recolhe com a aplicacao aberta.
* **Cartoes (`StatisticsCard.cs`):** CPU, GPU, Memoria e Commit e Sistema com min/media/max, tempo acima do limiar e sparkline GDI+ do canal principal com as falhas em branco (nunca mais intervalos do que minutos, para a ultima hora nao parecer tracejada; serie plana desenhada a meio). Sem OxyPlot; no `OnPaint` so se usam fontes partilhadas, canetas criadas por tema (libertadas no `Dispose`) e um buffer de pontos reutilizado.
* **Analise Automatica e incidentes (`StatisticsPanel.Lists.cs`):** distintivo Estavel, Atencao ou Alerta a partir do mesmo catalogo (achados sobre os minutos e incidentes ao vivo), achados com conselho e lista "Incidentes e picos do periodo" em hora local (ate 40 incidentes e 14 picos diarios), com as linhas antigas libertadas a cada recarga.
* **Corrigido durante a verificacao:** num programa de teste sem contexto de sincronizacao, a continuacao do `await` corria no thread pool e falhava ao acrescentar controlos; a pagina passou a devolver o resultado a UI explicitamente. As linhas criadas antes de a barra de scroll aparecer ficavam 12 px mais largas que a lista (valores cortados a direita); um passo de layout explicito apos cada carga resolve.
* **Verificado:** desenho da pagina em imagem (escuro, claro e historico desligado) e medicao de handles: GDI 52 para 52 e USER 69 para 69 em 100 recargas alternando periodos e estados, depois de os estados terem sido criados uma vez. Compilacao da solucao com 0 avisos e 0 erros em cada commit.
* **Nao verificado:** a gravacao ao longo de horas na aplicacao real (sensores, suspensao e retoma, fim de sessao), as regras com hardware real (TjMax, throttling, ventoinha parada) e o export com dados reais; ficam para o teste manual antes da release. `MainForm.Layout.cs` tem 471 linhas (ja tinha 465 antes desta fase).

---

## 37. Fase 36: Polimento Pre-Release v0.13.0 (Icone, Barra de Titulo, Export para IA e Metricas)
* **Icone novo:** a partir da arte `LibreHardwareHub.png` (2048 x 2048, ja com transparencia real), recortada ao conteudo visivel com margem de 5% e reduzida por metades com `HighQualityBicubic`. `icon.ico` tem 16, 20, 24, 32, 40, 48, 64, 128 e 256 px (256 em PNG); `smallicon.ico` (16 a 48 px) serve a bandeja e e escolhido pelo tamanho de icone pequeno do sistema; o `favicon.ico` do dashboard web e o logotipo do AboutBox tambem mudaram. `EmbeddedResources.AppIcon` e partilhado pela janela principal e por todos os dialogos; os icones antigos sairam dos `.resx`. O executavel e o instalador (`SetupIconFile`) usam o mesmo `icon.ico`.
* **Barra de titulo:** a barra nativa tinha 23 px e, com a janela maximizada, o Windows coloca a janela em -8,-8: os botoes nativos (30 px) comecavam nessa moldura e ficavam com 22 px visiveis. `MainForm.TitleBar.cs` trata `WM_NCCALCSIZE` (sem legenda; desce a area cliente pela moldura quando `IsZoomed`) e `WM_NCHITTEST` (legenda, minimizar, maximizar, fechar e borda superior), e os botoes enviam o mesmo `WM_SYSCOMMAND` (minimizar e fechar para a bandeja continuam). `FluentTitleBar` desenha a barra com 32 px logicos e botoes de 46 x 32 (57 x 40 a 125%, 69 x 48 a 150%), hover vermelho no fechar e titulo esbatido com a janela inativa. Snap Layouts do Windows 11 aparece ao passar no maximizar.
* **Export para IA:** dialogo com titulo, subtitulo, distintivos de tamanho (KB) e de privacidade, pre-visualizacao monoespacada com margens e contorno do tema, botao primario "Copiar para a area de transferencia" que mostra "Copiado!" durante 2 s sem mudar o foco, `Ctrl+C` (copia tudo, ou a selecao) e `Esc`. "Copiar resumo" de um clique na pagina Estatisticas e nas Definicoes, ao lado de "Pre-visualizar...".
* **Pasta do historico:** caminho completo e selecionavel nas Definicoes e no rodape da pagina Estatisticas, com "Abrir pasta" (cria a pasta e abre o `explorer.exe` com o caminho em `ArgumentList`, sem shell).
* **Metricas:** nomes com acentos (potencia, fisica, minimo, media) e `HistoryChannels.Label`, que so junta a unidade quando o nome nao a contem ("FPS" em vez de "FPS (FPS)", "Ventoinha minimo (RPM)").
* **Verificado:** compilacao com 0 avisos e 0 erros; icone extraido do executavel a 16, 32 e 256 px; barra medida numa `MainForm` real (normal: cliente no topo da janela, hit-test 20/9/8/2/12/13; maximizada: cliente em y=0, botoes com 32 px inteiros; clique no maximizar alterna os dois estados); dialogo, pagina e cartao desenhados nos temas escuro e claro; copiar pelo botao e por `Ctrl+C` com o texto exato na area de transferencia e "Copiado!" a voltar ao texto original apos 2 s; teste de export da Fase 34 repetido com a tabela corrigida.
* **Nao verificado:** a barra com o rato real (hover, Snap Layouts, arrastar entre monitores com DPI diferente) e a 125%/150% reais (so o calculo); "Abrir pasta" foi chamado mas a janela do Explorador nao pode ser confirmada a partir do ambiente de teste.

---

## 38. Fase 37: Estatisticas com Cartoes Clicaveis, Historico por Mes e Janela Novidades
* **Pasta do historico (`HistoryStore.cs`, `HistoryStore.Maintenance.cs`):** `history/AAAA-MM/AAAA-MM-DD.bin/.names/.jsonl`; os dias anteriores a ontem ficam num unico `AAAA-MM-DD.zip`, escrito num `.tmp`, verificado e so depois trocado pelos originais. `Maintain` (retencao, mover ficheiros soltos, comprimir) corre antes da primeira gravacao de cada sessao e de cada dia, na thread que ja gravava. A leitura aceita os tres formatos (solto na raiz, solto no mes, zip). Um zip corrompido e ignorado na leitura e nunca e substituido na escrita.
* **Informacao dos incidentes (`TelemetryHistoryService.Incidents.cs`, `IncidentLog.cs`):** processos somados por executavel com contagem, minimo de 0,05 MB/s em disco, valores dos canais no momento (`ctx`) e nova tentativa de identificar o programa no fim quando nenhum se destacou no inicio. As linhas antigas continuam legiveis.
* **Analise (`HistoryStatistics.cs`, `HistoryProblem.cs`, `AppUsage.cs`, `HistoryArea.cs`):** faixa habitual (percentis 10 a 90), distribuicao, agregacao por dia e por programa e agrupamento das ocorrencias repetidas. `HistoryChannels.IsPlausible` descarta temperaturas fora de 0 a 150 C e FPS fora de 5 a 1000, tambem nos minutos ja gravados.
* **Pagina (`UI/Statistics/`):** `HealthHeader` (veredicto), seis `StatisticsCard` por `HistoryArea`, `ProblemCard` e `BarListCard`. Varios dias sao desenhados em colunas diarias (o PC so esta ligado parte do tempo e uma linha unia dias sem dados); um so dia e uma linha com a faixa minimo a maximo. `StatisticsDetailView` abre no lugar dos cartoes; `Esc`, `Alt+Esquerda` ou "Voltar" regressam, primeiro do dia e depois do detalhe. Continua sem temporizador e com a leitura no thread pool.
* **Novidades (`ReleaseNotesDialog.cs`, `VersionList.cs`, `ReleaseNotesLibrary.cs`, `MainForm.ReleaseNotes.cs`):** abre logo com o `CHANGELOG.md` embutido e junta as GitHub Releases quando chegam. Na barra lateral e um item de acao (`SidebarItem.IsAction`): abre a janela sem mudar de pagina. O ponto desaparece quando as notas da versao instalada foram vistas (`notes.seenVersion`).
* **Verificado:** numa copia dos dados reais, 4 911 minutos e 40 incidentes iguais antes e depois de reorganizar (1 202 799 para 738 362 bytes), reabertura e nova compressao sem perdas, zip corrompido sem excecao na leitura e recusado na escrita, retencao e "Apagar historico" sem restos; com o historico desligado a pasta nem e criada; gravacao de incidentes com processos reais; paginas e janela desenhadas nos temas escuro, preto e claro, tambem com 760 px de largura; GDI 31 para 31 e USER 55 para 56 em 60 ciclos de recarga, detalhe, dia e janela Novidades; export para IA com 4 067 bytes (14 dias) e 0 nomes de programas com a privacidade ligada. Compilacao com 0 erros e sem avisos do compilador; o NuGet passou a avisar (NU1903) de vulnerabilidades conhecidas no `System.Text.Json` 10.0.14, que ja era usado.
* **Nao verificado:** a aplicacao completa com sensores reais (os ecras foram desenhados por um programa de teste fora do ecra), o item da barra lateral com o rato real e escalas de 125%/150%.

---

## 39. Fase 38: Reducao de CPU, RAM e Disco
* **Metodo:** a `MainForm` real num programa de teste com definicoes isoladas (GTX 1660, i5-14600K, sem elevacao), CPU por thread, memoria e custo de cada chamada, antes e depois.
* **Procura de placas NVIDIA (`NvidiaGroup.cs`):** corria a cada segundo, com cerca de 18 ms de CPU de cada vez, so para notar um reinicio do driver. Passa a cada 30 s; depois de um reinicio do driver a placa pode demorar esse tempo a voltar.
* **Leitura da GPU (`NvidiaGpu.cs`):** o driver mede o trafego PCIe durante 20 ms por sentido e bloqueia (62 dos 78 ms por ciclo). Le-se um sentido de cada vez a cada 5 s, por isso cada valor PCIe renova-se a cada 10 s; a percentagem de potencia (6 ms) renova-se a cada 2 s. Os outros sensores mantem o ritmo.
* **Memoria:** sensores que aparecem depois do arranque ja nao guardam 24 h de valores sem o grafico ligado; a pagina Estatisticas liberta os minutos lidos quando deixa de estar visivel (`ReleaseData`); ao ir para a bandeja a recolha e `Aggressive`, que devolve a memoria livre ao Windows.
* **Disco:** os sensores sem historico deixam de gravar uma entrada vazia (219 dos 256 KB do ficheiro de definicoes). O pacote `System.Text.Json` 10.0.14 saiu: usa-se o do .NET 8, o que tambem elimina o aviso NU1903.
* **Pacote Lite (`Publicar-Release.ps1`, `AppInfo.UsesInstalledRuntime`, `AppUpdater`):** executavel que usa o .NET instalado. Os pacotes autonomos continuam iguais: o executavel comprimido e descomprimido para a RAM, e sem compressao ocuparia 151 MB.
* **Medido:** ciclo de leitura de cerca de 110 para 45 ms; CPU na bandeja de cerca de 22 para 6 a 10 ms por segundo (de um nucleo); RAM privada na bandeja de 95 para 84 MB com o mesmo formato; autonomo comprimido contra Lite: 147 contra 97 MB aberta, 135 contra 84 MB na bandeja, 68,6 contra 9,6 MB em disco. Os 165 sensores ativos sao os mesmos antes e depois.
* **Testado e rejeitado:** GC nao concorrente (mais 25 MB de RAM com a janela aberta) e desligar o PGO (sem ganho visivel).
* **Nao verificado:** reinicio real do driver NVIDIA e atualizacao de uma copia Lite a partir de uma release publicada.

---

## 40. Fase 39: Datas das Estatisticas e Explicacao do Espaco
* **Datas (`HistoryRange`, `PeriodSelector`, `RangeCalendar`):** um periodo rapido (incluindo "Ontem") ou dias inteiros escolhidos num calendario que so ativa dias com dados. Um clique e "Ver so este dia", ou dois cliques para um intervalo; setas, Page Up/Down e Enter com o teclado. As setas ao lado passam ao dia anterior ou seguinte com dados, ou deslocam o intervalo pelo seu comprimento.
* **Correcao:** "7 dias" contava 168 horas e apanhava 8 dias do calendario ("8 de 7 dias com dados"). Os periodos de varios dias comecam a meia-noite local.
* **Barra lateral:** "Estatisticas" fica fixa no fundo, por cima de "Definicoes" (Ctrl+7 mantem-se).
* **Espaco (`HistoryStorageText`):** cartao "Os seus dados" e Definicoes mostram o tamanho real e o maximo estimado (hoje e ontem sem comprimir, restantes a 60%, aplicacao 24 h por dia): cerca de 1,6 MB em 7 dias, 3,0 MB em 14 e 6,2 MB em 30.
* **Verificado:** intervalos, calendario e setas sobre uma copia do historico real, temas claro e escuro.

---

## 41. Fase 40: Limpeza dos Menus
* **Retirado do menu Options:** Start Minimized, Minimize To Tray, Minimize On Close, Run On Windows Startup, Temperature Unit e Theme. Vivem em Definicoes, que ganhou "Minimizar para a bandeja" e o tema "Automatico (Windows)". As chaves gravadas nao mudam.
* **Movido para View:** Plot Location, Stroke Thickness e Split Panel Scaling Mode.
* **Mantido:** tudo o que so existe no menu (relatorio, hardware a ler, vista de tabela e grafico, registo CSV, intervalos, discos e servidor web).
* **Verificado:** menus lidos da janela real e os quatro temas aplicados; 0 avisos.

---

## 42. Fase 41: Fim do Servidor Web e do Relatorio
* **Retirado:** servidor HTTP embutido (`HttpServer`, dialogos de porta e autenticacao, painel `Resources/Web`, scripts `basicrest.py` e `LiquidCool.py`) e a opcao "Save Report" do menu File. `Computer.GetReport()` continua na biblioteca.
* **Consequencia:** ferramentas externas que liam `http://localhost:8085/data.json` deixam de receber dados. Com a janela escondida e sem sensores na bandeja, a leitura passa sempre a 5 s. As chaves antigas no ficheiro de configuracao sao ignoradas.
* Os relatorios e fases anteriores descrevem o servidor como existia nessa altura.

---

## 43. Fase 42: Retencao por Meses
* **Regra:** `history.retentionMonths` com 0 (nunca apagar, omissao), 1, 3, 6 ou 12. A chave antiga `history.retentionDays` e ignorada, por isso quem vinha de uma versao anterior tambem passa a nao apagar nada.
* **Seguranca:** escolher um limite apaga logo os dias mais antigos; se houver algum, a aplicacao pede confirmacao. Os atalhos de periodo das Estatisticas passam a aparecer sempre todos.
* **Medido (dados simulados, 401 dias):** abrir 30, 90 e 365 dias demora 0,1, 0,4 e 0,7 s e ocupa 13, 39 e 160 MB enquanto a pagina esta visivel; a primeira compressao de 400 dias demorou 5 s.

---

## 44. Fase 43: Minimizar, Barra Lateral, Logotipo e Cliques
* **Minimizar:** fica sempre na barra de tarefas; so o X vai para a bandeja. A chave antiga `minTrayMenuItem` e ignorada e o icone da bandeja esta sempre ativo (cede o lugar aos sensores que o utilizador la puser).
* **Barra lateral:** "Saude dos discos" na seccao Armazenamento e "Overlay HUD" no fundo. Os atalhos `Ctrl+1` a `Ctrl+9` passam a procurar o destino pelo nome interno (`ShortcutTags`), por isso mover entradas ja nao os altera.
* **Logotipo:** um so `icon.ico` (16 a 256 px, transparente) serve janela, barra de tarefas, bandeja, executavel e instalador; `smallicon.ico` e `icon.xcf` sairam.
* **Cartoes:** abrir um cartao demora cerca de 14 ms ate ao ecra; o atraso sentido era o Windows tratar o segundo clique rapido como duplo clique, que era ignorado. Os cartoes, grupos e tabela S.M.A.R.T. reagem agora em `OnMouseDown`.

---

## 45. Fase 44: Visao Geral Fixa, Paginas de Componente e Encaixe do Overlay
* **Visao geral (`HardwareBentoPanel`, `BentoCardBase`):** a expansao em linha inteira saiu; um cartao so desenha o resumo e um clique abre a pagina do componente (Esc, Alt+Esquerda ou "Voltar" regressam). `SensorGroupCard` mostra atual, minimo e maximo por tipo de sensor; mais de 10 sensores ocupam a linha inteira em varias colunas.
* **Resumo do dia:** `HistoryActions.Load` le o dia fora da thread da interface ao abrir a pagina e de 5 em 5 minutos, no ciclo de leitura ja existente (sem temporizador). Com o historico desligado nada e lido nem mostrado; ao sair da pagina os dados sao libertados.
* **Overlay (`SnapAxis`, `SnapGuideWindow`):** o mesmo calculo de encaixe serve a pre-visualizacao e o HUD no ecra. Largado num canto ou no centro de uma borda, o HUD fica ancorado nesse ponto. As linhas no ecra so existem durante o arrasto e nao recebem foco nem cliques.
* **Confirmacoes (`FluentConfirmDialog`):** o parametro `acknowledge` pede um visto antes de ativar o botao; usado no que apaga dados. Repor valores de CPU ou GPU durante um teste continua imediato.
* **Correcoes de base:** `FluentStyle.Outline` e o unico calculo de contorno (meio pixel de desvio esborratava duas margens e cortava as outras); `StackPanel.FitHeight` repete o calculo quando a barra de deslocamento aparece a meio, o que cortava os cartoes a direita.
* **Medido:** abrir a pagina de um componente demora 8 a 25 ms ate ao ecra.

---

## 46. Fase 45: Idiomas e Capturas de Ecra
* **Um ficheiro por lingua (`Resources/Languages/en-GB.json`):** o texto em portugues escrito no codigo, `L("...")`, e a chave da traducao. Em portugues nao se carrega nada; nas outras linguas le-se um so ficheiro embutido no arranque (cerca de 1000 textos, 13 ms e 360 KB). Uma frase em falta aparece em portugues.
* **Adicionar uma lingua:** copiar `en-GB.json` para o nome da cultura (por exemplo `es-ES.json`), traduzir os valores e compilar. A opcao aparece sozinha nas Definicoes.
* **Textos com valores (`LocText`):** `L($"Hoje: {x}")` procura "Hoje: {0}", por isso cada lingua pode mudar a ordem dos valores. Em portugues e uma interpolacao normal.
* **Verificador (`tools/Traducoes`):** `dotnet run --project tools/Traducoes` compara o codigo com cada ficheiro e acusa textos por traduzir, sem uso ou com valores diferentes. Corre antes de cada lancamento. Usa o Roslyn do SDK, sem pacotes NuGet.
* **Mudar de lingua:** `ui.language` guarda "auto" ou a cultura; a aplicacao fecha de forma limpa, liberta o mutex e abre de novo com `--show`. Em automatico, conta a lingua do Windows e depois o formato regional.
* **Chaves guardadas:** larguras de coluna, seccoes recolhidas, atalhos e nomes do Overlay nao dependem da lingua.
* **Capturas (`ScreenshotKeyForwarder`):** com uma janela de administrador em primeiro plano, o Windows nao entrega atalhos globais a programas normais. Ao largar Print Screen, o ambiente de trabalho passa a janela ativa (nada se move no ecra) e a tecla e repetida. Usa as mensagens de teclado das proprias janelas (`WM_INPUT`): sem hooks, sem temporizadores e sem ver teclas quando outro programa esta a frente. Se a Ferramenta de Recorte do Windows estiver ligada ao Print Screen, nao interfere.

---

## 47. Fase 46: Visao Geral Legivel e Avisos Falsos de Ventoinha
* **Causa dos avisos falsos:** com outro programa a usar o mesmo chip Super I/O (Armoury Crate, por exemplo), uma leitura vem de vez em quando errada em todos os canais. Uma so bastava para um conector vazio contar como "ja rodou" e os 0 RPM seguintes passarem por ventoinha parada. `FanSpinConfirmation` exige 10 s e 3 leituras seguidas.
* **Aviso unico:** depois de parada, a ventoinha so volta a contar como a rodar com 3 leituras seguidas; antes, cada leitura errada apagava o alerta e criava outro.
* **Simulado (1 h, 1 leitura por segundo, erro de 5 em 5 minutos):** conector vazio passa de 12 avisos para 0; ventoinha que para mesmo passa de 11 para 1, e o primeiro continua a sair aos 8 s.
* **Cartoes (`BentoCardBase`):** as subclasses so preenchem dados (`SetFigures`, `AddRow`, `SetBadge`); a base desenha todos da mesma forma. A cor so aparece quando um valor passa o limite. `NetworkBentoCard` mostra a placa com mais trafego (somar todas contava duas vezes as virtuais).
* **Grelha (`WrapGrid.BalanceRows`):** usa o menor numero de colunas que nao acrescenta linhas (6 cartoes em espaco para 4 ficam 3 + 3).
* **Resumo do dia (`HealthHeader.SetToday`, `HistoryProblem.IsOver`):** um alerta com fim registado e contado no passado. Um incidente sem fim conta como ativo.
* **Unidades:** `SensorType.Data` e sempre em bytes nesta biblioteca; a adivinha de unidades (`ToGigabytes`) saiu.
* **Medido:** atualizar a visao geral demora 0,02 a 0,09 ms por ciclo.

---

## 48. Fase 47: Barra Lateral por Componente e Navegacao Imediata
* **Barra lateral (`ComponentKind`):** uma entrada por tipo de componente presente no PC, na ordem da enumeracao; o numero de modulos, discos ou placas de rede ja nao a faz crescer. Com 12 entradas, as seccoes recolhiveis deixaram de fazer falta e sairam.
* **Paginas (`MainForm.Navigation.cs`):** uma pagina e identificada pela tag da entrada (null, `ComponentKind` ou texto) e por um separador (`PageTab`: Resumo, Ajuste, Saude, Sensores). `OpenPage` e o unico caminho para mudar de pagina: rato, teclado, cartoes e arranque. `Ctrl+1` a `Ctrl+9` abrem o mesmo de sempre; `Ctrl+F` abre "Todos os sensores".
* **Resumo e Sensores (`HardwareBentoPanel`):** um cartao por dispositivo, criado quando e preciso; a visao geral escolhe a placa grafica principal e a ligacao com mais trafego. Um dispositivo com 10 sensores ou menos tem uma so tabela.
* **Factos (`DetailsCard`):** modulos de RAM (tamanho e temperatura) e ligacao em uso. Os dados da rede sao pedidos ao Windows no thread pool, uma vez por abertura da pagina.
* **Troca de pagina:** o desenho da area fica suspenso (`WM_SETREDRAW`) enquanto a pagina e montada e e feito de uma vez no fim; a entrada escolhida na barra e pintada antes. Os cartoes eram reconstruidos duas ou tres vezes por clique e passam a se-lo uma.
* **Primeira abertura:** Overlay HUD e Definicoes sao preparados no fim de um ciclo de leitura cada um, so com a janela aberta e sem temporizadores.
* **Rodape (`AppFooter`):** versao e Novidades (com o ponto de notas por ver); o titulo da janela e so o nome.
* **Definicoes:** `navigation.page` guarda a ultima pagina. `ui.view_mode`, `navigation.scope` e `navigation.collapsed` sao removidas; quem usava a tabela completa comeca em "Todos os sensores".
* **Medido (sem administrador, clique ate a pagina pintada):** GPU 60-112 ms para 14-19 ms; outros componentes 17-65 ms para 10-29 ms; Overlay na primeira vez 361 ms para 84-107 ms; Definicoes 223 ms para 39-44 ms. 300 trocas de pagina sem crescer em objetos GDI nem USER.

---

## 49. Fase 48: Paginas Inteiras e Voltar a Origem
* **Paginas sem separadores (`HardwareBentoPanel`):** a pagina de um componente mostra, por ordem, os cartoes e o dia, um atalho (`ActionCard`), a saude dos discos (so em Discos) e todas as leituras (`SensorTables`). `DiskHealthPanel` passou de pagina a seccao, criada na primeira vez que se abre Discos.
* **Todas as leituras (`SensorTables`):** com a seccao fechada as tabelas nao sao criadas. A escolha vale para todos os componentes e fica em `navigation.readingsCollapsed`.
* **Identidade de uma pagina (`MainForm.Navigation.cs`):** um so objeto: null, `ComponentKind`, `HistoryArea` (detalhe do historico) ou texto. `PageTab` saiu. O ajuste e o detalhe do historico deixam marcada na barra lateral a entrada de onde se veio.
* **Voltar (`Place`, `GoBack`):** cada mudanca guarda a pagina, a posicao e o foco, ate 30. O botao, Esc, Alt+Esquerda e o botao lateral do rato (`WM_APPCOMMAND`) usam o mesmo caminho. Esc so conta quando o controlo com o foco nao o usa (uma lista aberta fecha-se primeiro) e quando o botao esta visivel. No detalhe de um dia, o primeiro "Voltar" regressa ao periodo inteiro.
* **Ordem na pagina (`StackPanel.SetOrder`):** o Windows poe no fim uma janela quando a cria, ou seja, quando e mostrada pela primeira vez, e o WinForms segue-o. A ordem e reposta sempre que a pagina e montada.
* **Espera pelos sensores (`Computer.Hardware`):** a lista de hardware pedia o mesmo bloqueio que `Traverse` mantem durante a leitura inteira, e a janela parava ate ela acabar. Passa a ler uma copia da lista de grupos, trocada so quando um grupo entra ou sai.
* **Cores (`SensorSeverity`):** "Distance to TjMax" e uma margem, por isso so avisa quando e pequena. O limite de 1,42 V aplica-se apenas a tensoes do processador e da memoria.
* **Medido com administrador (20 aberturas por pagina, ate estar pintada):** antes, 11 a 27 ms em mediana, com 8 paragens de 250 a 307 ms em 160 aberturas; agora, 23 a 33 ms, com maximo de 52 ms em 120 aberturas. A mediana sobe porque cada pagina mostra o que antes estava em dois ou tres separadores.
* **Recursos:** 360 trocas de pagina sem crescer em objetos GDI nem USER; atualizar a pagina custa menos de 0,02 ms por ciclo.

---

## 50. Fase 49: Uma Pagina por Disco e Valores SMART Explicados
* **Pagina Discos (`HardwareBentoPanel`, `StorageBentoCard`):** um cartao clicavel por disco, com a letra da unidade no titulo. A seccao de saude saiu da pagina: com varios discos, cada um aparecia duas vezes. Com mais do que um disco, o cartao do dia diz qual e o disco que o historico segue (`SensorLookup.HistoryDrive`) e as leituras juntam-se numa tabela por disco (ate 20 sensores).
* **Pagina de um disco (`DiskHealthPanel`):** a identidade da pagina e o `Identifier` do disco. Criada na primeira abertura, avaliada no maximo a cada 5 s e so enquanto visivel, sem comandos ao disco. Um disco retirado com a pagina aberta passa a dizer que ja nao esta ligado.
* **Explicacoes (`DiskSmartGuide`):** o numero de um atributo ATA muda de sentido de marca para marca, por isso o significado e procurado pelo nome que o `DiskInfoToolkit` da ao perfil do disco. Os seis que entram no veredicto (05, 0A, BB, C5, C6, C7) tem sempre o mesmo. Os que o fabricante nao publica dizem isso mesmo, sem inventar.
* **Lista (`DiskSmartCard`):** um cartao desenhado por grupo, sem um controlo por linha. Clique, ou setas e Enter, abre a explicacao por baixo do valor, uma de cada vez. Qualquer valor com aviso passa para o primeiro grupo e para o topo.
* **Valores (`DiskSmartTable`):** os totais usam os 48 bits; antes so os 32 de baixo, o que cortava os dados escritos de alguns SSD. Horas, dados e vida usam o que a biblioteca ja calculou para a marca. "Copiar valores" mantem a tabela tecnica completa.
* **Temperatura (`SensorLookup.DriveTemperature`):** nunca usa "Warning Temperature" nem "Critical Temperature", que sao limites. Vale para o cartao e para o historico.

---

## 51. Fase 50: Sem Barra de Menus e Aviso de Discos na Visao Geral
* **Barra de menus:** saiu por inteiro, com cerca de 90 componentes do `MainForm.Designer.cs`. Cada opcao passou para onde se usa; os nomes das definicoes guardadas sao os mesmos, por isso as escolhas do utilizador mantem-se.
* **Opcoes de leitura (`MainForm.Options.cs`, `SettingsPanel.Reading.cs`):** intervalo, componentes lidos, leituras SMART, discos em repouso, discos USB e registo em CSV. `UserRadioGroup` guarda agora os textos das escolhas, usados tanto nas Definicoes como nos menus de botao.
* **Menu de um botao (`OptionsMenu`):** liga itens a `UserOption` e `UserRadioGroup` e fica aberto enquanto se ligam e desligam opcoes. Usado em "Opcoes da lista" (`MainForm.Tree.cs`) e em "Escolher componentes".
* **Retirado:** "Reiniciar leitura", espessura das linhas (fixa em 2) e divisao proporcional entre lista e grafico. As chaves `plotStroke` e `splitPanelScalingSetting` sao removidas.
* **Aviso de discos (`HealthHeader.SetToday`, `HardwareBentoPanel.ShowHealth`):** usa o veredicto que os cartoes dos discos ja calculam, sem leituras novas. Um disco em mau estado passa a frente de tudo; um que so precisa de atencao cede a um alerta que esteja a acontecer. Com um disco, o clique abre a pagina dele; com varios, a pagina Discos. O texto so e refeito quando o dia ou o veredicto mudam.
* **Linha de uma pasta (`SettingRow`, `HistoryActions.FolderRow`):** quando nao ha espaco, o caminho encolhe em vez de tapar o nome.
* **Medido com administrador (60 trocas de pagina):** mediana de 3 a 13 ms, maximo de 47 ms.
* **Nao verificado:** varios discos fisicos ao mesmo tempo (testado com discos simulados).

---

## 52. Fase 51: FPS Automatico, Fugas de Memoria e Menos Consumo
* **FPS sem o HUD (`GameDetector`, `UpdateFpsMonitor`):** no fim de cada leitura o historico ja sabe que programa esta a frente, se ocupa o ecra inteiro e a carga da placa grafica. Com 20 % ou mais em duas leituras seguidas, e fora da lista de programas do Windows, browsers e leitores de video, e um jogo e a sessao ETW comeca; para ao sair do ecra inteiro, ao mudar de programa ou apos 30 s sem carga. Sem temporizadores novos e sem abrir processos. Com o historico ou `history.measureGames` desligados, nada disto corre.
* **Fugas (medidas a desligar e ligar cada componente):** todos os componentes retirados ficavam em memoria. Quem os prendia: `UpdateVisitor` (hora da ultima leitura), `OverlayTelemetry` (sensores em cache), `SensorTables` (lista de trabalho) e `FanControlEngine` (canais). Agora nenhum fica. 360 trocas de pagina sem crescer em memoria, objetos GDI nem USER.
* **Ventoinhas depois da suspensao (`FanControlEngine.RemoveMissingChannels`):** ao acordar, `Computer.Reset` cria todos os componentes de novo e os canais continuavam ligados aos antigos, ja fechados. Os canais de um componente que saiu sao retirados e os do novo comecam com as mesmas definicoes. Ao fechar um componente, a biblioteca devolve as ventoinhas a BIOS.
* **PawnIO (`PawnIo.ExecuteSingle`, `ExecuteVoid`):** portas e MSR sao lidos centenas de vezes por ciclo; o pedido passa a ser montado na pilha, sem alocar.
* **Relogios Intel (`IntelCpu`):** saiu a pausa de 1 ms por nucleo, que valia mais de 200 ms por leitura. A diferenca entre leituras com e sem pausa e menor do que a variacao natural.
* **SMART:** de origem, a cada 10 leituras. Na bandeja, onde os discos so sao lidos uma vez por minuto, o numero de leituras e convertido para o mesmo tempo.
* **Organizacao:** `PawnIoInstaller` saiu do construtor de `MainForm` (652 para 532 linhas); retirados `using`, constantes, perfis de CPU e parametros sem uso, indicados pelos analisadores do .NET.
* **Medido com administrador (v0.20.0 e esta alternadas, 12 s cada, duas vezes):** processador 32,5 e 33,8 ms/s para 19,5 e 22,1 ms/s; alocacoes 171 KB/s para 82 KB/s. Leitura completa 257 ms para 22 ms. O que sobra vem sobretudo do pacote que le os discos (38 KB por leitura).
* **FPS verificado:** programa de teste DirectX 11 em ecra inteiro a 144 FPS, detetado e registado sem o HUD, tambem com a janela na bandeja.
* **Nao verificado:** um jogo real, jogos OpenGL ou Vulkan, ligar e desligar o HUD a meio de um jogo e uma suspensao real do PC (simulada com `Computer.Reset`).

---

## 53. Fase 52: Definicoes com Separadores e Pesquisa
* **Separadores (`SettingsPanel.Tabs.cs`, `PageTabs`):** Geral, Sensores, Historico, Dados guardados, Registo CSV e Atualizacoes, cada um um `StackPanel` na mesma pagina; mudar so troca qual esta visivel. `PageTabs` usa o rato, o teclado e as medidas de `SegmentedBar`. Numa janela estreita os separadores aproximam-se e perdem o icone, para ficarem sempre todos a vista.
* **Pesquisa (`SettingsSearch`):** todas as palavras escritas tem de aparecer no nome, na descricao, nas escolhas da lista, nas palavras associadas (`SettingRow.Keywords`) ou no nome do separador, sem acentos nem maiusculas. O nome conta primeiro. Com uma ou duas letras so conta o inicio das palavras. O indice e feito na primeira pesquisa.
* **Sugestoes (`SuggestionList`):** um controlo por cima da pagina, e nao outra janela: o teclado fica sempre na caixa de pesquisa. Setas, Enter, rato e Esc; fecha com um clique fora. O filtro de mensagens so existe enquanto esta aberta.
* **Ir para uma opcao (`GoTo`):** abre o separador, desloca a pagina se for preciso, marca a linha e poe o teclado no controlo. A marca sai quando o foco sai da linha, sem temporizadores.
* **Linha de definicao (`SettingRow`):** saiu de `PageLayout.cs` para o seu ficheiro. Nas Definicoes os controlos ficam alinhados a direita (`EditorAtEnd`); nas paginas de ajuste tudo fica como estava.
* **Nova opcao:** basta criar a `SettingRow` no cartao certo, com `Keywords`; a pesquisa encontra-a sozinha.
* **Medido (40 aberturas, antes e depois):** mediana de 3,6 ms para 3,0 ms; primeira abertura 141 ms para 120 ms. 80 pesquisas com troca de separador sem crescer em objetos GDI.

---

## 54. Fase 53: Discos sem Dados SMART
* **Problema:** num PC com varios discos, um deles aparecia sem dados SMART ate se reiniciar a aplicacao.
* **Causa:** a biblioteca (`DiskInfoToolkit`) guarda, na primeira leitura, os comandos a que o disco respondeu e depois so repete esses. Um disco que demore mais de 3 s a responder (parado, a arrancar ou ocupado) fica 5 minutos sem ser tocado e sem nenhum comando guardado, logo nunca mais era lido. Um disco ja lido tambem perdia os valores ao fim de 3 leituras falhadas.
* **Nova leitura completa (`StorageDevice.WithoutProbePlan`):** sem dados, o disco volta a ser lido de raiz na 1.a, 2.a, 4.a, 8.a... leitura SMART, ate a 64.a (7 tentativas), e de novo quando acorda. Um disco que nunca responde deixa de ser incomodado. Os sensores de saude e temperatura sao criados quando os dados chegam. Sem temporizadores: usa o ciclo de leitura que ja existe.
* **Limites da biblioteca (`StorageGroup`):** espera de 1 minuto em vez de 5 depois de um disco nao responder, e 40 leituras falhadas em vez de 3 antes de esquecer os valores.
* **Pagina do disco:** diz porque nao ha dados (em repouso, ainda sem resposta, caixa USB, nao expoe) e, se a avaliacao falhar, diz isso em vez de ficar vazia ou com os valores do disco anterior. "Copiar diagnostico" copia `StorageDevice.GetReport`, sem o numero de serie.
* **Verificado:** num SSD SATA real, com o bloqueio da biblioteca imposto 3 s no arranque: antes ficava vazio para sempre, agora os 28 valores voltam sozinhos. 600 mil discos ao acaso avaliados sem erros.
* **Nao verificado:** o disco onde o problema foi visto, um disco rigido parado de verdade e uma caixa USB real.

---

## 55. Fase 54: Revisao de Recursos e Codigo
* **Componentes que entram e saem (`MainForm.HardwareAdded`, `HardwareRemoved`):** a biblioteca avisa de discos e placas de rede a partir de outras threads e a lista, a barra lateral e os icones da bandeja eram alterados ai mesmo. Agora passam para a thread da interface num so sitio; o `SystemTray` deixou de ouvir o `Computer` e e chamado pelo `MainForm`. `StorageGroup` troca a lista de discos em vez de a alterar, como ja fazia a rede.
* **Overclock repetido (`GpuTuningEngine.OnHardwareChanged`):** qualquer componente que entrasse ou saisse (uma VPN, um disco USB) refazia as placas graficas e voltava a aplicar o perfil de arranque. Como o temporizador de estabilidade arrancava numa thread sem mensagens, nunca terminava, e a marca de "desligou-se de forma inesperada" ficava guardada. So reage a placas graficas e sempre na thread da interface.
* **Lista de sensores (`Hardware.Sensors`):** cada acesso criava uma copia; agora a copia so e refeita quando um sensor entra ou sai. O array e partilhado: quem o quiser ordenar faz a sua copia (`Computer.GetReport`).
* **Discos (`StorageDevice.RefreshSmart`):** entre duas leituras SMART a biblioteca era chamada na mesma e copiava o disco inteiro por reflexao sem nada de novo. So e chamada na leitura SMART. As particoes (espaco livre) continuam a ser lidas de 5 em 5 minutos, na primeira leitura SMART depois disso.
* **NVIDIA:** rotacao e velocidade das ventoinhas vem na mesma resposta, que era pedida duas vezes por leitura.
* **Historico:** o anel dos ultimos 5 minutos (`SampleRing`, 96 KB) era preenchido a cada leitura e ja ninguem o lia. Saiu.
* **Etiqueta de estado (`FluentBadge`, `PageMetrics.ArrangeRow`):** quando nao ha espaco, encolhe com reticencias em vez de ficar por baixo dos botoes.
* **Codigo sem uso:** cerca de 25 membros que ninguem chamava (estilos de botao, formatos de texto, limites de CPU, propriedades de controlos). Menu de perfis da bandeja feito com um ciclo.
* **Medido sem administrador:** uma leitura completa aloca 17,8 KB em vez de 43,9 KB, e atualizar os cartoes 4,8 KB em vez de 12,1 KB. Com o intervalo mais curto, entre 69 e 118 KB/s conforme a pagina, em vez de 169 a 283 KB/s. O processador nao mudou de forma mensuravel. 360 trocas de pagina sem crescer em memoria, handles ou objetos GDI.
* **Verificado:** discos simulados ligados e desligados a partir de outra thread; disco que nunca responde com as mesmas 7 tentativas; ordem dos sensores igual depois de um relatorio.
* **Nao verificado:** medicoes com administrador, um disco USB e uma VPN reais, e o overclock de arranque numa placa que o suporte.

---

## 56. Fase 55: Nome dos Slots de RAM
* **Problema:** o numero de um modulo vem do endereco SPD e comeca em 0. "DIMM #1" e "DIMM #3" pareciam o 1.o e o 3.o slot quando sao o 2.o e o 4.o.
* **Nome do slot (`MemoryGroup.GetSlotNames`):** a BIOS lista os slots pela mesma ordem, com o nome impresso na placa (SMBIOS, `MemoryDevice.DeviceLocator`). O prefixo "Controller0-" e retirado. So e usado quando a BIOS e os modulos encontrados concordam nos slots ocupados e nenhum nome se repete; caso contrario fica o numero.
* **Identificadores:** nao mudam, por isso graficos, HUD e icones da bandeja ja escolhidos mantem-se.
* **Verificado:** numa MSI B760 com dois modulos (DIMMA2 e DIMMB2) e em sete casos simulados (MSI, ASUS, nomes repetidos, vazios ou em falta, slots que nao concordam e dois barramentos).
* **Nao verificado:** placas AMD, DDR5 e quatro modulos instalados.

---

## 57. Fase 56: Aviso de Ligacao PCIe Reduzida
* **Problema:** uma placa grafica no slot errado funciona com menos vias PCIe e perde desempenho sem nenhum sinal. Aconteceu num PC real (4 de 16 vias, num slot ligado ao chipset) e a aplicacao dizia que estava tudo bem.
* **Leitura (`PcieLink`):** vias em uso e suportadas, das propriedades que o Windows guarda de cada dispositivo PCI quando o PC arranca (`DEVPKEY_PciDevice_CurrentLinkWidth` e `MaxLinkWidth`). E feita uma unica vez por placa, em menos de 0,1 ms, sem temporizadores nem acesso ao driver.
* **Placas com comutador proprio:** sobe pelos dispositivos do mesmo fabricante e fica com a ligacao mais perto do processador. Sem dados, nao ha aviso.
* **Quando avisa:** 4 vias ou menos numa placa que suporta 8 ou mais. Com 8 de 16 nao avisa, porque e normal em muitas placas-mae. So conta a placa grafica principal, e nunca em computadores com bateria.
* **Onde:** frase da Visao geral (depois de um disco em mau estado ou de um alerta a decorrer), cartao da placa grafica e `NarrowLinkCard` na pagina da placa, com os passos e "Nao voltar a avisar" (`gpu.warnNarrowLink`).
* **Verificado:** leitura numa GTX 1660 a 16 de 16 vias, aviso simulado com 4 de 16, regra com dez combinacoes, tema claro e escuro, portugues e ingles, 800x600 com a barra recolhida.
* **Nao verificado:** placas AMD, portateis e PCs com UPS por USB (o Windows mostra-a como bateria e o aviso nao aparece). As Intel Arc nao sao abrangidas: o identificador que usam nao da acesso a estas propriedades.
