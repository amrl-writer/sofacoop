# ADR 0003: segurança no GitHub enquanto o repositório é privado

**Status:** aceito em 2026-12-28

- **CodeQL** exige repositório público ou plano pago. O job existe, mas só roda quando o repositório for público. Até lá valem os analisadores de segurança do .NET no nível máximo (`AnalysisModeSecurity=All`), com aviso como erro.
- **Segredos:** gitleaks, com versão e hash fixos, sobre todo o histórico.
- **Dependências:** `NuGetAudit` em todas as dependências, inclusive transitivas. Vulnerabilidade conhecida quebra o build.
