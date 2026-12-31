# ADR 0019: uma pasta de jogo por pessoa

**Status:** aceito em 2026-12-30. O dono pediu tudo automático, em todos os jogos.

## Problema

O Dark Souls III recusa a segunda cópia, usa uma identidade da Steam por pessoa, grava o save sempre no mesmo lugar e não sabe dividir a tela. Instalar o mod na pasta da Steam também afetaria o jogo normal.

## Decisão

A receita `multiInstance` pode ter `launch.copies`. O launcher faz o resto sozinho:

| Etapa | Como |
|---|---|
| Pastas | Uma por jogador, em `SofaCoop/<receita>/<n>`, ao lado do jogo. Arquivo de 1 MB ou mais vira link físico e não ocupa disco de novo. Os menores são copiados |
| Mod | Os pacotes vão só para essas pastas. Antes de gravar, o link é apagado, então o original não muda |
| Saves e configuração | Cada cópia recebe `USERPROFILE`, `APPDATA` e `LOCALAPPDATA` próprios, na pasta de dados do launcher |
| Configuração da partida | `ini` muda chaves, `files` escreve arquivos inteiros. Só `.ini`, `.cfg`, `.txt`, `.xml` e `.json` |
| Segunda cópia | `locks`: o launcher solta a trava com esse nome, só no processo que ele abriu |
| Janela | Sem borda, no pedaço da pessoa, na proporção `aspect`, com fundo preto atrás |
| Nome do personagem | `typesName`: segurar os dois analógicos escreve "Jogador N" pelo teclado daquela cópia |

As pastas são descartáveis. São montadas ao lado e só depois trocadas de lugar. Antes de cada partida o launcher confere o jogo, o mod e a própria versão. Se algo mudou, monta de novo sem perguntar. "Voltar ao original" apaga as pastas e mantém os saves de coop.

## Segurança

- `steam_api*` e `steamclient*` só podem ser trocados nessas pastas. No jogo da pessoa continua proibido, e o executável não pode ser trocado em lugar nenhum. O DRM não é tocado: ele confere a posse com a Steam de verdade, que precisa estar aberta e com a conta que tem o jogo.
- Os textos aceitam só `{player}`, `{players}`, `{room}` e `{steamId}`. Este é `76561198100000000` mais o jogador: um número de mentira, que só o emulador dentro das cópias usa e que nunca chega à Steam. A senha da sala é sorteada a cada partida.
- Junction ou link dentro do jogo é recusado. Disco sem link físico também, com mensagem.

## Pacotes

- **7z:** o gbe_fork só sai assim. Entra o SharpCompress 0.50.12 (MIT, mantido), porque o .NET não lê 7z. As regras são as mesmas do zip.
- **Código de um commit:** `dono/projeto/archive/<commit>.zip`, para projeto sem lançamento. O GitHub não garante que esse zip seja gerado igual para sempre. Se mudar, o hash não confere, a instalação para e o `catalog-watch` não percebe, porque só testa o link.
- **Nexus:** o site exige que a pessoa clique. O launcher abre a página, espera o arquivo aparecer em Downloads, reconhece por tamanho e SHA-256 e continua.

## Medido no Dark Souls III, pelo código do programa (2026-12-30)

Instalar leva 19 s. Abrir as duas cópias leva 40 a 45 s. Diferença média de imagem, pelo controle:

| | Tela 1 | Tela 2 |
|---|---|---|
| Parada, sem sessão | 0,14 a 0,58 | 0,30 a 1,40 |
| Câmera do controle 1 | 18,85 a 21,29 | 0,53 a 1,20 |
| Câmera do controle 2 | 0,31 a 0,66 | 18,10 a 18,94 |
| Parada, em sessão | 0,69 a 1,23 | 0,90 a 2,24 |
| Câmera do controle 1, em sessão | 26,42 a 31,65 | 0,98 a 2,24 |
| Câmera do controle 2, em sessão | 1,01 a 1,22 | 54,52 a 57,72 |

Tecla, clique e mouse foram medidos no mesmo dia, com a mesma DLL e o mesmo código de isolamento, mas nas pastas do protótipo: não passaram do ruído em nenhuma tela. Nas pastas montadas pelo programa isso não pôde ser repetido, porque o aviso do firewall ficou por cima.

## Limites

- O launcher nunca escreve num link, mas o jogo e o mod poderiam: um arquivo grande é o mesmo nas duas pastas, e mudaria o da Steam. O Dark Souls III não faz isso. O launcher confere o jogo da Steam depois de cada partida e, se mudou, avisa para verificar a integridade.
- No Nexus só vale a versão conferida. Se a pessoa baixar outra, a tela avisa.
- Na primeira partida o Windows pergunta se libera a rede para o jogo. Pode cancelar: a sessão de coop funcionou com ela bloqueada. O launcher não responde nem cria regra, porque isso exige administrador e é escolha da pessoa.
- Mudança feita nos gráficos dentro do jogo se perde: o arquivo é reescrito a cada partida.
- Jogo que acha a pasta de saves sem passar por essas variáveis não pode usar isto.
- Só dois jogadores foram medidos.
