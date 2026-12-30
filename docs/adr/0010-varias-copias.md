# ADR 0010: abrir várias cópias do jogo

**Status:** aceito em 2026-12-28, a pedido do dono

R.E.P.O. não divide a tela sozinho. O mod [REPO-SplitScreen-Mod](https://github.com/cazaBVdev/REPO-SplitScreen-Mod) (MIT) roda uma cópia por jogador e recebe tudo pela linha de comando. O SofaCoop faz o papel do iniciador dele: instala, divide a tela, distribui os controles e abre as cópias, uma de cada vez.

## Formato

`launch.kind` = `multiInstance`, com `arguments`. Só há troca de campos de uma lista fechada: `player`, `players`, `device`, `x`, `y`, `width`, `height`, `room` e `photonAppId`. Os nomes também são fechados: opções de janela da Unity (`-popupwindow`, `-screen-*`), opções do mod (`--split-*`) e valores simples. Chave solta, aspas, caminho e caractere de controle são recusados. Os argumentos vão em lista, sem shell. O iniciador `.exe` do mod não é instalado.

## O código da Photon

As cópias se encontram pela Photon, e o mod pede um App ID gratuito. Procuramos uma forma de dispensar isso:

| Opção | Resultado |
|---|---|
| Usar o App ID do próprio jogo | Recusado: seria burlar a autenticação do servidor oficial |
| `Zehs/LocalMultiplayer` | Pede **dois** códigos |
| `TheShySage/SeparateMonitorPlayer2` | Não pede código, mas o autor lista defeitos no jogador 2 (mapa, inimigos, online) |
| Código do projeto embutido no launcher | Possível no futuro. Depende de conta do dono, e o limite grátis de jogadores seria dividido por todo mundo |

Decisão: pedir **uma vez**. O launcher abre a página e lê o código copiado quando a pessoa manda. O App ID identifica um aplicativo e não é senha; mesmo assim, não aparece no registro nem no diagnóstico.

## Saves

O mod sabe abrir sozinho o save mais recente do jogador 1. **Isso fica desligado** (`--split-autostart=0`): no R.E.P.O., perder com todos mortos apaga o save, e a pessoa poderia perder a campanha dela num teste. O jogador 1 escolhe a partida; os outros entram sozinhos. Desde o ADR 0015, um save apagado durante a partida volta sozinho.

## Abertura

A Steam precisa estar aberta. Se não estiver, o launcher a abre e pede para tentar de novo. Se uma cópia fecha logo depois de abrir, as que ele abriu são encerradas e a tela explica.

## Riscos conhecidos

- Mod publicado em 2026-12-25, com pouquíssimos usuários. Continua `experimental`.
- Região fixa em `sa` (São Paulo).
- Não foi testado no jogo, nem se a Steam aceita as cópias abertas direto pelo executável.
