# ADR 0020: o launcher testa o coop sozinho antes da primeira partida

**Status:** aceito em 2026-12-30. O dono pediu um teste que não dependa dele nem da comunidade.

## Problema

Ninguém vai testar à mão cada jogo em cada computador. Placa de vídeo, versão do jogo, antivírus e controle mudam de pessoa para pessoa, e o erro só aparecia com o sofá cheio. A regra do ADR 0017 (nenhum controle mexe na tela do outro) também só era conferida por nós, neste computador.

## Decisão

A receita pode ter `launch.selfTest`. É dado, com dois formatos fechados:

- **Uma cópia por pessoa** (`multiInstance` com `copies`): `wake`, o botão que passa a abertura, e `probe`, dois botões em que o segundo desfaz o primeiro. O launcher abre as cópias já isoladas, com controles simulados no lugar dos de verdade, e chega a um menu que responde e volta. Depois aperta em um controle por vez, três rodadas, e compara todas as telas.
- **Mod que se testa** (`steam`): `arguments`, que ligam o teste do próprio mod, e `expect`, textos que precisam aparecer **todos** no registro dele. O último é o que o mod escreve ao terminar. Os argumentos passam pela mesma lista fechada do ADR 0009: opção nova exige mudar o código.

O teste roda depois de instalar. Roda de novo antes de jogar se mudar o jogo, o mod, a receita ou o launcher.

| Resultado | O que o launcher faz |
|---|---|
| Passou | libera a partida |
| Um controle mexeu na outra tela | desfaz a instalação e explica |
| O mod não carregou, ou terminou o teste e reprovou | desfaz a instalação e explica |
| Não deu para saber: tela sem resposta, prazo esgotado, jogo fechado no meio | libera, com aviso |
| O jogo não abriu, a Steam está fechada | tela de erro de sempre; não desinstala. Se o jogo não abriu, a pessoa pode tentar jogar direto; o teste volta quando o launcher abrir de novo |
| O jogo da Steam mudou, com uma pasta por pessoa | avisa e testa de novo na próxima vez |

## Como as telas são comparadas

- Cada tela é olhada por 2 s, e vale o tom mais claro de cada ponto. No menu do Dark Souls III o item escolhido acende e apaga sozinho, e numa foto só isso parecia alguém mexendo.
- Para achar o menu, o launcher aperta os dois botões de `probe` e confere se a tela muda e volta. Só aperta `wake` em tela que não reagiu a nenhum dos dois. Sem essa regra, a abertura comia um botão, o outro parava em "sair do jogo" e o teste fechava a cópia. Fundo que nunca para recebe `wake` a cada quatro voltas.

## Proteções

- O teste aperta botões sem saber o que há na tela. Por isso as cópias usam pastas de usuário só dele, apagadas no fim, e a receita de várias cópias sem `copies` não pode ter teste.
- O teste que vem no mod roda no save de verdade. O launcher copia antes e devolve inteiro depois, porque ninguém jogou. Arquivo novo que o mod criou fica: no PEAK, seis fotos do teste.
- As imagens têm 80x45 pontos em cinza, só da janela do jogo, e ficam na memória.
- Só acusa vazamento que aparece em mais da metade dos apertos do mesmo controle. Menos que isso não acusa, mas também não aprova: o jogo pode ter mudado a tela sozinho.
- Só encerra os processos que abriu. No teste do mod, encerra o executável do jogo pelo caminho exato, depois de conferir que ele estava fechado antes.

## Limites

Passar não prova uma partida longa, nem o coop dentro do jogo, nem o controle físico: os botões entram pela peça de isolamento, e um jogo que leia o aparelho por fora dela passaria. Só o mínimo de jogadores da receita é testado. A receita continua `experimental`: só uma pessoa jogando promove para `verified`.
