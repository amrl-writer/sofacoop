# ADR 0011: controles de PlayStation e saves da nuvem da Steam

- **Data:** 2026-12-29
- **Situação:** aceita

## Contexto
O SofaCoop só lia controles pelo XInput, que não vê DualSense nem DualShock 4. Quem tem esses controles não navegava no launcher, e o R.E.P.O. recebia "teclado e mouse" no lugar deles.
O backup não alcançava saves que a Steam guarda em `userdata`, caso comum no Valheim.

## Decisão
- Ler DualSense e DualShock 4 direto do Windows (HID), por cabo ou Bluetooth, **só escutando**. Mandar qualquer comando mudaria o modo do controle por baixo do jogo.
- Controle de Xbox mantém o número do Windows. O de PlayStation fica com o primeiro número livre e só troca se o Windows der esse número a um de Xbox.
- Havendo um controle de Xbox criado por programa (DS4Windows, DSX, Sunshine), os de PlayStation são ignorados: cada um já aparece de novo como Xbox, e contar os dois criaria um jogador a mais. Um DualShock 4 criado por programa só vale quando nenhum de verdade está à vista.
- `backupPath` ganha a raiz `steamCloud`: a pasta de cada conta em `userdata`. O caminho continua sendo `SafeRelativePath`, e a cópia só vai para a pasta de estado do SofaCoop. Nenhuma operação nova foi criada.

## Alternativas
- **SDL3:** entende mais controles, mas traz uma biblioteca nativa e liga o modo completo do DualSense por conta própria.
- **Windows.Gaming.Input:** não trata o DualSense como controle comum em toda versão do Windows.

## Consequências
- O mesmo controle ligado por cabo e Bluetooth ao mesmo tempo pode contar como dois. Use só um.
- Um controle virtual que não seja espelho, como o de um convidado pelo Sunshine, esconde os de PlayStation ligados aqui se for de Xbox, e fica escondido por eles se for de PlayStation.
- Controle de outra marca que não seja XInput continua invisível para o launcher. O jogo pode vê-lo.
- Com um controle de Xbox e um de PlayStation juntos, a ordem no R.E.P.O. depende da Unity e pode sair trocada. A tela ensina o F10 do mod.
- A leitura segue os formatos conhecidos dos controles e tem teste, mas ainda não foi conferida com um controle na mão.
