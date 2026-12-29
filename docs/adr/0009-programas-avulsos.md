# ADR 0009: recomps, emuladores e jogos grátis

**Status:** aceito em 2026-12-28, a pedido do dono

A receita ganhou o modo `standalone`: um programa completo, baixado da página oficial e instalado em `%LOCALAPPDATA%\SofaCoop\apps\<id>`. Usa o mesmo motor: hash fixo, diário, volta e aviso de arquivo alterado.

**O que muda na validação**
- `steamAppId` é zero e `category` é obrigatória (`recomp`, `emulator` ou `free`).
- O programa só abre o próprio `game.executable`, e só com o hash que foi instalado.
- A proteção "a receita não pode trocar o executável do jogo" não vale aqui, porque o executável é o programa. Continua valendo nos outros modos, e a de `steam_api*.dll` continua valendo em todos.

**Regras**
- Nenhum link, nome de site ou dica de onde achar ROM, ISO ou BIOS. A tela diz que o jogo é da pessoa.
- Só entra programa publicado como zip com endereço e conteúdo fixos. Por isso ficaram de fora, por enquanto: Perfect Dark e DuckStation (o mesmo endereço muda de conteúdo), Dolphin, PCSX2 e RPCS3 (outro formato), Starship (não confirmamos multiplayer local), Def Jam Vendetta (monta o jogo em 20 a 30 minutos, com vários passos) e Perfect Dark Zero (exige extrair o disco à mão).
