# ADR 0017: o aparelho de um não mexe na tela do outro

**Status:** aceito em 2026-12-30, a pedido do dono

## Regra

Em nenhum jogo o mouse, o teclado ou o controle de um jogador pode mexer na tela do outro. Jogo que abre uma cópia por pessoa só fica disponível depois de isso ser **medido no jogo real**. Aviso como "clique na sua tela" não serve.

## Como o programa garante

`launch.inputIsolatedOn` guarda a data da medição. Receita `multiInstance` sem essa data só é aceita como `broken`, e a tela mostra o motivo. O leitor de receitas recusa o resto, com teste.

O R.E.P.O. não tinha a medição e pedia F10 para acertar os controles. Está **bloqueado** até passar. PEAK, Valheim e Gang Beasts abrem uma cópia só, então não há outra janela para vazar.

## O que conta como medição

Com as cópias paradas e à vista, comparar a imagem de cada uma antes e depois de: mexer o mouse, clicar, apertar teclas e usar o controle de cada jogador. Só a tela do dono do aparelho pode mudar mais do que muda parada. Repetir com cada janela em primeiro plano.

## O que o Dark Souls III ensinou

O jogo só aceita controle quando acha que está em primeiro plano. Fazer as duas cópias acreditarem nisso resolve o controle e cria outro problema: as duas passam a ler o mesmo mouse e teclado. É preciso cortar todos os caminhos de uma vez, desde a abertura:

| Caminho | No protótipo |
|---|---|
| Janela em primeiro plano (`GetForegroundWindow`, `GetActiveWindow`) | Cada cópia recebe a própria janela |
| Controle (XInput) | DLL `xinput1_3.dll` na pasta da cópia, que lê só o controle do dono dela |
| Posição do mouse (`GetCursorPos`, `SetCursorPos`) | Valor próprio de cada cópia |
| Mouse e teclado por DirectInput | Sempre vazio |
| Teclado pelo Windows (`GetAsyncKeyState` e parecidos) | Sempre vazio |

Só a memória das cópias muda. Arquivo do jogo e proteção contra cópia ficam como estão, e isso nunca é usado em jogo ligado a servidor oficial.

No programa, isso é feito pela peça do ADR 0018.

**Medido:** movimento do mouse e controle, nas duas telas. **Não medido:** clique e teclado. Por isso o Dark Souls III ainda não tem receita.
