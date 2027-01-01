# Registo de alterações

Cada versão começa com um título `## vX.Y.Z - AAAA-MM-DD`. Este ficheiro é embutido na aplicação e serve de
alternativa às notas das Releases do GitHub quando não há ligação à Internet.

## v0.22.1 - 2027-01-01

### Novidades
- Aviso quando a placa grafica esta a usar menos vias PCIe do que devia (slot errado ou mal encaixada), com o que fazer para resolver. Pode ser desligado no proprio aviso.

### Melhorias e Correcoes
- Os modulos de RAM aparecem com o nome do slot que esta escrito na placa-mae ("DIMMA2") em vez de um numero contado a partir do zero ("DIMM #1").

## v0.22.0 - 2027-01-01

### Novidades
- As Definicoes estao divididas em seis separadores: Geral, Sensores, Historico, Dados guardados, Registo CSV e Atualizacoes. Numa janela normal cada um cabe inteiro, sem percorrer a pagina.
- Pesquisa nas Definicoes: ao escrever, aparecem sugestoes de todos os separadores. Encontra pelo nome, pela descricao, pelas escolhas ("escuro" leva ao tema) e por outras palavras do dia a dia, sem ligar a acentos. Escolher uma sugestao abre o separador e marca a opcao. Ctrl + F abre a pesquisa quando se esta nas Definicoes.

### Melhorias e Correcoes
- O que o historico guarda esta agora separado dos dados ja guardados (espaco, pasta, prazo e apagar).
- Um disco que demorasse a responder (por estar parado ou ocupado quando a aplicacao abria, por exemplo) ficava sem dados SMART ate se reiniciar a aplicacao. Agora volta a ser lido sozinho.
- A pagina de um disco sem dados SMART diz porque: esta em repouso, ainda nao respondeu, a caixa USB nao deixa ou o disco nao os tem. "Copiar diagnostico" copia o que o disco respondeu, para pedir ajuda.
- Ligar ou desligar um disco, uma VPN ou o Wi-Fi com a aplicacao aberta deixa de mexer na janela e no icone da bandeja fora de tempo, o que podia bloquear a aplicacao.
- Com "Aplicar no arranque do Windows" ligado, essas mudancas ja nao voltam a aplicar o overclock da placa grafica nem deixam marcado, por engano, que o PC se desligou de forma inesperada.
- A aplicacao movimenta menos de metade da memoria por segundo com a janela aberta, e o historico ocupa menos cerca de 100 KB.
- Numa janela pequena, a etiqueta das protecoes em Ventoinhas ja nao fica tapada pelo botao ao lado.

## v0.21.0 - 2026-12-27

### Novidades
- Os FPS dos jogos em ecra inteiro passam a ficar registados nas Estatisticas sozinhos, mesmo sem o Overlay HUD ligado (Alt + R). A medicao comeca quando o jogo comeca e para quando ele acaba. Desliga-se em Definicoes, "Medir FPS nos jogos". Nos jogos em janela continua a ser preciso o Overlay HUD.

### Melhorias e Correcoes
- Depois de o PC acordar da suspensao, as curvas das ventoinhas voltam a ser aplicadas. Antes ficavam presas ao componente de antes de adormecer.
- A aplicacao gasta menos (medido num Intel Core i5): cerca de um terco a menos de processador e metade da memoria movimentada por segundo, com a janela aberta. Com processadores Intel, ler todos os sensores passou de cerca de 250 para menos de 25 milissegundos.
- Um componente retirado ou desligado (um disco USB, uma ligacao VPN) ja nao fica na memoria ate fechar a aplicacao.
- Os valores SMART dos discos sao lidos a cada 10 leituras, e nao em todas, a menos que se escolha outra coisa nas Definicoes. Mudam muito devagar.
- O icone da bandeja so e redesenhado quando o valor muda, e mostra bem os valores de energia, ruido, condutividade e humidade.

## v0.20.0 - 2026-12-27

### Novidades
- Cada componente tem agora tudo numa so pagina, sem separadores no canto: o resumo em cima, depois o que se pode fazer (ajustar o processador ou a placa grafica, controlar as ventoinhas) e no fim todas as leituras. Quem nao quer ver as leituras fecha-as com um clique e a escolha fica guardada.
- Discos: um cartao por disco, com a letra, a saude, o espaco e a temperatura. Clicar num deles abre a pagina desse disco, com o motivo da avaliacao e todos os valores SMART.
- Os valores SMART passam a ter nomes simples, em tres grupos (saude, uso e desgaste, outros contadores), com os que precisam de atencao primeiro. Clicar num valor explica o que significa, se o deste disco esta bem e mostra os numeros originais.
- "Voltar" regressa sempre a pagina de onde se veio, na mesma posicao, e o botao diz qual e ("Voltar a Discos"). Tambem funciona com Esc, Alt+Esquerda e o botao lateral do rato.
- A barra de menus (Ficheiro, Ver, Opcoes e Ajuda) saiu. O que se le, de quanto em quanto tempo, o registo em CSV e as opcoes dos discos estao nas Definicoes; as opcoes da lista e do grafico estao no botao "Opcoes da lista", em "Todos os sensores". As escolhas ja feitas mantem-se.
- O resumo no topo da Visao geral avisa quando um disco precisa de atencao e diz porque. Clicar abre a pagina desse disco. Funciona mesmo com o historico desligado.

### Melhorias e Correcoes
- Mudar de pagina ja nao fica por vezes parado cerca de um quarto de segundo a espera da leitura dos sensores.
- Os graus que faltam ate ao limite do processador ("Distance to TjMax") e as tensoes sem limite conhecido deixam de aparecer a amarelo ou vermelho com tudo bem.
- Nas Definicoes, com a janela pequena, o caminho de uma pasta ja nao tapa o nome da linha.
- Sairam "Reiniciar leitura", a espessura das linhas do grafico e a divisao proporcional entre a lista e o grafico.
- O estado de cada disco deixa de aparecer repetido na mesma pagina.
- Os totais de dados escritos e lidos na tabela SMART apareciam cortados em alguns discos.
- Um disco que nao da a temperatura ja nao mostra o limite de aviso (por exemplo 70 graus) como se fosse a temperatura atual.

## v0.19.0 - 2026-12-26

### Novidades
- Barra lateral muito mais curta: uma entrada por componente (Processador, Placa grafica, Memoria RAM, Placa-mae, Discos, Rede) em vez de uma por modulo de RAM, por disco e por placa de rede. Recolhida, cabe toda no ecra.
- Cada componente tem uma so pagina, que abre num resumo curto. O ajuste de CPU e de GPU, a saude dos discos e as tabelas com todos os sensores passam a separadores no topo da pagina.
- Pagina "Todos os sensores", com a lista completa e a pesquisa (Ctrl+F). Substitui os botoes "Vista visual" e "Tabela completa".
- Rede organizada: so aparecem as ligacoes com trafego, com a velocidade, os maximos, o endereco IP, o router e os DNS da que esta em uso. A pagina da memoria mostra os modulos instalados.
- A versao e as Novidades passam para o rodape; a barra de titulo fica so com o nome da aplicacao.

### Melhorias e Correcoes
- As paginas abrem de uma so vez e em menos tempo, sem se verem os cartoes a serem montados. O Overlay HUD e as Definicoes deixam de demorar na primeira vez.
- O resumo do dia ja nao aparece com atraso ao voltar a Visao geral.

## v0.18.0 - 2026-12-26

### Novidades
- Visao geral refeita para se perceber de relance: todos os cartoes tem a mesma forma, com o nome do componente, dois numeros grandes, os detalhes que interessam e como correu o dia. Os termos tecnicos (tensoes, matriz de threads) ficam na pagina de cada componente.
- Cartao proprio para a rede, com a velocidade e o trafego da placa em uso.
- O resumo do topo distingue o que esta a acontecer do que ja passou: um problema da manha ja nao deixa o aviso vermelho o dia todo, e diz a hora e o programa que mais pesava.

### Melhorias e Correcoes
- Leituras erradas do chip da motherboard deixam de dar avisos falsos de ventoinha parada em conectores vazios. Uma ventoinha que para mesmo continua a ser avisada, agora uma so vez.
- Na memoria, a que os programas reservaram aparece com o nome certo; e ela que faz o Windows dizer que nao ha memoria.
- Os cartoes repartem-se por igual pelas linhas, sem deixar um sozinho, e os componentes que o PC nao tem deixam de aparecer.
- Trafego de rede e memoria de video abaixo de 100 MB apareciam com valores errados em GB.

## v0.17.0 - 2026-12-25

### Novidades
- Aplicacao toda em portugues e em ingles, incluindo os menus de cima, que ainda estavam em ingles. A lingua escolhe-se em Definicoes, "Idioma"; em automatico segue o Windows.
- Capturas de ecra com a aplicacao em primeiro plano: a tecla Print Screen volta a abrir programas como o Flameshot, o ShareX ou o Greenshot.

### Melhorias e Correcoes
- Datas e numeros seguem a lingua escolhida em toda a aplicacao, e o resumo para IA tambem.
- Os nomes das leituras do Overlay acompanham a lingua; os que foram escritos a mao ficam como estao.
- Mensagens do ajuste de CPU e GPU e do driver PawnIO com os acentos que faltavam.

## v0.16.0 - 2026-12-23

### Novidades
- Visao geral redesenhada: os cartoes tem tamanho fixo e ja nao abrem nem fecham no sitio. No topo aparece o resumo do dia (estado do PC, maximos de CPU e GPU e programa mais usado) e cada cartao mostra a media e o maximo de hoje.
- Pagina propria para cada componente, ao clicar no cartao ou na barra lateral: grafico de hoje e uma tabela por tipo de sensor com o valor atual, o minimo e o maximo. Inclui rede, modulos de memoria e outros que antes nao mostravam nada.
- Overlay: ao arrastar, as leituras encaixam nas linhas das outras e o HUD encaixa nas margens, bordas e centro do ecra, com linhas-guia. Alt move sem encaixar e as setas do teclado afinam ao pixel.

### Melhorias e Correcoes
- Apagar o historico ou dias antigos explica o que se perde e o que fica, e so avanca depois de marcar que se compreende que nao ha volta.
- Repor o aspeto do Overlay, repor os valores de CPU e GPU e aplicar um perfil de ventoinhas passam a explicar o que muda antes de avancar.
- Botoes, caixas e cartoes com contorno nitido e completo; os botoes ativos pareciam cortados. As descricoes das Definicoes usam todo o espaco livre em vez de terminarem em reticencias.
- Clicar numa leitura na pre-visualizacao do Overlay ja nao muda a disposicao; so muda ao arrastar.

## v0.15.0 - 2026-12-22

### Novidades
- Logotipo novo na janela, barra de tarefas, bandeja, executavel e instalador.

### Melhorias e Correcoes
- Cartoes, grupos e tabela S.M.A.R.T. abrem e fecham assim que se carrega no botao do rato, e os cliques rapidos seguidos deixam de se perder.
- Minimizar mantem a aplicacao na barra de tarefas; so o botao X a leva para a bandeja (ou a termina, conforme as Definicoes). A opcao "Minimizar para a bandeja" deixa de existir.
- Barra lateral: "Saude dos discos" passa para a seccao Armazenamento e "Overlay HUD" para o fundo, junto de Estatisticas. Os atalhos `Ctrl+1` a `Ctrl+9` nao mudam.

## v0.14.0 - 2026-12-21

### Novidades
- Pagina Estatisticas redesenhada: um veredicto do periodo em linguagem simples, seis cartoes clicaveis (Processador, Placa grafica, Memoria, Disco, Ventoinhas e Jogos), "O que merece atencao" com o que fazer em cada caso e os programas mais usados.
- Detalhe de cada cartao: grafico grande por metrica com valores ao passar o rato, media, valores habituais, maximo (quando e com que programa), distribuicao do tempo, comparacao por programa e lista de ocorrencias. Clicar num dia do grafico mostra so esse dia.
- Janela "Novidades" (icone na barra lateral ou `Ctrl+9`) para navegar pelas versoes e ver as alteracoes de cada uma; um ponto avisa quando ha notas por ver. As notas de versao sairam das Definicoes.

### Melhorias e Correcoes
- Pasta do historico organizada numa subpasta por mes, com os dias anteriores comprimidos num unico ficheiro por dia. Os ficheiros antigos sao reorganizados sozinhos na primeira gravacao; versoes anteriores a esta nao leem os dias comprimidos.
- Incidentes com mais contexto: programas somados por executavel com o numero de processos e o estado da maquina no momento. Ocorrencias repetidas aparecem agrupadas numa so mensagem.
- Aplicacao mais leve: menos de metade do CPU na bandeja (a placa NVIDIA era procurada de novo a cada segundo), leituras da GPU mais rapidas e memoria devolvida ao Windows ao minimizar.
- Novo pacote `Lite` (cerca de 10 MB em vez de 70 MB, e menos 50 MB de RAM) para quem tem o .NET 8 Desktop Runtime instalado.
- Estatisticas: novo atalho "Ontem", calendario para escolher um dia ou um intervalo (so dias com dados) e setas para andar entre datas; os periodos de varios dias contam dias inteiros.
- "Estatisticas" passa para o fundo da barra lateral, junto das Definicoes.
- A aplicacao explica quanto espaco o historico ocupa, o maximo que pode atingir e porque e comprimido.
- Menus mais curtos: arranque, bandeja, tema e unidade de temperatura ficam apenas em Definicoes (onde entram "Minimizar para a bandeja" e o tema "Automatico"); as opcoes do grafico passam para o menu View.
- Leituras impossiveis (disco a 0 C, picos de milhares de FPS) deixam de contar para as estatisticas.
- Removido o servidor web remoto (porta 8085, painel no navegador e `data.json`); programas externos que liam esse endereco deixam de receber dados.
- Removida a opcao "Save Report" do menu File.
- O historico deixa de ser apagado por omissao. Em Definicoes pode escolher apagar o que tiver mais de 1, 3, 6 ou 12 meses (pede confirmacao se ja houver dias nessas condicoes); substitui a retencao de 7, 14 ou 30 dias.
- Clicar no icone da barra de tarefas minimiza a janela sem a tirar de la; so o botao de minimizar da janela a leva para a bandeja. Clicar no icone da bandeja com a janela minimizada volta a mostra-la.

## v0.13.0 - 2026-12-09

### Novidades
- Historico de telemetria ("caixa negra") local, ligado por omissao e desligavel nas Definicoes: um resumo por minuto (minimo, media e maximo de 18 canais, tempo acima de 80/80/95 C, idle, energia e app em primeiro plano) em ficheiros diarios binarios, escritos em lotes de 5 minutos, com retencao de 7, 14 ou 30 dias. So regista com a aplicacao aberta (tambem na bandeja) e nada sai do PC.
- Nova pagina Estatisticas (`Ctrl+7`; Definicoes passa a `Ctrl+8`) com cobertura do periodo, cartoes com sparklines, Analise Automatica (Estavel, Atencao ou Alerta) e lista de incidentes e picos diarios.
- Deteccao de incidentes ao vivo: temperatura perto do limite, throttling, diferenca grande entre GPU Core e Hot Spot, CPU, GPU ou disco ocupados com o utilizador ausente, memoria comprometida acima de 90% e ventoinha parada, com os 3 processos mais pesados (sem abrir processos de jogos).
- Diagnostico para IA: resumo em Markdown ate 4 KB com pre-visualizacao, distintivos de tamanho e privacidade, "Copiar resumo" de um clique e `Ctrl+C`.
- Novo icone da aplicacao em todos os tamanhos (executavel, instalador, janela, bandeja e dashboard web).

### Melhorias e Correcoes
- Barra de titulo propria com 32 px e botoes de 46 x 32 px: os botoes ja nao ficam cortados com a janela maximizada; arrastar, Aero Snap e Snap Layouts continuam nativos.
- Caminho completo da pasta do historico nas Definicoes e nas Estatisticas, com "Abrir pasta".
- O monitor de FPS identifica processos por `NtQuerySystemInformation`, sem abrir handles para outros processos.
- Nomes das metricas com acentos e sem unidades repetidas (por exemplo "FPS" em vez de "FPS (FPS)").

## v0.12.0 - 2026-11-22

### Novidades
- Medicao em tempo real de FPS, 1% Low e Frametime (ms) no In-Game Overlay via ETW nativo (DXGI e DxgKrnl), sem injecao de DLLs, sem dependencias externas e com ativacao 100% on-demand (0% CPU quando o HUD esta oculto).
- Secao "Leituras" do Estudio de Overlay redesenhada: sensores ativos sempre agrupados no topo com reordenacao por drag-and-drop (com guia visual, auto-scroll e cancelamento por Esc) e sensores disponiveis em chips compactos de 1 clique.
- Barra lateral com item "Definicoes" fixo no fundo (sticky bottom) e accordions refinados com hover, chevron vetorial e contador de itens nas seccoes recolhidas.
- Metrica "VRAM Usada" no Overlay passa a suportar os tres formatos compactos (`GB + %`, `So GB`, `Usado / Total`), barra de progresso e cor automatica.

### Melhorias e Correcoes
- Auditoria global de sensores: centralizacao em `SensorLookup` garantindo distincao rigorosa entre GPU Core e GPU Hot Spot nos cartoes, ventoinhas, ajustes e resumo, alem de limites termicos proprios para GPU e legendas dinamicas reais.
- Endurecimento de seguranca no atualizador elevado e no instalador PawnIO: revalidacao SHA-256 com bloqueio de leitura contra substituicao em `%TEMP%`, validacao estrita de argumentos e reparse points em `--apply-update` / `--cleanup-update`, e comparacao em tempo constante na autenticacao do servidor web.
- Corrigida fuga de handles GDI no `ToolTip` do Estudio de Overlay ao reconstruir linhas e chips, e reforcado o ciclo de vida e pinning da sessao ETW em caso de arranque parcial falhado.

## v0.11.0 - 2026-11-21

### Novidades
- Nova pagina de Definicoes (`Ctrl+7`) com arranque automatico sem UAC, tema da interface, unidade de temperatura, opcoes de atualizacao e historico de notas de versao (online com fallback offline embutido).
- Atualizador nativo atraves das Releases do GitHub com verificacao de integridade SHA-256, dialogo Fluent de progresso e substituicao limpa do executavel preservando configuracoes e modo portatil.
- Pipeline automatizado de publicacao de releases via GitHub Actions e script `Lancar-Release.ps1`.

### Melhorias e Correcoes
- Blindagem do foco de teclado no In-Game Overlay (`ShowWithoutActivation`, `MA_NOACTIVATE` e `ShowNoActivate`) para nunca interromper teclas em jogos como Roblox e reforco de Z-order `HWND_TOPMOST`.
- Refactor visual minimalista nos temas Escuro, Preto OLED e Claro, com barras de 3 px, badges suaves, barra lateral refinada e respiro lateral alinhado.
- Corrigido o hash do Git na barra de titulo e o corte na linha de diagnostico SMART do cartao de armazenamento.
- Corrigidas fugas de recursos no desregisto de atalhos globais (`GlobalHotkeyManager`) e no evento `PowerModeChanged`.

## v0.10.1 - 2026-11-21

- Overlay HUD: deixa de roubar o foco do teclado ao jogo ao ser ligado pelo atalho global ou ao ser arrastado.
- Overlay HUD: o HUD é mantido por cima de jogos em modo Sem Bordas sem provocar cintilação. Em ecrã inteiro exclusivo continua a ser necessário o modo Sem Bordas.
- Interface minimalista: nova paleta escura, preta e clara, mini-blocos planos, barras de 3 px e selos de estado suaves.
- Barra lateral com indicador do item ativo e cartões com respiro adequado em relação à barra lateral.
- Cartão de armazenamento: a linha de diagnóstico SMART já não é cortada na base.
- A barra de título mostra apenas o número da versão.
- Nova página Definições (Ctrl+7) com arranque com o Windows, bandeja, tema, unidades, atualizações e notas de versão.
- Atualizações automáticas nativas a partir das Releases do GitHub, sem serviços em segundo plano.

## v0.10.0 - 2026-11-20

- Nova página Saúde dos discos (Ctrl+6) com avaliação S.M.A.R.T. para discos ATA e NVMe, sem acessos adicionais ao disco.
- Distinção entre vida reportada pelo disco (SSD e NVMe) e saúde estimada (discos mecânicos).
- Tabela de valores S.M.A.R.T. expansível e copiável por disco.
- Os cartões de armazenamento do painel principal usam o mesmo veredicto de saúde.

## v0.9.6 - 2026-11-05

- Identidade LibreHardwareHub, executável autónomo e dados em %AppData%\LibreHardwareHub.
- Modo portátil com o ficheiro portable.txt ao lado do executável.
- Instalação mais robusta do driver PawnIO em sistemas novos.
