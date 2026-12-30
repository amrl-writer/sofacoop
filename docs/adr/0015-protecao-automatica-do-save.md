# ADR 0015: proteger o save é trabalho do launcher

**Status:** aceito em 2026-12-30, a pedido do dono

## Regra

Nenhum jogo pode depender de um aviso como "não use sua campanha" ou "não leve este save para o online". Se o coop põe um save em risco, o launcher evita o risco sozinho. Receita que não consegue isso não entra.

## Decisão

- **Antes de cada partida**, os caminhos de `backupPath` são copiados para a pasta de estado. Se a cópia falhar, o jogo não abre. Ficam as 10 últimas cópias, além da feita na instalação.
- **Depois da partida**, save que existia antes e sumiu volta ao lugar, se a receita marcar `restoreDeleted`. Nunca grava por cima de um arquivo que existe.
- Se o launcher fechar antes do jogo, isso acontece na próxima abertura ou partida.
- `restoreDeleted` é um campo da operação `backupPath`, não uma operação nova. O destino é sempre o mesmo caminho de onde a cópia saiu.

Atalho de pasta (junction) dentro dos saves é recusado: seguir sem copiar deixaria o save sem proteção. Registro de partida ilegível é ignorado, para não travar o jogo.

Só o R.E.P.O. usa a marca, e só na pasta `saves`. PEAK e Valheim apagam arquivos próprios no uso normal (save rápido, cópias em rodízio), e devolvê-los juntaria lixo.

## Dark Souls III e outros com Seamless Co-op

O save do coop levado para o jogo normal online pode causar banimento. O protótipo só é aceito se:
- cada jogador do coop tiver a própria pasta de save, separada da conta de verdade;
- o launcher nunca copiar, renomear ou converter save do coop para o jogo normal, nem oferecer isso;
- o jogo aberto pela Steam, fora do SofaCoop, não carregar o Seamless nem ver o save do coop.

Isso ainda **não foi construído nem testado**.

## Limites

- No R.E.P.O., apagar um save pelo menu durante uma partida de coop também é desfeito. Para apagar de vez, use o jogo fora do SofaCoop.
- Save estragado ou piorado, mas não apagado, fica na cópia. Ainda não há botão para voltar a ela.
- Só vale para partida aberta pelo SofaCoop. Mas se o launcher fechar antes do jogo, um save apagado depois, mesmo fora do SofaCoop, também volta uma vez.
- Save criado e apagado na mesma partida não volta: não havia cópia dele.
