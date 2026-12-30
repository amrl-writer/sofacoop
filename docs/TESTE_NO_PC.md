# Teste no PC

Para quem tem o jogo instalado. Deu errado em algum passo? Em **Configurações**, escolha **Copiar diagnóstico** e cole o texto na conversa, com o número do passo. O texto não leva nome de usuário nem chaves.

Faça só depois do teste automático (veja `docs/PROGRESS.md`). O SofaCoop vai para a barra de tarefas quando o jogo abre e volta quando ele fecha, dizendo o que houve se algo falhou.

Os controles podem ser de Xbox, DualSense ou DualShock 4. Em **Configurações**, a tela de controles mostra quais o SofaCoop vê. Ligue cada controle por cabo **ou** Bluetooth, não pelos dois.

## Joy-Con (Switch 2 e Switch 1)

Precisa de: Bluetooth ligado e os Joy-Cons soltos do console.

| # | Faça | Tem que acontecer |
|---|---|---|
| 1 | **Configurações**, tela de controles, **Conectar Joy-Con** | Na primeira vez, pede para preparar o computador |
| 2 | **Preparar este computador** e **Sim** na pergunta do Windows | Aparecem os passos de conexão |
| 3 | Segure SYNC no Joy-Con esquerdo e depois no direito | "Conectado, falta escolher", com os dois |
| 4 | Aperte L e R juntos | Um cartão "Controle 1", par de Joy-Con. A luz 1 acende nos dois |
| 5 | Solte, ande com a alavanca esquerda e aperte o botão de baixo | O contorno anda e confirma |
| 6 | **Trocar jogadores** e aperte SL e SR em cada um, deitado | Dois controles. Em cada um, a alavanca segue a direção certa |
| 7 | Desligue um segurando SYNC um instante e aperte um botão nele | O cartão diz "Caiu" e depois volta para o mesmo número |
| 8 | Abra um jogo com os Joy-Cons conectados | Cada um controla um jogador, sem jogador repetido |
| 9 | Feche o SofaCoop e use os Joy-Cons no console | Funcionam como antes, sem parear de novo |

## PEAK (tela dividida)

Precisa de: PEAK instalado pela Steam, 2 controles e outra pessoa.

| # | Faça | Tem que acontecer |
|---|---|---|
| 1 | Abra o PEAK pela Steam uma vez, vá até o menu e feche | O jogo abre sem mod |
| 2 | Abra o SofaCoop e ande com o controle | O contorno branco segue o direcional |
| 3 | Escolha **PEAK** | Aparece **Instalar coop**, e não "Jogo não encontrado" |
| 4 | **Instalar coop**, depois **Baixar e instalar** | Em menos de 1 minuto: "Pronto. Está instalado." |
| 5 | **Jogar em coop**, com os 2 controles ligados | Os 2 aparecem como conectados |
| 6 | **Abrir o jogo** | O PEAK abre. Se a Steam perguntar entre DX12 e DX11, escolha DX12. No menu há o botão **Split the screen** |
| 7 | Entre com os 2 controles e jogue 10 minutos | Cada um controla o seu personagem, na sua metade da tela |
| 8 | Feche o jogo e escolha **Voltar ao original** no SofaCoop | Pergunta sobre arquivos que mudaram. Escolha **Guardar fora do jogo e voltar ao original** |
| 9 | Abra o PEAK pela Steam | O botão **Split the screen** sumiu, e seu progresso continua lá |

Anote também: quantos quadros por segundo, se algum controle foi confundido e se o som ficou estranho. O teste automático já passou neste jogo com 2 e 3 jogadores. Com 4, a mochila do jogador 4 falhou. O que falta é o passo 7, com gente e controles de verdade.

Se o jogo fechar sozinho no passo 6, o pacote BepInEx recomenda pôr `-dx12` nas opções de inicialização do PEAK, na Steam. Teste isso e conte o resultado.

## R.E.P.O. (uma janela por pessoa)

**Em pausa.** O programa não deixa jogar até o isolamento entre as telas ser medido no jogo real (ADR 0017). O roteiro abaixo vale para depois disso.

Precisa de: R.E.P.O. instalado pela Steam, Steam aberta **e com a conta escolhida**, 2 controles e outra pessoa.

**Na primeira vez, use dois controles de Xbox, ou um de Xbox e o teclado.** É o caminho que o mod trata melhor. Dois de PlayStation ficam para um segundo teste: só uma janela fica em primeiro plano, e o controle da outra pode parar. Não misture Xbox com PlayStation.

| # | Faça | Tem que acontecer |
|---|---|---|
| 1 | Abra o R.E.P.O. pela Steam uma vez, vá até o menu e feche | O jogo abre sem mod |
| 2 | No SofaCoop, escolha **R.E.P.O.**, **Instalar coop** e **Baixar e instalar** | "Pronto. Está instalado." |
| 3 | **Jogar em coop** | Só na primeira vez, pede o código da Photon |
| 4 | **Abrir a página da Photon**, crie a conta, um aplicativo **Photon PUN**, e copie o App ID | |
| 5 | **Já copiei o código** | Vai para os controles e mostra quem usa qual. Em **Jogadores**, escolha quantos vão jogar |
| 6 | **Abrir o jogo** e não mexa | Duas janelas, lado a lado, uma depois da outra. O SofaCoop vai para a barra de tarefas |
| 7 | O jogador 1 cria um **jogo novo** em partida privada. Se o jogo apagar um save que já existia, o SofaCoop o traz de volta ao fechar | O jogador 2, parado no menu principal, entra sozinho na mesma sala. Se não entrar, escolha entrar num jogo pelo menu dele |
| 8 | Joguem 10 minutos | Cada controle mexe só no seu personagem. Trocados? Clique em cada tela e aperte **F10** até acertar |
| 9 | Compre uma melhoria só com o jogador 1 | Só ele fica com ela. As duas cópias usam a mesma conta Steam, então anote se o outro também ganhou |
| 10 | Feche as duas. O SofaCoop volta sozinho para a tela. Escolha **Voltar ao original** | O jogo volta a abrir sem mod |

## Valheim (tela dividida)

Precisa de: Valheim instalado pela Steam, 2 controles, teclado por perto.

| # | Faça | Tem que acontecer |
|---|---|---|
| 1 | No SofaCoop, escolha **Valheim**, **Instalar coop** e **Baixar e instalar** | "Pronto. Está instalado." |
| 2 | **Jogar em coop**, **Abrir o jogo** e entre num mundo **de teste** | O jogo abre normal |
| 3 | Aperte **F10** no teclado | A tela pede um botão de cada controle |
| 4 | Joguem 10 minutos | Tela dividida, cada um no seu controle |
| 5 | Feche e escolha **Voltar ao original** | Pergunta sobre arquivos que mudaram. Escolha **Guardar fora do jogo e voltar ao original**. O jogo volta a abrir sem mod |

## Gang Beasts (mesma tela, até 8)

Precisa de: Gang Beasts instalado pela Steam, internet e controles de Xbox.

| # | Faça | Tem que acontecer |
|---|---|---|
| 1 | Na Steam, **Propriedades > Controle**, desative a Entrada Steam do jogo | |
| 2 | No SofaCoop, escolha **Gang Beasts**, **Instalar coop** e **Baixar e instalar** | "Pronto. Está instalado." |
| 3 | **Jogar em coop** e **Abrir o jogo** | A primeira vez demora alguns minutos. O Windows pode pedir para instalar o .NET 6 |
| 4 | Jogo local, com até 4 controles | Funciona como sempre |
| 5 | Do quinto em diante, um por vez: **A** para ligar e **A** para entrar | Cada um ganha um boneco. Estes controles não vibram |
| 6 | Feche e escolha **Voltar ao original** | Pergunta sobre arquivos que mudaram. Escolha **Guardar fora do jogo e voltar ao original**. O jogo volta a abrir sem mod |
