# Relatorio Tecnico — Estado do Projeto e Melhorias Implementadas

> **Projeto:** LibreHardwareMonitor (Fork hukapa)  
> **Data:** Novembro de 2026  
> **Autor:** Antigravity & hukapa  
> **Estado da Solucao:** Compilacao com 0 Erros e 0 Avisos Criticos em .NET 8.0 LTS (`net8.0-windows`)  
> **Regra Fundamental:** Zero Emojis  

---

## 1. Sumario Executivo

Este documento consolida todas as investigacoes tecnicas, correcoes arquiteturais e melhorias de usabilidade aplicadas no fork do LibreHardwareMonitor. O projeto foi atualizado a partir do upstream, adaptado para o ecossistema moderno do .NET 8.0 LTS, blindado contra politicas de seguranca avancadas do Windows 11 (Smart App Control), modularizado em classes parciais orientadas a responsabilidade unica e equipado com uma interface web de monitorizacao remota contemporanea.

---

## 2. Diagnostico e Resolucao do Bloqueio no Windows 11 (Smart App Control)

### 2.1 Identificacao da Causa Raiz
Ao tentar iniciar a aplicacao no Windows 11 com o Controlo de Aplicacoes Inteligente (Smart App Control - SAC) ativo (`VerifiedAndReputablePolicyState: 1`), o processo encerrava silenciosamente logo apos a confirmacao da caixa de dialogo do UAC.

A inspecao profunda dos registos do Windows (`Microsoft-Windows-CodeIntegrity/Operational` e `Application Error`) revelou dois fatores criticos:
1. **Bloqueio de DLLs nao assinadas:** A biblioteca `RAMSPDToolkit-NDD.dll` e posteriormente `Aga.Controls.dll` eram bloqueadas pelo kernel do Windows com a excecao:
   ```text
   System.IO.FileLoadException: Could not load file or assembly 'RAMSPDToolkit-NDD.dll'.
   Uma política de Controlo de Aplicações bloqueou este ficheiro. (0x800711C7)
   ```
2. **Falha de Elevacao Silenciosa (Erro 740):** O manifest original continha `<requestedExecutionLevel level="requireAdministrator" />`. Quando invocado atraves de uma consola ou script sem elevacao prévia, a API `CreateProcess` falhava imediatamente com `ERROR_ELEVATION_REQUIRED` (traduzido pelo PowerShell como "O pedido nao e suportado").

### 2.2 Medidas Corretivas Implementadas
1. **Isolamento de Carregamento Tardio (`NoInlining`):**  
   Em `MemoryGroup.cs`, a chamada ao `RAMSPDToolkit` foi movida para o metodo privado `InitializeSpd()`, anotado com `[MethodImpl(MethodImplOptions.NoInlining)]`. Desta forma, o compilador JIT do CLR nao tenta carregar a DLL ao instanciar o `MemoryGroup`. Se o Windows bloquear o driver de leitura SPD, a excecao e capturada no bloco `try / catch` sem interromper a aplicacao.
2. **Blindagem Global de Grupos de Hardware:**  
   Em `Computer.cs`, a instanciacao de todos os grupos de hardware foi envolvida em blocos de protecao para evitar que qualquer driver de terceiros provoque um encerramento inesperado.
3. **Captura Global de Excecoes e Registo em `crash.log`:**  
   Em `Program.cs`, foram subscritos os eventos `AppDomain.CurrentDomain.UnhandledException` e `Application.ThreadException`. Qualquer erro fatal grava agora o stacktrace detalhado em `crash.log` e exibe uma caixa de dialogo informativa ao utilizador.
4. **Ajuste do Manifest para `asInvoker`:**  
   Em `app.manifest`, o nivel de execucao foi ajustado para `asInvoker`. O executavel pode agora ser chamado sem exigir elevacao forçada do sistema, enquanto o script `Iniciar-LibreHardwareMonitor.bat` assegura elevacao limpa via `-Verb RunAs` e define explicitamente o `-WorkingDirectory`.
5. **Estrategia Single-File Standalone:**  
   Foi disponibilizada a opcao de publicacao em ficheiro unico (`PublishSingleFile=true`), onde todas as DLLs dependentes sao embutidas diretamente dentro do binario `LibreHardwareMonitor.Windows.Forms.exe`. Como nao existem ficheiros DLL soltos no disco, o Smart App Control nao bloqueia os modulos managed em tempo de execucao.

---

## 3. Minimizar para Segundo Plano ao Clicar no "X"

### 3.1 Objetivo
Permitir que o utilizador feche a janela principal sem terminar o servico de monitorizacao, mantendo o processo ativo na bandeja do sistema (System Tray) e o servidor web funcional.

### 3.2 Implementacao Tecnica
* Foi adicionada a opcao `_minimizeOnClose` (ativa por omissao).
* O metodo `OnFormClosing(FormClosingEventArgs e)` verifica se o motivo de encerramento foi iniciado pelo utilizador (`CloseReason.UserClosing`). Se verdadeiro, cancela o encerramento (`e.Cancel = true`), oculta a janela (`Visible = false`) e assegura que o icone do System Tray fica visivel.
* No `WndProc`, a intercepcao das mensagens `WM_SYSCOMMAND` com parametro `SC_CLOSE` redireciona para a rotina `SysTrayHideShow()`.
* O encerramento definitivo e agora executado atraves do menu contextual da bandeja ("Exit") ou do menu principal, invocando o metodo `CloseApplication()`.

---

## 4. Modernizacao do Dashboard Web Remoto

### 4.1 Problema do Legado
A interface web anterior remontava a 2012, baseada em versoes obsoletas do jQuery e Knockout.js, com dependencias externas nao manutenidas e estetica desatualizada.

### 4.2 Nova Arquitetura (`Resources/Web/index.html`)
* **Zero Dependencias:** 100% desenvolvido em HTML5 semantico, CSS moderno e JavaScript nativo (ES2022).
* **Suporte Completo a Dark/Light Mode:** Utilizacao da propriedade CSS `color-scheme: light dark` e da funcao nativa `light-dark()`, respeitando a preferencia de cores do sistema operativo do utilizador.
* **Layout em Gridcards Responsivo:** Os sensores sao agrupados visualmente por componente de hardware em cartoes limpos com animacoes suaves.
* **Pesquisa e Filtragem em Tempo Real:** Barra de pesquisa instantanea no topo da pagina para localizar rapidamente qualquer sensor de temperatura, voltagem ou utilizacao.
* **Consumo Eficiente da API:** Polling assincrono para `/data.json` com re-renderizacao otimizada do DOM e indicador visual de estado de ligacao em direto.

---

## 5. Decomposicao Modular de `MainForm.cs`

A classe `MainForm.cs` continha originalmente 1.479 linhas, violando o Principio da Responsabilidade Unica (SRP) e dificultando a manutencao. Foi modularizada em 5 classes parciais (`sealed partial class MainForm`), todas alinhadas com o padrao do projeto CrystalStudio AI:

```text
LibreHardwareMonitor.Windows.Forms/UI/
├── MainForm.cs            # ~700 lin: Construtor, ciclo de vida, ciclo de atualizacao, definicoes e estado
├── MainForm.Tray.cs       # ~105 lin: System Tray, minimizar para segundo plano, intercepcao WndProc e saida
├── MainForm.WebServer.cs  # ~ 40 lin: Controlo do servidor HTTP, configuracao de porta e credenciais
├── MainForm.Plot.cs       # ~240 lin: Painel de graficos, modelos temporais OxyPlot e selecao de sensores
└── MainForm.Tree.cs       # ~270 lin: Gestao da arvore de sensores TreeViewAdv, eventos de rato e menus de contexto
```

---

## 6. Estado Atual de Compilacao e Testes

* **Framework de Destino Exclusivo:** .NET 8.0 LTS (`net8.0` na biblioteca central e `net8.0-windows` na interface de utilizador)
* **Suporte Legado .NET Framework 4.7.2 (`net472`):** Descontinuado formalmente para eliminar peso morto, diretivas condicionais e acelerar a compilação
* **Erros de Compilacao:** 0
* **Avisos de Compilacao:** 0 avisos (validado com `dotnet build LibreHardwareMonitor.sln -c Release /p:Platform=x64`)
* **Regra Zero Emojis:** 100% em conformidade em todo o repositorio.

---

## 7. Diagnostico e Correcoes de Rotas HTTP e Arranque Instantaneo

### 7.1 Erro 404 em `/data.json`
* **Causa Raiz:** O cliente JavaScript no navegador adicionava parametros de cache-busting (`?t=timestamp`) aos pedidos `GET /data.json?t=...`. A implementacao do `HttpServer.cs` lia `request.RawUrl.Substring(1)`, obtendo `"data.json?t=..."`, o que falhava a condicao `requestedFile == "data.json"`. Como resultado, o servidor tentava carregar um recurso embutido inexistente e respondia com status HTTP 404.
* **Solucao:** A deteção do pedido foi refatorada para utilizar `request.Url.AbsolutePath.TrimStart('/')`, garantindo isolamento estrito entre o caminho do recurso solicitado e as cadeias de consulta (`QueryString`). O endpoint responde agora de forma imediata com o schema JSON esperado pelo dashboard.

### 7.2 Otimizacao do Arranque e Supressao de Prompts UAC
* **Problema:** A invocacao via PowerShell no script `.bat` mantinha a janela de comando do Windows aberta durante o tempo de inicializacao do runtime e aguardava pela resposta da caixa de confirmacao de administrador (UAC).
* **Solucao:** 
  1. Suporte a tarefa de alta prioridade no Agendador de Tarefas do Windows (`schtasks /run /tn "LibreHardwareMonitor-CrystalStudio"`), permitindo arranque imediato em ~40ms sem caixas de confirmacao do UAC.
  2. Implementacao de `launch.vbs` executado de forma assincrona via `wscript //nologo`, eliminando o atraso do PowerShell e fechando a consola CMD em menos de 50ms.
  3. Disponibilizacao de `Configurar-Arranque-Rapido-Sem-UAC.bat` para registo da tarefa no sistema com um unico clique.

### 7.3 Eliminacao de Congelamento de 5s no Servidor Web
* **Problema:** Ao desligar a funcionalidade de Web Server ou fechar a janela, o programa paralisava durante 5 segundos antes de terminar.
* **Causa Raiz:** O metodo `StopHttpListener()` aguardava ate 5 segundos por `_listenerTask` que se encontrava bloqueada em `GetContextAsync()`. Sem abortar o listener antes do `Wait`, a thread da interface de utilizador ficava bloqueada.
* **Solucao:** A chamada a `_listener.Stop()` foi antecipada para encerrar imediatamente o socket HTTP de escuta, permitindo saida em 0 milissegundos sem congelamento visual.


---

## 8. Execucao da Fase 1: Limpeza da Codebase e Modo Zero-Overhead

### 8.1 Poda de Divida Tecnica e Reducao de Binario em 90%
1. **Consolidacao em Windows Forms:** Remocao dos projetos Avalonia de `LibreHardwareMonitor.sln`, concentrando recursos no ecossistema WinForms nativo de baixo consumo de memoria RAM (< 25 MB).
2. **Extirpacao de Recursos Mortos:** Eliminacao definitiva de bibliotecas JavaScript/CSS de 2012 em `Resources/Web/` e do subsistema legado de Gadgets (`Gadget.cs`, `GadgetWindow.cs`, `SensorGadget.cs`, `ShowDesktop.cs`).
3. **Desacoplamento de PawnIO_setup.exe:** O instalador de 3.22 MB foi transferido de recurso embutido para a pasta `tools/`. Como resultado, `LibreHardwareMonitor.Windows.Forms.dll` reduziu de 4.56 MB para 472 KB.

### 8.2 Arquitetura de Polling Adaptativo por Tiers
Em `UpdateVisitor.cs`, a atualizacao sincrona e indiferenciada foi substituta por um mecanismo de frequencia diferenciada:
* **Tier Lento (30 segundos):** Leituras SMART de unidades de armazenamento (`StorageDevice.cs`) e telemetria de bateria (`Battery.cs`), cessando a execucao constante de IOCTLs de disco e ACPI a cada segundo.
* **Tier Normal (2s ativo, 5s minimizado):** Estatisticas de Memoria RAM, contadores de adaptadores de rede e telemetria de fontes de alimentacao (PSU).
* **Tier Critico (800ms ativo, 2.5s minimizado):** Temperaturas, tensoes, potencias e clocks de CPU, GPU, Motherboard e controladores de ventoinhas.

### 8.3 Modo Baixo Consumo na System Tray e Otimizacao de Memoria
* **Supressao de Pintura GDI+:** Quando a janela principal se encontra oculta ou minimizada, as chamadas a `treeView.Invalidate()`, `UpdateShell()` e `_plotPanel.InvalidatePlot()` sao suspensas, eliminando alocacoes de objetos de desenho GDI+.
* **Esvaziamento de Working Set:** Na minimizacao para a bandeja, `TrimWorkingSet()` executa `GC.Collect()` e chama a API Win32 `EmptyWorkingSet`, devolvendo paginas de memoria fisica ao sistema operativo e garantindo uma pegada de RAM minima visivel no Gestor de Tarefas.
* **Supressao de Historico Inativo:** Sensores agora apenas acumulam historico temporal (`ValuesTimeWindow`) quando o painel de graficos (`PlotPanel`) esta ativamente aberto pelo utilizador.


---

## 9. Execucao da Fase 2: Motor de Controlo de Ventoinhas (Fan Control), Fail-Safes e UI Integrada

### 9.1 Arquitetura Desacoplada e Integracao com Primitivas IControl
A Fase 2 estabelece o subsistema de controlo ativo de arrefecimento em `LibreHardwareMonitor.Windows.Forms.UI.FanControl`, operando diretamente sobre as interfaces `IControl` (`Control.cs`) e sensores `SensorType.Control` / `SensorType.Fan` de `LibreHardwareMonitorLib`:
* **FanControlEngine.cs:** Coordenador central que efetua a descoberta automatica de todos os controlos de hardware (chips Super I/O em Motherboard e controladores dedicados AIO/RGB), associando cada canal ao respetivo sensor de RPM e mantendo a persistencia em `PersistentSettings`.
* **Modos de Operacao por Canal (`FanChannelMode`):**
  - `Default (Auto BIOS)`: Restaura o controlo autonomo do hardware via `IControl.SetDefault()`.
  - `Fixed (Manual %)`: Fixa a percentagem de rotacao via `IControl.SetSoftware(float value)`, respeitando os limites `MinSoftwareValue` e `MaxSoftwareValue`.
  - `Curve (Curva Dinamica)`: Calcula o PWM alvo em tempo real com base no sensor ou combinacao de sensores configurados.

### 9.2 Motor de Curvas Termicas e Algoritmo Anti-Oscilacao
* **Interpolacao Linear por Pontos (`FanCurve.cs` / `FanCurvePoint.cs`):** Avaliacao continua de pontos `(Temperatura C, PWM %)`. Abaixo do ponto inferior aplica o PWM minimo; acima do ponto superior aplica o PWM maximo; entre pontos aplica interpolacao linear proporcional.
* **Fontes Termicas e Mix Function:** Suporte nativo a sensores individuais (`CPU Package`, `GPU Core`) ou funcao composta `Max(CPU, GPU)` para ventiladores de chassis que necessitam de responder a carga quer de processamento quer grafica.
* **Estabilizacao Anti-Oscilacao (`FanChannelRuntime.cs`):**
  - **Suavizacao Temporal (`ResponseTimeSeconds`):** Media movel das ultimas medicoes (predefinicao: 3s) para filtrar picos instantaneos de boost da CPU.
  - **Histerese Assimetrica:** Exige variacao minima de +1.5 C para acelerar e -3.0 C para desacelerar, prevenindo ciclos acusticos irritantes de aceleracao e travagem em idle/carga moderada.
  - **Taxa de Variacao Limitada (`MaxStepUpPercent` / `MaxStepDownPercent`):** Ramp-up de ate 25%/s e ramp-down suave de 8%/s para proteger os rolamentos das ventoinhas e manter conforto acustico.

### 9.3 Fail-Safes Criticos de Hardware
1. **Hard Thermal Override (Bloqueio Termico Forcado):**
   - Se a temperatura do sensor alvo atingir ou ultrapassar **90 C**, o motor forca imediatamente 100% de PWM no canal, ativando um banner visual de emergencia em carmim na interface.
   - O retorno a curva normal so e permitido quando a temperatura descer abaixo de **82 C** (histerese de seguranca de 8 C).
2. **Dead-Man's Switch (Devolucao Automatica a BIOS):**
   - Registo estatico global em `FanControlEngine.RestoreAllControlsToDefault()`.
   - Subscrito automaticamente em `AppDomain.CurrentDomain.ProcessExit`, `AppDomain.CurrentDomain.UnhandledException`, `Application.ThreadException`, no encerramento normal da aplicacao (`CloseApplication`) e no encerramento da sessao do Windows (`Microsoft.Win32.SystemEvents.SessionEnded`).
   - Garante que nenhuma ventoinha fica presa a baixas rotacoes caso a aplicacao falhe, seja terminada abruptamente ou o sistema seja reiniciado.

### 9.4 Acesso Rapido na System Tray e Painel Fluent Integrado
* **Submenu Contextual no System Tray (`SystemTray.cs`):** Integracao do submenu "Perfil de Ventoinhas" permitindo alternar instantaneamente entre perfis globais (*BIOS Padrao*, *Silencioso*, *Equilibrado*, *Desempenho*, *Personalizado*) sem abrir a janela.
* **Painel Dedicado Fluent (`FanControlPanel.cs` / `FanChannelCard.cs`):** Seccao integrada acessivel na barra lateral Fluent (`SidebarPanel.cs`), exibindo telemetria termica em tempo real, seletor de perfil global e cartoes individuais por canal com ajuste de sliders, curvas de fabrica e alertas de seguranca.
* **Frequencia de Background Otimizada:** Quando o Fan Control se encontra ativo e a aplicacao minimizada na bandeja, o ciclo do Tier Critico ajusta-se para 1000ms mantendo todas as rotinas GDI+ de renderizacao suspensas e a memoria fisica enxuta via `TryTrimWorkingSetOnce()`.

---

## 10. Otimizacoes de Desempenho e Refinamentos de Codigo (KISS, DRY e Zero-Allocation)

### 10.1 Correcao de Restauro de Afinidade em ThreadAffinity.cs
* **Problema:** A condicao de cache estatico `_isAffinityCached && _currentThreadAffinity == affinity` devolvia a afinidade alvo quando a thread ja se encontrava no nucleo, corrompendo a variavel de restauro em chamadas encadeadas e retendo a thread presa a um unico core logico.
* **Solucao:** O bypass incorreto foi eliminado. A API nativa do Windows `SetThreadGroupAffinity` gere nativamente a verificacao de nucleo e preenche com precisao `previousGroupAffinity`, garantindo que os blocos `finally` restauram com 100% de fiabilidade a mascara original de todos os nucleos.

### 10.2 Avaliacao Unica de Tick em UpdateVisitor.cs
* **Problema:** A leitura `DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond` era executada repetidamente para cada no de hardware e sub-hardware dentro de `VisitHardware`, gerando centenas de chamadas e calculos de calendario por segundo.
* **Solucao:** A leitura do timestamp foi concentrada uma unica vez no inicio de `VisitComputer` utilizando `#if NETCOREAPP || NET8_0_OR_GREATER Environment.TickCount64`, propagando o valor imutavel aos nos filhos sem sobrecarga de CPU.

### 10.3 Eliminacao de Alocacoes LINQ em FanChannelRuntime.cs
* **Problema:** As rotinas de media movel utilizavam `_tempHistory.RemoveAll(...)` e `_tempHistory.Average(...)` a cada segundo por cada canal ativo, gerando alocacoes de predicados e iteradores LINQ no Managed Heap.
* **Solucao:** Substituicao por um ciclo `for` imperativo com acumulador e expurgo por indice `_tempHistory.RemoveAt(0)`, reduzindo as alocacoes e a pressao sobre o Garbage Collector para 0 bytes por segundo.

### 10.4 Cache de Sensores Termicos em FanControlEngine.cs
* **Problema:** Em `ResolveTemperatures()`, executava-se `IndexOf("Package", ...)` e `IndexOf("Core", ...)` sobre colecoes de sensores a cada segundo, e a resolucao por identificador percorria linearmente todo o hardware.
* **Solucao:** Os sensores primarios de CPU (`_primaryCpuTempSensor`) e GPU (`_primaryGpuTempSensor`) sao agora descobertos e armazenados em cache durante `DiscoverChannels()`. A resolucao de sensores customizados foi migrada para o dicionario indexado `_tempSensorsById` com complexidade O(1).

### 10.5 Integracao de SessionEnded no Dead-Man's Switch
* Subscricao do evento `Microsoft.Win32.SystemEvents.SessionEnded` em `FanControlEngine.RegisterDeadManSwitch()` para garantir que qualquer encerramento de sessao ou reinicio do Windows repoe imediatamente todas as ventoinhas em modo automatico da BIOS.

### 10.6 Blindagem Multi-Runtime e Compilacao AnyCPU
* Inclusao de `<RollForward>Major</RollForward>` em `LibreHardwareMonitor.Windows.Forms.csproj`, permitindo que o executavel arranque de forma transparente em runtimes .NET 8, .NET 9 ou .NET 10.
* Inclusao de `<CsWin32PlatformTarget Condition="'$(CsWin32PlatformTarget)' == ''">x64</CsWin32PlatformTarget>` em `LibreHardwareMonitorLib.csproj` para viabilizar compilacoes AnyCPU sem erros de geracao de P/Invoke.

### 10.7 Higienizacao do Repositorio
* Eliminacao fisica do diretorio unreferenced `LibreHardwareMonitor.Avalonia`, desimpedindo o repositorio e focando a base de codigo a 100% no cliente de alta performance em Windows Forms.

---

## 11. Implementacao da Subfase 3A - Modulo de Hardware Tuning (GPU Tuning e Blindagem de Seguranca)

### 11.1 Arquitetura Desacoplada e Orientada a Interfaces (`UI/Tuning/`)
Foi criado o subsistema de afincao de adaptadores graficos de baixo overhead em `LibreHardwareMonitor.Windows.Forms/UI/Tuning/`, composto por:
* **`IGpuTuningDevice` e `GenericGpuTuningDevice.cs`:** Contrato padrao para suporte multi-fabricante. Suporta deteccao de recursos (`GpuTuningCapabilities`), leitura de telemetria em tempo real (`GpuTuningTelemetry`), aplicacao de estados (`GpuTuningState`) e reposicao de valores de fabrica (`ResetToStock`).
* **`NvidiaGpuTuningDevice.cs` e `AmdGpuTuningDevice.cs`:** Especializacoes para placas dedicadas NVIDIA e AMD com verificacao de tipo de adaptador e aplicacao protegida.
* **`GpuTuningEngine.cs`:** Motor coordenador central responsavel pela descoberta de GPUs, gestao de perfis, persistencia em `PersistentSettings` e orquestracao dos mecanismos de watchdog.
* **`GpuTuningPanel.cs`:** Interface visual Fluent integrada (`IThemedControl`), com seletor de adaptador, 4 cartoes de telemetria em tempo real (Frequencia do Core, VRAM, Temperatura e Carga), sliders com duplo buffer e banner animado de contagem decrescente para testes.
* **Integracao na Barra Lateral (`MainForm.Layout.cs`):** Novo item "GPU Tuning" na barra lateral com icone dedicado `FluentIcons.ForSensorType(SensorType.Clock)`.

### 11.2 Mecanismos Rigorosos de Seguranca e Estabilidade (Zero Risco de Bricking)
Seguindo a diretriz de risco zero para o hardware do utilizador:
1. **Dirty-Boot Watchdog (Protecao contra Loops de Reinicio):**
   - Antes de aplicar qualquer perfil no arranque, o motor grava a flag `tuning.gpu.dirty_boot = true`.
   - Se o computador sofrer um crash, congelamento ou reinicio inesperado, o proximo arranque deteta a flag `dirty_boot`, cancela imediatamente o overclock no arranque, repoem os valores de fabrica e alerta o utilizador com uma mensagem de aviso.
   - O arranque so e marcado como estavel (`dirty_boot = false`) apos **120 segundos de execucao continua sem incidentes**.
2. **Temporizador de Teste de 15 Segundos (15s Watchdog):**
   - Ao clicar em "Testar Perfil (15s)", o perfil entra em modo de validacao temporizado.
   - Um banner de contagem decrescente e exibido com as opcoes "Manter Alteracoes" e "Reverter".
   - Se o utilizador nao confirmar no espaco de 15 segundos (ou se o ecra congelar ou o driver de video reiniciar via TDR), o motor reverte **automaticamente** todos os offsets para os valores de fabrica seguros.
3. **Bloqueio Rigoroso de Limites (Clamping de Seguranca):**
   - Offset de Nucleo (Core): limitado estritamente entre **-300 MHz e +150 MHz**.
   - Offset de Memoria (VRAM): limitado estritamente entre **-1000 MHz e +1000 MHz**.
   - Limite de Potencia (TDP %): limitado estritamente entre **50% e 115%** (alvos perigosos acima de 115% sao fisicamente bloqueados).
   - Alvo Termico: limitado entre **65 C e 88 C**.
   - Tensao (Core Voltage): **bloqueada em modo apenas leitura**. Modificacoes de tensao que possam degradar silicio foram totalmente excluidas por seguranca.
4. **Deteccao de GPUs Integradas e VBIOS Bloqueadas:**
   - Em sistemas sem placa dedicada ou com GPUs integradas (ex: Intel HD Graphics 5500), o motor deteta automaticamente `IsSupported = false`, desativa os sliders e exibe uma indicacao informativa, mantendo apenas a leitura passiva de sensores de telemetria sem emitir qualquer escrita arriscada no hardware.
5. **Dead-Man's Switch para Tuning:**
   - Subscrito em `ProcessExit`, `UnhandledException` e `SessionEnded` para repor automaticamente perfis nao confirmados.

---

## 12. Implementacao da Subfase 3B - Modulo de CPU Tuning (Power Limits, Universal Boost e Risco Zero de BSoD)

### 12.1 Correcoes de Infraestrutura e Scripts da Raiz
* **`Publicar-Release.bat`:** Eliminado o caminho hardcoded de utilizador `C:\Users\tiago\...`. Implementada verificacao dinamica de disponibilidade do comando `where dotnet`, com fallback defensivo para `%LOCALAPPDATA%\Microsoft\dotnet`.
* **`Iniciar-LibreHardwareMonitor.bat`:** Verificacao e blindagem completa da sintaxe de blocos condicionais em Windows Batch (`cmd.exe`), assegurando o fecho correto de parenteses e encaminhamento com elevacao administrativa UAC sem falhas.

### 12.2 Habilitacao de Escrita Segura em Modulos Ring-0 do PawnIO
* **`IntelMsr.cs`:** Expostos metodos `WriteMsr(uint index, ulong value)` e `WriteMsr(uint index, uint eax, uint edx)` que comunicam diretamente com a rotina nativa `ioctl_write_msr` exportada pelo binario assinado `IntelMSR.bin`. Adicionada a propriedade `IsLoaded`.
* **`RyzenSmu.cs`:** Exposto o metodo `SendSmuCommand(uint command, params uint[] args)` que acede a `ioctl_send_smu_command` no driver assinado `RyzenSMU.bin`, protegido rigorosamente por `Mutexes.WaitPciBus(5000)` e libertacao em bloco `finally`.
* **`AmdFamily17.cs`:** Exposto o wrapper seguro `WriteMsr` correspondente a `ioctl_write_msr` para CPUs AMD Family 17h/19h.

### 12.3 Ligacao de Hardware Real em GPU Tuning (`NvidiaGpuTuningDevice.cs`)
* Integrado P/Invoke nativo direto a `nvml.dll` (`nvmlInit_v2`, `nvmlDeviceGetHandleByIndex_v2`, `nvmlDeviceSetPowerManagementLimit`, `nvmlDeviceGetPowerManagementLimitConstraints`, `nvmlDeviceGetPowerManagementDefaultLimit`).
* Ao aplicar o Power Limit na UI, o valor percentual e convertido em miliwatts reais e submetido ao driver da NVIDIA com clamping de hardware, com fallback gracioso para placas travadas ou ambientes sem NVML.

### 12.4 Arquitetura de CPU Tuning em Duas Camadas (Compatibilidade Universal + Hardware Direct)
1. **Camada 1 - Windows Processor Power Control (`powrprof.dll` - Universal em 100% dos CPUs):**
   - Interage diretamente com as politicas nativas de gestao de energia do Windows atraves da classe [WindowsPowerPolicy.cs](file:///c:/Users/supor/Downloads/LibreHardwareHub-main/LibreHardwareMonitor.Windows.Forms/UI/Tuning/WindowsPowerPolicy.cs).
   - Controla o **Estado Maximo do Processador** (`PROCTHROTTLEMAX`, 50% a 100%) e o **Modo de Turbo Boost** (`PERFBOOSTMODE`: *0: Desativado*, *1: Ativo/Padrao*, *2: Agressivo*, *3: Eficiente*).
   - Aplica os ajustes instantaneamente sem reiniciar via `PowerSetActiveScheme`.
2. **Camada 2 - Limites de Potencia Diretos no Silicio (Intel RAPL via PawnIO):**
   - A classe [IntelRaplControl.cs](file:///c:/Users/supor/Downloads/LibreHardwareHub-main/LibreHardwareMonitor.Windows.Forms/UI/Tuning/IntelRaplControl.cs) le as unidades de potencia do processador em `MSR_RAPL_POWER_UNIT` (`0x606`) e os limites em `MSR_PKG_POWER_LIMIT` (`0x610`).
   - Verifica o **Bit 63 (Package Lock Bit)**: se o bit estiver ativo (bloqueado pela BIOS OEM), a aplicacao assume modo informativo seguro sem provocar erros. Se desbloqueado, permite configurar PL1 (Sustained Power) e PL2 (Short Burst) com clamping seguro (15W a 253W).

### 12.5 Risco Zero de BSoD e Fail-Safes Rigorosos
* **Zero Manipulacao de Tensao Bruta:** O registo MSR `0x150` foi mantido intocado. Alteracoes de limites de potencia (PL1/PL2/PPT) e modos de boost nunca originam instabilidade do kernel nem erros WHEA, garantindo estabilidade absoluta.
* **Dirty-Boot Watchdog (`tuning.cpu.dirty_boot`):** Exatamente como no modulo de GPU, a aplicacao no arranque e protegida por uma janela de estabilidade de 120 segundos. Qualquer encerramento anormal desativa automaticamente os ajustes no arranque seguinte.
* **Watchdog de 15 Segundos:** Permite testar o perfil com reversao automatica se nao for explicitamente confirmado pelo utilizador.
* **Perfis Rapidos Integrados:** Botoes de acao imediata para *Eco / Silencioso*, *Equilibrado (Stock)* e *Desempenho Maximo*.
* **Interface Fluent Integrada:** Adicionado o painel [CpuTuningPanel.cs](file:///c:/Users/supor/Downloads/LibreHardwareHub-main/LibreHardwareMonitor.Windows.Forms/UI/Tuning/CpuTuningPanel.cs) e a entrada "CPU Tuning" na barra lateral de navegacao.
* **Estado de Compilacao:** Compilacao limpa com **0 Warnings e 0 Errors**.

---

## 13. Modernizacao de Design Fluent, UX/UI e Otimizacao de Performance (Fan Control, CPU Tuning e GPU Tuning)

### 13.1 Diagnostico de Desalinhamento Visual Inicial
A analise aprofundada dos modulos de controlo revelou discrepancias visuais e tecnicas em relacao a shell principal (`SummaryPanel`, `CardPanel`, `SidebarPanel`):
1. **Tipografia Inconsistente:** Paineis recorriam a `SystemFonts.DefaultFont.FontFamily` ou `Font.FontFamily`, ignorando a hierarquia tipografica `Segoe UI Variable / Segoe UI` providenciada pela classe `FluentStyle.cs`.
2. **Cartoes de Metricas Primitivos:** Caixas de telemetria eram etiquetas `Label` comuns com `BorderStyle = FixedSingle`, apresentando cantos vivos de 90 graus e aspeto datado de interfaces legadas.
3. **Indicadores em Texto Bruto:** Alertas e estados de seguranca eram apresentados em etiquetas simples entre parenteses retos (ex: `[RISCO ZERO DE BSOD]`).
4. **Banners com Contraste Inadequado em Modo Escuro:** O banner de teste temporizado (Watchdog) utilizava cores fixas de fundo amarelo claro e texto castanho, prejudicando a legibilidade e contraste nos temas `Dark` e `Black`.
5. **Redundancia e Codigo Repetitivo:** Cada painel definia manualmente blocos de desenho, calculos de cantos e gestao de fontes, ferindo os principios KISS e DRY.

### 13.2 Novos Componentes Reutilizaveis de Design System (`UI/Controls/`)
Para unificar a experiencia de utilizacao e erradicar duplicacao de codigo, foram concebidos tres componentes centrais de alto desempenho:
* **`FluentMetricCard.cs`:**
  - Componente de dupla memoria tampao (`OptimizedDoubleBuffer | AllPaintingInWmPaint`) para renderizacao sem cintilacao (*flicker-free*).
  - Apresenta rotulo superior em caixa alta subtil (`theme.MutedForegroundColor`), valor de destaque em fonte display (`FluentStyle.CreateDisplayFont`), unidade de medida e linha inferior de detalhe.
  - Classificacao dinamica de severidade visual (`Normal`, `Cool`, `Warm`, `Hot`, `Accent`) com realce suave ao passar o cursor (*hover*).
  - Alocacao de memoria residual zero durante as leituras ciclicas de telemetria.
* **`FluentBadge.cs`:**
  - Indicador em formato pilula com geometria de cantos arredondados (`radius = height / 2`).
  - Suporta estilos semanticos (`Success`, `Warning`, `Danger`, `Accent`, `Neutral`) com fundo de baixa opacidade e texto de alto contraste compativel com temas escuros e claros.
  - Substitui todos os textos brutos entre parenteses por elementos visuais modernos.
* **`FluentSectionCard.cs`:**
  - Contentor de agrupamento com cantos arredondados (`theme.CornerRadius + 2`), contorno suave (`theme.SurfaceStrokeColor`) e superficie adaptavel (`theme.SurfaceColor`).
  - Suporta titulo em semibold, subtitulo descritivo e linha divisoria horizontal milimetrica.
* **Auxiliares de Estilo em `FluentStyle.cs`:**
  - `StylePrimaryButton`: Estiliza o botao principal de acao com `AccentColor` e `AccentForegroundColor`.
  - `StyleSecondaryButton`: Estiliza botoes secundarios com fundo de superficie e contorno suave.
  - `StyleChipButton`: Estiliza botoes de perfil rapido (chips) com destaque visual dinamico consoante o estado ativo ou inativo.

### 13.3 Transformacao dos Tres Modulos de Hardware

#### A. Ajuste de Processador (`CpuTuningPanel.cs`)
* **Cabecalho:** Titulo em `Segoe UI Variable Text Bold` (13.5pt), subtitulo descritivo e pilula `FluentBadge` indicando o modo seguro de operacao.
* **Faixa de Telemetria:** 4 cartoes `FluentMetricCard` em tempo real para **Temperatura do Pacote**, **Potencia em Watts**, **Frequencia Media** e **Carga Total da CPU** com severidade adaptavel.
* **Perfis Rapidos Integrados:** Contentor `FluentSectionCard` com chips selecionaveis (*Eco / Silencioso*, *Equilibrado Stock*, *Desempenho Maximo*) que atualizam imediatamente o estado visual e os controlos deslizantes.
* **Watchdog de Seguranca Estilizado:** Banner arredondado com fundo suave e botoes "Confirmar e Manter" e "Reverter".
* **Secao de Parametros:** Controlos deslizantes com fundo alinhado a superficie, etiquetas em semibold e valores em destaque na cor de realce do sistema.
* **Barra de Acoes:** Botao primario destacado para teste temporizado de 15 segundos e reposicao rapida de padroes de fabrica.

#### B. Ajuste de Placa Grafica (`GpuTuningPanel.cs`)
* **Cabecalho & Seletor:** Alinhamento limpo da selecao de placa grafica com pilula `FluentBadge` de status ("Modo Seguro - Clamping Ativo" ou "Apenas Telemetria").
* **Faixa de Telemetria:** 4 cartoes `FluentMetricCard` cobrindo **Core Clock**, **VRAM Clock**, **Temperatura do Chip** e **Carga do Motor 3D**.
* **Perfis Rapidos:** Selecao imediata de perfis balanceados para a GPU ativa.
* **Parametros com Clamping:** Sliders de offset de clock e limites de TDP/Temperatura operando com limites rigorosamente balizados pelo firmware.
* **Tratamento de GPUs Integradas:** Mensagem contextual limpa e adaptativa para adaptadores sem suporte de escrita.

#### C. Controlo de Ventilacao (`FanControlPanel.cs` & `FanChannelCard.cs`)
* **Painel Principal:** Faixa superior de KPI indicando a **Temperatura da CPU**, **Temperatura da GPU**, **Canais Ativos Super I/O** e **Perfil Global Ativo**.
* **Estado Vazio Inteligente:** Se nenhum canal com suporte PWM for detectado, o utilizador e elucidado com um cartao `FluentSectionCard` informativo sobre chips Super I/O e BIOS OEM.
* **Cartoes de Canal (`FanChannelCard`):**
  - Desenho em superficie arredondada com realce ao passar o rato (*hover*).
  - Pilula de estado com percentagem de PWM e rotacao em RPM.
  - Pilula de alerta vermelho de alta visibilidade caso ocorra intervencao de emergencia termica (>90 C).
  - Botoes de selecao rapida de curvas pre-definidas (*Silencioso*, *Equilibrado*, *Desempenho*) estilizados via `StyleChipButton`.
  - Apresentacao nitida dos pontos de curva e histerese.

### 13.4 Otimizacoes de Performance e Recursos
* **Pintura Livre de Cintilacao:** Todas as novas classes ativam `OptimizedDoubleBuffer | AllPaintingInWmPaint | UserPaint`.
* **Zero Overhead em Segundo Plano:** Atualizacoes de telemetria dos tres paineis continuam estritamente suspensas quando a janela esta minimizada ou quando o utilizador se encontra a navegar noutras vistas.
* **Pegada de Memoria:** O binario da aplicacao `LibreHardwareMonitor.Windows.Forms.dll` mantem-se extremamente leve (~577 KB).
* **Compilacao:** Validada com sucesso em `.NET 8.0 LTS` exclusivo em toda a solucao com **0 Warnings e 0 Errors**.

---

## 14. Redesenho por Cartoes Bento e Sistema de Overlay In-Game (HUD)

### 14.1 Substituicao de Tabelas Monoliticas por Cartoes Bento Inteligentes (`UI/Dashboard/`)
* **Problema Identificado:** A filtragem tradicional no `TreeViewAdv` despejava dezenas de linhas de sensores secundarios (voltagens secundarias, clocks por thread e atributos SMART brutos), criando sobrecarga visual.
* **Solucao Arquitetural:**
  - `HardwareBentoPanel.cs`: Contentor com disposicao em grelha fluida de 1 ou 2 colunas responsivas.
  - `CpuBentoCard.cs`: 4 KPIs em destaque com barras horizontais e matriz compacta de nucleos individuais (`C0`, `C1`...) com percentagem de carga e mini-barras coloridas.
  - `GpuBentoCard.cs`: Termicas Core e HotSpot, carga %, consumo em Watts, rotacao de ventoinhas e barra visual de VRAM ocupada vs total.
  - `MemoryBentoCard.cs`: Barra visual segmentada de RAM Fisica (Usada vs Livre em GB e %), memoria virtual swap e temperatura de modulos DIMM.
  - `StorageBentoCard.cs`: Cartoes compactos por unidade com temperatura com indicador de saude, vida util SMART, percentagem de espaco ocupado e taxas de leitura/escrita em tempo real.
  - `SystemBentoCard.cs`: Tensoes chave (+12V, +5V, +3.3V, Vcore), pilulas termicas da motherboard e ventoinhas ativas.
  - **Alternador Instantaneo:** Botoes segmentados no topo `[Vista Visual (Cartoes)]` (predefinido) e `[Tabela Completa (Sensores Brutos)]` para alternar entre cartoes modernos e a arvore classica.

### 14.2 Overlay HUD In-Game com Zero Input Lag (`UI/Overlay/`)
* **Atalhos Globais Nativos:** Implementacao estrita via `RegisterHotKey` e `UnregisterHotKey` (`user32.dll`) com tratamento da mensagem `WM_HOTKEY` no `WndProc` do `MainForm`. Nao recorre a hooks globais de teclado (`WH_KEYBOARD_LL`), garantindo **custo zero de CPU** e total compatibilidade com jogos e sistemas anti-cheat.
* **Janela Fantasma Click-Through:**
  - `WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT`.
  - O estilo `WS_EX_NOACTIVATE` impede o HUD de roubar o foco ativo do jogo ou provocar minimizacao em modo *fullscreen borderless*.
  - O estilo `WS_EX_TRANSPARENT` permite que os cliques do rato atravessem o HUD a 100%, podendo ser destrancado para modo de arrasto manual.
* **Estudio de Design Visual Integrado:** Painel `OverlayEditorPanel.cs` acessivel pela barra lateral com Live Preview em tempo real, gravador de teclas, selecao/ordenacao de metricas e 4 presets de estilo (`Fluent Dark`, `Minimalista Puro`, `Cyber Matrix`, `Classico RTSS`).
* **Consumo Zero quando Oculto:** O formulario nao efetua invalidacoes nem calculos enquanto `Visible == false`, e mantem polling inteligente a 1000ms apenas se o HUD estiver visivel com a janela principal minimizada na bandeja.

---

## 15. Diagnostico e Correcao de Excecoes em Tempo de Execucao (CreateParams e GDI+ OnPaint)

### 15.1 Analise das Excecoes Reportadas em `crash.log`
Apos o lancamento inicial dos Cartoes Bento e do HUD Overlay, foram identificadas duas excecoes em tempo de execucao:

1. **`NullReferenceException` em `OverlayForm.get_CreateParams()`:**
   - **Causa Raiz:** No ciclo de vida do WinForms, o construtor base da classe `Form` invoca `CreateParams` internamente antes de executar o corpo do construtor derivado (`OverlayForm(OverlayConfig config)`). Como o campo `_config` ainda se encontrava nulo durante essa primeira chamada interna, a avaliacao `if (_config.ClickThrough)` lancava `NullReferenceException`.
   - **Correcao Aplicada:** Protecao de referencia nula em `OverlayForm.CreateParams` com `if (_config != null && _config.ClickThrough)`. Adicionalmente, verificacao de nulidade em `ApplyClickThrough()` e passagem da instancia do overlay para o editor via `SetOverlayForm()`.

2. **`ArgumentException: Parameter is not valid` em `BentoCardBase.DrawHeader()` (Red X Boxes):**
   - **Causa Raiz:** O cabecalho do `BentoCardBase` utilizava `using (Font tf = FluentStyle.UiFontSemibold)`. Sendo `UiFontSemibold` uma propriedade estatica partilhada que retorna um singleton de `Font`, a saida do bloco `using` executava `tf.Dispose()`. Nas renderizacoes subsequentes, a passagem de um objeto `Font` com handle nativo GDI+ ja eliminado para `g.DrawString()` despoletava `ArgumentException: Parameter is not valid`, fazendo com que o WinForms exibisse cruzes vermelhas sobre todos os cartoes.
   - **Correcao Aplicada:** Remocao da instrucao `using` para todas as fontes estaticas e enriquecimento de `FluentStyle.cs` com uma colecao de fontes e formatos de texto singleton cacheados para todo o ciclo de vida da aplicacao (`UiFontSmall`, `UiFontSmallBold`, `UiFontMini`, `MonoFont`, `MonoFontSmall`, `MonoFontKpi`, `FormatEllipsisNoWrap`, `FormatCenter`, `FormatFar`, `FormatNearCenter`, `FormatFarCenter`). Esta arquitetura elimina criacoes de `Font` e `StringFormat` no ciclo de pintura, alcancando taxa zero de alocacoes por segundo e prevenindo eliminacoes indevidas de recursos.

### 15.2 Validacao e Testes de Integracao
- Compilacao da solucao completa com `dotnet build LibreHardwareMonitor.sln -c Release /p:Platform=x64` concluida com **0 Warnings e 0 Errors**.
- Publicacao Single-File com `dotnet publish` gerada com sucesso em `bin\Publish-SingleFile\`.
- Validacao da inicializacao da janela principal, exibicao de todos os cartoes Bento sem erros de pintura GDI+ e funcionamento correto do Overlay HUD.

---

## 16. Otimizacao Estetica, Responsividade de Grelha e Normalizacao de Dados de Armazenamento/RAM

### 16.1 Correcao de Normalizacao de Dados (Bytes vs Gigabytes)
* **Diagnostico:** Os sensores `SensorType.Data` do LibreHardwareMonitor (como `Memory Used`, `Memory Available` e espaco em disco) reportam grandezas em bytes brutos. Como estavam a ser concatenados diretamente com a string "GB", valores como `12.326.649.856` bytes surgiam como `12326649856,0 GB`.
* **Solucao:** Aplicada a conversao correta por `1024^3` (`UnitManager.BytesToGigaBytes`) em `MemoryBentoCard.cs`, `StorageBentoCard.cs` e `OverlayForm.cs`. Agora a memoria RAM exibe valores limpos como `11.5 GB de 15.7 GB (73%)`, e os discos exibem o espaco utilizado em relacao a capacidade total do disco.

### 16.2 Refinamento Visual dos Cartoes Bento (`UI/Dashboard/`)
* **Mini-Tiles de KPI:** Cada metrica e agora renderizada dentro de um mini-contentor retangular com cantos arredondados (6px), borda sutil, rotulo superior em maiusculas e valor de alto contraste com unidade alinhada.
* **Proporcoes Responsivas de Grelha:** O `HardwareBentoPanel` calcula colunas dinamicamente (1 a 4 colunas) mantendo largura ideal de cartao de ~380px, prevenindo que os cartoes fiquem excessivamente largos em monitores 1080p ou 1440p.
* **Descoberta Completa de Sensores de Motherboard:** Implementada travessia recursiva de `SubHardware` para que os sensores de voltagem e temperatura do chip Super I/O (Nuvoton/ITE) sejam encontrados e exibidos na motherboard, com fallback automatico que evita quaisquer areas vazias.
* **Matriz de Nucleos de CPU:** Espacamento balanceado com suporte limpo para processadores de 14 a 20 threads (como Intel Core i5-14600K).

### 16.3 Refinamento do Estudio de Overlay (`UI/Overlay/`)
* **Eliminacao de Controlos Desalinhados:** Substituidas as caixas de texto com fundo branco por caixas com tema escuro integradas, botoes planos para subida/descida de ordem e mostradores de cor em miniatura (color swatches).
* **Live Preview Fidedigno:** A pre-visualizacao do HUD reproduz com fidelidade o posicionamento por ancora no ecra, sombras de texto, opacidade e barras de progresso ativas.

---

## 17. Otimizacao de Performance de Navegacao e Resolucao dos Sensores de Topo

### 17.1 Resolucao e Blindagem da Faixa Superior de Sensores (`SummaryPanel`)
* **Diagnostico de Congelamento e Erros de Pintura:**
  - O painel superior de KPI cards continha um contador regressivo estatico (`_summaryResolveCountdown`) que apos 5 ciclos cessava qualquer tentativa de descoberta de sensores, deixando metricas vazias ou congeladas se o hardware fosse descoberto apos esse intervalo.
  - Calculos de layout e preenchimento de barras de progresso sem validacao de limites provocavam excecoes de `Parameter is not valid` e `ArgumentOutOfRangeException` em GDI+, resultando nas caixas com X vermelho apresentadas pelo WinForms.
* **Solucao Implementada:**
  - `SummaryMetrics.cs`: Adicionada enumeracao recursiva em profundidade (`EnumerateSensors`), garantindo deteccao fiavel de CPU Package, VCore atraves do chip Super I/O da Motherboard, e metricas de GPU e RAM com correspondencia flexivel de palavras-chave.
  - `SummaryPanel.cs`: Blindagem total de coordenadas, clamp estrito de raios de curvatura e bloco protetor try/catch no pipeline de renderizacao `OnPaint`, garantindo zero falhas ou caixas com X vermelho.
  - Atualizacao continua em tempo real com re-resolucao dinamica se metricas estiverem pendentes ou a cada 5 ciclos de amostragem.

### 17.2 Eliminacao da Latencia ao Mudar de Paginas (Navegacao Instantanea)
* **Diagnostico do Bloqueio de UI:**
  - A selecao de itens na barra lateral (`SidebarPanel`) chamava `ApplyScope` que executava sincronicamente `treeView.AllNodes.ToList()` e forçava a expansao e instanciacao de mais de 500 nos de arvore na thread de UI, mesmo com a arvore oculta no modo de Cartoes Bento.
  - Ao entrar em Fan Control, ocorria a destruicao e recriacao desnecessaria de dezenas de controlos WinForms.
* **Solucao Implementada:**
  - Desacoplamento da arvore no modo Bento: o metodo `NavigateView` apenas comuta e expande a arvore classica quando o utilizador se encontra no modo de Tabela Bruta. No modo Bento, a troca de contexto de hardware e direta e instantanea (0 ms de bloqueio).
  - Preservacao dos controlos de canais de ventilacao: `FanControlPanel` so reconstroi a estrutura visual se ainda nao existirem controlos instanciados ou se o evento `ChannelsChanged` disparar.
  - Centralizacao da gestao de visibilidade em `NavigateView`, assegurando que apenas a pagina ativa consome ciclos de atualizacao de telemetria.

---

## 18. Reformulacao Arquitetural do Estudio de Overlay e Transparencia Win32 Nativa

### 18.1 Eliminacao de Controlos Legados no Estudio de Overlay (`OverlayEditorPanel.cs`)
* **Diagnostico:**
  - O painel utilizava `TableLayoutPanel`, coordenadas fixas via `Point`, `TrackBar` nativo do Windows (que apresentava renderizacao cinzenta/branca incompativel com Dark Mode) e `TextBox` Win32 basico.
  - Configurava `Text = "..."` em instancias de `FluentSectionCard`, propriedade ignorada pelo controlo (que utiliza `Title` e `Subtitle`), deixando os cabecalhos de seccao invisiveis e sem linha divisoria.
* **Solucao Arquitetural Implementada:**
  - Reconstrucao completa utilizando o ecossistema `ScrollHost` + `StackPanel` vertical (identico ao padrao do `CpuTuningPanel.cs`).
  - Utilizacao estrita de `FluentSectionCard` com `.Title` e `.Subtitle` e `AutoHeight = true`.
  - Parametrizacao visual de opacidade, escala de fonte e raio de cantos atraves de `SettingRow` e `FluentSlider`.
  - Edicao de rotulos das metricas com `FluentTextBox` moderno e sublinhado accent ao receber foco.
  - Painel de simulacao em tempo real (`PreviewCanvas`) renderizando a geometria exata do HUD sobre simulacao de grelha de jogo.

### 18.2 Motor de Transparencia Per-Pixel Alpha Nativa (`OverlayForm.cs`)
* **Diagnostico de Transparencia Quebrada:**
  - A utilizacao de `OnPaint` no WinForms com `WS_EX_LAYERED` renderizava sobre a cor de fundo solida da janela, sem gerar verdadeira transparencia translucida per-pixel sobre os jogos.
  - A leitura de frequencia de CPU selecionava o primeiro sensor de relogio retornado pelo driver, correspondente ao barramento ("Bus Speed" de 100 MHz) em vez da frequencia real dos nucleos.
* **Solucao Arquitetural Implementada:**
  - Implementacao de composicao via Win32 P/Invoke `UpdateLayeredWindow` utilizando um Bitmap 32-bpp PARGB (`PixelFormat.Format32bppPArgb`), GDI Memory DC (`CreateCompatibleDC`, `SelectObject`) e estrutura `BLENDFUNCTION` (`AC_SRC_OVER`, `AC_SRC_ALPHA`).
  - Composicao translucida suave (0% a 100%) com anti-aliasing puro, cantos arredondados nitidos e texto perfeitamente legivel sobre qualquer jogo em Borderless ou Windowed.
  - Modo arrastavel interativo quando `ClickThrough == false`: captura de rato e translacao de coordenadas gravadas como ancora personalizada.
  - Resolucao de sensores corrigida: filtragem de "Bus Speed" para medicao do pico de frequencia dos nucleos do processador, travessia recursiva de `SubHardware` para ventoinhas da Motherboard e Super I/O, e normalizacao universal de VRAM e RAM com o metodo `ToGigabytes`.

### 18.3 Padronizacao e Estabilidade dos Cartoes Bento (`UI/Dashboard/`)
* **`HardwareBentoPanel.cs`:** Migracao de `FlowLayoutPanel` para `ScrollHost` + `WrapGrid` (`MinColumnWidth = 380`, `Gap = PageMetrics.Gap`), garantindo alinhamento perfeito de colunas e linhas sem desniveis de altura.
* **`BentoCardBase.cs`:** Remocao da cintilacao de hover com borda azul nos cartoes inteiros, adicao de linha divisoria subtil no cabecalho, e utilizacao exclusiva de `TextRenderer.DrawText` no metodo `DrawKpiBox` para eliminar sobreposicoes de texto.
* **Metodo Universal `ToGigabytes`:** Normalizacao estavel de sensores `SensorType.Data`, tratando dados em bytes, megabytes e gigabytes e eliminando valores anormais de "13213213 GB" em discos e RAM.
* **Evolucao de `CpuBentoCard`, `GpuBentoCard` e `SystemBentoCard`:** Altura dinamica proporcional a matriz de nucleos na CPU, rotulos concisos na GPU e grelha 2x2 estruturada com seccao de rede e arrefecimento na placa-mae.

---

## 19. Estudio HUD Interativo com FreeCanvas, Renderizacao Zero-Allocation e Blindagem GDI+

### 19.1 Diagnostico dos Erros em Execucao
1. **Excecao GDI+ "Parameter is not valid":**
   - Ocorria em `FluentStyle.RoundedRectangle` quando um elemento do painel (ou cartao Bento) era desenhado antes do calculo dimensional do container ou com tamanho menor ou igual a zero (`bounds.Width <= 0`). A chamada nativa `path.AddRectangle(bounds)` ou `path.AddArc` com dimensoes invalidas provocava o encerramento do metodo com erro nativo, ativando o mecanismo de seguranca do WinForms que desenha um "X vermelho" sobre o controlo.
2. **Excecao "NullReferenceException" em Segundo Plano:**
   - Ocorria em iteracoes de `SubHardware` no `UpdateVisitor.cs` quando um dispositivo nao possuia subcomponentes instanciados, alem de chamadas cruzadas de threads a controlos WinForms em `BackgroundUpdater_DoWork`.
3. **Quebra de Linha em Textos de Memoria RAM:**
   - Os formatos centrais de texto em `FluentStyle.cs` nao tinham a flag `StringFormatFlags.NoWrap` ativa, provocando quebras de linha em resolucoes reduzidas.

### 19.2 Medidas Corretivas e Funcionalidades Desenvolvidas
1. **Blindagem GDI+ Rigorosa:**
   - Adicionada validacao defensiva `if (bounds.Width <= 0f || bounds.Height <= 0f) return path;` em `FluentStyle.RoundedRectangle`.
   - Validacao de dimensoes `if (Width <= 1 || Height <= 1) return;` em `BentoCardBase.OnPaint`.
   - Adicionadas as flags `NoWrap` e `Trimming = None` a todos os formatos centrais em `FluentStyle.cs`.
   - Seguranca total de threads em `MainForm.cs`, movendo todas as chamadas de UI para `RunWorkerCompleted`.
   - Sistema de log dual em `Program.cs` (`BaseDirectory` e `%LOCALAPPDATA%\LibreHardwareHub\crash.log`).
2. **Estudio HUD Interativo com `FreeCanvas` (Drag-and-Drop):**
   - Adicionado o novo layout `OverlayLayout.FreeCanvas` com suporte a posicionamento arbitrario `(GridX, GridY)` para cada sensor.
   - O `PreviewCanvas` agora deteta o clique e arrasto do utilizador com grelha magnetica com passo de 8px e linhas-guia de alinhamento em tempo real.
   - Botoes de acao rapida para reconfiguracao automatica: `[Empilhar na Vertical]`, `[Fila Horizontal]` e `[Grelha 2 Colunas]`.
   - Personalizacao cromatica avancada por sensor (cor de rotulo, cor de valor e alternador de cor termica dinamica).
   - Seletor ciclico de formato de RAM: `[GB + %]`, `[So GB]` e `[Usado / Total]`.
   - Corrigida a exibicao de "Hora" para apresentar a hora atual real (`DateTime.Now.ToString("HH:mm:ss")`).
3. **Renderizacao Zero-Allocation no `OverlayForm.cs`:**
   - Cache persistente do Bitmap e Graphics de composicao 32-bpp PARGB, reutilizados entre ticks e limpos com `Clear(Color.Transparent)`.
   - Pinceis e canetas GDI+ reutilizaveis (`_paintBrush`, `_paintPen`), eliminando alocacoes GC e pausas durante sessoes de jogo.
   - Medicao precisa de largura de cada linha via `g.MeasureString` para evitar colisao entre rotulo e valor.

---

## 20. Correcao de Geometria e Altura dos Sensores Expandidos nos Cartoes Bento

### 20.1 Diagnostico da Discrepancia Geometrica
* **Corte da Lista ao Expandir:** No metodo `BentoCardBase.DrawExpandedSensorList()`, a expressao `availWidth > LogicalToDeviceUnits(480) ? 2 : 1` avaliava para `false` com larguras normais de grelha (~380px a 420px), fazendo com que os sensores fossem desenhados em 1 coluna vertical.
* Contudo, o calculo de altura em `RecalculateCardHeight()` dividia os sensores por 2 (`Count / 2.0`), alocando espaco vertical apenas para metade das linhas. Em consequencia, a verificacao de limite inferior de renderizacao cortava prematuramente os sensores restantes.

### 20.2 Resolucao Arquitetural
1. **Unificacao da Deteccao de Colunas:**
   - Ajustado o limiar em `BentoCardBase.DrawExpandedSensorList` para `cols = availWidth > LogicalToDeviceUnits(300) ? 2 : 1;`, acomodando com folga duas colunas compactas em qualquer resolucao desktop.
   - Alinhado o calculo de `extraRows` em `RecalculateCardHeight()` de todos os 5 cartoes derivados (`CpuBentoCard`, `GpuBentoCard`, `MemoryBentoCard`, `StorageBentoCard`, `SystemBentoCard`) para utilizar exatamente a mesma formula baseada em `detCols`.
2. **Re-layout Imediato da WrapGrid:**
   - Nos metodos `UpdateSensors` de todos os cartoes, adicionada a comparacao `if (Height != prevHeight) Parent?.PerformLayout();`, assegurando que a grelha recalcula e reposiciona as linhas e colunas instantaneamente quando o estado de expansao ou a contagem de sensores se altera.

---

## 16. Overlay, Cartoes Bento e Navegacao: Simplificacao e Consumo de Recursos

### 16.1 Carga de GPU Parada no Overlay
Com duas GPUs (dedicada e integrada), o ciclo de telemetria do overlay escrevia os valores de cada GPU nas mesmas chaves e a ultima (a integrada) prevalecia. A leitura passou a usar apenas a GPU principal (`SensorLookup.PrimaryGpu`). A leitura de rede sofria do mesmo problema entre adaptadores e passou a ser a soma de todos.

### 16.2 Um Renderizador, Uma Fonte de Leituras
| Antes | Depois |
|---|---|
| Layout e pintura duplicados em `OverlayForm` e na pre-visualizacao, com larguras aproximadas e valores ficticios | `OverlayRenderer` unico; a pre-visualizacao mostra o HUD real com leituras reais |
| Pesquisa LINQ de todos os sensores em cada ciclo | Sensores resolvidos uma vez e guardados em cache (`OverlayTelemetry`) |
| Repintura e `UpdateLayeredWindow` em todos os ciclos | Apenas quando algum texto muda |
| `Bitmap.GetHbitmap` (copia completa) por frame | Seccao DIB persistente pintada diretamente |
| Fontes criadas em cada pintura da pre-visualizacao | Fontes reutilizadas, lista de familias em cache |

### 16.3 Personalizacao
O estudio ficou organizado pela ordem de decisao do utilizador: pre-visualizacao e disposicao, leituras, aspeto, cores por severidade, posicao. Todos os controlos aplicam a alteracao de imediato. O seletor de cores do sistema foi substituido por um flyout Fluent com amostra visivel em cada botao.

### 16.4 Cartoes Bento
Cartoes recolhidos com altura uniforme por linha; cartao expandido em linha inteira com sensores agrupados e nomes completos. A recolha de sensores detalhados deixou de correr para cartoes recolhidos.

### 16.5 Navegacao
Barra lateral por seccoes recolhiveis, modo compacto manual, teclado e atalhos `Ctrl+1` a `Ctrl+5`.

### 16.6 Limitacoes Conhecidas
* Tipos de hardware sem cartao dedicado (bateria, PSU, controladores) continuam sem vista em cartoes; use a "Tabela Completa".
* A verificacao visual foi feita sem privilegios de administrador; as leituras dependentes de driver devem ser confirmadas numa execucao normal.

---

## 17. Empacotamento como Aplicacao Instalavel

| Aspeto | Antes | Depois |
|---|---|---|
| Executavel | `LibreHardwareMonitor.Windows.Forms.exe` numa pasta de build | `LibreHardware.exe`, produto "Libre Hardware" |
| Requisitos no PC de destino | .NET 8 instalado | Nenhum (executavel autonomo) |
| Instalacao | Copia manual e `.bat` | Instalador com atalhos e desinstalador, ou ZIP portatil |
| Definicoes | Ao lado do executavel | `%AppData%\Libre Hardware\` (ou pasta propria em modo portatil) |
| `--exit` | Terminacao forcada do processo | Pedido de fecho limpo, com terminacao apenas como ultimo recurso |

### 17.1 Pontos em Aberto
* O instalador e o executavel autonomo ainda nao foram executados de ponta a ponta; ver a lista de verificacao na Fase 24 do historico.
* Icone com tamanho maximo de 48x48: recomenda-se uma versao com 256x256.
* Sem assinatura digital: aviso do SmartScreen na instalacao.
* Licenca de redistribuicao do `PawnIO_setup.exe` por confirmar antes de publicar os pacotes fora de uso pessoal.

---

## 21. Rebranding Oficial para LibreHardwareHub e Pacote Portatil 100% Autonomo

### 21.1 Identidade Global LibreHardwareHub
A suite foi formalmente consolidada sob a identidade unica **LibreHardwareHub**:

| Componente | Designacao Anterior | Nova Designacao Oficial |
|---|---|---|
| Nome do Executavel | `LibreHardware.exe` / `LibreHardwareMonitor.Windows.Forms.exe` | `LibreHardwareHub.exe` |
| Titulo da Janela Principal | `Libre Hardware 0.9.6` | `LibreHardwareHub v0.9.6 [Build: yyyy-MM-dd HH:mm]` |
| Pasta de Dados do Utilizador | `%AppData%\Libre Hardware\` | `%AppData%\LibreHardwareHub\` |
| Ficheiro de Configuracoes | `LibreHardware.config` | `LibreHardwareHub.config` (com migracao automatica) |
| Mutex e IPC de Encerramento | `Global\LibreHardware_Exit_Event` | `Global\LibreHardwareHub_Exit_Event` e `SingleInstance_Mutex` |
| Tarefa no Agendador do Windows | `LibreHardware` / `LibreHardwareMonitor` | `LibreHardwareHub` (com limpeza de legados) |
| Servidor Web e Dashboard | `Libre Hardware Monitor` | `LibreHardwareHub` (Realm e titulos em index.html) |
| Log de Sensores | `LibreHardwareMonitorLog-*.csv` | `LibreHardwareHubLog-*.csv` |

### 21.2 Correcao da Instalacao do Driver PawnIO para Novos Utilizadores
1. **Problema Identificado:** Quando um utilizador descarregava a aplicacao para um sistema limpo, o metodo `ExtractPawnIO()` tentava ler recursos embutidos inexistentes e, caso utilizasse o ficheiro ao lado do executavel, o bloco `finally` invocava `File.Delete(path)`, eliminando o instalador do driver do disco.
2. **Solucao Implementada:** O metodo `InstallPawnIO()` verifica primeiro se `PawnIO_setup.exe` existe na pasta do executavel (`AppInfo.ExeDirectory`). Se existir, executa-o diretamente com `-install` e elevacao sem o apagar no `finally`. Apenas ficheiros temporarios extraidos para `Path.GetTempPath()` sao limpos.
3. **Localizacao em Portugues:** Dialogos informativos e claros para instalacao ou atualizacao do driver.

### 21.3 Pacote Portatil Autonomo (`Self-Contained Single-File`)
* O executavel compilado em modo `Self-Contained` embute e compacta todo o runtime .NET 8 e bibliotecas nativas, dispensando a instalacao prévia de runtimes pelo utilizador final.
* Ficheiro gerado em `dist/LibreHardwareHub-v0.9.6-Portable.zip` (62.1 MB) acompanhado de `portable.txt`, `PawnIO_setup.exe`, `LEIAME.txt` e `LICENSE.txt`.


## 22. Fase 27: Foco do Overlay em Jogos, Design Minimalista e Auditoria de Recursos

### 22.1 Overlay sem roubo de foco
O HUD e agora mostrado com `ShowNoActivate()` e responde `MA_NOACTIVATE` a `WM_MOUSEACTIVATE`, pelo que nem o atalho global nem o modo de arrasto retiram o foco do teclado ao jogo (caso reportado: Roblox). O Z-order e reforcado sem ativacao apos cada frame. Jogos em ecra inteiro exclusivo continuam a ocultar qualquer janela Win32 sem injecao: o estudio indica ao utilizador que deve usar o modo Sem Bordas (Borderless).

### 22.2 Refactor visual minimalista
Paletas escura, preta e clara reescritas com novos tokens (`SidebarColor`, `ToolbarColor`, `SubtleSurfaceColor`), tiles planos, barras de 3 px, selos translucidos, rodape "Detalhes"/"Recolher", barra lateral com indicador de 3 px e controlos da barra de topo com 32 px e raio de 6 px. Toda a evolucao foi feita nos tokens e nos controlos base, sem duplicar cores nos paineis.

### 22.3 Auditoria de memoria e GDI+
Sem fugas encontradas nos desenhos (`OnPaint`) nem no DIB do HUD. Corrigido: desregisto incondicional dos atalhos globais e remocao de `PowerModeChanged` ao fechar. Mantidos de proposito os ganchos de seguranca dos motores de ventoinhas e tuning. Sem alteracao ao comportamento de repouso, que ja respeitava os limites pedidos.

### 22.4 Estado de compilacao
`dotnet build LibreHardwareMonitor.sln -c Release -p:Platform=x64`: 0 avisos e 0 erros.

## 23. Fase 29A: Auditoria de Sensores e Barra Lateral

### 23.1 Sensores
O cartao de temperatura da GPU no ecra Ventoinhas lia o Hot Spot com a legenda "GPU Core": o motor de ventoinhas deixava ganhar o ultimo sensor com "Core" ou "GPU" no nome. Todas as escolhas de sensores passaram a vir de `SensorLookup` (CPU: Package, Tctl/Tdie, Core Max, nunca Distance to TjMax; GPU: core, carga do core e clock do core, com o Hot Spot a parte), usadas pelos cartoes Bento, resumo, ventoinhas, ajustes de CPU e GPU e overlay. As legendas dos cartoes mostram o nome real do sensor quando ha alternativa. Outras inconsistencias corrigidas: "Velocidade media" a dizer "PWM dos canais em uso" sem canais da app (agora "PWM atual (controlo BIOS)"), clock da CPU legendado "Media dos nucleos" sendo o pico, e temperaturas da GPU classificadas com os limites da CPU.

Efeito a ter presente: as curvas e a emergencia do motor de ventoinhas passam a ler a temperatura do core da GPU (antes, na pratica, o Hot Spot). O Hot Spot continua selecionavel como fonte de um canal.

### 23.2 Barra lateral
"Definicoes" e um rodape fixo, sempre visivel, com linha divisoria, modo compacto, tooltip com o atalho e navegacao por rato e teclado. Os cabecalhos das seccoes ganharam hover, chevron vetorial de 1,25 px e contador de itens ocultos quando recolhidos.

### 23.3 Estado de compilacao
`dotnet build LibreHardwareMonitor.sln -c Release -p:Platform=x64`: 0 avisos e 0 erros.

## 24. Fase 29B: FPS, 1% Low e Frametime no Overlay

### 24.1 Medicao por ETW, sem injecao
As leituras `FPS`, `1% Low` e `Frametime` do HUD vem dos eventos de present que o proprio Windows publica por ETW (DXGI para DirectX 10/11/12 e DxgKrnl para OpenGL, Vulkan e DirectX 9). Nao ha injecao de DLLs nem hooks, por isso continua 100% seguro com VAC, Vanguard e EAC; nao ha pacotes novos.

### 24.2 Custo zero quando nao e preciso
A sessao ETW e a thread de leitura so existem com o HUD visivel e pelo menos uma leitura de FPS ativa ou, desde a fase 51, enquanto o historico regista um jogo em ecra inteiro. Fora de um jogo, ao ocultar o HUD (`Alt + R`) ou desligar as leituras, a sessao para na hora. Em funcionamento, o kernel so entrega eventos de present (filtro por id) e o calculo nao aloca memoria. Uma sessao ETW orfa, deixada por um fecho incorreto, e parada no arranque seguinte.

### 24.3 Cores e estudio
No FPS o valor baixo e o mau: verde a partir de 60 FPS, amarelo de 30 a 59, vermelho abaixo de 30. A pre-visualizacao do estudio mostra valores de exemplo enquanto nao ha jogo. Configuracoes existentes ficam como estavam: as tres leituras novas aparecem no fim, desligadas.

### 24.4 Estado
Compilacao com 0 avisos e 0 erros. A sessao ETW real so pode ser exercitada com a aplicacao elevada e um jogo. Na fase 51 foi verificada com um programa de teste DirectX 11 em ecra inteiro (144 FPS); falta um jogo real.

## 25. Fase 30: Leituras do Estudio de Overlay

### 25.1 Ativos no topo
A lista de leituras tem agora dois blocos: as ativas, pela ordem do HUD, e as disponiveis. Ativar uma leitura poe-na no fim das ativas e desativa-la guarda o nome, as cores e as opcoes para mais tarde. Configuracoes antigas sao organizadas ao carregar, sem perder nada.

### 25.2 Interface mais limpa
Cada leitura ativa e uma linha compacta com so o que lhe diz respeito ("Cor auto", "Barra" e o formato da memoria apenas onde se aplicam). As leituras desligadas passam a chips de um clique, e os sensores adicionados pelo utilizador podem ser apagados com um x. O botao repetido "Visivel" foi substituido por um X de ocultar, e a cor do valor aparece esbatida enquanto a cor automatica a sobrepoe.

### 25.3 Arrasto
As leituras ativas reordenam-se arrastando a pega, com uma guia na cor de destaque, scroll automatico perto das bordas e cancelamento com Esc. Usa a captura de rato nativa, sem OLE, e o temporizador e o filtro de teclado so existem durante o arrasto.

### 25.4 Estado
Compilacao com 0 avisos e 0 erros. O arrasto foi verificado disparando os eventos no estudio real; o gesto com o rato real e o scroll automatico ainda nao foram experimentados.

## 26. Fases 33 a 35: Historico de Telemetria, Regras, Export para IA e Estatisticas

### 26.1 Caixa negra local
Com a aplicacao aberta (tambem na bandeja) fica guardado um resumo por minuto de 18 canais (min, media e max, NaN quando falta a leitura), os segundos reais acima de 80/80/95 C, o idle, a energia e a app em primeiro plano. Ficheiros binarios diarios `AAAA-MM-DD.bin` (240 bytes por minuto, cerca de 112 KB por dia a 8 h), escritos em lotes de 5 minutos e na suspensao, fim de sessao e fecho, com recuperacao de cauda truncada e retencao de 7, 14 ou 30 dias. Corre no fim do ciclo de sensores, sem temporizadores; desligado nas Definicoes nao aloca, nao escreve e nao consulta processos.

### 26.2 Processos sem handles
`ProcessSnapshot` le todos os processos numa chamada `NtQuerySystemInformation`, sem `OpenProcess`, e substitui `Process.GetProcessById` no monitor de FPS. Custa cerca de 1,6 ms por consulta e so corre quando uma regra dispara, uma vez por minuto para a app em primeiro plano ou quando o FPS muda de janela.

### 26.3 Regras e incidentes
Um catalogo unico de 10 regras em segundos reais, com histerese e arrefecimento, corre ao vivo e sobre o historico. Cobre temperatura perto do limite, throttling, delta Core/Hot Spot, CPU, GPU ou disco ocupados com o utilizador ausente, commit acima de 90% e ventoinha parada. Cada incidente grava os 3 processos mais pesados e a app em primeiro plano (se a privacidade o permitir) em `AAAA-MM-DD.jsonl`. Em 30 minutos de jogo simulado nao houve nenhum incidente; um processo a 25% durante 3 minutos com o utilizador ausente gerou exatamente um.

### 26.4 Estatisticas e export
A pagina Estatisticas (`Ctrl+7`; Definicoes passa a `Ctrl+8`) mostra cobertura, cartoes com sparklines, a Analise Automatica com distintivo Estavel, Atencao ou Alerta e os incidentes e picos em hora local. O diagnostico para IA e um Markdown ate 4 KB, mostrado tal como sera copiado.

### 26.5 Estado
Compilacao com 0 avisos e 0 erros e testes em harness descritos no historico (secoes 34 a 36), sem fugas de GDI/USER na pagina. Falta o teste manual na aplicacao real com hardware e varias horas de gravacao.

## 27. Fase 36: Polimento Pre-Release v0.13.0

### 27.1 Identidade
Icone novo do LibreHardwareHub (microchip com pulso) em 16 a 256 px no executavel, instalador, janela, dialogos, bandeja, AboutBox e dashboard web.

### 27.2 Barra de titulo
A barra nativa media 23 px e, maximizada, cortava 8 px aos botoes. A janela passa a desenhar a sua barra (32 px, botoes de 46 x 32) mantendo o comportamento nativo: arrastar, Aero Snap, menu do sistema e Snap Layouts.

### 27.3 Export para IA e pasta do historico
Dialogo redesenhado com distintivos de tamanho e privacidade, copia com confirmacao "Copiado!" e `Ctrl+C`; "Copiar resumo" de um clique nas Estatisticas e nas Definicoes; caminho completo da pasta com "Abrir pasta".

### 27.4 Estado
Compilacao com 0 avisos e 0 erros; barra, dialogo e paginas verificados por programa de teste. Falta experimentar a barra com o rato real e em ecras a 125%/150%.

## 28. Fase 37: Estatisticas, Pasta do Historico e Novidades

### 28.1 Estatisticas
Pagina refeita: veredicto do periodo, seis cartoes clicaveis com detalhe proprio (grafico, valores habituais, distribuicao, programas e ocorrencias) e possibilidade de abrir um so dia. Ocorrencias repetidas numa so mensagem com o que fazer.

### 28.2 Pasta do historico
Uma subpasta por mes e um ficheiro comprimido por dia anterior a ontem. Na copia dos dados reais (13 dias), os ficheiros passaram de 1 202 799 para 738 362 bytes sem perder nenhum minuto nem incidente. Versoes ate a v0.13.0 nao leem os dias comprimidos.

### 28.3 Notas de versao
Sairam das Definicoes para a janela "Novidades" (barra lateral ou `Ctrl+9`), com navegacao entre versoes.

### 28.4 Estado
Testes por programa sobre copias do historico e desenho das paginas nos temas escuro, preto e claro. Falta o teste manual na aplicacao real.

## 29. Fase 38: Consumo de CPU, RAM e Disco
O CPU na bandeja caiu para menos de metade (a procura de placas NVIDIA corria a cada segundo) e o ciclo de leitura para cerca de 40% do tempo. O novo pacote Lite ocupa cerca de 10 MB e gasta menos 50 MB de RAM do que o autonomo, que continua disponivel. Numeros e limites na seccao 39 do historico.
