# ADR 0002: receita é dado, nunca código

**Status:** aceito em 2026-12-28

A receita só combina as operações da lista fechada da especificação. Não há script, comando, expressão, variável de ambiente nem URL livre: a origem é uma fonte conhecida mais uma referência, e o código monta o endereço.

**Ampliado depois:** `standalone` (ADR 0009) e `multiInstance`, com campos de uma lista fechada nos argumentos (ADR 0010).

**Consequência:** jogo que precise de algo fora da lista exige mudar o programa, com revisão. É o preço para um catálogo comprometido não virar execução de código.
