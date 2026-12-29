"""Gera catalog/games.tsv: jogos da Steam com tela compartilhada, ou só com coop online.

Os números vêm da busca da loja, por categoria; os detalhes, da API IStoreBrowseService.
Nenhuma das duas pede chave. Só biblioteca padrão.
Uso: python tools/coletar-catalogo.py catalog/games.tsv
"""
import json
import re
import sys
import time
import urllib.parse
import urllib.request

SEARCH = "https://store.steampowered.com/search/results/?"
ITEMS = "https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?"
# Categorias que a própria editora declara na loja.
SHARED, VERSUS, COOP, ONLINE_COOP = 24, 37, 39, 38
FULL_PAD, PARTIAL_PAD = 28, 18
# "Só para adultos" e "nudez ou sexo frequente": o programa fica na TV da sala.
ADULT = {3, 4}
# Um pedido por vez, com pausa: mais rapido que isso a loja recusa.
PAUSE = 1.6


def get(url):
    for attempt in range(6):
        time.sleep(PAUSE)
        try:
            request = urllib.request.Request(url, headers={"User-Agent": "SofaCoop-catalog"})
            with urllib.request.urlopen(request, timeout=60) as reply:
                data = json.load(reply)
            if data:
                return data
        except (OSError, ValueError) as error:
            print(f"tentativa {attempt + 1}: {error}", file=sys.stderr)
        time.sleep(60 * (attempt + 1))
    raise SystemExit("a Steam nao respondeu; nada foi gravado")


def search(category, start):
    query = {"query": "", "start": start, "count": 100, "category1": 998, "category3": category,
             "sort_by": "Released_DESC", "infinite": 1, "cc": "us", "l": "english", "ignore_preferences": 1}
    data = get(SEARCH + urllib.parse.urlencode(query))
    return data["total_count"], {int(n) for n in re.findall(r'data-ds-appid="(\d+)"', data["results_html"])}


def details(ids):
    body = {"ids": [{"appid": n} for n in ids], "context": {"language": "english", "country_code": "US"},
            "data_request": {"include_categories": True, "include_reviews": True}}
    return get(ITEMS + urllib.parse.urlencode({"input_json": json.dumps(body)}))["response"].get("store_items", [])


def row(item):
    categories = item.get("categories", {})
    players = set(categories.get("supported_player_categoryids", []))
    pads = set(categories.get("controller_categoryids", []))
    name = " ".join(item.get("name", "").split())
    local = players & {SHARED, VERSUS, COOP}
    if not name or item.get("type") != 0 or not (local or ONLINE_COOP in players) or ADULT & set(item.get("content_descriptorids", [])):
        return None
    flags = "".join(letter for letter, on in (
        ("s", local), ("c", COOP in players), ("v", VERSUS in players), ("o", ONLINE_COOP in players),
        ("f", item.get("is_free")), ("p", FULL_PAD in pads), ("q", PARTIAL_PAD in pads and FULL_PAD not in pads)) if on)
    reviews = item.get("reviews", {}).get("summary_filtered", {})
    return item["appid"], flags, reviews.get("review_count", 0), reviews.get("percent_positive", 0), name


def main(path):
    ids = set()
    for category in (SHARED, ONLINE_COOP):
        total, found = search(category, 0)
        for start in range(90, total, 90):
            found |= search(category, start)[1]
        print(f"categoria {category}: {len(found)} de {total}", flush=True)
        if len(found) < total * 0.98:
            raise SystemExit("coleta incompleta; nada foi gravado")
        ids |= found
    ordered = sorted(ids)
    games = []
    for start in range(0, len(ordered), 150):
        games += [line for item in details(ordered[start:start + 150]) if (line := row(item))]
    games.sort()
    with open(path, "w", encoding="utf-8", newline="\n") as out:
        out.write(f"# steam {time.strftime('%Y-%m-%d', time.gmtime())}\n")
        for line in games:
            out.write("\t".join(map(str, line)) + "\n")
    print(f"{len(games)} jogos gravados, de {len(ids)} encontrados")


if __name__ == "__main__":
    main(sys.argv[1])
