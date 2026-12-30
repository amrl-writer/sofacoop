# Código de terceiros dentro do programa

| Projeto | Uso | Licença |
|---|---|---|
| [Couchlink](https://github.com/cranebeaker/couchlink) | DLL que separa os aparelhos de cada cópia (ADR 0018) | [MIT](third_party/couchlink-hook/LICENSE) |
| [MinHook](https://github.com/TsudaKageyu/minhook), com o Hacker Disassembler Engine | Dentro da mesma DLL | [BSD-2-Clause](third_party/couchlink-hook/third_party/minhook/LICENSE.txt) |
| [ProtoInput](https://github.com/SplitScreen-Me/splitscreenme-protoInput) | Ideias seguidas pela DLL | [MIT](third_party/couchlink-hook/THIRD_PARTY.md) |
| [SharpCompress](https://github.com/adamhathcock/sharpcompress) | Abre os pacotes 7z (ADR 0019) | MIT |

O programa publicado precisa ir acompanhado destes textos. Os pacotes do .NET estão em `Directory.Packages.props`.
