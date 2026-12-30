# ADR 0004: instalação transacional

**Status:** aceito em 2026-12-28

A especificação pede um diário gravado antes de cada mudança. Em vez de uma linha por mudança, gravamos **um diário completo antes da primeira**: a lista de arquivos com o hash novo, o hash original e o backup.

Desfazer compara o conteúdo atual de cada arquivo com esses hashes. Por isso não depende de saber em que ponto parou e pode ser repetido se cair de novo.

- Estado e backups ficam fora da pasta do jogo, para ela voltar idêntica.
- Cada arquivo é gravado ao lado do destino e trocado de uma vez.
- **Arquivo que mudou depois da instalação** fica onde está, ou vai para uma pasta do launcher se a pessoa preferir. Isso inclui o que o mod gera ao rodar, como logs e configurações. Nunca é apagado.
- Backup de save é só cópia. Sozinho, o launcher nunca grava por cima de um save com conteúdo. As exceções estão no ADR 0015: save que **sumiu** ou ficou **sem conteúdo**, e troca pedida pela pessoa.
