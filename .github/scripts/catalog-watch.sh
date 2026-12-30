#!/usr/bin/env bash
# Procura versão nova ou link quebrado nas receitas e abre issue. Nunca altera receita nem hash.
set -euo pipefail
report=""
for recipe in catalog/recipes/*.json; do
  id=$(jq -r .id "$recipe")
  while IFS=$'\t' read -r source ref; do
    [[ "$ref" =~ ^[A-Za-z0-9._+/-]+$ ]] || { report+="- \`$id\`: ref fora do padrão"$'\n'; continue; }
    IFS=/ read -r owner name version asset <<< "$ref"
    case "$source" in
      thunderstore)
        url="https://thunderstore.io/package/download/$owner/$name/$version/"
        latest=$(curl -fsSL --max-time 30 "https://thunderstore.io/api/experimental/package/$owner/$name/" | jq -r '.latest.version_number // empty' || true) ;;
      github)
        # Código de um commit: não há versão para comparar, só o link.
        if [[ "$version" == archive ]]; then
          curl -fsSL --max-time 60 -o /dev/null "https://github.com/$owner/$name/archive/$asset" || report+="- \`$id\`: download quebrado em $ref"$'\n'
          continue
        fi
        url="https://github.com/$owner/$name/releases/download/$version/${asset//+/%2B}"
        latest=$(gh api "repos/$owner/$name/releases/latest" --jq .tag_name || true) ;;
      *) continue ;; # O Nexus proíbe consulta automática sem app registrado.
    esac
    curl -fsSL --max-time 60 -r 0-0 -o /dev/null "$url" || report+="- \`$id\`: download quebrado em $ref"$'\n'
    if [[ -z "$latest" ]]; then report+="- \`$id\`: não consegui consultar $owner/$name"$'\n'
    elif [[ ! "$latest" =~ ^[A-Za-z0-9._+-]+$ ]]; then report+="- \`$id\`: versão com nome estranho em $owner/$name"$'\n'
    elif [[ "$latest" != "$version" ]]; then report+="- \`$id\`: $owner/$name tem a versão $latest; a receita usa $version"$'\n'; fi
  done < <(jq -r '.packages[] | [.source, .ref] | @tsv' "$recipe")
done
if [[ -z "$report" ]]; then echo "Catálogo em dia."; exit 0; fi
printf '%s' "$report"
title="Catálogo: revisar receitas"
body="${report}"$'\n'"Revise à mão: baixe, confira o conteúdo, teste e só então atualize o hash."
existing=$(gh issue list --state open --search "in:title \"$title\"" --json number --jq '.[0].number // empty')
if [[ -n "$existing" ]]; then gh issue edit "$existing" --body "$body"; else gh issue create --title "$title" --body "$body"; fi
