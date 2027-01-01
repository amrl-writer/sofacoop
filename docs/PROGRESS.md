# Progresso

**Fase atual:** catálogo, R.E.P.O. e programas avulsos, pedidos pelo dono em 2026-12-28. Fase 4 decidida (ADR 0007)

| Fase | Estado |
|---|---|
| 0. Fundação | Concluída. CI verde, autor correto |
| 1. Motor | Concluída. Testado com jogo falso |
| 2. PEAK | Concluída. Receita `experimental` |
| 3. Interface | Concluída. Fluxo inteiro só com controle, com capturas no CI |
| 4. Pesquisa Souls | Concluída. O dono aceitou emulador de Steam se for tudo automático |
| Extra. Catálogo e busca | Concluída: 50.830 jogos, 15 receitas (ADR 0008 a 0010 e 0014) |
| Extra. Teste automático | No programa, com PEAK e Dark Souls III (ADR 0020) |
| 5. Souls | Dark Souls III no programa, `experimental`: instala, abre, separa controles e saves, e desfaz (ADR 0019). Falta gente jogando |
| 6. Lançamento | `v0.1.0` publicada como versão de teste em 2027-01-01, com o repositório público, a pedido do dono. Gerada à mão a partir do `1fb854c`, com `SHA256SUMS` e licenças. Faltam `release.yml`, SBOM e atestado |

## Testado (automático, com jogo falso)
- Instalar e voltar deixa a pasta idêntica: conteúdo, datas, atributos e pastas.
- Queda de energia simulada em cada operação da instalação, da volta e da recuperação.
- **Pacotes reais das 14 receitas**: baixar, instalar e desfazer numa pasta que imita o jogo (`SOFACOOP_TESTES_DE_REDE=1`).
- **Catálogo**: 20 jogos sorteados conferidos numa segunda fonte da Steam, todos iguais. Pior busca na lista inteira: 7,7 ms nesta máquina.
- **Busca**: teclado do computador, teclado na tela só com controle, filtros e volta ao mesmo lugar.
- **Várias cópias**: processos de verdade abertos com os argumentos certos, mas de um programa do Windows, não do R.E.P.O.
- **Telas**: instalar, jogar, voltar, erro, escolha de pasta, configurações e jogo atualizado, só com controle simulado, em 1080p.
- O programa abre de verdade nesta máquina (janela, capa da Steam, fechar).
- Detecção da Steam com bibliotecas falsas.
- Zips maliciosos, junctions, hash errado, redirecionamento indevido e antivírus apagando DLL.
- Os 10 programas avulsos instalados pelo launcher abriram janela e responderam por 6 s neste PC (2026-12-29). Cemu e ares também foram removidos na mesma rodada.
- **Falhas ao abrir**: jogo que não abre, fecha cedo, já está aberto, Steam sem conta, mod incompatível e mod que não carregou. Cada uma com a sua mensagem (jogo falso).
- **Carregadores de verdade** (2026-12-29): os pacotes do PEAK e do Gang Beasts rodaram dentro de outro jogo em Unity, pelo launcher. Os dois carregadores funcionam neste PC, o antivírus não bloqueou, e o launcher percebeu que o mod não era daquele jogo.
- **Tipo de tela**: nas 14 receitas. Na busca, 1.229 dos 10.031 jogos locais têm o tipo; nos outros aparece "tipo não informado".
- **PEAK de verdade** (2026-12-30, versão 3.2.0, build 27441198, RTX 4050 Laptop, janela 1280x720), pelo teste automático do mod com controles simulados, instalado pelo código do launcher:
  - 2 jogadores: 25 de 25 passos, mais escalada (21) e perigos (26, dos quais 2 pulados pelo mod). Média de 42 quadros por segundo na ilha.
  - 3 jogadores: 29 de 29, média de 21 quadros por segundo.
  - 4 jogadores: 31 de 33, nas duas rodadas, média de 21 a 22. Falhou guardar item na mochila do jogador 3 e o jogador 4 vestir a mochila. É do mod, não do launcher.
  - A tela de entrada do mod, com 3 e com 4 controles simulados.
  - Pela Steam de verdade: abriu em DX12 sem perguntar nada, o mod carregou e o launcher percebeu o fechamento.
  - Voltar ao original deixou a pasta do jogo idêntica.

- **Tela inicial nova e capas** (2026-12-30): com a Steam deste PC e as imagens de verdade, em 1080p, com controle simulado. Capa que não existe, resposta que não é imagem e volta de uma tela de erro têm teste.

- **Proteção do save a cada partida** (ADR 0015): com jogo falso, incluindo queda no meio e save em uso, e com uma cópia dos arquivos reais do R.E.P.O. (`SOFACOOP_SAVES_REAIS`). Voltar a um save guardado também. Dentro do jogo real e com a nuvem da Steam, não.

- **Joy-Con do Switch 2 e do Switch 1** (ADR 0016): leitura dos botões e da alavanca, par, um só deitado, quatro jogadores, queda e volta, com Joy-Cons falsos. Neste PC, a procura por Bluetooth começa e para sem erro. A tela inteira passa só com o controle.

- **Protótipo do Dark Souls III no Windows** (2026-12-30, 1.15.2, Seamless Co-op 0.1.1, gbe_fork `release-2026_08_23`, RTX 4050 Laptop, janelas pequenas, qualidade baixa). Feito com scripts fora do repositório, **nada disso está no programa**:
  - Duas cópias abertas juntas, com o mod carregado e a Steam de verdade conferindo a posse do jogo. Dois personagens criados e andando no mundo. De 2,9 a 3,8 GB de memória de vídeo no PC todo.
  - Isolamento medido com cada janela em primeiro plano, nos menus, no mundo e durante a sessão de coop: tecla, clique e mouse não mexeram em nenhuma tela, e cada controle virou só a câmera da própria. Uma leitura ficou em dúvida: com a janela 2 na frente, a câmera do controle 2 coincidiu com 2,61 de diferença na tela 1, que parada dava até 1,18 (ADR 0017). Sem o isolamento, a tecla E e o clique mudaram a tela, então o teste enxerga vazamento. Essa comparação foi feita só nos menus.
  - Saves do coop em pastas próprias (`.co2`, identidade de cada cópia). A pasta da Steam ficou igual: 89 arquivos com o mesmo tamanho e data.
  - **Os dois jogaram no mesmo mundo.** Na primeira fogueira cada um recebeu os itens do mod; um abriu a sessão, o outro entrou em menos de 20 s, e cada tela mostrou o outro personagem com nome, vida e 10 ms de atraso. O ataque de cada um apareceu na tela do outro. O andar foi visto só do jogador 2 na tela do 1. A sessão durou poucos minutos.
  - Um personagem morreu na beira do penhasco (causa não vista), renasceu e continuou na sessão.
  - O botão de sair do jogo fica apagado durante a sessão. É preciso desfazê-la antes, com o Rusted Pendant.
  - **Não testado:** a peça de isolamento do programa (ADR 0018) dentro do Dark Souls III, controles de verdade, tela cheia, chefe, fogueira seguinte, sessão longa e mais de 2 jogadores.

- **Dark Souls III pelo programa** (2026-12-30, ADR 0019), pelo mesmo código da tela, com controles simulados: baixar, montar, abrir, isolar, dividir a tela lado a lado e empilhada, escrever o nome só com o controle, saves separados com cópia antes da partida, sessão de coop com senha sorteada, fechar e desfazer. O jogo da Steam ficou igual (89 arquivos, lidos um a um). Aberto de novo depois das correções da revisão: janelas no lugar e sem borda.

- **Teste automático antes da primeira partida** (2026-12-30, ADR 0020), pelo mesmo código da tela, neste PC:
  - PEAK: o mod se testou no jogo real e o launcher aprovou nas duas rodadas (153 s e 89 s, da abertura ao fechamento). O PEAK deixa seis arquivos de teste do mod na pasta de saves.
  - Dark Souls III: aprovado três vezes com o método final, em até 2min45. Em cada uma, 12 apertos: de 40 a 42 pontos mudaram na tela de quem apertou e nenhum na do outro.
  - **Prova contrária**, no Dark Souls III: com as duas cópias ligadas de propósito ao controle 1, as duas telas mudaram (40 e 42), o launcher reprovou e desinstalou.
  - Nos dois jogos, a pasta da Steam ficou igual depois de desfazer, e os saves também.
  - O próprio teste revelou três defeitos, corrigidos: desfazer logo depois de fechar falhava porque o Windows ainda segurava a pasta; item de menu que pisca parecia vazamento; e a abertura podia comer um botão e levar o teste a "sair do jogo".

## Não testado
- Teste automático: a tela do launcher do começo ao fim no jogo real (foi pelo mesmo código, sem a janela), outro computador, e mais de 2 jogadores.
- Dark Souls III: a tela do launcher usada até o fim no jogo real, controles de verdade, tecla e mouse nas pastas novas, partida longa, chefe, e se o aviso do firewall some na segunda vez.
- **Joy-Con de verdade, de nenhum dos dois Switch.** Os formatos vêm de documentação da comunidade. Também não: o ViGEmBus instalado, o controle virtual dentro de um jogo e o alcance do Bluetooth com quatro Joy-Cons.
- Tela inicial nova numa TV, com controle de verdade.
- PEAK com pessoas e controles reais, em tela cheia, e uma partida inteira. Por isso a receita continua `experimental` e `testedGameBuilds` continua vazio.
- Gang Beasts **de verdade**: não está instalado.
- Gang Beasts com mais de 4 controles. O autor do mod diz ter testado com 8 de Xbox. O MelonLoader foi testado num jogo Mono; o Gang Beasts é IL2CPP e faz downloads na primeira abertura.
- Jogar em dois nos recomps e emuladores. Eles só foram abertos, sem ROM e sem controle.
- Remover o programa logo depois de fechar: na rodada de 2026-12-29, 8 dos 10 foram recusados com `GameRunning`. A verificação foi refeita e agora espera até 3 s o programa terminar de fechar, mas a rodada com os programas de verdade ainda não foi repetida, e o erro não se repetiu com processos de teste.
- Controle de PlayStation na mão. A leitura tem teste com relatórios montados, não com o aparelho. No R.E.P.O., o da janela sem foco pode parar.
- O launcher voltar para a frente depois de um jogo em tela cheia. Testado em 2026-12-29 com duas janelas leves do Windows: minimizou e voltou ativo.
- Duas cópias de um jogo da Steam até o menu. Em 2026-12-29 duas cópias de um programa em Unity abriram, mas a Steam estava sem conta escolhida e a memória livre acabou antes do fim. Daí vieram o aviso de Steam sem conta (visto funcionando com a Steam real) e o prazo de 60 s para a janela.
- Aperto dobrado quando a Steam aberta transforma o controle em teclado. É suspeita: conferir com o controle na mão.
- Reconhecer controle virtual do DS4Windows. O código compara o aparelho pai, mas não havia um para testar.
- Backup dos saves da nuvem com uma conta Steam de verdade. Testado com pastas falsas.
- Divisão da tela escolhida no launcher (ADR 0013): testada até os argumentos das janelas e o arquivo do mod, não dentro do R.E.P.O. nem do Valheim.
- R.E.P.O.: **bloqueado** até medir o isolamento (ADR 0017). Também não testados: nem o mod, nem a Photon, nem a abertura de duas cópias. Valheim: nada no jogo.
- Controle físico e leitura a 3 metros numa TV.
- Queda de energia de verdade. A simulação interrompe as operações do programa, não o disco físico.

## Ambiente
- PEAK está instalado na máquina de desenvolvimento. DS3 também, desde 2026-12-30. Elden Ring e DSR **não**.
- O PEAK 3.2.0 apaga ao abrir o save rápido (`quicksave.peak`) de versões antigas, com ou sem mod. O backup do launcher guarda uma cópia.
- SDK do .NET 10 instalado na pasta do usuário, fora do PATH. Para abrir com dois cliques, gere o programa pronto: `dotnet publish src/SofaCoop.App -c Release -o artifacts/SofaCoop`.
- `main` sem proteção. O repositório agora é público, então já dá para ligar (ADR 0003).
- Merge é local, por fast-forward (ADR 0003).

## Próxima tarefa
- Joy-Con: instalar o ViGEmBus pelo launcher, rodar `JoyConPlatformTests` (o teste pulado passa a valer) e seguir o roteiro de `docs/TESTE_NO_PC.md` com os controles na mão.
- PEAK: jogar em dois com controles de verdade (roteiro abaixo). Para repetir o teste automático do mod: `-splitscreen-autotest -players 2`, também com `-climb-test`, `-hazard-test` ou `-setup-shot`.
- Pratfall continua só online: não há mod local. Duas cópias só dá para tentar com o jogo instalado.
- Dono: roteiros de R.E.P.O., PEAK e Valheim em `docs/TESTE_NO_PC.md`.
- Repetir `RealProgramTests` (`SOFACOOP_TESTES_DE_ABRIR=1`, abre janelas na tela) para confirmar a remoção logo depois de fechar.
- Zelda: Breath of the Wild em tela dividida (`Jaumjvrs/SavageWind-Coop` 0.7.9 com `Revivedx/SavageWindRecomp` 0.7.3-beta.1). Só vale com a cópia do jogo do próprio dono. Wind Waker (`synvdev/WindWakerCOOP`) fica de fora: é online, e no mesmo PC não separa dois controles iguais.
- Isolamento (ADR 0018), testado com um programa falso e a `dinput8.dll`: controle, tecla, movimento e clique só chegam à cópia do dono; cópia que não confirma derruba todas; a DLL sai no fim. **Não testado:** jogo real, teclado, mouse e controle físicos chegando a uma cópia, as DLLs `xinput*` e vibração. O Defender acusou `version.dll` e `winmm.dll`, que saíram do projeto. Se acusar outra, parar e avisar o dono.
- Revisão independente do isolamento: 12 achados corrigidos ou anotados como limite no ADR 0018. DLL de controle trazida por outra DLL já vem isolada na primeira leitura. A primeira versão dessa correção travava a abertura; a atual abriu 80 cópias falsas seguidas sem travar, inclusive lendo por `xinput1_3`, `1_4` e `9_1_0`. A vibração, a camada da Steam e a queda do launcher foram corrigidas, mas **não testadas**.
- O dono não tem tempo de testar à mão: medir tudo sozinho, com aparelhos simulados e comparação de imagens.
- Teste automático nos próximos: R.E.P.O. e Skyrim precisam estar instalados para escrever a receita do teste. Valheim e Gang Beasts seguem `experimental`, sem teste. O dono autorizou desinstalar o Dark Souls III depois da prova: para mexer nele de novo, é preciso baixar outra vez.
- Skyrim: receita com o [ALYSLC](https://github.com/Joessarian/Adventurers-Like-You-Skyrim-Local-Co-op), mesma tela, 2 a 4 pessoas. O download é pelo Nexus. Depois do Dark Souls III.
- Fase 6: `release.yml`, SBOM, atestado e teste do `.exe` em outro PC.
- Conferir num navegador se o Ko-fi do Two Fingers tem download.
- Atualizar o catálogo: `python tools/coletar-catalogo.py catalog/games.tsv` (uns 15 minutos), depois revisar a mudança.
