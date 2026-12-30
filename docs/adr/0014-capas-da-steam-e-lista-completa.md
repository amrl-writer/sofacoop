# ADR 0014: capas pela internet, lista completa e tela inicial nova

**Status:** aceito em 2026-12-30, a pedido do dono

O dono procurou Dark Souls e não achou, viu muitos jogos sem imagem e achou o programa feio. Mandou como referência uma tela inicial de console: arte do jogo na tela toda, abas em cima e uma fileira de capas, que ele quer em pé.

## Lista

A lista só tinha jogos com coop **declarado** na loja, e a editora de Dark Souls não declara. Agora entra todo jogo da Steam com coop e, sem coop declarado, todo jogo com 50 análises ou mais. A tela diz o que a loja informa: "Só online", "Multijogador" ou "Sem multijogador". Isso muda o alcance do ADR 0008, não as regras dele sobre o que a tela pode afirmar.

A coleta usa `IStoreQueryService/Query`, sem chave, e continua não gravando nada se vier menos de 98% da loja.

## Capas

A especificação pede para usar as capas do cache local da Steam e não versionar nenhuma. As duas coisas continuam. A mudança: quando a capa não está no cache, o launcher a busca no servidor de imagens da Steam.

- Um domínio só, `shared.akamai.steamstatic.com`, por HTTPS, sem seguir redirecionamento, com limite de 4 MB.
- O nome do arquivo vem da lista embutida e passa por um formato fechado, porque vira endereço e nome no disco.
- Capa não tem hash: ela muda quando a editora quer, e não é executada. O que não abre como imagem é descartado e não fica guardado.
- As imagens ficam em `covers`, na pasta de dados do launcher, com limite de 3000 arquivos.
- Sem internet, ou sem capa, aparece um pôster desenhado pelo launcher. Emuladores e recomps usam sempre esse, para não usar arte de terceiros.

**Privacidade:** o servidor da Steam vê o endereço de internet do computador e quais capas foram pedidas, como quando alguém abre a loja. Nada identifica a pessoa, e o launcher não manda nada a mais ninguém. A tela de configurações diz isso.

## Tela inicial

Abas "Coop pronto", "Minha Steam", "Populares" (jogos com modo na mesma TV, por número de análises) e "Clássicos e grátis", trocadas também com LB e RB. O jogo escolhido fica no mesmo lugar e a fileira anda. A marca, as cores e os textos são do SofaCoop.
