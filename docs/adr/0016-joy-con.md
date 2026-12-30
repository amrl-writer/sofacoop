# ADR 0016: Joy-Con do Switch 2 e do Switch 1

- **Data:** 2026-12-30
- **Situação:** aceita, a pedido do dono (facilidade para conectar, com prioridade para o Switch 2)

## Contexto
O Joy-Con do Switch 2 usa Bluetooth de baixa energia com um formato só da Nintendo. O Windows não o reconhece como controle e o pareamento comum o derruba. O do Switch 1 pareia, mas os jogos não o entendem como controle de Xbox.

## Decisão
- O launcher conecta sozinho. Switch 2: escuta o anúncio do Joy-Con e fala direto com ele, sem pareamento do Windows. Switch 1: faz o pareamento que a pessoa faria nas configurações e lê o aparelho.
- A escolha é a mesma do Switch: **L + R** formam um par; **SL + SR** usam um só, deitado. Até quatro jogadores.
- Cada jogador vira um controle de Xbox criado pelo **ViGEmBus** 1.22.0. As receitas não mudam: para elas é um controle de Xbox qualquer.
- Os botões valem pela posição, não pela letra: o de baixo é o A do Xbox.
- O ViGEmBus é baixado da página do autor, com SHA-256 fixo, e o arquivo fica travado entre a conferência e a permissão de administrador, que é a do próprio Windows. Só é instalado quando a pessoa pede. Não é operação de receita.
- Nada é gravado no Joy-Con. O pareamento dele com o console continua como estava.
- Joy-Con novo só entra com a tela de conectar aberta e o SYNC apertado. Um já conhecido volta com um botão. Assim não se pega o Joy-Con de quem joga Switch por perto.
- Joy-Con do Switch 2 que emudece solta os botões em 0,7 s e é dado como caído em 5 s, sem esperar o Windows.
- Joy-Con do Switch 1 que já foi a um console não volta com o pareamento antigo. A tela oferece desfazê-lo; nunca é desfeito sozinho.
- Quem cai no meio do jogo solta todos os botões e volta para o mesmo lugar; o controle dele não some do jogo.

## Alternativas
- **Controle virtual do próprio Windows** (`InputInjector`): testado neste PC em 2026-12-30. Não exige instalar nada, mas criou um só controle em vez de quatro, e o XInput não o enxergou.
- **vJoy:** não aparece como controle de Xbox, e cada jogo teria de ser configurado.
- **Steam Input:** entende o Joy-Con do Switch 1. Para o do Switch 2 por Bluetooth não achamos confirmação da Valve.
- **Biblioteca Nefarius.ViGEm.Client:** arquivada e com DLL nativa. As poucas chamadas necessárias foram escritas aqui.
- **Gravar o endereço do PC no Joy-Con:** facilitaria a volta, mas mexe no pareamento com o console.

## Consequências
- O ViGEmBus está aposentado pelo autor desde 2023: não recebe correções. Continua assinado, e a 1.22.0 não tem mais o atualizador que virou risco. Se um Windows futuro o recusar, troca-se só `VirtualPads`.
- Um Joy-Con conhecido é puxado para o PC quando alguém aperta um botão nele com o launcher na frente. Para usar no Switch, feche ou minimize o SofaCoop.
- Um só, deitado, não tem a segunda alavanca: jogo com câmera precisa do par.
- Sem vibração do jogo, sensor de movimento nem modo mouse por enquanto.
- O Joy-Con do Switch 1 continua visível como aparelho comum. Um jogo ou a Steam que também o leia pode contar o mesmo jogador duas vezes.
- Os formatos vêm de `ndeadly/switch2_controller_research` e `dekuNukem/Nintendo_Switch_Reverse_Engineering`. **Nada foi testado com um Joy-Con na mão.**
