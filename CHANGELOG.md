# Changelog

Formato: [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/). Versões: [SemVer](https://semver.org/lang/pt-BR/).

## [Não lançado]

## [0.1.0] - 2027-01-01

Primeira versão de teste.

### Alterado
- Jogo que abre uma cópia por pessoa só pode ser jogado depois de medido que mouse, teclado e controle de um não mexem na tela do outro. O R.E.P.O. fica em pausa até passar.

- Com uma cópia por pessoa, dá para misturar controles de Xbox e PlayStation, e ligar mais um no meio não troca ninguém de tela.

### Adicionado
- Isolamento de controle, mouse e teclado para jogos com uma cópia por pessoa (ADR 0018). Se uma cópia não confirmar, todas são fechadas. Testado com um programa falso, ainda não num jogo.
- **Conectar Joy-Con**, do Switch 2 e do Switch 1, direto pelo launcher: SYNC para conectar, L + R para o par, SL + SR para um só. Ainda não testado com um Joy-Con de verdade.
- **Recuperar save**, na tela do jogo: volta a um save guardado, e dá para desfazer. Save vazio ou zerado volta sozinho.
- Os saves são copiados antes de cada partida. No R.E.P.O., um save que o jogo apagou volta sozinho.
- Tela inicial nova: arte do jogo na tela toda, abas e uma fileira de capas em pé. LB e RB trocam de lista.
- Capas buscadas no servidor de imagens da Steam quando não estão no computador, e pôster próprio para o que não tem capa.
- A busca mostra capas e acha também os jogos conhecidos sem coop declarado na loja, como Dark Souls.
- Fundação do projeto: solução, CI, busca de segredos, auditoria de dependências e modelo de ameaças.
- Validação de caminhos vindos de receitas e de arquivos zip.
- Receitas em JSON com schema e lista fechada de operações.
- Planejamento, instalação com diário, recuperação depois de queda e volta ao original.
- Download só de domínios conhecidos, com SHA-256 obrigatório.
- Detecção de jogos da Steam e abertura do jogo.
- Receita experimental do PEAK. O teste automático do mod passou no jogo real com 2 e 3 jogadores; com 4, a mochila do jogador 4 falha.
- Verificação semanal de versões novas e links quebrados.
- Interface completa, navegável só com controle.
- Diagnóstico sem dados pessoais e registro local com rotação.
- Pesquisa e decisão sobre Elden Ring e Dark Souls (ADR 0007).
- Busca rápida em 18.786 jogos da Steam, com filtros, pelo teclado ou só com controle.
- Receitas experimentais de R.E.P.O. (uma cópia por jogador) e Valheim.
- Instalação de recomps, emuladores e um jogo de luta grátis, da página oficial.
- Todo jogo mostra se é tela dividida, mesma tela ou uma janela por pessoa, com filtros na busca.
- Receita experimental do Gang Beasts com até 8 jogadores na mesma tela.
- O launcher acompanha o jogo aberto pela Steam, volta quando ele fecha e explica se não abriu, se fechou cedo ou se o mod falhou.

- Escolha da divisão da tela no R.E.P.O. e no Valheim (ADR 0013). No PEAK, a escolha é no menu do mod.

### Corrigido
- A falha do mod do PEAK, do R.E.P.O. e do Valheim agora fica no registro e no diagnóstico.
- Na busca, apertar para cima no primeiro resultado não prende mais o controle.
- O launcher em tela cheia não esconde mais as perguntas da Steam ao abrir um jogo com mod.
- Arquivo do mod apagado pelo antivírus é percebido antes de abrir o jogo.
- DualSense e DualShock 4 navegam no launcher e são distribuídos entre os jogadores.
- O backup inclui os saves que a Steam guarda para a nuvem (Valheim).
- Uma cópia do jogo que fecha sozinha é percebida na hora.
- Com a Steam aberta sem ninguém na conta, o launcher avisa em vez de abrir cópias que fechariam.
- Em jogo de várias cópias, a pessoa escolhe quantos jogam. Um controle ligado à toa não abre mais uma tela.
- Controle repetido pelo DS4Windows não conta como dois jogadores.
- O jogo aberto é percebido mesmo com a biblioteca da Steam atrás de uma junction.
- O diagnóstico inclui o registro de cada jogador do R.E.P.O.
- O programa pronto é um arquivo só e abre sem o .NET instalado.
- Um programa que acabou de fechar não deve mais contar como aberto, e um que acabou de abrir conta na hora.
