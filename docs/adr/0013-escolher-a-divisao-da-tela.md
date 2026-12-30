# ADR 0013: escolher a divisão da tela

**Status:** aceito em 2026-12-30, a pedido do dono

A tela **Controles**, antes de abrir o jogo, ganhou o botão **Divisão da tela**. A escolha fica guardada por jogo.

| Jogo | Quem divide | Opções |
|---|---|---|
| R.E.P.O. | O launcher, que posiciona as janelas | 2: lado a lado ou um em cima do outro. 3: dois em cima e um embaixo, ou um à esquerda e dois à direita. 4: só em grade |
| Valheim | O mod, pela configuração `SplitMode` | Lado a lado ou um em cima do outro |
| PEAK | O mod, no menu dele | A pergunta aparece no jogo, com 2 ou 3 pessoas. O mod não tem configuração para isso, então o launcher não mostra o botão |

## Formato

`launch.layout`, só com `kind` = `steam`: `file`, `section`, `key`, `standard` e `alternate`. É o mesmo tipo de edição do `writeIni`, mas feita ao abrir o jogo, fora do diário da instalação. Por isso é mais presa: só escreve em `BepInEx/config/*.cfg`, sem subpasta, e os dois valores são fixos na receita.

Sem escolha, o arquivo não é tocado: vale o que o mod ou a pessoa puser, e o botão mostra esse valor. Se o arquivo não puder ser lido ou gravado, o jogo abre assim mesmo e o registro anota. Ao voltar ao original, ele é tratado como qualquer arquivo criado ou mudado depois da instalação.

## Não testado

As janelas do R.E.P.O. e o Valheim, dentro dos jogos. Nenhum dos dois está instalado.
