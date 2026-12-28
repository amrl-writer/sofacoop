# SofaCoop: especificação e prompt para o Claude Code

Launcher de Windows que instala e abre mods de **coop local na mesma tela**. A pessoa aponta a pasta do jogo e o launcher faz o resto.

"SofaCoop" é nome provisório.

---

## 1. Como usar este arquivo

1. Crie uma pasta vazia, por exemplo `C:\dev\sofacoop`, e coloque este arquivo dentro dela.
2. Abra o Claude Code nessa pasta.
3. Cole o prompt abaixo. É o único que você precisa escrever.

```text
Leia SOFACOOP.md inteiro. Ele é a especificação deste projeto e vale mais que suas suposições.

Execute o ciclo da seção 12, fase por fase, sem me pedir para continuar entre elas.
Registre o estado em docs/PROGRESS.md, para que uma sessão nova retome do ponto certo.

Pare e me chame só nos casos da seção 13. Fora deles, decida, registre a decisão
em docs/adr/ e siga.

Nunca diga que algo funciona sem ter rodado. Separe sempre "testado" de "não testado".

Comece agora pela Fase 0.
```

Para retomar em outra sessão:

```text
Leia SOFACOOP.md e docs/PROGRESS.md e continue o ciclo de onde parou.
```

---

## 2. Produto

**Problema.** Instalar mod de coop local hoje exige achar o mod, baixar dependências, copiar arquivos para a pasta certa, editar configuração e torcer para uma atualização não quebrar tudo. O Nucleus Co-op resolve parte disso, mas a experiência de uso é ruim.

**Fluxo principal**

1. O launcher encontra as bibliotecas da Steam sozinho, ou a pessoa aponta a pasta do executável.
2. Reconhece o jogo e a versão instalada.
3. Mostra o que será baixado, de onde e quem é o autor.
4. Faz backup, baixa, verifica, instala e configura.
5. Oferece dois botões: **Jogar em coop** e **Voltar ao original**.

**Requisitos de experiência**

- Interface em português (pt-BR), com textos preparados para tradução.
- Navegável do início ao fim só com controle, e legível a 3 metros, numa TV.
- Nada de terminal ou edição manual de arquivo.
- Todo erro diz o que aconteceu e o que fazer em seguida.

**Fora do escopo da v1:** coop online, loja de mods genérica, criação de mods, Linux e Mac.

---

## 3. Jogos da v1

Pesquisa feita em 28/12/2026. **Reconfirme cada item antes de escrever a receita**, porque versões mudam. Os App IDs marcados com * não foram conferidos.

| Jogo | App ID | Caminho | Situação |
|---|---|---|---|
| PEAK | 3527290 | Mod nativo de tela dividida, 2 a 4 jogadores | **Primeiro alvo** |
| Elden Ring | 1245620 | A: mod nativo Two Fingers. B: Seamless Co-op em duas instâncias | A não confirmado para download |
| Dark Souls III | 374320* | Seamless Co-op em duas instâncias | Exige a pesquisa da Fase 4 |
| Dark Souls Remastered | 570940* | Seamless Co-op em duas instâncias | Exige a pesquisa da Fase 4 |

### PEAK

- Mod: https://thunderstore.io/c/peak/p/LeFinnaBust/PEAK_Local_Split_Screen/ (1.1.0 na data da pesquisa).
- Dependência: https://thunderstore.io/c/peak/p/BepInEx/BepInExPack_PEAK/ (5.4.75301).
- No BepInExPack, vai para a raiz do jogo o **conteúdo** da pasta `BepInExPack`, não a pasta em si.
- Jogadores entram apertando A, cada um no seu controle.
- Conflita com outros mods de multiplayer local.
- Existe também um instalador próprio do autor, que altera arquivos em `PEAK_Data`. Se ele já tiver sido usado, detecte e peça a remoção antes, senão o mod carrega duas vezes.
- Não encontrei licença declarada. Baixe sempre da origem e nunca redistribua.

### Elden Ring

- **Opção A, preferida:** Two Fingers Mod, que anuncia uma cópia do jogo e até 4 jogadores. https://ko-fi.com/twofingersmod e https://youtu.be/TjrTqN-Hlws
  - **Atenção:** não achei link de download, e um catálogo de mods o cita numa "watchlist". Pode não ter sido lançado. Verifique na Fase 4.
  - Se existir download público, vira a receita principal.
- **Opção B:** Seamless Co-op, de LukeYui. https://github.com/LukeYui/EldenRingSeamlessCoopRelease/releases (v2.0.1, para o jogo 1.17, na data da pesquisa). É um mod online, então jogar na mesma tela exige duas instâncias do jogo.

### Dark Souls

- Seamless Co-op de DSR: https://www.nexusmods.com/darksoulsremastered/mods/899
- Seamless Co-op de DS3: Nexus Mods, mesmo autor.
- Referência técnica de duas instâncias de DS3, em Linux: https://github.com/DaughterOfMars/ds3-seamless-splitscreen

### Próximos candidatos

Raft (https://www.nexusmods.com/raft/mods/141) e Halo: Campaign Evolved (https://www.nexusmods.com/halocampaignevolved/mods/53), ambos com mod nativo.

---

## 4. Stack

| Item | Escolha | Motivo |
|---|---|---|
| Linguagem | C# no .NET LTS atual | Bom acesso a Windows, processos e janelas |
| Interface | Avalonia | Visual próprio e testes sem abrir janela |
| Controle | XInput, atrás de uma interface | Dá para trocar por SDL depois |
| Testes | xUnit | Padrão da plataforma |
| Distribuição | `.exe` único, self-contained, win-x64 | Sem instalar .NET |

Dependência nova só entra com justificativa, licença compatível e manutenção ativa. Se trocar algum item da tabela, registre num ADR.

---

## 5. Arquitetura

```text
src/
  SofaCoop.Core/       regras puras: receitas, plano de instalação, versões
  SofaCoop.Platform/   Windows: Steam, processos, arquivos, credenciais
  SofaCoop.Sources/    GitHub, Thunderstore, Nexus
  SofaCoop.App/        interface Avalonia
tests/
  SofaCoop.Core.Tests/
  SofaCoop.Integration.Tests/   usa pastas de jogo falsas
catalog/
  schema/recipe.schema.json
  recipes/*.json
docs/
  adr/  PROGRESS.md  THREAT_MODEL.md  TESTE_NO_PC.md
```

`Core` não acessa disco, rede nem Windows diretamente. Isso permite testar a lógica inteira sem ter os jogos.

### Receita: dados, nunca código

Cada jogo é um JSON validado por schema. **Receita não executa script, comando nem expressão.** As operações permitidas são uma lista fechada:

`extract`, `copy`, `writeIni`, `writeJson`, `requireFile`, `conflictFile`, `backupPath`

Exemplo ilustrativo. O hash e a lista de versões são preenchidos na curadoria:

```json
{
  "schemaVersion": 1,
  "id": "peak-local-split-screen",
  "game": { "name": "PEAK", "steamAppId": 3527290, "executable": "PEAK.exe" },
  "mode": "native-splitscreen",
  "players": { "min": 2, "max": 4 },
  "testedGameBuilds": [],
  "status": "experimental",
  "packages": [
    {
      "id": "bepinex",
      "source": "thunderstore",
      "ref": "BepInEx/BepInExPack_PEAK/5.4.75301",
      "sha256": "PREENCHER_NA_CURADORIA",
      "install": [{ "op": "extract", "from": "BepInExPack/", "to": "." }]
    }
  ]
}
```

O nome do executável e os caminhos precisam ser confirmados no pacote real.

**Status de receita:** `experimental` (nunca testada num jogo real), `verified` (testada, com data e build), `broken` (bloqueada, com motivo). Só uma pessoa jogando promove para `verified`.

### Instalação transacional

1. Montar o plano e mostrar.
2. Verificar espaço, permissões, jogo fechado e conflitos.
3. Baixar para uma pasta temporária e conferir o hash.
4. Fazer backup do que será sobrescrito, além dos saves.
5. Gravar um diário de operações **antes** de cada mudança.
6. Aplicar. Se falhar, desfazer tudo.
7. Ao abrir de novo depois de uma queda de energia, detectar o diário incompleto e recuperar.

**Voltar ao original** remove só o que o launcher instalou e restaura o backup. Arquivo que a pessoa alterou depois da instalação nunca é apagado em silêncio.

### Atualização do jogo

Se a build mudou desde o último teste, avise antes de abrir. Ofereça tentar assim mesmo, procurar mod atualizado ou voltar ao original.

---

## 6. Fontes de download

| Fonte | Comportamento |
|---|---|
| GitHub Releases | Automático |
| Thunderstore | Automático |
| Nexus, conta Premium | Automático, pela API oficial e com a chave da pessoa |
| Nexus, conta grátis | Abre a página do arquivo; a pessoa baixa; o launcher reconhece o arquivo pelo hash e continua |

Regras do Nexus:

- Leia https://help.nexusmods.com/article/114-api-acceptable-use-policy antes de implementar.
- Chave pessoal serve para teste e uso próprio. **Versão pública exige registrar o app no Nexus.**
- Envie nome e versão do aplicativo em toda requisição.
- É proibido automatizar cliques, raspar páginas ou contornar a espera da conta grátis.

---

## 7. Segurança: obrigatório

O programa baixa DLLs de terceiros e grava na pasta de jogos. Trate todo download e toda receita como hostil.

**Downloads**
- Só HTTPS, com lista fechada de domínios, inclusive depois de redirecionamento.
- SHA-256 obrigatório e fixado na receita. Se não bater, aborta. Não existe botão "continuar assim mesmo".
- Limites de tamanho e tempo.

**Extração e escrita**
- Bloquear path traversal (zip slip), caminho absoluto, UNC, nome reservado do Windows e fluxo alternativo (ADS).
- Bloquear zip bomb com limite de tamanho total, quantidade de arquivos e taxa de compressão.
- Resolver o caminho final e confirmar que está dentro da pasta do jogo. Recusar links simbólicos e junctions.

**Catálogo remoto**
- Assinado com chave assimétrica e verificado no cliente com a chave pública embutida.
- Recusar catálogo mais antigo que o já instalado.
- Chave privada nunca entra no repositório nem no log.

**Privilégios e processos**
- Roda como usuário comum. Se a pasta exigir administrador, explique; nunca eleve o programa inteiro.
- Processos abertos com lista de argumentos, nunca por concatenação em shell.
- Nunca desativar antivírus, SmartScreen ou UAC, nem criar exclusão no Defender.

**Dados**
- Chave do Nexus no Gerenciador de Credenciais do Windows.
- Sem telemetria. Relatório de diagnóstico só é gerado a pedido, sem nome de usuário, chave ou caminho pessoal.

**Limites do projeto**
- Exige cópia legítima. Não inclui nem baixa crack ou arquivo de jogo, e não remove DRM.
- Não burla anti-cheat para entrar em servidor oficial. Modo coop usa o iniciador do próprio mod, fora do matchmaking oficial.
- Não redistribui mods. Baixa da origem, com crédito e link do autor.

Escreva `docs/THREAT_MODEL.md` na Fase 0 e atualize a cada fase. Cada item acima precisa de ao menos um teste automático, quando for testável.

---

## 8. Jogos com duas instâncias

Afeta Dark Souls e a opção B do Elden Ring. **Não implemente antes da pesquisa da Fase 4.**

Perguntas que a pesquisa precisa responder, com evidência:

1. O Two Fingers já tem download público?
2. O Nucleus Co-op pode ser controlado por linha de comando ou arquivo, sem mostrar a interface dele? Qual a licença? Repositório: https://github.com/SplitScreen-Me/splitscreenme-nucleus
3. Como cada handler resolve a trava de instância única, os saves separados, a entrada por controle e a conexão entre as cópias?
4. O handler usa emulador de Steam ou altera o DRM?

Opções a comparar num ADR:

| Opção | A favor | Contra |
|---|---|---|
| Nucleus por baixo, sem a interface dele | Aproveita centenas de handlers | Depende de terceiro e pode não aceitar controle externo |
| Orquestrador próprio | Experiência sob controle | Trabalho grande e frágil por jogo |
| Só mods nativos | Simples e estável | Dark Souls fica de fora por enquanto |

Se o único caminho viável remover DRM ou depender de emulador de Steam, pare e apresente o problema (seção 13).

Avise sobre o peso: duas instâncias quase dobram o uso de VRAM e RAM. Meça a máquina e alerte antes de instalar.

---

## 9. GitHub

**Repositório**
- Conta `amrl-writer`, repositório `sofacoop`, **privado** até o dono autorizar abrir.
- O dono não quer o nome real no GitHub. Configure `user.name` como `amrl-writer` e o e-mail `noreply` da conta **só neste repositório**, antes do primeiro commit. Confira autor, licença, README e metadados do executável.
- Licença sugerida: MIT. Confirme a compatibilidade das dependências.

**Fluxo**
- `main` protegida; trabalho em branch curta com pull request.
- Conventional Commits, commits pequenos e com testes.
- SemVer e `CHANGELOG.md` no formato Keep a Changelog.
- Se o plano da conta não permitir proteger branch em repositório privado, registre isso e siga o mesmo fluxo por disciplina.

**Arquivos:** `README.md`, `LICENSE`, `SECURITY.md`, `CONTRIBUTING.md`, `CHANGELOG.md`, `CLAUDE.md`, `.editorconfig`, `.gitignore`, `.gitattributes`, modelos de issue e de pull request. O modelo de receita nova pede link, autor, versão, build do jogo e prova de teste.

**GitHub Actions**
- `ci.yml`: formatação, build com avisos como erro, testes, validação das receitas pelo schema.
- `security.yml`: CodeQL, auditoria de dependências e busca de segredos. Onde o plano não oferecer um recurso, use alternativa gratuita.
- `release.yml`: disparado por tag; gera `.exe`, `SHA256SUMS`, SBOM e atestado de procedência, se disponível.
- `catalog-watch.yml`: semanal; detecta versão nova ou link quebrado e abre issue. **Nunca atualiza hash nem publica receita sozinho.**
- Actions de terceiros fixadas por SHA, `permissions` mínimas por job e nenhum segredo exposto a pull request de fork.

**Assinatura do executável.** Sem certificado, o SmartScreen vai alertar. Documente com honestidade no README e ensine a conferir o hash. Não ensine a desligar a proteção.

---

## 10. Qualidade

- Nullable ativado e avisos como erro.
- Cobertura mínima de 85% em `Core`. Instalação, desfazer e extração com todos os caminhos de falha testados.
- Teste de integração com jogo falso: instalar, abrir, desinstalar e comparar a pasta com o estado inicial, **byte a byte**.
- Teste que interrompe a instalação em cada passo e confirma a recuperação.
- Zips maliciosos como material de teste, gerados pelo próprio teste.
- Sem `TODO` solto, código morto, `catch` vazio ou dado falso apresentado como real.
- Logs locais, com rotação.

---

## 11. Design

- Tema escuro, com a capa do jogo em destaque e uma ação principal por tela.
- Foco do controle sempre visível. A confirma, B volta.
- Texto mínimo de 24 px em 1080p no modo TV.
- Telas: biblioteca, jogo, plano de instalação, progresso, controles conectados, erro e configurações.
- Textos curtos e diretos. Nada de frase de marketing.
- Identidade própria, sem logo ou personagem dos jogos na marca do launcher. Não versionar capas; buscar as que já estão no cache local da Steam.

---

## 12. Ciclo de trabalho

Em cada fase, repita até cumprir o critério de saída:

1. Ler `docs/PROGRESS.md`.
2. Escolher a menor tarefa que avança a fase.
3. Escrever o teste, implementar e rodar tudo.
4. Revisar o próprio diff procurando falha de segurança, caso não coberto e complexidade sem uso.
5. Corrigir, abrir o pull request, esperar o CI passar e fazer o merge.
6. Atualizar `docs/PROGRESS.md` e o changelog.

Se a mesma abordagem falhar três vezes, pare de insistir, registre o que aprendeu e tente outra.

| Fase | Entrega | Critério de saída |
|---|---|---|
| 0. Fundação | Repositório, CI, `CLAUDE.md`, ADRs, modelo de ameaças | CI verde e autor dos commits correto |
| 1. Motor | Schema, plano, download, backup, instalar, desfazer | Testes das seções 7 e 10 passando com jogo falso |
| 2. PEAK | Detecção da Steam, receita, abrir o jogo | Instala e desfaz sobre o pacote real; receita `experimental` |
| 3. Interface | Telas completas com controle | Fluxo inteiro sem mouse, com capturas em 1080p |
| 4. Pesquisa Souls | Respostas e ADR da seção 8 | Decisão com evidência e protótipo mínimo |
| 5. Souls | Elden Ring, depois DS3 e DSR | Receitas `experimental` ou bloqueio documentado |
| 6. Lançamento | Release `v0.1.0`, README e guia de teste | `.exe` gerado pelo CI, com hash |

O computador de desenvolvimento pode não ter os jogos. Nesse caso, termine tudo que dá para testar sem eles e escreva `docs/TESTE_NO_PC.md`: no máximo 10 passos por jogo, com o resultado esperado em cada um. O botão "Copiar diagnóstico" deve gerar tudo que você precisa para corrigir à distância.

---

## 13. Quando parar e chamar o dono

- Login: `gh auth login`, Nexus ou Steam. Nunca peça senha ou chave no chat.
- Tornar o repositório público ou publicar o primeiro release.
- Gastar dinheiro, como em certificado de assinatura.
- Testar num jogo real, com controles na mão.
- Dark Souls ou Elden Ring só serem viáveis com remoção de DRM ou emulador de Steam.
- Apagar ou alterar algo fora da pasta do projeto que não tenha backup.

Ao chamar, traga: o que falta, sua recomendação e **uma** pergunta.

---

## 14. Pronto significa

- [ ] CI verde e nenhum alerta alto de segurança aberto.
- [ ] Instalar e voltar ao original devolve a pasta idêntica ao início.
- [ ] Queda no meio da instalação é recuperada.
- [ ] Fluxo completo só com controle.
- [ ] PEAK jogado por duas pessoas na mesma tela, confirmado pelo dono.
- [ ] Elden Ring e Dark Souls funcionando, ou com o motivo do bloqueio documentado.
- [ ] README permite que outra pessoa instale sem ajuda.
- [ ] Nenhum nome real, segredo, mod ou arquivo de jogo no histórico do Git.
