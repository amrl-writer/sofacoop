# Modelo de ameaças

**O que protegemos:** o computador e os saves da pessoa, a pasta do jogo e a chave do Nexus.

**De quem desconfiamos:** pacote de mod, resposta de rede, catálogo remoto, receita, e o conteúdo da pasta do jogo.

**Fora do alcance:** um mod com hash correto roda com os poderes da pessoa. O hash prova que é o arquivo que a curadoria viu, não que ele é inofensivo. A interface precisa mostrar autor e origem antes de instalar.

| # | Ameaça | Defesa | Teste | Estado |
|---|---|---|---|---|
| 1 | Zip slip, caminho absoluto, UNC, nome reservado, ADS | `SafeRelativePath` | `SafeRelativePathTests`, `ZipPackageTests` | Testado |
| 2 | Zip bomb | `ArchivePolicy` antes de extrair; leitura limitada ao tamanho declarado | `ArchivePolicyTests`, `ZipPackageTests` | Testado |
| 3 | Link simbólico ou junction desviando a escrita | `GameFolder.Resolve`, repetido antes de cada gravação | `InstallerTests` (junction), `ZipPackageTests` (link no zip) | Testado |
| 4 | Download trocado | SHA-256 fixo na receita; o arquivo fica travado entre conferir e extrair | `PackageDownloaderTests`, `ZipPackageTests` | Testado |
| 5 | Redirecionamento para fora ou para HTTP | Lista fechada, conferida a cada salto | `PackageDownloaderTests` | Testado |
| 6 | Download sem fim | Tamanho exato da receita e tempo máximo | `PackageDownloaderTests` | Testado |
| 7 | Receita maliciosa | Operações fechadas; campo desconhecido ou repetido recusado; endereço montado pelo código | `RecipeReaderTests` | Testado |
| 8 | Queda no meio da instalação | Diário completo antes da primeira mudança | `InstallerTests`, com queda em cada passo, inclusive na volta e na recuperação | Testado |
| 9 | Perda de arquivo alterado pela pessoa | Comparação de hash; o que mudou fica ou é guardado | `InstallerTests` | Testado |
| 10 | Catálogo remoto falso ou antigo | Assinatura e recusa de versão menor | | Não há catálogo remoto (ADR 0006) |
| 11 | Injeção em linha de comando | Lista de argumentos, sem shell; iniciador de mod só abre com o hash instalado; argumentos de receita só com campos de lista fechada | `SteamTests`, `LaunchTests` | Testado |
| 12 | Vazamento da chave do Nexus | O programa não pede nem usa chave: a pessoa baixa pelo site (ADR 0019) | | Não se aplica |
| 13 | Dados pessoais no diagnóstico | `Redactor`; montado só a pedido | `DiagnosticsTests`, `FlowTests` | Testado |
| 14 | Action de terceiro comprometida | SHA fixo, permissões mínimas | Revisão | Ativo |
| 15 | Segredo ou nome real no Git | gitleaks e checagem de autor no CI | `security.yml` | Ativo |
| 16 | Registro local adulterado apontando para fora do jogo | Caminhos do registro passam pela mesma validação | `InstallerTests` | Testado |
| 17 | Receita trocando a biblioteca da Steam ou o executável | Destinos protegidos no planejador | `InstallPlannerTests` | Testado |
| 18 | Programa avulso trocando arquivo de jogo | Pasta própria do launcher; só abre o próprio executável, com o hash instalado | `LaunchTests`, `SearchTests` | Testado |
| 19 | Vazamento do código da Photon | Fica só em `settings.json`; fora do registro e do diagnóstico; a área de transferência só é lida a pedido | `SearchTests` | Testado |
| 20 | Instalador do ViGEmBus trocado antes de virar administrador | SHA-256 fixo, conferido de novo com o arquivo travado até o fim; a permissão é a do Windows | `JoyConPlatformTests`, `JoyConScreenTests` | Testado sem instalar de verdade |
| 21 | Joy-Con de outra pessoa entrar sozinho | Novo só com a tela aberta e SYNC; conhecido só pelo endereço dele | `JoyConTests` | Testado com controle falso |
| 22 | Cópia do jogo aberta sem isolamento, com o aparelho de um mexendo na tela do outro | Pergunta a cada cópia, e tudo fecha sem um sim completo (ADR 0018) | `IsolationTests` | Testado com programa falso |
| 23 | DLL de isolamento trocada ou adulterada | Compilada no nosso CI de um commit fixo, embutida no programa; na pasta do jogo só durante a partida | `IsolationTests` | Parcial: a DLL na pasta não é travada |
| 24 | Receita usando a pasta por pessoa para mexer no jogo de verdade ou em outra pasta | Links apagados antes de gravar; jogo da Steam conferido depois da partida, porque o próprio jogo pode escrever num link; só configuração, por `SafeRelativePath`; campos de lista fechada (ADR 0019) | `GameCopiesTests`, `CopySetupTests` | Testado, também no Dark Souls III |
| 25 | Trava de outro programa ser solta | Só no processo que o launcher abriu, e só com o nome da receita | `SteamTests` | Testado |
| 26 | Receita usando o teste automático para apertar botões no save de verdade, passar opções perigosas ao jogo ou se dar por aprovada | Com uma cópia por pessoa, pastas de usuário só do teste. No teste que vem no mod, o save de antes volta inteiro. Só botões de menu; opções da mesma lista fechada; resultado preso ao jogo, ao mod, à receita e à versão do launcher; vazamento desfaz a instalação. O texto que o mod precisa dizer é conferido só na revisão da receita (ADR 0020) | `SelfTestTests`, `ScreenTestTests`, `SelfTestScreenTests` | Testado, também no PEAK e no Dark Souls III |

**Risco aceito:** entre conferir que não há link e gravar, outro programa da mesma pessoa poderia criar um. Quem já roda com os poderes dela não ganha nada com isso.
