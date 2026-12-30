# ADR 0018: isolamento com a peça do Couchlink

- **Data:** 2026-12-30
- **Situação:** aceita pelo dono

## Contexto
O ADR 0017 exige que o aparelho de um não mexa na tela do outro. O protótipo do Dark Souls III mudava a memória do jogo por fora, com endereços daquela versão. Não serve para outros jogos nem para um programa pronto.

## Decisão
- Usar a pasta `hook/` do [Couchlink](https://github.com/cranebeaker/couchlink), licença MIT, no commit `468d1dd4ea83b1b90d1883816502ef7962a10bcd`. Traz o MinHook (BSD-2-Clause) e ideias do ProtoInput (MIT). O código fica em `third_party/couchlink-hook`; as mudanças estão em `ORIGEM.txt`.
- A DLL é **compilada no nosso CI** a partir desse código. Nenhum binário pronto do projeto deles é usado nem versionado.
- Ela entra com o nome de uma DLL do Windows que o jogo já carrega ao abrir (`xinput1_3`, `xinput1_4`, `xinput9_1_0` ou `dinput8`), na pasta do jogo, e sai quando a última cópia fecha. Só jogos de 64 bits. Arquivo do jogo e de outro mod nunca é trocado: se o nome já está em uso, tenta o próximo. A camada da Steam dentro do jogo fica desligada, porque lê o teclado do computador.
- **Falha fechada.** Se a DLL não carrega, o jogo abriria sem isolamento e sem avisar. Por isso o launcher pergunta a cada cópia, ao abrir e de novo no fim, se controle, foco, teclado, mouse e controles por outros caminhos estão isolados. Sem um "sim" completo, fecha todas. Não há opção de continuar.
- As cópias só recebem o que o launcher manda: o controle do dono, ou o teclado e o mouse. Teclado e mouse, só enquanto uma das cópias está na frente; o controle descansa enquanto o launcher está na frente. Cada cópia vê um controle só, sempre o primeiro. Assim Xbox e PlayStation podem se misturar.
- O dono é o **aparelho**, não o número. Ligar outro controle no meio não troca ninguém de tela. Quem ficou sem assume um controle sem dono apertando um botão. O Windows não diz qual controle de Xbox é qual: se dois caírem juntos e voltarem com os números trocados, eles se trocam.
- O launcher não fecha com as cópias abertas: sem ele, os controles param.
- Não é operação de receita, e a receita não escolhe nada disso. O jogo ainda precisa de `inputIsolatedOn`, medido nele.

## O Defender
Em 2026-12-30, o Windows Defender pôs em quarentena `version.dll` e `winmm.dll`, compiladas no CI, como `Trojan:Win32/Wacatac.B!ml`, uma detecção por aprendizado de máquina. Elas não chegaram a executar. Parece alarme falso, mas isso não foi provado. O dono decidiu tirar as duas, e a lista tem só as quatro que não foram acusadas.

Não se cria exclusão, não se desativa proteção e não se muda a DLL para escapar da detecção. Se outra for acusada, ela sai, ou a peça toda sai.

## Alternativas
- **Escrever do zero:** o mesmo trabalho, com menos teste em jogos de verdade.
- **Mudar a memória por fora:** depende da versão de cada jogo e chama mais atenção de antivírus.
- **ProtoInput ou Nucleus Co-op:** o primeiro injeta por fora; o segundo é GPL.

## Consequências
- Jogo que não carrega nenhum dos quatro nomes ao abrir não roda com várias cópias. O R.E.P.O. ainda não foi conferido.
- Se o launcher morrer no meio, os controles ficam parados, mas uma tecla apertada pode continuar valendo até o jogo fechar.
- Jogo que se fecha e pede para a Steam abrir de novo aparece como "fechou sozinho", e a cópia que a Steam abrir não é isolada nem fechada. Conferir em cada jogo antes de liberar.
- Tela de toque e o modo antigo de controle do Windows (`joyGetPosEx`) não são isolados. Conferir em cada jogo.
- Controle de PlayStation não vibra nas cópias.
- Quem compila aqui baixa as DLLs do CI: `gh run download <id> -n isolamento -D artifacts/isolamento`. Sem elas o programa compila, mas a publicação falha de propósito.
- Nunca usar em jogo ligado a servidor oficial com anti-cheat.
