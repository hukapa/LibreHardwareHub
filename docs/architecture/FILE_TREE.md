# LibreHardwareHub — Arvore de Ficheiros e Registo Arquitetural

> **Finalidade:** Registo central de consulta rapida de toda a codebase do LibreHardwareHub.  
> **Regra de Limites de Linhas:** Ficheiros devem respeitar o intervalo de **250 a 450 linhas** sempre que possivel.  
> **Regra Fundamental:** Zero Emojis e responsabilidade unica (SRP).  

---

## 1. Mapa Global da Solucao

```text
LibreHardwareMonitor/
+-- Iniciar-LibreHardwareMonitor.bat             # Launcher rapido com deteccao e arranque elevado
+-- CHANGELOG.md                                 # Registo de alteracoes; embutido na aplicacao como alternativa offline das notas de versao
+-- tools/                                      # Ferramentas e instaladores externos desacoplados
|   +-- PawnIO_setup.exe                        # Instalador de Ring-0 PawnIO (3.22 MB desacoplado)
|   \-- Traducoes/                              # Verificador: compara cada L("...") do codigo com os ficheiros de idioma
+-- docs/                                      # Hub Central de Documentacao
|   +-- INDEX.md                               # Guia Master de navegacao e sitemap
|   +-- architecture/
|   |   \-- FILE_TREE.md                       # Este ficheiro: registo rapido de todos os ficheiros e funcoes
|   +-- reports/
|   |   \-- RELATORIO_ESTADO_E_MELHORIAS.md    # Relatorio tecnico detalhado (SAC, .NET 8, Tray, Web, Fan Control)
|   +-- history/
|   |   \-- DOCUMENTATION.md                   # Historico cronologico de engenharia
|   \-- agents/
|       \-- AGENTS.md                          # Regras e padroes para programadores e agentes
|
+-- LibreHardwareMonitor.Windows.Forms/            # Projeto Desktop WinForms Principal
|   +-- Program.cs                             # Ponto de entrada, verificacao de integridade, CLI (--exit/--elevate) e crash handler
|   +-- Resources/
|   |   +-- app.manifest                       # Manifest de compatibilidade OS e nivel de execucao (asInvoker)
|   |   +-- Languages/                         # Um JSON por idioma (en-GB.json); a chave e o texto em portugues
|   +-- UI/
|   |   +-- MainForm.cs                        # Classe parcial: Construtor, ciclo de vida e estado
|   |   +-- MainForm.Designer.cs               # Controlos graficos gerados pelo designer WinForms
|   |   +-- MainForm.Layout.cs                 # Classe parcial: barra lateral, cabecalho das paginas, paginas e rodape
|   |   +-- MainForm.Navigation.cs             # Classe parcial: troca de paginas, voltar a origem, atalhos e pagina inicial
|   |   +-- MainForm.Tray.cs                   # Classe parcial: Bandeja do sistema e minimizar ao fechar 'X'
|   |   +-- MainForm.Plot.cs                   # Classe parcial: Painel de graficos, selecao e sincronizacao
|   |   +-- MainForm.Tree.cs                   # Classe parcial: Gestao de TreeViewAdv, colunas e contexto
|   |   +-- MainForm.Overlay.cs                # Classe parcial: configuracao, telemetria, atalhos e refresh do overlay
|   |   +-- MainForm.Updates.cs                # Classe parcial: pagina Definicoes, servico de atualizacoes e verificacao 6 s apos o arranque
|   |   +-- MainForm.History.cs                # Classe parcial: gravador de historico no fim do ciclo de sensores, suspensao e pagina Estatisticas
|   |   +-- MainForm.ReleaseNotes.cs           # Classe parcial: janela Novidades (Ctrl+9) e ponto de notas por ver no rodape
|   |   +-- MainForm.TitleBar.cs               # Classe parcial: barra de titulo propria (WM_NCCALCSIZE, WM_NCHITTEST, botoes por WM_SYSCOMMAND)
|   |   +-- SensorLookup.cs                    # Escolha de hardware/sensores principais e formatacao de valores (sem LINQ)
|   |   +-- UpdateVisitor.cs                   # Motor de polling adaptativo por tiers (Critico, Normal, Lento)
|   |   +-- SystemTray.cs                      # Gestor de icones na area de notificacao do Windows e menu de perfis
|   |   +-- PlotPanel.cs                       # Painel de desenho com biblioteca OxyPlot
|   |   +-- ScaledPlotModel.cs                 # Modelo escalonado para visualizacao temporal de sensores
|   |   +-- Node.cs                            # No base da arvore de exibicao
|   |   +-- HardwareNode.cs                    # No que encapsula um componente de hardware
|   |   +-- SensorNode.cs                      # No que encapsula um sensor individual
|   |   +-- TypeNode.cs                        # No agrupador por tipo de sensor (Temperatura, Tensao, etc.)
|   |   +-- UserOption.cs                      # Mapeamento bidirecional de definicoes booleanas em menus
|   |   +-- UserRadioGroup.cs                  # Mapeamento de grupos de selecao mutualmente exclusivos
|   |   +-- UnitManager.cs                     # Gestor de unidades de medida (Celsius vs Fahrenheit)
|   |   +-- AboutBox.cs                        # Dialogo "Sobre" com informacoes de versao e creditos
|   |   +-- ParameterForm.cs                   # Dialogo para ajuste fino de parametros de calibracao
|   |   +-- Dashboard/                         # Painel de Cartoes Bento Inteligentes (Substituicao de Tabelas Brutas)
|   |   |   +-- ActionCard.cs                  # Atalho largo para o que se pode fazer com o componente
|   |   |   +-- BentoCardBase.cs               # Base dos cartoes: dados comuns (dois numeros, linhas de detalhe, estado) e limites
|   |   |   +-- BentoCardBase.Drawing.cs       # Classe parcial: desenho igual para todos os cartoes
|   |   |   +-- CpuBentoCard.cs                # Cartao do processador com uma barra por nucleo logico
|   |   |   +-- GpuBentoCard.cs                # Cartao da placa grafica: memoria de video, ponto mais quente, consumo e ventoinha
|   |   |   +-- MemoryBentoCard.cs             # Cartao de RAM: em uso, livre, reservada pelos programas e modulos
|   |   |   +-- NetworkBentoCard.cs            # Cartao de uma ligacao de rede e escolha da principal
|   |   |   +-- ComponentKind.cs               # Tipos de componente: nome, ordem e area do historico
|   |   |   +-- DetailsCard.cs                 # Lista de factos: modulos de RAM e ligacao em uso
|   |   |   +-- StorageBentoCard.cs            # Cartao de Armazenamento com saude SMART, espaco e taxa de leitura/escrita
|   |   |   +-- SystemBentoCard.cs             # Cartao da motherboard: temperatura e ventoinhas
|   |   |   +-- HardwareBentoPanel.cs          # Visao geral e pagina inteira de cada componente
|   |   |   +-- SensorGroupCard.cs             # Tabela de sensores do mesmo tipo: atual, minimo e maximo
|   |   |   \-- SensorTables.cs                # Seccao "Todas as leituras", que se pode fechar
|   |   +-- Overlay/                           # In-Game Overlay (HUD) e Keybind Global
|   |   |   +-- GlobalHotkeyManager.cs         # Gestor nativo de atalhos globais via user32.dll RegisterHotKey (Zero Input Lag)
|   |   |   +-- OverlayConfig.cs               # Opcoes do HUD e persistencia (a ordem da lista de leituras e a ordem de exibicao)
|   |   |   +-- OverlayMetricItem.cs           # Enumeracoes do overlay e modelo de uma leitura
|   |   |   +-- OverlayTelemetry.cs            # Leituras do HUD com sensores em cache; indica se algum texto mudou
|   |   |   +-- OverlayRenderer.cs             # Medicao, disposicao e pintura do HUD (usado pela janela e pela pre-visualizacao)
|   |   |   +-- OverlayForm.cs                 # Janela HUD em camadas sobre DIB persistente, click-through e arrasto
|   |   |   +-- Fps/                           # Medicao de FPS, 1% Low e frametime por ETW (sem injecao, so com leituras no HUD ou um jogo a registar)
|   |   |   |   +-- EtwNative.cs               # P/Invoke de advapi32/user32 e estruturas x64 escritas em offsets documentados
|   |   |   |   +-- GameDetector.cs            # Decide se ha um jogo em ecra inteiro para medir sem o HUD
|   |   |   |   +-- FrameTimeBuffer.cs         # Buffer circular sem alocacoes, FpsSnapshot e calculo do 1% Low
|   |   |   |   \-- FpsMonitorService.cs       # Sessao ETW "LibreHardwareHub_FPS_ETW", thread de leitura e filtro do jogo em primeiro plano
|   |   |   +-- OverlayPreviewCanvas.cs        # Pre-visualizacao ao vivo com arrasto, encaixe e teclas (disposicao livre)
|   |   |   +-- SnapAxis.cs                    # Linhas de alinhamento de um eixo e encaixe na mais proxima
|   |   |   +-- SnapGuideWindow.cs             # Linha-guia no ecra enquanto o HUD e arrastado
|   |   |   +-- OverlayEditorPanel.cs          # Estudio do HUD: toolbar, pre-visualizacao, aspeto, severidade e posicao
|   |   |   +-- OverlayMetricRow.cs            # Linha compacta de uma leitura ativa: pega, nome, cores, pills, setas, ocultar e gesto de arrasto
|   |   |   +-- OverlayMetricList.cs           # Lista das leituras ativas: indice de insercao, linha guia, scroll automatico e Esc no arrasto
|   |   |   +-- OverlayMetricChip.cs           # Chips "+ nome" das leituras disponiveis, grelha que quebra linha e legendas dos blocos
|   |   |   +-- OverlayIconButton.cs           # Botoes vetoriais (fechar, subir, descer) e a pega de arrasto de 6 pontos
|   |   |   \-- OverlayEditorPanel.Metrics.cs  # Classe parcial: lista de leituras e menu "Adicionar sensor"
|   |   +-- Statistics/                        # Pagina Estatisticas (Ctrl+7), criada no primeiro clique
|   |   |   +-- StatisticsPanel.cs             # Barra com o periodo, veredicto, cartoes, problemas e programas; leitura no thread pool
|   |   |   +-- StatisticsDetailView.cs        # Detalhe de uma area: metricas, grafico, valores, distribuicao, programas e ocorrencias
|   |   |   +-- DetailRows.cs                  # StatTile (um valor), IncidentRow (uma ocorrencia) e ControlRows
|   |   |   +-- HealthHeader.cs                # Veredicto do periodo e horas registadas
|   |   |   +-- ClickableCard.cs               # Base dos cartoes clicaveis (rato, foco e Enter)
|   |   |   +-- ProblemCard.cs                 # Um problema agrupado e o que fazer
|   |   |   +-- BarListCard.cs                 # Lista com barras: programas e distribuicao do tempo
|   |   |   +-- AreaSummary.cs                 # Estado, frase, cor e icone de cada area
|   |   |   +-- HistoryChart.cs                # Grafico interativo (valores ao passar o rato, clique num dia)
|   |   |   +-- ChartPainter.cs                # Desenho GDI+ partilhado pelos cartoes e pelo detalhe
|   |   |   +-- ChartData.cs                   # Dados, eixos e formatos do grafico
|   |   |   +-- StatisticsCard.cs              # Cartao clicavel de uma area: valor, estado, frase e grafico pequeno
|   |   |   +-- HistoryActions.cs              # Copiar resumo, abrir a pasta do historico, linha com o caminho e FeedbackButton ("Copiado!")
|   |   |   \-- AiExportPreviewDialog.cs       # Pre-visualizacao do Markdown para IA: distintivos de tamanho e privacidade, copiar e Ctrl+C
|   |   +-- Settings/                          # Pagina Definicoes (Ctrl+8), criada no primeiro clique
|   |   |   +-- SettingsContext.cs             # Opcoes e acoes do MainForm que a pagina usa (mesmos objetos do menu)
|   |   |   +-- SettingsPanel.cs               # Montagem da pagina; separadores Geral e Atualizacoes
|   |   |   +-- SettingsPanel.Tabs.cs          # Classe parcial: separadores, sugestoes e ir para uma opcao
|   |   |   +-- SettingsPanel.Reading.cs       # Classe parcial: separadores Sensores e Registo CSV
|   |   |   +-- SettingsPanel.History.cs       # Classe parcial: separadores Historico e Dados guardados
|   |   |   \-- SettingsSearch.cs              # Procura por palavras em todas as opcoes, sem acentos nem maiusculas
|   |   +-- Updates/                           # Atualizador nativo (UI)
|   |   |   +-- UpdateService.cs               # Verificar, descarregar em segundo plano e perguntar se reinicia
|   |   |   +-- UpdateDialog.cs                # Dialogo Fluent com notas, progresso e botoes
|   |   |   +-- ReleaseNotesDialog.cs          # Janela Novidades: versoes a esquerda, alteracoes a direita
|   |   |   +-- VersionList.cs                 # Lista de versoes com data e estado (Instalada, Nova)
|   |   |   \-- ReleaseNotesView.cs            # Notas de versao como texto simples com altura automatica
|   |   +-- Controls/                          # Controlos Fluent personalizados
|   |   |   +-- CardPanel.cs                   # Contentor de superficie arredondada com contorno suave
|   |   |   +-- FluentBadge.cs                 # Indicador visual moderno em formato pilula (status, seguranca e alertas)
|   |   |   +-- FluentConfirmDialog.cs         # Pergunta Sim/Nao com tema (Cancelar por omissao, acao destrutiva a vermelho, visto obrigatorio opcional)
|   |   |   +-- FluentTitleBar.cs              # Barra de titulo de 32 px: icone, titulo e botoes de 46 x 32 px desenhados no cliente
|   |   |   +-- FluentComboBox.cs              # Caixa de selecao suspensa Fluent com cantos arredondados e chevron nativo
|   |   |   +-- FluentColorPicker.cs           # Botao de cor com amostra e flyout HSV (quadrado, matiz, paleta, hex)
|   |   |   +-- FluentMetricCard.cs            # Cartao KPI Fluent de alta performance (rotulo, valor grande, unidade e severidade)
|   |   |   +-- FluentSectionCard.cs           # Painel de seccao arredondado com cabecalho estilizado e borda suave
|   |   |   +-- SearchBox.cs                   # Caixa de pesquisa estilizada
|   |   |   +-- SuggestionList.cs              # Sugestoes por baixo de uma caixa de pesquisa
|   |   |   +-- PageTabs.cs                    # Separadores de uma pagina, com icone (usa SegmentedBar)
|   |   |   +-- SettingRow.cs                  # Linha de definicao: nome, descricao e controlo
|   |   |   +-- SidebarItem.cs                 # Entrada de navegacao (texto, icone, tag, seccao e atalho)
|   |   |   +-- SidebarPanel.cs                # Navegacao: entradas por seccao, modo compacto, teclado e scroll
|   |   |   +-- SidebarPanel.Paint.cs          # Classe parcial: pintura da barra lateral
|   |   |   \-- AppFooter.cs                   # Rodape das paginas: versao e Novidades
|   |   +-- FanControl/                        # Subsistema de Controlo Ativo de Ventilacao
|   |   |   +-- FanControlTypes.cs             # Enumeracoes de modos de canal e perfis globais
|   |   |   +-- FanCurvePoint.cs               # Ponto imutavel de curva (Temperatura, PWM %)
|   |   |   +-- FanCurve.cs                    # Interpolacao linear, serializacao e curvas de fabrica
|   |   |   +-- FanChannelConfig.cs            # Definicoes de configuracao e persistencia por canal
|   |   |   +-- FanChannelRuntime.cs           # Motor de canal: media movel, histerese assimetrica e Hard Thermal Override
|   |   |   +-- FanSpinConfirmation.cs         # Confirma que um conector tem mesmo uma ventoinha a rodar
|   |   |   +-- FanControlEngine.cs            # Orquestrador central, descoberta de IControl e Dead-Man's Switch
|   |   |   +-- FanChannelCard.cs              # Cartao de canal com modo, slider fixo e selecao de curva
|   |   |   \-- FanControlPanel.cs             # Painel integrado de controlo de ventiladores Fluent
|   |   +-- Tuning/                            # Subsistema de Hardware Tuning (GPU e CPU Tuning Seguro)
|   |   |   +-- GpuTuningTypes.cs              # Tipos, capacidades, estado e telemetria de afinacao de GPU
|   |   |   +-- IGpuTuningDevice.cs            # Interface de dispositivo de afincao multi-fabricante
|   |   |   +-- GenericGpuTuningDevice.cs      # Dispositivo generico e deteccao de GPUs integradas (leitura segura)
|   |   |   +-- NvidiaGpuTuningDevice.cs       # Implementacao para adaptadores NVIDIA com clamping e NVML nativo
|   |   |   +-- AmdGpuTuningDevice.cs          # Implementacao para adaptadores AMD Overdrive com limites rigorosos
|   |   |   +-- GpuTuningEngine.cs             # Motor de GPU tuning: Dirty-Boot Watchdog (120s) e Teste Watchdog (15s)
|   |   |   +-- GpuTuningPanel.cs              # Interface Fluent com sliders, telemetria em tempo real e banner de teste
|   |   |   +-- WindowsPowerPolicy.cs          # Gestao de politicas de energia nativas do Windows via powrprof.dll
|   |   |   +-- IntelRaplControl.cs            # Leitura e escrita de limites RAPL (PL1/PL2) via MSR 0x610 (PawnIO)
|   |   |   +-- CpuTuningTypes.cs              # Tipos, capacidades, estado e telemetria de afinacao de CPU
|   |   |   +-- CpuTuningEngine.cs             # Motor de CPU tuning: Camadas Universal + RAPL com Dirty-Boot Watchdog
|   |   |   \-- CpuTuningPanel.cs              # Interface Fluent de controlo de CPU (Boost Mode, Estado Maximo e PL1/PL2)
|   |   +-- Icons/
|   |   |   +-- FluentIcons.cs                 # Gerador vetorial GDI+ de iconografia dinamica por sensor e hardware
|   |   |   \-- FluentIconShapes.cs            # Primitivas geometricas dos icones
|   |   \-- Themes/
|   |       +-- Theme.cs                       # Classe abstrata base e gestao do tema ativo (Auto/Dark/Light)
|   |       +-- DarkTheme.cs                   # Paleta de cores para tema escuro
|   |       +-- LightTheme.cs                  # Paleta de cores para tema claro
|   |       +-- BlackTheme.cs                  # Paleta de cores para tema de contraste preto profundo
|   |       +-- ThemedToolStripRenderer.cs     # Renderizador visual customizado para menus
|   |       +-- ThemedTreeRenderer.cs          # Renderizador de nos da arvore TreeViewAdv
|   |       +-- ThemedScrollIndicators.cs      # Barras de deslocamento estilizadas
|   |       +-- ThemedHScrollIndicator.cs      # Indicador de barra horizontal
|   |       \-- ThemedVScrollIndicator.cs      # Indicador de barra vertical
|   \-- Utilities/
|       +-- PersistentSettings.cs              # Leitura e escrita de definicoes em ficheiro XML/config
|       +-- Localization/                      # Loc (idioma, cultura e L("...")) e LocText (textos com valores)
|       +-- ScreenshotKeyForwarder.cs          # Repete o Print Screen para as ferramentas de captura com a app em primeiro plano
|       +-- PawnIoInstaller.cs                # Pergunta e instala ou atualiza o driver PawnIO (copia junto do executavel ou embutida, verificada)
|       +-- ProcessSnapshot.cs                 # Lista de processos por NtQuerySystemInformation, sem abrir handles (CPU, memoria privada, I/O)
|       +-- History/                           # Historico de telemetria (caixa negra), regras, incidentes e export para IA
|       |   +-- TelemetryHistoryService.cs     # Gravador passivo: baldes de 1 minuto, lotes de 5 min, suspensao, retencao
|       |   +-- TelemetryHistoryService.Incidents.cs # Regras ao vivo, fotografias de processos antes/depois e incidentes JSONL
|       |   +-- TelemetrySampler.cs            # Um valor por canal a partir do SensorLookup (rebind a cada 60 amostras)
|       |   +-- SystemProbe.cs                 # RAM/commit, idle, energia e janela em primeiro plano/ecra inteiro (Win32)
|       |   +-- HistoryChannel.cs              # 18 canais, unidades, casas decimais e limiares fixos (80/80/95 C)
|       |   +-- HistoryFormat.cs               # Formato binario: cabecalho de 64 bytes e registos de 240 bytes
|       |   +-- HistoryBucketBuilder.cs        # Agregacao NaN-safe e segundos reais acima do limiar
|       |   +-- HistoryStore.cs                # Leitura e escrita dos dias (pasta do mes ou zip), cauda truncada e espaco
|       |   +-- HistoryStore.Maintenance.cs    # Classe parcial: retencao, mudanca para pastas por mes e compressao dos dias anteriores
|       |   +-- SampleRing.cs                  # Anel em RAM dos ultimos 5 minutos de amostras
|       |   +-- TelemetryRuleCatalog.cs        # Catalogo unico de 10 regras temporais com histerese
|       |   +-- RuleEvaluator.cs               # Motor das regras em segundos reais (ao vivo e sobre o historico)
|       |   +-- IncidentLog.cs                 # Incidentes em JSON lines (inicio e fim)
|       |   +-- HistoryAnalysis.cs             # Cobertura, interrupcoes, resumo, achados e picos de um periodo ou de um so dia
|       |   +-- HistoryStatistics.cs           # Faixa habitual, distribuicao e agregacao por dia
|       |   +-- HistoryProblem.cs              # Ocorrencias repetidas agrupadas e a sua descricao
|       |   +-- HistoryArea.cs                 # Areas da pagina (CPU, GPU, memoria, disco, ventoinhas, jogos) e os seus canais
|       |   +-- AppUsage.cs                    # Tempo e medias por programa em primeiro plano
|       |   \-- AiDiagnosticsExporter.cs       # Markdown ate 4 KB para colar num assistente de IA
|       +-- AppUpdater.cs                      # GitHub Releases (HttpClient + System.Text.Json), descarga e validacao do pacote
|       +-- UpdateApplier.cs                   # Troca do executavel: --apply-update e --cleanup-update
|       +-- ReleaseNotes.cs                    # Markdown para linhas simples e CHANGELOG.md embutido
|       +-- ReleaseNotesLibrary.cs             # Junta o CHANGELOG.md embutido as GitHub Releases
|       +-- Logger.cs                          # Registo historico de leituras em ficheiro CSV
|       +-- StartupManager.cs                  # Configuracao de arranque automatico com o Windows
|       \-- EmbeddedResources.cs               # Extracao de imagens e recursos binarios embutidos
|
+-- LibreHardwareMonitorLib/                   # Biblioteca Nuclear de Leitura de Hardware
|   +-- Hardware/
|   |   +-- Computer.cs                        # Fachada central: gestao de grupos e traversal de visitantes
|   |   +-- IComputer.cs                       # Interface publica de acesso aos grupos de hardware
|   |   +-- IHardware.cs                       # Contrato para qualquer componente de hardware detetado
|   |   +-- ISensor.cs                         # Contrato de um sensor (Value, Min, Max, SensorType)
|   |   +-- Sensor.cs                          # Implementacao base de sensor com historico temporal
|   |   +-- Hardware.cs                        # Implementacao base com suporte a arvore hierarquica
|   |   +-- SensorType.cs                      # Enumeracao (Voltage, Clock, Temperature, Load, Fan, Flow, Power, etc.)
|   |   +-- Control.cs                         # Implementacao de IControl para manipulacao de portas PWM
|   |   +-- IControl.cs                        # Contrato de controlo de hardware (SetDefault, SetSoftware)
|   |   +-- ThreadAffinity.cs                  # Gestao otimizada de afinidade de thread com cache local [ThreadStatic]
|   |   +-- Cpu/                               # Leitura de CPU (Intel, AMD Zen/Ryzen) via MSR e PawnIO
|   |   +-- Gpu/                               # Leitura de placas graficas (Nvidia NVAPI, AMD ADL, Intel)
|   |   +-- Memory/                            # Memoria virtual, memoria fisica total e deteccao SPD
|   |   +-- Motherboard/                       # Chips Super I/O (ITE, Nuvoton, Winbond, Fintek, SMSC)
|   |   +-- Storage/                           # SMART de discos HDD, SSD SATA e NVMe
|   |   +-- Controller/                        # Controladores externos (AquaComputer, NZXT, Corsair, Razer, Arctic)
|   |   +-- Network/                           # Placas de rede (taxas de download e upload via Performance Counters)
|   |   +-- Psu/                               # Fontes de alimentacao inteligentes (Corsair, MSI)
|   |   \-- Battery/                           # Baterias de portateis (capacidade restante, taxa de descarga)
|   +-- Interop/
|   |   +-- Kernel32.cs                        # Chamadas Win32 nativas para memoria e processos
|   |   \-- SetupApi.cs                        # Enumeracao de dispositivos de hardware do Windows
|   \-- PawnIO/                                # Suporte ao driver moderno PawnIO para acesso Ring-0
|
\-- Aga.Controls/                              # Componente WinForms TreeViewAdv Multicoluna
    +-- Tree/
    |   +-- TreeViewAdv.cs                     # Controlo de arvore com renderizacao virtualizada de alto desempenho
    |   +-- TreeColumn.cs                      # Definicao de coluna (largura, cabecalho, visibilidade)
    |   +-- TreeModel.cs                       # Modelo de dados hierarquico que alimenta a arvore
    |   \-- NodeControls/                      # Controlos embutidos nas celulas (CheckBox, TextBox, Icon)
    \-- Threading/
        \-- AbortableThreadPool.cs             # Pool de threads para tarefas assincronas de interface
```

---

## 2. Registo Detalhado de Responsabilidades por Ficheiro

### 2.1 Modulo de Interface Desktop (`LibreHardwareMonitor.Windows.Forms`)

| Ficheiro | Responsabilidade Principal | Limite de Linhas | Dependencias Criticas |
|---|---|---|---|
| `Program.cs` | Ponto de entrada, verificacao de integridade de ficheiros, CLI (--exit/--elevate), mutex unico e crash handler. | <= 250 lin | `System.Windows.Forms`, `MainForm`, `FanControlEngine` |
| `UI/MainForm.cs` | Orquestracao principal do formulario, ciclo de vida, construtor, polling adaptativo e despacho de atualizacoes. | <= 800 lin | `Computer`, `PersistentSettings`, `FanControlEngine` |
| `UI/MainForm.Layout.cs` | Disposicao da janela: barra lateral, cabecalho das paginas de componente, paginas e rodape. | <= 250 lin | `SidebarPanel`, `AppFooter`, `HardwareBentoPanel` |
| `UI/MainForm.Navigation.cs` | Unico caminho para mudar de pagina (`OpenPage`) e para voltar (`GoBack`), atalhos, pagina inicial e pesquisa da lista de sensores. | <= 400 lin | `ComponentKind`, `HistoryArea` |
| `UI/MainForm.Overlay.cs` | Cria a janela do HUD e os atalhos globais, aplica e persiste a configuracao e atualiza HUD e pre-visualizacao apos cada ciclo de sensores. | <= 150 lin | `OverlayForm`, `OverlayTelemetry`, `GlobalHotkeyManager` |
| `UI/SensorLookup.cs` | Escolha do hardware principal (GPU dedicada, memoria fisica), pesquisa de sensores por palavras-chave e formatacao por tipo de sensor. | <= 250 lin | `IHardware`, `ISensor` |
| `UI/Overlay/OverlayTelemetry.cs` | Resolve e guarda em cache os sensores de cada leitura (reavaliados a cada 10 ciclos) e devolve se algum texto mudou. | <= 300 lin | `SensorLookup`, `OverlayConfig` |
| `UI/Overlay/OverlayRenderer.cs` | Unico codigo de layout e pintura do HUD, com fontes em pixeis (independente do DPI). | <= 350 lin | `OverlayConfig`, `OverlayTelemetry` |
| `UI/Overlay/OverlayForm.cs` | Janela em camadas: pinta diretamente numa seccao DIB selecionada num DC de memoria e chama `UpdateLayeredWindow`. | <= 350 lin | `OverlayRenderer`, `user32.dll`, `gdi32.dll` |
| `UI/Overlay/OverlayEditorPanel.cs` | Pagina do estudio; cada controlo e criado por um helper que o liga a um valor da configuracao. | <= 450 lin | `OverlayPreviewCanvas`, `FluentColorButton` |
| `UI/Overlay/Fps/EtwNative.cs` | Chamadas Win32 de ETW (`StartTraceW`, `EnableTraceEx2` com filtro por id de evento, `OpenTraceW`, `ProcessTrace`, `CloseTrace`) e leitura de `EVENT_RECORD` sem alocar. Tudo x64. | <= 250 lin | `advapi32.dll`, `user32.dll` |
| `UI/Overlay/Fps/GameDetector.cs` | Jogo = ecra inteiro, GPU a 20 % ou mais em duas leituras e um programa que nao seja do Windows, browser ou leitor de video. Usa so o que o historico ja recolheu. | <= 150 lin | `TelemetryHistoryService` |
| `UI/Overlay/Fps/FrameTimeBuffer.cs` | Buffer circular de 4096 frames e array de ordenacao reutilizavel; FPS e frametime (1 s) e 1% Low (5 s, media dos `ceil(n/100)` frames mais lentos). Sem alocacoes. | <= 200 lin | `Stopwatch` |
| `UI/Overlay/Fps/FpsMonitorService.cs` | Ciclo de vida da sessao ETW (Start/Stop idempotentes, sessao orfa, `ProcessExit`), DXGI e DxgKrnl sem dupla contagem e processo em primeiro plano. | <= 350 lin | `EtwNative`, `FrameTimeBuffer` |
| `UI/Overlay/OverlayMetricRow.cs` | Uma leitura ativa numa linha de 36 px: so mostra as pills que se aplicam, esbate a cor do valor com "Cor auto" e inicia o arrasto pela pega ou por espaco livre (limiar de 4 px, captura de rato nativa). | <= 300 lin | `OverlayMetricItem`, `FluentTextBox`, `FluentColorButton` |
| `UI/Overlay/OverlayMetricList.cs` | Segue a linha arrastada: indice de insercao, guia de 2 px, scroll automatico perto das bordas e cancelamento com Esc; temporizador e filtro so existem durante o arrasto. | <= 250 lin | `OverlayMetricRow`, `ScrollHost` |
| `UI/Overlay/OverlayMetricChip.cs` | Chips das leituras desligadas (um clique ativa, x apaga os personalizados), a grelha que os distribui e as legendas "ATIVOS" e "DISPONIVEIS". | <= 250 lin | `OverlayMetricItem` |
| `UI/MainForm.Updates.cs` | Liga a pagina Definicoes e o servico de atualizacoes ao formulario; verificacao unica 6 s apos o arranque por um temporizador de interface. | <= 150 lin | `SettingsPanel`, `UpdateService` |
| `UI/Settings/SettingsPanel*.cs` | Pagina Definicoes (Ctrl+8): seis separadores e pesquisa com sugestoes em todos eles; criada no primeiro clique. | <= 300 lin | `SettingsContext`, `UserOption`, `UpdateService`, `TelemetryHistoryService` |
| `UI/Updates/ReleaseNotesDialog.cs` | Janela Novidades (Ctrl+9): navegar entre versoes; abre com as notas embutidas e completa com o GitHub. | <= 250 lin | `ReleaseNotesLibrary`, `VersionList`, `ReleaseNotesView` |
| `UI/MainForm.TitleBar.cs` + `UI/Controls/FluentTitleBar.cs` | Barra de titulo propria de 32 px logicos: a area cliente comeca no topo da janela (descida pela moldura quando maximizada) e o hit-test devolve os codigos nativos, por isso arrastar, Aero Snap, menu do sistema e Snap Layouts continuam nativos. | <= 260 lin | `user32.dll` |
| `UI/MainForm.History.cs` | Cria o gravador, chama-o no fim de `BackgroundUpdater_DoWork` (sem temporizador), trata suspensao e retoma e abre a pagina Estatisticas. | <= 100 lin | `TelemetryHistoryService`, `StatisticsPanel` |
| `UI/Statistics/StatisticsPanel.cs` | Pagina Estatisticas (Ctrl+7): periodo, veredicto, seis cartoes, problemas e programas; leitura no thread pool. | <= 400 lin | `HistoryAnalysis`, `StatisticsCard`, `StatisticsDetailView` |
| `UI/Statistics/StatisticsDetailView.cs` | Detalhe de uma area ou de um so dia. | <= 300 lin | `HistoryStatistics`, `HistoryChart` |
| `UI/Statistics/StatisticsCard.cs` | Cartao clicavel `IWrapGridItem` de uma area; desenho pelo `ChartPainter`, sem fontes nem bitmaps criados no `OnPaint`. | <= 250 lin | `AreaSummary`, `ChartPainter` |
| `Utilities/PawnIoInstaller.cs` | Oferece a instalacao do PawnIO quando falta ou e anterior a 2.0; a copia extraida e conferida por SHA-256 e apagada no fim. | <= 150 lin | `VerifiedFile`, `AppInfo` |
| `Utilities/ProcessSnapshot.cs` | `NtQuerySystemInformation(SystemProcessInformation)` com buffer nativo reutilizado; exclui PID 0, PID 4 e Memory Compression; nunca abre processos. | <= 250 lin | `ntdll.dll` |
| `Utilities/History/TelemetryHistoryService*.cs` | Gravador passivo e incidentes ao vivo; desligado nao aloca, nao escreve e nao consulta processos. | <= 400 lin | `TelemetrySampler`, `HistoryStore`, `RuleEvaluator` |
| `Utilities/History/HistoryStore*.cs` | Dias em UTC numa pasta por mes, dias anteriores em zip, recuperacao de cauda truncada, retencao de 7/14/30 dias. | <= 300 lin | `HistoryFormat` |
| `Utilities/History/TelemetryRuleCatalog.cs` + `RuleEvaluator.cs` | Regras em segundos reais com histerese, libertacao de 10 s e arrefecimento de 5 min; as mesmas ao vivo e sobre o historico. | <= 250 lin | `HistoryChannel` |
| `Utilities/History/AiDiagnosticsExporter.cs` | Markdown ate 4 KB: periodo, cobertura, hardware, tabela, achados, ate 10 incidentes agrupados e picos (sem nomes com a privacidade ligada). | <= 200 lin | `HistoryAnalysis` |
| `UI/Updates/UpdateService.cs` | Estado da verificacao, descarga opcional em segundo plano e dialogo de reinicio; nada corre entre verificacoes. | <= 200 lin | `AppUpdater`, `UpdateApplier`, `UpdateDialog` |
| `Utilities/AppUpdater.cs` | Consulta as Releases do GitHub (um `HttpClient`, 15 s, `User-Agent`), compara versoes, descarrega e valida o ZIP portatil. | <= 250 lin | `System.Net.Http`, `System.Text.Json` |
| `Utilities/UpdateApplier.cs` | Troca o executavel com `--apply-update PID DESTINO` e limpa `%TEMP%` com `--cleanup-update`, sem tocar em `portable.txt`, definicoes nem registos. | <= 250 lin | `AppInfo`, `AppUpdater` |
| `UI/Dashboard/BentoCardBase.cs` | Geometria fixa dos cartoes (`IWrapGridItem`): dados da subclasse e desenho comum; o clique abre a pagina do componente. | <= 400 lin | `WrapGrid`, `SensorLookup` |
| `UI/Controls/SidebarPanel.cs` | Linhas de navegacao por seccao, modo compacto, selecao por rato e teclado. | <= 400 lin | `SidebarItem`, `Theme` |
| `UI/MainForm.Tray.cs` | Controlo da barra de notificacoes (System Tray), intercepcao do comando fechar no botao 'X' e esvaziamento unico de WorkingSet. | <= 150 lin | `SystemTray`, `FormClosingEventArgs`, `psapi.dll` |
| `UI/MainForm.Plot.cs` | Sincronizacao do formulario ou painel embutido de graficos, selecao de cores de sensores e rotacao de logs. | <= 300 lin | `PlotPanel`, `OxyPlot`, `Logger` |
| `UI/MainForm.Tree.cs` | Gestao de eventos da arvore `TreeViewAdv`, redimensionamento de colunas, cliques, atalhos de teclado e menu de contexto. | <= 400 lin | `TreeViewAdv`, `SensorNode`, `HardwareNode` |
| `UI/UpdateVisitor.cs` | Polling adaptativo por tiers (Tier Lento 30s, Tier Normal 2-5s, Tier Critico 800ms-1000ms com Fan Control). | <= 150 lin | `IVisitor`, `IHardware` |
| `UI/FanControl/FanControlEngine.cs` | Orquestrador de canais `IControl`, aplicacao de perfis globais e Dead-Man's Switch para seguranca de hardware. | <= 300 lin | `IControl`, `ISensor`, `PersistentSettings` |
| `UI/FanControl/FanChannelRuntime.cs` | Avaliacao de PWM por canal com media movel, histerese assimetrica (+1.5C/-3.0C) e Hard Thermal Override (>=90C -> 100%). | <= 200 lin | `IControl`, `FanChannelConfig` |
| `UI/FanControl/FanControlPanel.cs` | Painel Fluent para monitorizacao e configuracao de todas as ventoinhas com seletor de perfil e telemetria. | <= 200 lin | `FanControlEngine`, `FanChannelCard` |
| `UI/FanControl/FanChannelCard.cs` | Cartao interativo com modos BIOS, Fixo (slider) e Curva (botoes de perfis), e banner de alerta termico. | <= 250 lin | `FanChannelRuntime`, `Theme` |
| `UI/Tuning/GpuTuningEngine.cs` | Orquestrador de afincao de GPU, Dirty-Boot Watchdog (120s) e Temporizador de Teste de Seguranca (15s). | <= 300 lin | `IGpuTuningDevice`, `PersistentSettings` |
| `UI/Tuning/GpuTuningPanel.cs` | Painel Fluent para overclock/undervolt seguro de GPU com cartoes de telemetria, sliders e protecao de teste. | <= 350 lin | `GpuTuningEngine`, `IThemedControl` |
| `UI/Tuning/NvidiaGpuTuningDevice.cs` | Especializacao de afincao para NVIDIA com limites rigorosos de seguranca (clamping). | <= 150 lin | `GenericGpuTuningDevice`, `GpuTuningState` |
| `UI/Tuning/AmdGpuTuningDevice.cs` | Especializacao de afincao para AMD Overdrive com limites de protecao termica e energetica. | <= 150 lin | `GenericGpuTuningDevice`, `GpuTuningState` |
| `UI/Tuning/GenericGpuTuningDevice.cs` | Implementacao base segura com deteccao passiva de GPUs integradas e telemetria pura sem escritas arriscadas. | <= 150 lin | `IGpuTuningDevice`, `IHardware` |
| `Utilities/PersistentSettings.cs` | Mecanismo de persistencia de configuracoes em XML com fallback automatico para ficheiro `.backup`. | <= 250 lin | `System.Xml`, `ISettings` |
| `Utilities/AppInfo.cs` | Nome e identificador da aplicacao, pasta de dados (AppData ou portatil), caminhos de configuracao e crash log, migracao do `.config` antigo e nome do evento de saida. | <= 150 lin | `System.IO` |
| `installer/LibreHardware.iss` | Instalador Inno Setup: ficheiros, atalhos, tarefas opcionais (arranque, PawnIO) e fecho limpo da instancia em execucao antes de atualizar. | <= 150 lin | Inno Setup 6 |
| `scripts/Publicar-Release.ps1` | Publica o executavel autonomo e gera instalador e ZIP portatil em `dist/`. | <= 120 lin | `dotnet publish`, `ISCC.exe` |
| `scripts/Lancar-Release.ps1` | Lanca uma versao: valida, exige notas no `CHANGELOG.md`, atualiza `Directory.Build.props`, compila, faz commit, tag anotada e push (`-Simular` so valida). | <= 200 lin | `git`, `dotnet`, `Notas-Versao.ps1` |
| `scripts/Notas-Versao.ps1` | Funcao `Get-ReleaseNotesSection`: extrai do `CHANGELOG.md` as notas de uma versao (aceita `## vX.Y.Z`, `## [X.Y.Z]` e `## X.Y.Z`). | <= 80 lin | `CHANGELOG.md` |
| `.github/workflows/release.yml` | Em cada tag `v*`: confere a versao, compila, gera o ZIP portatil e o instalador (se possivel) e publica a Release com `gh release create`. | <= 150 lin | `Publicar-Release.ps1`, `Notas-Versao.ps1`, `gh` |

---

## 3. Padroes de Seguranca de Hardware e Fail-Safes

1. **Hard Thermal Override:**  
   Se qualquer temperatura monitorizada por uma curva atingir ou exceder 90 C, o motor forca imediatamente 100% de PWM no canal, ignorando restricoes de taxa de variacao e ativando o alerta visual. A saida do modo de emergencia so ocorre com histerese aos 82 C.

2. **Dead-Man's Switch:**  
   Garante a devolucao de todos os canais de controlo para a gestao autonoma da BIOS (`IControl.SetDefault()`) perante qualquer encerramento inesperado (`UnhandledException`, `ThreadException`), fecho regular da aplicacao ou termino de sessao do utilizador.

3. **Prevencao de Regressao de Memoria (TrimWorkingSet Unico):**  
   Invocado estritamente uma unica vez por transicao para o estado minimizado/oculto atraves de `TryTrimWorkingSetOnce()`. Nunca e executado dentro do ciclo continuo do timer, prevenindo hard page faults continuos no kernel.
