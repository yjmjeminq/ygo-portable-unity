"""Locally review acknowledged NPC losses. Never export a player's cards, moves, IDs or seeds."""
import argparse
from collections import Counter
import json
from pathlib import Path
import random

from audit_free_duel import read, roster
from learn_duel_recovery import dump, holdout, lines


def integers(row, *keys):
    return all(type(row.get(key)) is int for key in keys)


def analyze(rows, decks):
    header, *body, end = rows
    if (header.get("kind") != "start" or header.get("localOnly") is not True or
            not integers(header, "schema", "aiSeat", "humanSeat", "opponentDeck", "opponentCharacter") or
            header["schema"] != 1):
        raise ValueError("Invalid recorder header")
    if (end.get("kind") != "end" or end.get("status") != "finished" or end.get("complete") is not True or
            not integers(end, "winner", "turns", "responses", "retries", "nativeErrors", "pendingResponses", "rejectedResponses") or
            not 0 <= end["turns"] <= 65535 or end.get("protocolClean") is not True or end.get("winner") not in (0, 1) or
            any(end.get(k) != 0 for k in ("retries", "nativeErrors", "pendingResponses", "rejectedResponses"))):
        raise ValueError("Unfinished, surrendered or unclean match")
    seat = header["aiSeat"]
    if {seat, header["humanSeat"]} != {0, 1} or header.get("humanGoesFirst") is not (seat == 1):
        raise ValueError("Recording changed seats")
    deck = decks[header["opponentDeck"]]
    if deck["charId"] != header["opponentCharacter"] or any(
            Counter(header[record]) != Counter(deck.get(pile) or [])
            for record, pile in (("aiMain", "main"), ("aiExtra", "extra"))):
        raise ValueError("NPC no longer matches this preset")
    submitted, confirmed, alerts = 0, set(), []
    for row in body:
        sequence = row["sequence"]
        if not integers(row, "sequence"):
            raise ValueError("Invalid response number")
        if row["kind"] == "response_result":
            # Automatic prompts can nest. Confirmation order need not match input order.
            if (not 1 <= sequence <= submitted or sequence in confirmed or
                    row["accepted"] is not True or not integers(row, "retryDelta") or row["retryDelta"] != 0):
                raise ValueError("Missing or repeated positive acknowledgement")
            confirmed.add(sequence)
            continue
        submitted += 1
        if (row["kind"] != "response" or sequence != submitted or not integers(row, "player", "turn") or
                row["player"] not in (0, 1) or not integers(row["prompt"], "playerId") or
                not 0 <= row["turn"] <= end["turns"] or type(row["replayViaSession"]) is not bool):
            raise ValueError("Missing or duplicate response")
        pilot = row["player"] == seat
        if row["actor"] != ("ai" if pilot else "human") or row["prompt"]["playerId"] != row["player"]:
            raise ValueError("Actor mismatch")
        if not pilot or end["winner"] == seat or not row["replayViaSession"]:
            continue
        prompt = row["prompt"]
        event = dict(turn=row["turn"], sequence=sequence)
        if prompt["messageType"] == 11 and row["answer"] == "07-00-00-00" and prompt["canEp"]:
            summons = [m["code"] for k in ("summonable", "spSummonable") for m in prompt[k]
                       if m["controller"] == seat and m["code"]]
            count = len(summons) + sum(1 for m in prompt["mSetable"] if m["controller"] == seat and m["code"])
            if count:
                alerts.append(dict(**event, kind="end", choices=count, ace=deck["sigCard"] in summons))
        elif (prompt["messageType"] == 10 and row["answer"] in ("02-00-00-00", "03-00-00-00") and
              (prompt["canM2"] if row["answer"].startswith("02") else prompt["canEp"])):
            count = sum(m["controller"] == seat for m in prompt["attackable"])
            if count:
                alerts.append(dict(**event, kind="battle", choices=count))
    if submitted == 0 or submitted != end["responses"] or submitted != len(confirmed):
        raise ValueError("Recording and footer disagree")
    return dict(deck=deck["id"], seat=seat, won=end["winner"] == seat, turns=end["turns"], moments=alerts)


def recheck(decks, affected, seeds, target):
    # Only a training deck ID crosses from review to self-play. Fresh NPC opponents,
    # no player decks, player inputs or losses as labels. No holdout decks in this set.
    eligible = [d for d in decks if not holdout(d["id"])]
    selected = sorted((d for d in eligible if d["id"] in affected), key=lambda d: d["id"])
    if not selected or not seeds:
        return 0
    games = 0
    with target.open("x", encoding="utf-8") as out:
        for step, seed in enumerate(seeds):
            rng = random.Random(seed)
            for i, deck in enumerate(selected):
                rivals = [d for d in eligible if d["charId"] != deck["charId"] and d["seriesIdx"] == deck["seriesIdx"]]
                if not rivals:
                    continue
                rival = rng.choice(rivals)
                first, second = (deck, rival) if (step + i) % 2 == 0 else (rival, deck)
                fixture = dict(Id=60000 + i, Seed=seed, Seat=(step + i) % 2, Rival="previous",
                               Era="GX" if first["seriesIdx"] == 1 else "5DS", Method=0,
                               First=first, Second=second, FirstTargets=[first["sigCard"]], SecondTargets=[second["sigCard"]])
                out.write(json.dumps(fixture, ensure_ascii=False, separators=(",", ":")) + "\n")
                games += 1
    return games


def review(source, output, seeds=()):
    if not source.is_dir() or not source.name or len(set(seeds)) != len(seeds) or any(n <= 0 for n in seeds):
        raise ValueError("Use a recording directory and distinct positive seeds")
    training = list(roster())
    decks = {d["id"]: d for d in read("opponents_db.json")["decks"]}
    decks.update({d["id"]: d for d in training})
    seen, results, rejected = set(), [], 0
    for index, path in enumerate(sorted(source.glob("*.jsonl")), 1):
        try:
            if path.name.endswith(".partial.jsonl") or path.stat().st_size > 9 * 1024 * 1024:
                raise ValueError("Partial or oversized file")
            rows = list(lines(path))
            result = analyze(rows, decks)
            identity = rows[0]["id"]
            if not isinstance(identity, str) or not identity or identity in seen:
                raise ValueError("Duplicate or missing recording ID")
            seen.add(identity)
            results.append(dict(fileNumber=index, **result))
        except (ValueError, KeyError, TypeError, IndexError, OSError, AttributeError, RecursionError):
            rejected += 1
    output.mkdir(parents=True, exist_ok=False)
    losses = [r for r in results if not r["won"]]
    selected = {r["deck"] for r in losses if any(m["kind"] == "end" for m in r["moments"])}
    games = recheck(training, selected, seeds, output / "recheck.jsonl")
    summary = dict(accepted=len(results), excluded=rejected, npcLosses=len(losses), recheckGames=games, results=results)
    dump(output / "review.json", summary)
    text = ["# 개인 대전 NPC 복기", "",
            f"정상 종료 {len(results)}판 중 NPC 패배 {len(losses)}판입니다. 미완료·오류·중복 등 {rejected}건을 제외했습니다.",
            "번호는 파일명 순서입니다. 남은 소환과 공격은 재검토 후보입니다. 그 수가 이득인지는 따로 검증해야 합니다.",
            "", "| 파일 번호 | NPC 덱 | 종료 턴 | 다시 볼 입력 |", "| ---: | --- | ---: | --- |"]
    for item in losses:
        title = decks[item["deck"]]["title"].replace("|", " ")
        marks = []
        for m in item["moments"]:
            what = "공격" if m["kind"] == "battle" else "에이스 포함 전개" if m["ace"] else "소환·세트"
            marks.append(f'{m["turn"]}턴 #{m["sequence"]} {what} {m["choices"]}개')
        text.append(f'| {item["fileNumber"]} | {item["deck"]} {title} | {item["turns"]} | {" · ".join(marks) or "해당 신호 없음"} |')
    text.extend(["", f"훈련용 기본 덱과 새 시드로 재점검할 대전은 {games}판입니다. 개인 입력과 패배 기록은 훈련 표본에 포함하지 않습니다."])
    (output / "review.md").write_text("\n".join(text) + "\n", encoding="utf-8")
    return summary


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path, help="Local PersonalReplays folder")
    parser.add_argument("--output", type=Path, required=True, help="Fresh local report folder")
    parser.add_argument("--recheck-seeds", type=int, nargs="+", default=(), help="Optional fresh training seeds for NPC self-play")
    args = parser.parse_args()
    summary = review(args.source, args.output, args.recheck_seeds)
    print({k: value for k, value in summary.items() if k != "results"})


if __name__ == "__main__":
    main()
