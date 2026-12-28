# ADR 0006: catálogo embutido na v0.1

**Status:** aceito em 2026-12-28

As receitas vão dentro do executável. Não há catálogo remoto na v0.1, então a assinatura e a recusa de catálogo antigo, exigidas pela especificação para catálogo remoto, ainda não existem no código.

**Por quê:** com um jogo, receita nova pode sair junto com versão nova do programa, já protegida pelo hash do release. Um catálogo remoto pede uma chave de assinatura que só o dono pode guardar.

**Quando mudar:** antes de aceitar qualquer receita vinda da rede, implementar assinatura e recusa de versão menor, com testes.
