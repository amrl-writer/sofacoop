# SofaCoop

`SOFACOOP.md` é a especificação e vale mais que suposições. `docs/PROGRESS.md` diz onde o trabalho parou. Leia os dois antes de começar e atualize o segundo ao terminar.

## Comandos

```powershell
dotnet build -c Release
dotnet test tests/SofaCoop.Core.Tests -c Release -p:CollectCoverage=true
dotnet test tests/SofaCoop.Integration.Tests -c Release
dotnet format --verify-no-changes
```

## Regras que não mudam

- `Core` não acessa disco, rede nem Windows.
- Receita é dado. Operação nova exige ADR e teste de abuso.
- Caminho de receita ou zip só chega ao disco como `SafeRelativePath`.
- Hash não confere: aborta. Sem opção de continuar.
- Todo texto da interface fica nos recursos de tradução.
- Separe "testado" de "não testado". Só uma pessoa jogando promove receita para `verified`.
- Autor dos commits: `amrl-writer`, e-mail `noreply`. Nenhum nome real, caminho pessoal, mod ou arquivo de jogo no repositório.
- Branch curta, pull request, CI verde, merge com `gh pr merge --squash --delete-branch --author-email 332060531+amrl-writer@users.noreply.github.com`. Sem essa opção o GitHub grava o e-mail pessoal da conta (ADR 0003).
