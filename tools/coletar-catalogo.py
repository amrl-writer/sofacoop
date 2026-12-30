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
# O que a editora escreve na descrição. "Shared/Split Screen" repete a categoria da loja e não diz qual dos dois é.
AMBIGUOUS = re.compile(r"shared\s*(?:/|or|and|&)\s*split[\s-]*screen|split\s*(?:/|or|and|&)\s*shared[\s-]*screen", re.I)
SPLIT = re.compile(r"split[\s-]*screen", re.I)
TOGETHER = re.compile(r"(?:same|shared)[\s-]+screen", re.I)
DENIED = re.compile(r"\b(?:no|not|without|never|isn't|doesn't|lacks?)\b[^.!?]{0,30}$", re.I)
# Os mais conhecidos em que a descrição não diz ou engana, classificados à mão. Vale mais que a descrição.
KNOWN = {
    622770: "d",  # Hacktag
    2787320: "d",  # Revenge of the Savage Planet
    620: "d",  # Portal 2
    42910: "m",  # Magicka
    94400: "m",  # Nidhogg
    204360: "m",  # Castle Crashers®
    207140: "m",  # SpeedRunners
    221040: "d",  # Resident Evil 6
    238460: "m",  # BattleBlock Theater®
    250900: "m",  # The Binding of Isaac: Rebirth
    251470: "m",  # TowerFall Ascension
    252110: "m",  # Lovers in a Dangerous Spacetime
    265930: "d",  # Goat Simulator
    268910: "m",  # Cuphead
    274190: "m",  # Broforce
    285900: "m",  # Gang Beasts
    287290: "d",  # Resident Evil Revelations 2
    291550: "m",  # Brawlhalla
    311210: "d",  # Call of Duty®: Black Ops III
    311690: "m",  # Enter the Gungeon
    312530: "m",  # Duck Game
    323850: "m",  # Move or Die
    330020: "m",  # Children of Morta
    383980: "m",  # Rivals of Aether
    386940: "m",  # Ultimate Chicken Horse
    389730: "m",  # TEKKEN 7
    413150: "d",  # Stardew Valley
    418530: "m",  # Spelunky 2
    477160: "d",  # Human Fall Flat
    674940: "m",  # Stick Fight: The Game
    678950: "m",  # DRAGON BALL FighterZ
    728880: "m",  # Overcooked! 2
    837470: "m",  # Untitled Goose Game
    985890: "m",  # Streets of Rage 4
    996770: "m",  # Moving Out
    1016920: "m",  # Unrailed!
    1222700: "d",  # A Way Out
    1313140: "m",  # Cult of the Lamb
    1364780: "m",  # Street Fighter™ 6
    1384160: "m",  # GUILTY GEAR -STRIVE-
    1509960: "m",  # PICO PARK
    1557740: "m",  # ROUNDS
    1599600: "m",  # PlateUp!
    1672970: "m",  # Minecraft Dungeons
    1686940: "m",  # Bopl Battle
    1778820: "m",  # TEKKEN 8
    1942280: "m",  # Brotato
    1971870: "m",  # Mortal Kombat 1
    2001120: "d",  # Split Fiction
    2225070: "d",  # Trackmania
}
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
            "data_request": {"include_categories": True, "include_reviews": True, "include_basic_info": True, "include_full_description": True}}
    return get(ITEMS + urllib.parse.urlencode({"input_json": json.dumps(body)}))["response"].get("store_items", [])


def screen(item):
    """"d" para tela dividida, "m" para todos na mesma tela, vazio quando a descrição não diz ou diz as duas coisas."""
    text = item.get("basic_info", {}).get("short_description", "") + " . " + item.get("full_description_bbcode", "")
    text = AMBIGUOUS.sub(" ", re.sub(r"<[^>]+>|\[[^\]]+\]", " ", text))
    said = [any(not DENIED.search(text[max(0, m.start() - 45):m.start()]) for m in kind.finditer(text)) for kind in (SPLIT, TOGETHER)]
    return "" if said[0] == said[1] else "d" if said[0] else "m"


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
    if local:
        flags += KNOWN.get(item["appid"]) or screen(item)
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
    for start in range(0, len(ordered), 50):
        games += [line for item in details(ordered[start:start + 50]) if (line := row(item))]
    games.sort()
    with open(path, "w", encoding="utf-8", newline="\n") as out:
        out.write(f"# steam {time.strftime('%Y-%m-%d', time.gmtime())}\n")
        for line in games:
            out.write("\t".join(map(str, line)) + "\n")
    print(f"{len(games)} jogos gravados, de {len(ids)} encontrados")


if __name__ == "__main__":
    main(sys.argv[1])
