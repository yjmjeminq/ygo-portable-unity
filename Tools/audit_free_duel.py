"""Validate the Free Duel NPC override and optionally emit paired gameplay Master fixtures."""
import argparse
import json
import random
from collections import Counter
from pathlib import Path

from modernize_opponents import available_scripts, EXTRA_TYPES, ONE_COPY

ASSETS = Path(__file__).resolve().parents[1] / "Assets" / "StreamingAssets"
EXCLUDED_GX = {108, 110, 123, 134, 199, 207, 209, 213, 214, 215, 225, 3100, 3101, 3102, 3103}
MONSTER, FUSION, RITUAL, TUNER, SYNCHRO = 1, 0x40, 0x80, 0x1000, 0x2000
LATER = 0x800000 | 0x1000000 | 0x4000000
SERIES = {1: "GX", 2: "5DS"}


def read(name):
    return json.loads((ASSETS / name).read_text(encoding="utf-8-sig"))


def roster():
    db = read("opponents_db.json")
    actors = {c["id"]: c["seriesIdx"] for c in db["characters"] if not c["isMeta2026"]
              and c["seriesIdx"] in SERIES and (c["seriesIdx"] != 1 or c["id"] not in EXCLUDED_GX)}
    levels = {row["charId"]: row["deckIds"] for row in read("opponent_deck_levels.json")["opponents"]}
    original = {(d["charId"], d["id"]) for d in db["decks"]}
    expected = {deck: (actor, series) for actor, series in actors.items() for deck in levels[actor]}
    recipes = read("free_duel_decks.json")["decks"]
    actual = {d["id"]: (d["charId"], d["seriesIdx"]) for d in recipes}
    if (actual != expected or len(recipes) != len(expected) or
            any((actor, deck) not in original for deck, (actor, _) in expected.items())):
        raise ValueError("Free Duel NPC, series or deck IDs differ from the selectable level catalog")
    return recipes


def check_materials(ace, main, extra):
    # Necessary conditions only. Text restrictions and field availability require a native duel.
    codes = Counter(c["code"] for c in main + extra)
    names = Counter(c["name"] for c in main + extra)
    required = {
        39823987: [78275321], 66818682: [78552773], 45037489: [19642774],
        60800381: [63977008], 16327715: [63977008], 63804806: [99899504],
        47027714: [80280737], 8310162: [36521459], 17393207: [47355498],
        75748977: [70860415, 6355563, 33744268], 99551425: [8471389, 11384280],
    }
    for card, materials in required.items():
        if codes[card] and not all(codes[material] for material in materials):
            return f"missing named material or enabler for {card}"
    if codes[7391448] and not any(c["type"] & TUNER and c["attr"] == 1 for c in main):
        return "Goyo Guardian needs an EARTH Tuner"
    if ace["code"] in (13995824, 77506119) and not any(c["type"] & TUNER and c["race"] == 0x4000 for c in main):
        return "missing Beast Tuner"
    if ace["code"] in (67030233, 40939228) and not (codes[21159309] or codes[291414]):
        return "missing Majestic Dragon or Converging Wills Dragon"
    if any(codes[x] for x in (97836203, 51447164, 24696097, 35952884)) and not any(
            c["type"] & TUNER and c["type"] & SYNCHRO for c in extra):
        return "missing Synchro Tuner"
    if ace["code"] == 84544192 and (not codes[79856792] or sum(n.startswith("보옥수 ") for n in names) < 7):
        return "missing Rainbow Dragon or seven Crystal Beast names"
    if ace["type"] & RITUAL and not any(c["type"] & 0x82 == 0x82 for c in main):
        return "missing Ritual Spell"
    if ace["type"] & FUSION and ace["code"] != 75748977 and not any(
            any(word in c["name"] for word in ("융합", "퓨전", "체인지", "파워 본드", "다크 콜링", "네오스",
                                                "천년의 십자", "아로마블렌드", "암흑계의 등극", "아르카나 포스", "보옥수"))
            for c in main):
        return "no known Fusion or alternate route"
    if ace["type"] & SYNCHRO:
        if ace["name"] == "해피 레이디·SC" and sum("해피" in c["name"] for c in main) >= 2:
            return None  # Can treat a Harpie as a Tuner.
        materials = [c for c in main + extra if c["type"] & MONSTER and c["code"] != ace["code"]]
        tuners = [c["level"] for c in main if c["type"] & TUNER]
        sums = {0}
        for c in materials:
            if not c["type"] & TUNER:
                sums |= {level + c["level"] for level in sums if level + c["level"] < ace["level"]}
        if not any(ace["level"] - level in sums - {0} for level in tuners):
            return "missing Tuner and non-Tuner level combination"
    return None


def audit(recipes):
    cards = {c["code"]: c for c in read("cards_kr.json")["cards"]}
    scripts = available_scripts(ASSETS / "cardscripts.pack")
    seen = set()
    for deck in recipes:
        def require(condition, reason):
            if not condition:
                raise ValueError(f'{deck["id"]} {deck["title"]} - {reason}')
        main, extra, side = ([cards[x] for x in deck[pile]] for pile in ("main", "extra", "side"))
        require(40 <= len(main) <= 60 and max(len(extra), len(side)) <= 15, "invalid size")
        forbidden = LATER | (SYNCHRO if deck["seriesIdx"] == 1 else 0)
        counts = Counter()
        for pile, is_extra in ((main, False), (extra, True), (side, None)):
            for card in pile:
                code, kind = card["code"], card["type"]
                require(not kind & forbidden, f"later mechanic {code}")
                require(is_extra is None or bool(kind & EXTRA_TYPES) == is_extra, f"wrong pile {code}")
                require(kind & 0x10 or code in scripts, f"missing effect script {code}")
                key = card["alias"] or code
                counts[key] += 1
                require(counts[key] <= (1 if key in ONE_COPY else 3), f"copy limit {code}")
        ace = cards[deck["sigCard"]]
        require(ace["type"] & MONSTER and ace in main + extra, "missing monster ace")
        error = check_materials(ace, main, extra)
        require(not error, error)
        signature = tuple(sorted(counts.items()))
        require(signature not in seen, "duplicate recipe")
        seen.add(signature)
    print(f"Validated {len(recipes)} NPC recipes, {dict(Counter(SERIES[d['seriesIdx']] for d in recipes))}")


def matchups(recipes, seed, rival="previous", start=10000, both_seats=True):
    rng = random.Random(seed)
    number = start
    for series, title in SERIES.items():
        decks = sorted((d for d in recipes if d["seriesIdx"] == series), key=lambda d: d["id"])
        rng.shuffle(decks)
        if len(decks) % 2:
            decks.append(next(d for d in decks if d["charId"] != decks[-1]["charId"]))
        for first, second in zip(decks[::2], decks[1::2]):
            number += 1
            for seat in ((0, 1) if both_seats else (0,)):
                yield dict(Id=number, Seed=seed, Seat=seat, Rival=rival, Method=0, Era=title,
                           First=first, Second=second, FirstTargets=[first["sigCard"]], SecondTargets=[second["sigCard"]])


def emit(recipes, path, seed, rival="previous"):
    count = 0
    with path.open("x", encoding="utf-8") as output:
        for row in matchups(recipes, seed, rival):
            output.write(json.dumps(row, ensure_ascii=False, separators=(",", ":")) + "\n")
            count += 1
    print(f"Wrote {count} matched games to {path}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--fixtures", type=Path)
    parser.add_argument("--seed", type=int, default=12615)
    args = parser.parse_args()
    decks = roster()
    audit(decks)
    if args.fixtures:
        emit(decks, args.fixtures, args.seed)
