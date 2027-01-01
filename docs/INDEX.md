# LibreHardwareHub — Guia Master do Projeto e Navegacao de Documentacao

> **Versao:** 0.10.1 (Fork hukapa)  
> **Nome Oficial do Produto:** LibreHardwareHub  
> **Arquitetura:** .NET 8.0 LTS Exclusivo (`net8.0` / `net8.0-windows`) + WinForms  
> **Publico:** Desenvolvedores, Engenheiros de Software e Agentes de IA  
> **Regra Fundamental:** Zero Emojis em toda a documentacao, codigo e commits.  

---

## 1. Visao Geral do Sistema

O **LibreHardwareHub** e uma suite avancada, moderna e resiliente de monitorizacao de hardware para Windows, desenhada para inspecionar em tempo real os sensores de Motherboard, Processador (CPU), Placa Grafica (GPU), Memoria RAM, Discos (HDD/SSD/NVMe), Controladores de Ventoinhas, Fontes de Alimentacao (PSU) e Baterias.

Este fork mantem o foco na modernizacao do ecossistema para .NET 8.0 LTS, melhorias de usabilidade na interface desktop e desacoplamento arquitetural.

### Capacidades Nucleares
1. **Monitorizacao Abrangente de Sensores:** Leitura de temperaturas, tensoes, frequencias de relogio, potencias (Watts), percentagens de uso, taxas de fluxo e nivel de desgaste.
2. **Grelha de Cartoes Bento Inteligentes (`HardwareBentoPanel`):** Cartoes de alta densidade (KPIs, matriz de nucleos, VRAM, armazenamento) com a mesma altura por linha. No topo, o resumo do dia tirado do historico. Um clique num cartao, ou na barra lateral, abre a pagina desse componente: resumo com o grafico de hoje, atalho para o ajuste ou as ventoinhas e, no fim, uma tabela por tipo de sensor com atual, minimo e maximo. A lista bruta esta em "Todos os sensores".
3. **In-Game Overlay (HUD) e Keybind Global (`UI/Overlay/`):** HUD transparente sobreposto aos jogos acionado por tecla de atalho (`RegisterHotKey`, sem hooks globais), `WS_EX_TRANSPARENT | WS_EX_NOACTIVATE` e modo click-through. O estudio de personalizacao mostra uma pre-visualizacao identica ao HUD real (mesmo renderizador, leituras reais), permite adicionar qualquer sensor do PC, escolher disposicao (lista, barra, grelha, livre por arrasto), cores com seletor Fluent proprio, limites de severidade, ecra, ancora e margem.
4. **Controlo Ativo de Ventoinhas (Fan Control):** Motor inteligente de controlo de ventilacao por curvas personalizadas com histerese assimetrica, suavizacao temporal e Hard Thermal Override de seguranca (>=90 C -> 100%).
5. **Modulo de Hardware Tuning (GPU e CPU Tuning Seguro):** Afinacao e controlo de placas graficas e processadores com limites estritos (clamping), teste temporizado de 15 segundos (15s Watchdog) e protecao automatica contra falhas de arranque (Dirty-Boot Watchdog com janela de estabilidade de 120s).
6. **Design System Fluent Unificado (`UI/Controls/`):** Componentes de alta performance (`FluentMetricCard`, `FluentBadge`, `FluentSectionCard`) integrados em Fan Control, CPU Tuning e GPU Tuning com tipografia Segoe UI, suporte nativo a temas (Dark/Light/Black) e desenho livre de cintilacao.
7. **Minimizar para Segundo Plano ao Clicar no "X":** O encerramento no botao "X" da janela principal coloca a aplicacao na bandeja (System Tray), mantendo a monitorizacao e curvas de ventilacao ativas; minimizar deixa-a na barra de tarefas.
8. **Resiliencia ao Windows 11 Smart App Control (SAC):** Isolamento de drivers de terceiros nao assinados com carregamento tardio protegido (`NoInlining`), assegurando que a aplicacao inicia mesmo em ambientes com politicas de seguranca empresariais ativas.
9. **Arquitetura Modular em Classes Parciais:** Decomposicao de classes monoliticas (como `MainForm.cs`), respeitando o Principio da Responsabilidade Unica (SRP) e o limite de linhas.
10. **Navegacao por Componente (`SidebarPanel`, `MainForm.Navigation.cs`):** Barra lateral com uma entrada por tipo de componente e as ferramentas, botao de modo compacto e navegacao por teclado (setas, Home, End). Cada componente tem tudo numa pagina; o ajuste de CPU e de GPU abre a partir dela. "Voltar", Esc, Alt+Esquerda e o botao lateral do rato regressam a pagina de origem. `Ctrl+1` a `Ctrl+9` abrem a visao geral, Ventoinhas, ajuste de CPU, ajuste de GPU, Overlay, Discos, Estatisticas, Definicoes e Novidades; `Ctrl+F` abre "Todos os sensores". "Estatisticas" e "Definicoes" ficam fixas no fundo e a versao esta no rodape das paginas.
11. **Resolucao Unica de Sensores (`UI/SensorLookup.cs`):** Um unico ponto escolhe o hardware principal (GPU dedicada antes da integrada, memoria fisica) e formata valores; cartoes, resumo KPI e overlay partilham as mesmas regras.
12. **Saude dos Discos (`UI/DiskHealth/`):** Pagina so de leitura de cada disco, aberta a partir do cartao dele em Discos. Interpreta os dados S.M.A.R.T./NVMe ja recolhidos em segundo plano: veredicto (Bom, Atencao, Mau, Desconhecido), vida, tempo ligado, dados escritos, temperatura e os motivos em linguagem simples. Os valores S.M.A.R.T. tem nomes simples e cada um explica-se ao clicar; a tabela tecnica pode ser copiada. Criada apenas no primeiro clique, reavaliada no maximo a cada 5 s enquanto visivel e nunca acorda discos em repouso.
13. **Definicoes e Atualizacoes (`UI/Settings/`, `UI/Updates/`, `Utilities/AppUpdater.cs`):** Pagina `Ctrl+8` criada no primeiro clique, com seis separadores (Geral, Sensores, Historico, Dados guardados, Registo CSV, Atualizacoes) e uma pesquisa com sugestoes de todos eles (`Ctrl+F` nesta pagina). Nao ha barra de menus: as opcoes da lista e do grafico estao no botao "Opcoes da lista" de "Todos os sensores". As notas de versao abrem na janela "Novidades" (icone na barra lateral ou `Ctrl+9`), com navegacao entre versoes (GitHub Releases com `CHANGELOG.md` embutido como alternativa offline). O atualizador usa so `HttpClient` e `System.Text.Json`: uma consulta 6 s apos o arranque e nada em segundo plano. A troca do executavel e feita pelo novo executavel (`--apply-update`), que preserva `portable.txt` e as definicoes.
14. **FPS, 1% Low e Frametime no HUD (`UI/Overlay/Fps/`):** Leituras `fps_avg`, `fps_1low` e `frametime_ms` do Overlay, medidas a partir dos eventos de present que o Windows publica por ETW (DXGI e DxgKrnl): sem injecao de DLLs, sem hooks de DirectX, OpenGL ou Vulkan e sem pacotes novos. A sessao ETW e a thread de leitura so existem com uma leitura de FPS visivel no HUD ou, com o historico ligado, enquanto ha um jogo em ecra inteiro (`GameDetector`; desliga-se nas Definicoes); fora disso nao ha sessao, nem thread, nem CPU. Cores invertidas (valor baixo e o mau) e valores de exemplo na pre-visualizacao do estudio.
15. **Historico de Telemetria e Estatisticas (`Utilities/History/`, `UI/Statistics/`):** Caixa negra local, ligada por omissao e desligavel nas Definicoes: um resumo por minuto (min/media/max de 18 canais, segundos reais acima de 80/80/95 C, idle, energia, app em primeiro plano) gravado em ficheiros diarios binarios, numa subpasta por mes e com os dias anteriores a ontem comprimidos em `AAAA-MM-DD.zip`, com lotes de 5 minutos; por omissao nada e apagado e o utilizador pode escolher um limite de 1, 3, 6 ou 12 meses. So regista com a aplicacao aberta, sem temporizadores proprios (corre no fim do ciclo de sensores). Um catalogo unico de regras com histerese deteta ao vivo temperatura perto do limite, throttling, delta Core/Hot Spot, consumo com o utilizador ausente, commit acima de 90% e ventoinha parada, gravando os 3 processos mais pesados por `NtQuerySystemInformation` (sem abrir processos de jogos). A pagina Estatisticas (`Ctrl+7`) mostra o veredicto do periodo, seis cartoes clicaveis com detalhe proprio (ate um so dia) e os problemas agrupados; o export para IA gera Markdown ate 4 KB, revisto antes de copiar.

---

## 2. Mapa e Indice de Documentacao (`/docs`)

A documentacao esta estruturada tematicamente no diretorio `/docs`:

```text
LibreHardwareMonitor/
├── docs/
│   ├── INDEX.md                             # Este ficheiro: Guia Master e sitemap do projeto
│   │
│   ├── architecture/
│   │   └── FILE_TREE.md                     # Registo mestre de consulta rapida: mapa de ficheiros, funcoes e limites
│   │
│   ├── reports/
│   │   └── RELATORIO_ESTADO_E_MELHORIAS.md  # Relatorio tecnico detalhado (.NET 8, Smart App Control, Tray, Web)
│   │
│   ├── history/
│   │   └── DOCUMENTATION.md                 # Historico cronologico de todas as alteracoes e sessoes de engenharia
│   │
│   └── agents/
│       └── AGENTS.md                        # Playbook para Agentes de IA: padroes DRY/KISS, regras de codigo e Zero Emojis
```

---

## 3. Padrao Arquitetural e Limites Rigorosos de Linhas

Para manter a codebase manutenivel, legivel e facilmente operavel por humanos e agentes:
* **Classes C# (.cs):** Limite recomendado de **250 a 450 linhas** por ficheiro ou classe parcial.
* **Principio da Responsabilidade Unica (SRP):** Cada ficheiro cumpre uma finalidade logica bem delimitada.
* **Regra Zero Emojis:** Todos os artefactos, codigos, mensagens de commit e documentacoes utilizam texto formal tecnico sem iconografia emoji.

---

## 4. Estrutura Modular da Solucao

```text
LibreHardwareMonitor/
├── Aga.Controls/                            # Controlo WinForms TreeViewAdv com suporte multicoluna para sensores
├── LibreHardwareMonitorLib/                 # Biblioteca central de deteccao de hardware e leitura de sensores
│   ├── Hardware/                            # Deteccao por categorias (CPU, GPU, Memory, Storage, etc.)
│   ├── Interop/                             # PInvoke e chamadas nativas Win32
│   └── PawnIO/                              # Modulos de comunicacao I/O de baixo nivel
├── LibreHardwareMonitor.Windows.Forms/      # Interface desktop principal WinForms
│   ├── UI/                                  # Formularios, controlos e classes parciais de MainForm
│   │   ├── MainForm.cs                      # Ciclo de vida principal, construtor e estado
│   │   ├── MainForm.Tray.cs                 # Integracao com a bandeja do sistema e intercepcao de fecho
│   │   ├── MainForm.Plot.cs                 # Graficos, escalas e selecao de sensores
│   │   └── MainForm.Tree.cs                 # Arvore de sensores, menus de contexto e eventos de rato
│   │   ├── MainForm.Options.cs              # O que e lido, com que frequencia, e registo em CSV (opcoes das Definicoes)
│   │   ├── MainForm.Layout.cs               # Shell Fluent: barra lateral, cabecalho das paginas e rodape
│   │   ├── MainForm.Overlay.cs              # Ligacao do overlay: configuracao, telemetria partilhada, atalhos e refresh
│   │   ├── SensorLookup.cs                  # Escolha de hardware/sensores e formatacao de valores (partilhado)
│   ├── Utilities/                           # Configuracoes persistentes, historico e logger
│   └── Resources/                           # Recursos graficos e manifest
├── installer/LibreHardware.iss               # Script Inno Setup do instalador
├── scripts/Publicar-Release.ps1             # Gera instalador e copia portatil em dist/
└── Iniciar.bat                              # Compila e arranca a aplicacao durante o desenvolvimento
```

---

## 5. Como Compilar, Executar e Distribuir

### Pre-requisitos de desenvolvimento
* Windows 10/11 x64
* .NET 8.0 SDK (versao 8.0.400 ou superior)
* Inno Setup 6 (apenas para gerar o instalador): `winget install JRSoftware.InnoSetup`

### Ciclo de desenvolvimento
`Iniciar.bat` compila e arranca a aplicacao a partir de `bin\Publish-SingleFile\LibreHardwareHub.exe` (build rapida, dependente do .NET instalado).

```powershell
dotnet build LibreHardwareMonitor.sln -c Release /p:Platform=x64
```

### Pacotes de distribuicao
```powershell
scripts\Publicar-Release.bat
```
Gera em `dist\` (pasta ignorada pelo Git):
* `LibreHardwareHub-v<versao>-Setup.exe`: instalador (Program Files, atalho no Menu Iniciar, desinstalador, opcoes de atalho no ambiente de trabalho, arranque com o Windows e driver PawnIO).
* `LibreHardwareHub-v<versao>-Portable.zip`: copia portatil 100% autonoma; o ficheiro `portable.txt` faz com que as definicoes fiquem na propria pasta.

* `LibreHardwareHub-v<versao>-Lite.zip`: a mesma copia portatil com um executavel de cerca de 10 MB que usa o .NET 8 Desktop Runtime instalado; o atualizador descarrega o mesmo tipo de pacote que esta a correr.

O executavel do instalador e da copia portatil e autonomo (inclui o runtime do .NET 8 embutido e compactado) e nao requer nada instalado no PC de destino. A versao vem de `Directory.Build.props`.

### Lancar uma nova versao
1. Acrescentar no topo de `CHANGELOG.md` a seccao da versao, com o titulo `## vX.Y.Z - AAAA-MM-DD` e uma linha `- ...` por alteracao. Este texto e o corpo da Release no GitHub e as notas de versao mostradas na aplicacao. Fazer commit.
2. Duplo clique em `scripts\Lancar-Release.bat` (a versao e a desse titulo) e responder `s` quando tudo estiver validado:

```powershell
.\scripts\Lancar-Release.ps1
```

3. O script espera que a Release apareca no GitHub (cerca de 5 minutos, pelo workflow `.github/workflows/release.yml`) e indica a ligacao. Quem tem a aplicacao recebe o aviso de atualizacao.

Antes de perguntar, `Lancar-Release.ps1` valida o formato `X.Y.Z`, que o ramo e `main` e inclui o que esta no GitHub, que a versao e superior a atual, que a tag ainda nao existe, que ha notas no `CHANGELOG.md`, que a solucao compila sem avisos e que os pacotes Portable e Lite sao gerados em `dist`. So depois faz o commit `release: vX.Y.Z`, a tag anotada e o envio dos dois em simultaneo (`git push --atomic`); se algo falhar antes, `Directory.Build.props` e reposto. Opcoes: `-Simular` (valida tudo sem comitar nem enviar), `-Version`, `-IncluirAlteracoes` e `-Sim` (sem confirmacao). O workflow recusa tags que nao coincidam com a versao de `Directory.Build.props`; tags com sufixo (ex.: `v0.11.0-beta`) sao publicadas como pre-lancamento, que o atualizador ignora.

A Release tem de ter o ficheiro `*-Portable.zip`: e esse que o atualizador da aplicacao descarrega.

### Onde ficam os dados
| Modo | Definicoes, registos CSV e `crash.log` |
|---|---|
| Instalado ou desenvolvimento | `%AppData%\LibreHardwareHub\` |
| Portatil (`portable.txt` ao lado do executavel) | Pasta do executavel |

Na primeira execucao, um ficheiro `.config` antigo existente em `%AppData%\Libre Hardware\` ou ao lado do executavel e copiado automaticamente para a nova localizacao.

### Linha de comandos
| Argumento | Efeito |
|---|---|
| `--exit` | Pede a instancia em execucao que feche de forma limpa (ventoinhas devolvidas a BIOS); so termina a forca se nao responder em 10 s |
| `--register-startup` / `--unregister-startup` | Cria ou remove a tarefa agendada de arranque com o Windows (usado pelo instalador) |
| `--elevate` | Reinicia com privilegios de administrador |
