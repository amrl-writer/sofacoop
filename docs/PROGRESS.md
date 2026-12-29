# Progresso

**Fase atual:** catálogo, R.E.P.O. e programas avulsos, pedidos pelo dono em 2026-12-28. Fase 4 decidida (ADR 0007)

| Fase | Estado |
|---|---|
| 0. Fundação | Concluída. CI verde, autor correto |
| 1. Motor | Concluída. Testado com jogo falso |
| 2. PEAK | Concluída. Receita `experimental` |
| 3. Interface | Concluída. Fluxo inteiro só com controle, com capturas no CI |
| 4. Pesquisa Souls | Concluída. O dono aceitou emulador de Steam se for tudo automático |
| Extra. Catálogo e busca | Concluída: 18.786 jogos, 13 receitas (ADR 0008 a 0010) |
| 5. Souls | A fazer. Candidato: Dark Souls III. Precisa do jogo instalado para o protótipo |
| 6. Lançamento | A fazer |

## Testado (automático, com jogo falso)
- Instalar e voltar deixa a pasta idêntica: conteúdo, datas, atributos e pastas.
- Queda de energia simulada em cada operação da instalação, da volta e da recuperação.
- **Pacotes reais das 13 receitas**: baixar, instalar e desfazer numa pasta que imita o jogo (`SOFACOOP_TESTES_DE_REDE=1`).
- **Catálogo**: 20 jogos sorteados conferidos numa segunda fonte da Steam, todos iguais. Pior busca na lista inteira: 7,7 ms nesta máquina.
- **Busca**: teclado do computador, teclado na tela só com controle, filtros e volta ao mesmo lugar.
- **Várias cópias**: processos de verdade abertos com os argumentos certos, mas de um programa do Windows, não do R.E.P.O.
- **Telas**: instalar, jogar, voltar, erro, escolha de pasta, configurações e jogo atualizado, só com controle simulado, em 1080p.
- O programa abre de verdade nesta máquina (janela, capa da Steam, fechar).
- Detecção da Steam com bibliotecas falsas.
- Zips maliciosos, junctions, hash errado, redirecionamento indevido e antivírus apagando DLL.
- Os 10 programas avulsos instalados pelo launcher abriram janela e responderam por 6 s neste PC (2026-12-29). Cemu e ares também foram removidos na mesma rodada.

## Não testado
- Jogar em dois nos recomps e emuladores. Eles só foram abertos, sem ROM e sem controle.
- Remover o programa logo depois de fechar: na rodada de 2026-12-29, 8 dos 10 foram recusados com `GameRunning`. A verificação foi refeita e agora espera até 3 s o programa terminar de fechar, mas a rodada com os programas de verdade ainda não foi repetida, e o erro não se repetiu com processos de teste.
- Controle de PlayStation na mão. A leitura tem teste com relatórios montados, não com o aparelho. No R.E.P.O., o da janela sem foco pode parar.
- O launcher voltar para a frente depois de um jogo em tela cheia. Testado em 2026-12-29 com duas janelas leves do Windows: minimizou e voltou ativo.
- Duas cópias de um jogo da Steam até o menu. Em 2026-12-29 duas cópias de um programa em Unity abriram, mas a Steam estava sem conta escolhida e a memória livre acabou antes do fim. Daí vieram o aviso de Steam sem conta (visto funcionando com a Steam real) e o prazo de 60 s para a janela.
- Aperto dobrado quando a Steam aberta transforma o controle em teclado. É suspeita: conferir com o controle na mão.
- Reconhecer controle virtual do DS4Windows. O código compara o aparelho pai, mas não havia um para testar.
- Backup dos saves da nuvem com uma conta Steam de verdade. Testado com pastas falsas.
- R.E.P.O.: nem o mod, nem a Photon, nem a abertura de duas cópias. Valheim: nada no jogo.
- Nada foi testado num jogo real. O autor do mod do PEAK só testou no Steam Deck.
- Controle físico e leitura a 3 metros numa TV.
- Queda de energia de verdade. A simulação interrompe as operações do programa, não o disco físico.

## Ambiente
- PEAK, Elden Ring, DS3 e DSR **não** estão instalados na máquina de desenvolvimento.
- SDK do .NET 10 instalado na pasta do usuário, fora do PATH. Para abrir com dois cliques, gere o programa pronto: `dotnet publish src/SofaCoop.App -c Release -o artifacts/SofaCoop`.
- `main` sem proteção: o plano da conta não permite em repositório privado (ADR 0003).
- Merge é local, por fast-forward (ADR 0003).

## Próxima tarefa
- Dono: roteiros de R.E.P.O., PEAK e Valheim em `docs/TESTE_NO_PC.md`.
- Repetir `RealProgramTests` (`SOFACOOP_TESTES_DE_ABRIR=1`, abre janelas na tela) para confirmar a remoção logo depois de fechar.
- Zelda: Breath of the Wild em tela dividida (`Jaumjvrs/SavageWind-Coop` 0.7.9 com `Revivedx/SavageWindRecomp` 0.7.3-beta.1). Só vale com a cópia do jogo do próprio dono. Wind Waker (`synvdev/WindWakerCOOP`) fica de fora: é online, e no mesmo PC não separa dois controles iguais.
- Fase 5: protótipo de Dark Souls III no Windows, dentro dos limites do ADR 0007.
- Fase 6: `release.yml`, README completo e teste do `.exe` único. Parar antes de publicar.
- Conferir num navegador se o Ko-fi do Two Fingers tem download.
- Atualizar o catálogo: `python tools/coletar-catalogo.py catalog/games.tsv` (uns 15 minutos), depois revisar a mudança.
