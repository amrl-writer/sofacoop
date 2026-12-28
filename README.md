# SofaCoop

Launcher de Windows que instala e abre mods de **coop local na mesma tela**.

**Estado:** em desenvolvimento. Ainda não há versão para baixar. O que já funciona está em [docs/PROGRESS.md](docs/PROGRESS.md).

## Desenvolver

Precisa do SDK do .NET 10.

```powershell
dotnet build -c Release
dotnet test tests/SofaCoop.Core.Tests -c Release -p:CollectCoverage=true
dotnet test tests/SofaCoop.Integration.Tests -c Release
dotnet test tests/SofaCoop.App.Tests -c Release
```

## Limites

- Exige cópia legítima do jogo. Não remove DRM nem burla anti-cheat.
- Não redistribui mods: baixa da origem, com crédito e link do autor.
- Não envia telemetria.

Licença [MIT](LICENSE).
