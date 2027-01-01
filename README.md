# SofaCoop

Launcher de Windows que instala e abre mods de **coop local na mesma tela**.

**Estado:** versão de teste. Nenhum jogo foi confirmado ainda com duas pessoas e controles de verdade. O que já funciona está em [docs/PROGRESS.md](docs/PROGRESS.md).

## Baixar

1. Baixe o [SofaCoop-0.1.0.zip](https://github.com/amrl-writer/sofacoop/releases/download/v0.1.0/SofaCoop-0.1.0.zip), extraia e abra o `SofaCoop.exe`. Precisa de Windows 10 ou 11 de 64 bits.
2. Comece pelo PEAK: é preciso ter o jogo na Steam e dois controles.

O programa ainda não tem assinatura digital, então o Windows pode avisar que não conhece o autor. Os hashes estão em `SHA256SUMS`, na [página da versão](https://github.com/amrl-writer/sofacoop/releases/tag/v0.1.0). Se o antivírus acusar algo, não abra e [avise](https://github.com/amrl-writer/sofacoop/issues).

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
