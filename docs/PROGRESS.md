# Progresso

**Fase atual:** 4, Pesquisa Souls

| Fase | Estado |
|---|---|
| 0. Fundação | Concluída. CI verde, autor correto |
| 1. Motor | Concluída. Testado com jogo falso |
| 2. PEAK | Concluída. Receita `experimental` |
| 3. Interface | Concluída. Fluxo inteiro só com controle, com capturas no CI |
| 4 e 5. Souls | A fazer |
| 6. Lançamento | A fazer |

## Testado (automático, com jogo falso)
- Instalar e voltar deixa a pasta idêntica: conteúdo, datas, atributos e pastas.
- Queda de energia simulada em cada operação da instalação, da volta e da recuperação.
- **Pacotes reais do PEAK**: baixar, instalar e desfazer numa pasta que imita o jogo (`SOFACOOP_TESTES_DE_REDE=1`).
- **Telas**: instalar, jogar, voltar, erro, escolha de pasta, configurações e jogo atualizado, só com controle simulado, em 1080p.
- O programa abre de verdade nesta máquina (janela, capa da Steam, fechar).
- Detecção da Steam com bibliotecas falsas.
- Zips maliciosos, junctions, hash errado, redirecionamento indevido e antivírus apagando DLL.

## Não testado
- Nada foi testado num jogo real. O autor do mod do PEAK só testou no Steam Deck.
- Controle físico e leitura a 3 metros numa TV.
- Queda de energia de verdade. A simulação interrompe as operações do programa, não o disco físico.

## Ambiente
- PEAK, Elden Ring, DS3 e DSR **não** estão instalados na máquina de desenvolvimento.
- SDK do .NET 10 instalado na pasta do usuário, fora do PATH.
- `main` sem proteção: o plano da conta não permite em repositório privado (ADR 0003).
- Merge é local, por fast-forward (ADR 0003).

## Próxima tarefa
- Fase 4: responder às perguntas da seção 8 e escrever o ADR.
