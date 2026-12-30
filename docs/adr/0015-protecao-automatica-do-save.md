# ADR 0015: proteger o save é trabalho do launcher

**Status:** aceito em 2026-12-30, a pedido do dono

## Regra

Nenhum jogo pode depender de um aviso como "não use sua campanha" ou "não leve este save para o online". Se o coop põe um save em risco, o launcher evita o risco sozinho. Receita que não consegue isso não entra.

## Decisão

- **Antes de cada partida**, os caminhos de `backupPath` são copiados para a pasta de estado. Se a cópia falhar, o jogo não abre. Ficam as 10 últimas cópias, além da feita na instalação.
- **Depois da partida**, save que existia antes e sumiu volta ao lugar, se a receita marcar `restoreDeleted`. Sozinho, nunca grava por cima de um save com conteúdo.
- **Save vazio ou só com zeros**, que antes tinha conteúdo, também volta sozinho, em qualquer jogo. É o que sobra quando algo cai no meio da gravação.
- **Recuperar save**, na tela do jogo, mostra as cópias diferentes entre si e troca o save de agora pela escolhida. O de agora vira uma cópia antes, então dá para desfazer. A troca é anotada antes de começar: se cair no meio, recomeça na próxima abertura, depois de guardar o que estiver lá. Cópia igual a outra não ocupa lugar, e nenhuma sai por 7 dias depois de uma troca, para dar tempo de testar qual é a boa.
- Se o launcher fechar antes do jogo, isso acontece na próxima abertura ou partida.
- `restoreDeleted` é um campo da operação `backupPath`, não uma operação nova. O destino é sempre o mesmo caminho de onde a cópia saiu.

Atalho de pasta (junction) dentro dos saves é recusado: seguir sem copiar deixaria o save sem proteção. Registro de partida ilegível é ignorado, para não travar o jogo.

Só o R.E.P.O. usa a marca, e só na pasta `saves`. PEAK e Valheim apagam arquivos próprios no uso normal (save rápido, cópias em rodízio), e devolvê-los juntaria lixo.

## Dark Souls III e outros com Seamless Co-op

O save do coop levado para o jogo normal online pode causar banimento. O protótipo só é aceito se:
- cada jogador do coop tiver a própria pasta de save, separada da conta de verdade;
- o launcher nunca copiar, renomear ou converter save do coop para o jogo normal, nem oferecer isso;
- o jogo aberto pela Steam, fora do SofaCoop, não carregar o Seamless nem ver o save do coop.

Construído em 2026-12-30 (ADR 0019). No Dark Souls III real, os saves do coop ficaram na pasta de cada jogador e a pasta do jogo da Steam não mudou. Não testado: abrir depois o jogo pela Steam para ver que ele ignora o save do coop.

## Limites

- No R.E.P.O., apagar um save pelo menu durante uma partida de coop também é desfeito. Para apagar de vez, use o jogo fora do SofaCoop.
- Save estragado que ainda tem conteúdo não é percebido: cada jogo tem o seu formato. Para isso existe o botão.
- Trocar o save não apaga arquivo criado depois da cópia.
- No Valheim, a troca vale para todas as contas da Steam usadas neste computador.
- A reação da nuvem da Steam a uma troca não foi testada. Ela pode perguntar qual versão usar: a deste computador.
- Só vale para partida aberta pelo SofaCoop. Mas se o launcher fechar antes do jogo, um save apagado depois, mesmo fora do SofaCoop, também volta uma vez.
- Save criado e apagado na mesma partida não volta: não havia cópia dele.
