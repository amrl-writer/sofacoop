# ADR 0001: stack

**Status:** aceito em 2026-12-28

.NET 10, Avalonia 12, xUnit v3 e XInput, como na especificação. O .NET 10 é o LTS atual (suporte até 2028-11-14); o 11 é STS.

- **xUnit 3.2.2, não 4.x:** `Avalonia.Headless.XUnit` 12.2.2 exige `>=3.2.2, <4.0.0`.
- **NJsonSchema (MIT) para validar receitas, só nos testes.** `JsonSchema.Net` foi recusado: a versão atual usa um EULA próprio.
- **No aplicativo, a receita é lida por tipos fechados** com `System.Text.Json`, que recusa campo desconhecido. O schema serve a quem escreve receitas e ao CI.
- Versões de pacotes centralizadas e travadas por lock file.
