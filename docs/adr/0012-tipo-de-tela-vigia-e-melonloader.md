# ADR 0012: tipo de tela, vigia do jogo e MelonLoader

- **Data:** 2026-12-29
- **Situação:** aceita

## Contexto
O dono pediu que todo jogo diga se divide a tela ou se põe mais gente na mesma imagem, e quer Gang Beasts com mais de 4 pessoas. Também pediu que os erros prováveis fossem previstos antes do teste com gente jogando.
Rodar o pacote real do PEAK num jogo em Unity que não é o PEAK mostrou que o mod podia falhar sem ninguém saber: o BepInEx só anotava o próprio carregamento, e o launcher não olhava mais nada depois de pedir o jogo à Steam.

## Decisão
- **Tipo de tela.** Nos mods, sai do modo da receita: `native-splitscreen` é tela dividida, `shared-screen` (novo) é mesma tela, `dual-instance` é uma janela por pessoa. Programa avulso declara em `screen`; emulador usa `varies`, porque depende do jogo.
- **Jogos da loja.** A Steam junta os dois tipos numa categoria só. O coletor lê a descrição da editora e só marca quando ela fala de um tipo e não do outro. Os mais conhecidos em que ela não diz estão numa lista à mão no coletor. O resto aparece como "tipo não informado". A etiqueta "Split Screen" dos usuários foi descartada: marca jogo errado.
- **Vigia.** Ao abrir pela Steam, o launcher minimiza, espera o executável aparecer (3 minutos) e volta quando ele fecha. Antes, confere se o jogo já está aberto e se há conta na Steam.
- **Registro do mod.** Ao fechar, o launcher procura no registro sinais de mod incompatível e avisa em português. As receitas com BepInEx ligam `WriteUnityLog`, sem o qual a falha não fica no registro.
- **MelonLoader.** Gang Beasts só tem mod para ele. O pacote vem do Thunderstore com hash fixado, como os outros, e nenhuma operação nova foi criada.

## Consequências
- **Exceção à regra do hash:** na primeira abertura, o próprio MelonLoader baixa da internet as ferramentas que precisa para ler o jogo, e pode instalar o .NET 6 da Microsoft. Isso acontece fora do SofaCoop e sem a nossa conferência. O .NET 6 continua no Windows depois de voltar ao original.
- O MelonLoader cria `Plugins` e `UserLibs` vazias. A receita põe a licença dele nas duas, para que voltar ao original também as remova.
- O sinal de incompatibilidade é um palpite pelo texto do registro. Mod que falha sem escrever nada passa como bom, e um erro parecido de outra parte do jogo pode culpar o mod.
- A descrição da loja pode estar errada, e a lista à mão também.
- Jogo que demora mais de 3 minutos para abrir, por atualização ou primeira abertura, recebe o aviso antes da hora. O aviso não fecha nada, e o launcher continua acompanhando até outra partida começar.
- Jogo do catálogo sem receita abre pela Steam sem vigia: o launcher continua atrás dele, em tela cheia.
