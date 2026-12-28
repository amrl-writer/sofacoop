# Modelo de ameaças

**O que protegemos:** o computador e os saves da pessoa, a pasta do jogo e a chave do Nexus.

**De quem desconfiamos:** pacote de mod, resposta de rede, catálogo remoto, receita, e o conteúdo da pasta do jogo.

**Fora do alcance:** um mod com hash correto roda com os poderes da pessoa. O hash prova que é o arquivo que a curadoria viu, não que ele é inofensivo. A interface precisa mostrar autor e origem antes de instalar.

| # | Ameaça | Defesa | Teste | Estado |
|---|---|---|---|---|
| 1 | Zip slip, caminho absoluto, UNC, nome reservado, ADS | `SafeRelativePath` | `SafeRelativePathTests` | Caminho pronto; extração na Fase 1 |
| 2 | Zip bomb | Limite de total, quantidade e taxa | | Fase 1 |
| 3 | Link simbólico ou junction desviando a escrita | Resolver o destino e recusar | | Fase 1 |
| 4 | Download trocado | SHA-256 fixo na receita, sem opção de ignorar | | Fase 1 |
| 5 | Redirecionamento para fora ou para HTTP | Lista fechada, conferida a cada salto | | Fase 1 |
| 6 | Download sem fim | Limite de tamanho e tempo | | Fase 1 |
| 7 | Receita maliciosa | Operações fechadas, campo desconhecido recusado | | Fase 1 |
| 8 | Queda no meio da instalação | Diário gravado antes de cada mudança | | Fase 1 |
| 9 | Perda de arquivo alterado pela pessoa | Comparação de hash antes de remover | | Fase 1 |
| 10 | Catálogo remoto falso ou antigo | Assinatura e recusa de versão menor | | Fase 2 |
| 11 | Injeção em linha de comando | Lista de argumentos, sem shell | | Fase 2 |
| 12 | Vazamento da chave do Nexus | Gerenciador de Credenciais; nunca em log | | Quando houver fonte Nexus |
| 13 | Dados pessoais no diagnóstico | Filtro de usuário, caminho e chave | | Fase 3 |
| 14 | Action de terceiro comprometida | SHA fixo, permissões mínimas | Revisão | Ativo |
| 15 | Segredo ou nome real no Git | gitleaks e checagem de autor no CI | `security.yml` | Ativo |
