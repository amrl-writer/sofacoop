# ADR 0007: Elden Ring e Dark Souls

**Status:** decidido pelo dono em 2026-12-28, contra a recomendação original.

## Decisão

O dono aceita emulador de Steam, **desde que ninguém precise configurar nada à mão**. Os limites que continuam:

- Só para jogo que a pessoa tem.
- O launcher não remove DRM e não usa crack. Isso exclui o Steamless e a `winmm.dll` "Online-Fix.Me", e portanto os handlers do Nucleus para DS3 e DSR como estão.
- Mod de tela dividida dentro de uma cópia só continua tendo preferência.

**Candidato:** Dark Souls III, pelo caminho do [ds3-seamless-splitscreen](https://github.com/DaughterOfMars/ds3-seamless-splitscreen), que não toca no DRM. Ele só roda em Linux: falta provar no Windows, com o jogo instalado. Nada disso foi construído ainda. A regra que protege `steam_api*.dll` no planejador só muda junto com esse protótipo, em ADR próprio.

## O que a pesquisa achou

Fontes lidas em 2026-12-28. Nada foi executado, e nenhum desses jogos está instalado aqui.

**1. O Two Fingers já tem download público?** Não encontramos. O [vídeo do autor](https://www.youtube.com/watch?v=TjrTqN-Hlws), de 2026-10-31, diz no título "mod in development", e a descrição só aponta para o Ko-fi. O Ko-fi recusou leitura automática, então **falta conferir a página num navegador**.

**2. Dá para controlar o Nucleus sem a interface dele?** Não achamos como. No [código](https://github.com/SplitScreen-Me/splitscreenme-nucleus) (commit `3d22c0e`), o primeiro argumento só deixa um jogo selecionado na janela principal (`MainForm.cs:227`, `UI_Functions.cs:103`). Não inicia a partida, e a documentação lida não cita linha de comando. Licença GPL-3.0.

**3 e 4. Como os handlers resolvem cada ponto, e usam emulador de Steam ou mexem no DRM?**

| | Elden Ring v41 | Dark Souls III v11 | Dark Souls Remastered v10 |
|---|---|---|---|
| Instância única | Fecha `SekiroMutex` | Fecha `DarkSoulsIIIMutex` | Fecha mutex por nome parcial |
| Cópias | Links simbólicos por jogador | Links simbólicos por jogador | Links simbólicos por jogador |
| Controle | Gancho XInput do ProtoInput | XInputPlus | XInputPlus |
| Conexão entre cópias | Seamless Co-op | Seamless Co-op | Seamless Co-op |
| **Emulador de Steam** | **Sim**: `UseGoldberg = true` | **Sim**: `steamclient64.dll` do gbe_fork | **Sim**: `steamclient64.dll` do gbe_fork |
| **DRM** | Nenhuma remoção vista no script | **Remove**: `SteamlessPatch` no executável | Nenhum Steamless no script |
| **Crack** | Não visto | **`winmm.dll` com a marca "Online-Fix.Me"** | **`winmm.dll` com a marca "Online-Fix.Me"** |

Saves separados: os handlers dão um Steam ID diferente a cada jogador, e os três apontam para pastas de perfil do Nucleus. O comportamento real não foi testado.

A alternativa pública para DS3 que não toca no DRM, [ds3-seamless-splitscreen](https://github.com/DaughterOfMars/ds3-seamless-splitscreen), só roda em Linux e **também usa o Goldberg** na conexão entre as cópias.

SHA-256 dos pacotes lidos, para repetir a conferência:
- Elden Ring `001f6b4b65ee737601c7d0f1708db79db5df77e8a482ca7cf4a62f3a8f0d4c80`
- DS3 `ea3e16658ac86c6cbde60af1d52179ae581f8c9462b7540a293d4565a3efaa1f`
- DSR `647d228e3f4e0c006a3fcbde463f1fd5a06aa202f7e2b730f9aadccb8eaf807c`

Só soubemos do conteúdo depois de baixar. Os arquivos foram lidos sem extrair nem executar e apagados em seguida.

## Opções

| Opção | Situação |
|---|---|
| Nucleus por baixo | Sem controle externo encontrado, e os três handlers usam emulador de Steam |
| Orquestrador próprio | Trava, saves e controle têm solução conhecida. A conexão entre cópias, em todo caminho que achamos, passa por emulador de Steam |
| **Só mods nativos** | Respeita todas as regras. Elden Ring espera o Two Fingers, e Dark Souls fica de fora |

## Recomendação original (não seguida)

Só mods nativos. Elden Ring, DS3 e DSR aparecem como "Ainda não disponível", com o motivo na tela. O Elden Ring volta à pauta quando o Two Fingers tiver download público.

## Não pesquisado

Duas contas Steam, cada uma com sua cópia do jogo, em duas sessões do Windows no mesmo PC. Não usaria emulador, mas não sabemos se funciona.

## Protótipo

Não foi feito. Um protótipo de duas instâncias dependeria do emulador de Steam, que é justamente o que está em decisão.

## Nexus

A [política da API](https://help.nexusmods.com/article/114-api-acceptable-use-policy) exige registrar o programa antes do uso público e não aceita chave pessoal em aplicativo público. Com só mods nativos, a v0.1 não precisa do Nexus.
