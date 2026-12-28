# ADR 0003: segurança no GitHub enquanto o repositório é privado

**Status:** aceito em 2026-12-28

- **CodeQL** exige repositório público ou plano pago. O job existe, mas só roda quando o repositório for público. Até lá valem os analisadores de segurança do .NET no nível máximo (`AnalysisModeSecurity=All`), com aviso como erro.
- **Segredos:** gitleaks, com versão e hash fixos, sobre todo o histórico.
- **Dependências:** `NuGetAudit` em todas as dependências, inclusive transitivas. Vulnerabilidade conhecida quebra o build.
- **Proteção da `main`:** a API respondeu 403 ("Upgrade to GitHub Pro or make this repository public"). Até lá, o fluxo de pull request com CI verde vale por disciplina. **Ao abrir o repositório, ligar a proteção.**
- **E-mail nos merges:** ao fazer o merge, o GitHub assina o commit com o e-mail principal da conta, que é pessoal, e recusa o `noreply` em `--author-email`. Por isso o merge é local, por fast-forward, depois do CI verde. **Antes de abrir o repositório:** ligar "Keep my email addresses private" na conta e conferir as referências `refs/pull/*/merge`.
