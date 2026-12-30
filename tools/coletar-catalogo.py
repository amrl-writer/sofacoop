"""Gera catalog/games.tsv: todo jogo da Steam com coop, e os conhecidos sem coop declarado.

A lista vem da API IStoreQueryService; as descrições, da API IStoreBrowseService.
Nenhuma das duas pede chave. Só biblioteca padrão.
Uso: python tools/coletar-catalogo.py catalog/games.tsv
"""
import json
import re
import sys
import time
import urllib.parse
import urllib.request
from concurrent.futures import ThreadPoolExecutor

QUERY = "https://api.steampowered.com/IStoreQueryService/Query/v1/?"
ITEMS = "https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?"
# Categorias que a própria editora declara na loja.
SHARED, VERSUS, COOP, ONLINE_COOP = 24, 37, 39, 38
# "Multijogador", "coop" e "PvP" sem dizer onde, PvP online, MMO, entre plataformas, PvP e coop em rede local.
# Dark Souls só declara isto.
MULTIPLAYER = {1, 9, 20, 27, 36, 47, 48, 49}
# Jogo sem coop declarado só entra se for conhecido: quem procura precisa achar.
MIN_REVIEWS = 50
PAGE = 1000
# Das ordenações testadas, a única que não repetiu jogo entre uma página e outra.
SORT = 2
WORKERS = 3
COVER, HERO = "library_600x900.jpg", "library_hero.jpg"
IMAGE = re.compile(r"(?:[0-9a-f]{40}/)?[A-Za-z0-9_-]+\.(?:jpg|png)")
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
# Poucos pedidos por vez, com pausa, para a loja não recusar.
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


def page(start):
    body = {"query": {"start": start, "count": PAGE, "sort": SORT, "filters": {"released_only": True, "type_filters": {"include_games": True}}},
            "context": {"language": "english", "country_code": "US"},
            "data_request": {"include_categories": True, "include_reviews": True, "include_assets": True}}
    reply = get(QUERY + urllib.parse.urlencode({"input_json": json.dumps(body)}))["response"]
    return reply["metadata"]["total_matching_records"], reply.get("store_items", [])


def descriptions(ids):
    body = {"ids": [{"appid": n} for n in ids], "context": {"language": "english", "country_code": "US"},
            "data_request": {"include_basic_info": True, "include_full_description": True}}
    items = get(ITEMS + urllib.parse.urlencode({"input_json": json.dumps(body)}))["response"].get("store_items", [])
    return {item["appid"]: item for item in items if "appid" in item}


def image(item, usual, *names):
    """Vazio quando é o nome de sempre, "-" quando não há."""
    assets = item.get("assets", {})
    found = next((assets[n] for n in names if IMAGE.fullmatch(assets.get(n, ""))), "-")
    return "" if found == usual else found


def screen(item):
    """"d" para tela dividida, "m" para todos na mesma tela, vazio quando a descrição não diz ou diz as duas coisas."""
    text = item.get("basic_info", {}).get("short_description", "") + " . " + item.get("full_description_bbcode", "")
    text = AMBIGUOUS.sub(" ", re.sub(r"<[^>]+>|\[[^\]]+\]", " ", text))
    said = [any(not DENIED.search(text[max(0, m.start() - 45):m.start()]) for m in kind.finditer(text)) for kind in (SPLIT, TOGETHER)]
    return "" if said[0] == said[1] else "d" if said[0] else "m"


def row(item):
    """A linha do jogo, ou nada se ele não entra. A tela dividida é preenchida depois."""
    categories = item.get("categories", {})
    players = set(categories.get("supported_player_categoryids", []))
    pads = set(categories.get("controller_categoryids", []))
    reviews = item.get("reviews", {}).get("summary_filtered", {})
    count = reviews.get("review_count", 0)
    name = " ".join(item.get("name", "").split())
    local = players & {SHARED, VERSUS, COOP}
    coop = local or ONLINE_COOP in players
    if not name or item.get("type") != 0 or not (coop or count >= MIN_REVIEWS) or ADULT & set(item.get("content_descriptorids", [])):
        return None
    flags = "".join(letter for letter, on in (
        ("s", local), ("c", COOP in players), ("v", VERSUS in players), ("o", ONLINE_COOP in players), ("u", not coop and players & MULTIPLAYER),
        ("f", item.get("is_free")), ("p", FULL_PAD in pads), ("q", PARTIAL_PAD in pads and FULL_PAD not in pads)) if on)
    return [item["appid"], flags, count, reviews.get("percent_positive", 0), name,
            image(item, COVER, "library_capsule", "hero_capsule", "header"), image(item, HERO, "library_hero")]


def main(path):
    pool = ThreadPoolExecutor(WORKERS)
    try:
        collect(path, pool)
    finally:
        # Se a Steam parou de responder, o que está na fila não adianta mais.
        pool.shutdown(cancel_futures=True)


def collect(path, pool):
    total, items = page(0)
    seen = {item["appid"]: item for item in items if "appid" in item}
    games = {n: line for n, item in seen.items() if (line := row(item))}
    # Uma página a mais: a loja ganha jogos enquanto a coleta roda.
    for _, items in pool.map(page, range(PAGE, total + PAGE, PAGE)):
        for item in items:
            if "appid" in item:
                seen[item["appid"]] = None
                if line := row(item):
                    games[item["appid"]] = line
        print(f"{len(seen)} de {total}, {len(games)} entram", flush=True)
    if len(seen) < total * 0.98:
        raise SystemExit("coleta incompleta; nada foi gravado")
    local = sorted(n for n, line in games.items() if "s" in line[1])
    found = {}
    for part in pool.map(descriptions, (local[start:start + 50] for start in range(0, len(local), 50))):
        found |= {n: screen(item) for n, item in part.items()}
        print(f"descrições: {len(found)} de {len(local)}", flush=True)
    if len(found) < len(local) * 0.98:
        raise SystemExit("descrições incompletas; nada foi gravado")
    for n in local:
        games[n][1] += KNOWN.get(n) or found.get(n, "")
    with open(path, "w", encoding="utf-8", newline="\n") as out:
        out.write(f"# steam {time.strftime('%Y-%m-%d', time.gmtime())}\n")
        for n in sorted(games):
            out.write("\t".join(map(str, games[n])) + "\n")
    print(f"{len(games)} jogos gravados, de {len(seen)} na loja")


if __name__ == "__main__":
    main(sys.argv[1])
