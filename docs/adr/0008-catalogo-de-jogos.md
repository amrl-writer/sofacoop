# ADR 0008: catálogo de jogos com busca

**Status:** aceito em 2026-12-28, a pedido do dono

A biblioteca mostra o que o launcher instala. A busca mostra muito mais: os jogos da Steam com tela compartilhada e os que só têm coop pela internet.

## De onde vem

`catalog/games.tsv` é gerado por `tools/coletar-catalogo.py` e embutido no executável. As fontes são a busca pública da loja e `IStoreBrowseService/GetItems`, sem chave. O script faz um pedido por vez, com pausa, e não grava nada se vier menos de 98% do total anunciado.

Uma linha por jogo: número na Steam, marcas, quantidade de análises, porcentagem positiva e nome. As marcas são as categorias que a **editora** declara na loja. Ficam de fora jogos marcados como só para adultos.

## O que a tela pode afirmar

- "Mesma TV" quer dizer que a loja informa isso. A tela diz que ninguém do SofaCoop testou.
- "Só online" quer dizer que não temos receita. Não quer dizer que não exista mod.
- "Na minha Steam" vem das pastas da Steam deste computador: jogos instalados ou com imagem na biblioteca. É aproximado, não sai do computador e só serve para filtrar e ordenar.

## Consequências

- Lista é dado sem poder nenhum: não baixa, não instala, não abre nada fora de `steam://` com um número.
- A lista envelhece. Atualizar é rodar o script e revisar a mudança num pull request.
