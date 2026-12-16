"""Mine paired alternatives to ending with no monsters. Candidate files stay outside the game."""
import argparse
from collections import Counter, defaultdict
from itertools import chain
import hashlib
import json
import random
import subprocess
import sys
from math import comb
from pathlib import Path

from audit_free_duel import emit, matchups, read, roster


ROOT = Path(__file__).resolve().parents[1]
POLICY = ROOT / "Assets/Resources/DuelAiPolicy.json"


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def lines(path):
    with path.open(encoding="utf-8-sig") as src:
        for line in src:
            if line.strip():
                yield json.loads(line)


def dump(path, data):
    with path.open("x", encoding="utf-8") as out:
        json.dump(data, out, ensure_ascii=False, indent=2)
        out.write("\n")


def holdout(deck):
    # Same playable split as DuelAiTraining.IsHoldout.
    return deck % 5 == 2 or deck in (51079, 51209, 50369, 51409, 51779, 82024, 51824, 51854)


# Fixed character coverage for regression only. This intentionally uses both halves of
# the deck split and must never enter prepare()'s training pool.
PILOTS = (35, 16, 1, 10, 19, 3200, 3, 32, 119, 107, 109, 111, 120, 136, 137, 143, 181)
VRAINS_RIVALS = (143, 181, 177, 187, 189, 191)


def pilot_pairs(decks, seeds):
    groups = defaultdict(list)
    for deck in decks:
        if deck["charId"] in PILOTS or deck["charId"] in VRAINS_RIVALS:
            groups[deck["charId"]].append(deck)
    for round_index, seed in enumerate(seeds):
        rng = random.Random(seed)
        for index, pilot in enumerate(PILOTS):
            for slot in range(3):
                actor = rng.choice(groups[pilot])
                cross = slot == 1
                rivals = [entry for k, group in groups.items() if k != pilot for entry in group
                          if (entry["seriesIdx"] != actor["seriesIdx"]) == cross]
                rival = rng.choice(rivals)
                first, second = (actor, rival) if (index + round_index + slot) % 2 == 0 else (rival, actor)
                era = "mixed" if cross else {1: "GX", 2: "5DS", 5: "VRAINS"}[actor["seriesIdx"]]
                for seat in (0, 1):
                    yield dict(Id=76000 + 3 * index + slot, Seed=seed, Seat=seat, Era=era, Rival="previous",
                               Method=0, First=first, Second=second,
                               FirstTargets=[first["sigCard"]], SecondTargets=[second["sigCard"]])


def fixtures(args):
    if len(set(args.seeds)) != len(args.seeds) or args.one_seat and args.pool != "train":
        raise ValueError("Use distinct seeds. Evaluation always swaps pilots.")
    if args.pool == "pilots":
        vrains = [d for d in read("opponents_db.json")["decks"]
                  if d["seriesIdx"] == 5 and 51000 <= d["id"] < 52000 and d["charId"] in VRAINS_RIVALS]
        rows = pilot_pairs([*roster(), *vrains], args.seeds)
    else:
        decks = [d for d in roster() if args.pool == "all" or holdout(d["id"]) == (args.pool == "holdout")]
        rows = (row for seed in args.seeds for row in matchups(decks, seed, start=30000, both_seats=not args.one_seat))
    count, represented = 0, set()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    with args.output.open("x", encoding="utf-8") as out:
        for row in rows:
            out.write(json.dumps(row, ensure_ascii=False, separators=(",", ":")) + "\n")
            represented.update((row["First"]["id"], row["Second"]["id"]))
            count += 1
    print(f"Wrote {count} games for {len(represented)} {args.pool} decks.")


def fixture_key(d):
    return d["Id"], d["Seed"], d["Seat"]


def key(r):
    return r["matchup"], r["seed"], r["candidate"]


def records(directory):
    summary = load(directory / "summary.json")
    if summary["finishedCleanly"] != summary["scheduled"] or summary["invalidMatches"]:
        raise ValueError(f"Not a complete clean batch: {directory}")
    seen = set()
    for path in sorted(directory.glob("matches-*.jsonl")):
        for r in lines(path):
            if (key(r) in seen or r.get("winner") not in (0, 1) or r.get("capped") or r.get("error") or
                    r["nativeErrors"] or any(s["retries"] for s in r["sides"])):
                raise ValueError(f"Invalid or duplicate game in {path}")
            # A hung speculative duel can make both pilots fall back on every subsequent
            # request even though the foreground game still returns a valid winner.
            if (sum(s.get("detachedRequested", 0) for s in r["sides"]) >= 12 and
                    not any(s.get("detachedAccepted", 0) for s in r["sides"])):
                raise ValueError(f"No planning result in an entire game at {key(r)} in {path}")
            seen.add(key(r))
            yield r
    if len(seen) != summary["scheduled"]:
        raise ValueError("Missing game records")


def loss_summary(row, fixture, seat):
    """Use the recorded decision, never the final outcome, to label available actions."""
    side = row["sides"][seat]
    deck = fixture["First" if seat == 0 else "Second"]
    if deck["id"] != side["deck"]:
        raise ValueError("Recorded pilot and deck disagree")
    events, flags = [], set()
    if side["provenMissedBattleWins"]:
        flags.add("battle")
    if side["uncompensatedAceTrades"] or side["linkMaterialDowngrades"]:
        flags.add("material")
    if side["emptyMonsterEndTurns"]:
        flags.add("empty")
    if side["selfDestructionWithoutEquipRuleLoss"]:
        flags.add("self")
    if side["wastedHandtraps"]:
        flags.add("response")
    for tr in side["unusedDevelopmentTraces"]:
        step = tr["step"]
        if not 0 <= step < len(row["replay"]):
            raise ValueError("Missing recorded End prompt")
        decision = row["replay"][step]
        if (decision["player"], decision["message"], decision["turn"], decision["answer"]) != (
                seat, 11, tr["turn"], "07-00-00-00"):
            raise ValueError("Trace is not the recorded End prompt")
        options = sorted({m["card"] for m in tr["options"]})
        available = any(m["card"] == deck["sigCard"] and m["command"] in (0, 1) for m in tr["options"])
        if available:
            flags.add("ace")
        if not tr["monsters"]:
            flags.add("recovery")
            if tr["interruptions"]:
                flags.add("stopped")
        events.append(dict(step=step, turn=tr["turn"], options=options, aceAvailable=available,
                           bodies=tr["monsters"], interruptions=tr["interruptions"],
                           life=tr["life"], opposingAttack=tr["attackTotal"]))
    return dict(match=key(row), seat=seat, deck=deck["id"], title=deck["title"], ace=deck["sigCard"],
                turns=row["turns"], flags=sorted(flags), events=events)


def review(args):
    # Report only public board measurements and the losing pilot's own offered actions.
    # A remaining option is a lead, not proof that playing it wins.
    labels = dict(battle="검출된 전투 승리 누락", material="에이스 또는 링크 소재 손실",
                  ace="에이스 소환 후보를 두고 종료", stopped="견제 후 빈 몬스터 존과 남은 선택지",
                  recovery="빈 몬스터 존과 남은 선택지", empty="몬스터가 없는 턴 종료", self="자기 파괴 기록",
                  response="패 트랩 낭비 기록")
    losses, by_deck, seen = [], {}, set()
    games = 0
    for directory in args.source:
        fixtures = {fixture_key(f): f for p in directory.glob("fixtures-*.jsonl") for f in lines(p)}
        for row in records(directory):
            k = key(row)
            if k not in fixtures or k in seen:
                raise ValueError(f"Missing or repeated fixture {k}")
            seen.add(k)
            f = fixtures[k]
            if (f.get("ResumeAtInspection") or f.get("AlternateResponse") or f.get("RecordedMatch") or
                    row.get("openingOnly") or not row.get("replay")):
                raise ValueError("Review complete, unforced games only")
            for seat in (0, 1) if args.both else (row["candidate"],):
                games += 1
                deck = row["sides"][seat]["deck"]
                rec = by_deck.setdefault(deck, Counter())
                rec["games"] += 1
                if row["winner"] == seat:
                    rec["wins"] += 1
                    continue
                loss = loss_summary(row, f, seat)
                losses.append(loss)
                rec["losses"] += 1
                rec.update(loss["flags"])
    counts = Counter(flag for loss in losses for flag in loss["flags"])
    losses.sort(key=lambda r: (tuple(flag not in r["flags"] for flag in labels), r["match"], r["seat"]))
    out = args.output
    out.mkdir(parents=True, exist_ok=False)
    dump(out / "losses.json", dict(seats=games, losses=len(losses), flags=counts, byDeck=by_deck, rows=losses))
    rows = ["# 패배 리플레이 검토", "",
            f"{len(seen)}경기에서 {games}개 좌석을 확인했다. 패배한 좌석은 {len(losses)}개다.",
            "한 패배에 여러 항목이 겹칠 수 있다. 남은 행동의 효과는 같은 시점에서 다시 대전해야 판단할 수 있다.",
            "", "| 관측 항목 | 해당 패배 수 |", "| --- | ---: |"]
    rows.extend(f"| {label} | {counts[tag]} |" for tag, label in labels.items())
    rows.extend(["", "## 반복 확인할 덱", "", "| 덱 | 패배 / 대전 | 에이스 후보 | 빈 필드 전개 후보 |",
                 "| --- | ---: | ---: | ---: |"])
    for deck, rec in sorted(by_deck.items(), key=lambda kv: (-kv[1]["recovery"] - kv[1]["ace"], kv[0]))[:20]:
        if not (rec["recovery"] or rec["ace"]):
            continue
        title = next(loss["title"] for loss in losses if loss["deck"] == deck).replace("|", " ")
        rows.append(f'| {deck} {title} | {rec["losses"]}/{rec["games"]} | {rec["ace"]} | {rec["recovery"]} |')
    rows.extend(["", "## 재생 위치", "", "모든 패배의 선택지는 같은 폴더의 `losses.json`에 있다. 입력 번호는 0부터 센다.", "",
                 "| 매치 · 시드 · 정책 좌석 | 패배 좌석 | 덱 | 턴 · 입력 번호 | 확인할 선택 |",
                 "| --- | ---: | --- | --- | --- |"])
    names = {c["code"]: c["name"] for c in read("cards_kr.json")["cards"]}
    for loss in losses:
        eligible = [e for e in loss["events"] if e["aceAvailable"] or not e["bodies"]]
        if not eligible:
            continue
        event = min(eligible, key=lambda e: (not e["aceAvailable"], e["step"]))
        focus = [loss["ace"]] if event["aceAvailable"] else event["options"][:4]
        display = ", ".join(names.get(i, str(i)) for i in focus).replace("|", " ")
        identity = " · ".join(map(str, loss["match"]))
        rows.append(f'| {identity} | {loss["seat"]} | {loss["deck"]} | {event["turn"]}턴 · {event["step"]} | {display} |')
    (out / "review.md").write_text("\n".join(rows) + "\n", encoding="utf-8")
    print(f"Reviewed {len(seen)} games, {len(losses)} losses. {dict(counts)}")


def opportunities(r, player, cards, required):
    # Sample both eventual winners and losers. Neither the outcome nor hidden cards decide which action to try.
    seen = set()
    for tr in r["sides"][player]["unusedDevelopmentTraces"]:
        if tr["monsters"] or tr["life"] <= tr["attackTotal"]:
            continue  # Emergency defense has its own rules and tests.
        for move in tr["options"]:
            code, cmd, loc = move["card"], move["command"], move["location"]
            card = cards[code]
            if cmd == 0 and (card["level"] > 4 or card["atk"] < tr["opposingAttack"] or
                             code in (14558127, 97268402, 23434538, 59438930, 94145021)):
                continue
            if cmd == 5 and loc not in (2, 8, 16):
                continue
            if cmd == 1 and loc not in (2, 16):
                continue
            rule = code, cmd, loc
            if rule in seen or required is not None and rule not in required:
                continue
            seen.add(rule)
            yield tr, move


def rule_key(item):
    return item["card"], item["command"], item["location"]


def prepare(args):
    cards = {c["code"]: c for c in read("cards_kr.json")["cards"]}
    decks = {d["id"]: d for d in roster()}
    required = {rule_key(r) for r in load(args.rules)["recovery"]} if args.rules else None
    out = args.output.resolve()
    out.mkdir(parents=True, exist_ok=False)
    (out / "tapes").mkdir()
    index, seen, source_seeds = [], set(), set()
    with (out / "control.jsonl").open("x", encoding="utf-8") as controls, \
            (out / "alternative.jsonl").open("x", encoding="utf-8") as alternatives:
        for directory in args.source:
            fixtures = {fixture_key(f): f for path in directory.glob("fixtures-*.jsonl") for f in lines(path)}
            for r in records(directory):
                source_seeds.add(r["seed"])
                f = fixtures[key(r)]
                if f.get("ResumeAtInspection") or f.get("AlternateResponse"):
                    raise ValueError("Mining a previous intervention would bias the sample")
                if any(holdout(deck["id"]) != args.heldout or
                       any(decks[deck["id"]][pile] != deck[pile] for pile in ("main", "extra"))
                       for deck in (f["First"], f["Second"])):
                    raise ValueError("Deck leakage or modified source deck")
                recorded = r if r.get("replay") else load(Path(f["RecordedMatch"]))
                if key(recorded) != key(r) or recorded["winner"] != r["winner"]:
                    raise ValueError("Audit and original transcript differ")
                for seat in range(2):
                    case = r["matchup"], r["seed"], seat
                    if case in seen:
                        continue  # Same shuffled duel is one sample per seat.
                    choices = list(opportunities(r, seat, cards, required))
                    if not choices:
                        continue
                    seen.add(case)
                    tr, move = min(choices, key=lambda pair: (pair[0]["step"], -pair[1]["command"], pair[1]["index"]))
                    step = tr["step"]
                    action = recorded["replay"][step]
                    if action["player"] != seat or action["message"] != 11 or action["answer"] != "07-00-00-00":
                        raise ValueError(f"Not an End decision: {case} step {step}")
                    tape = out / "tapes" / ("-".join(map(str, case)) + ".json")
                    dump(tape, recorded)
                    data = {k: f[k] for k in ("First", "Second", "Id", "Seed", "Era", "Method")}
                    data.update(Seat=seat, Rival="previous", RecordedMatch=str(tape), InspectStep=step, ResumeAtInspection=True)
                    controls.write(json.dumps(data, ensure_ascii=False) + "\n")
                    code = (move["index"] << 16) | move["command"]
                    data["AlternateResponse"] = code.to_bytes(4, "little").hex("-").upper()
                    alternatives.write(json.dumps(data, ensure_ascii=False) + "\n")
                    index.append(dict(case=case, step=step, turn=tr["turn"], interrupted=bool(tr["interruptions"]),
                                      originalLoss=r["winner"] != seat, deck=r["sides"][seat]["deck"],
                                      name=cards[move["card"]]["name"], move=move, answer=data["AlternateResponse"]))
    dump(out / "index.json", {"heldout": args.heldout, "sourceSeeds": sorted(source_seeds), "samples": index})
    print(f"Collected {len(index)} empty-field decisions including {sum(x['originalLoss'] for x in index)} losses.")


def score(samples):
    gains = sum(x["change"] == 1 for x in samples)
    losses = sum(x["change"] == -1 for x in samples)
    discordant = gains + losses
    p = sum(comb(discordant, i) for i in range(gains, discordant + 1)) / (2 ** discordant)
    return dict(comparisons=len(samples), gained=gains, lost=losses, net=gains - losses, oneSidedP=p)


def paired(args):
    left, right = (load(d / "manifest.json") for d in (args.control, args.alternative))
    for field in ("baselineCommit", "candidateCommit", "candidatePolicySha256", "candidatePlanning", "rivalPlanning", "planningPollRate",
                  "sources", "inputs"):
        if left.get(field) != right.get(field):
            raise ValueError(f"Branch builds differ in {field}")
    for manifest, filename in ((left, "control.jsonl"), (right, "alternative.jsonl")):
        if manifest["fixtureSha256"] != hashlib.sha256((args.cases / filename).read_bytes()).hexdigest():
            raise ValueError("Wrong experiment input")
    before, after = ({key(r): r for r in records(d)} for d in (args.control, args.alternative))
    index = load(args.cases / "index.json")
    if index["heldout"] or set(before) != set(after) or set(before) != {tuple(x["case"]) for x in index["samples"]}:
        raise ValueError("Only complete matched training samples may update the proposal")
    for item in index["samples"]:
        k = tuple(item["case"])
        a, b, i = before[k], after[k], item["step"]
        if (a["replay"][:i] != b["replay"][:i] or b["replay"][i]["answer"] != item["answer"] or
                any((x["deck"], x["initial"]) != (y["deck"], y["initial"]) for x, y in zip(a["sides"], b["sides"]))):
            raise ValueError(f"Prefix, action or opening mismatch at {k}")
        if a["replay"][i]["answer"] != "07-00-00-00":
            continue  # The controller already continued. Never reward overriding a different action.
        item["change"] = int(b["winner"] == k[2]) - int(a["winner"] == k[2])
        yield item


def fit(args):
    groups = defaultdict(list)
    for row in paired(args):
        groups[rule_key(row["move"])].append(row)
    report = []
    for rule, examples in groups.items():
        values = score(examples)
        independent = len({x["case"][1] for x in examples})
        report.append(dict(card=rule[0], command=rule[1], location=rule[2], name=examples[0]["name"],
                           seeds=independent, **values))
    report.sort(key=lambda s: (-s["net"], s["oneSidedP"], s["card"]))
    # Screening only. A training win is never a release gate.
    shortlist = [r for r in report if r["comparisons"] >= 3 and r["seeds"] >= 2 and r["net"] >= 2 and
                 r["oneSidedP"] <= .25]
    model = load(POLICY)
    installed = model.get("recovery") or []
    known = {rule_key(r) for r in installed}
    additions = [dict(zip(("card", "command", "location"), rule_key(r)))
                 for r in shortlist if rule_key(r) not in known]
    model["recovery"] = installed + additions
    index = load(args.cases / "index.json")
    args.output.mkdir(parents=True, exist_ok=False)
    dump(args.output / "report.json", dict(summary=score(list(chain.from_iterable(groups.values()))),
                                           trainingSeeds=index.get("sourceSeeds") or sorted({r["case"][1] for r in index["samples"]}),
                                           groups=report, decisions=list(chain.from_iterable(groups.values()))))
    dump(args.output / "candidate.json", model)
    print(f"Compared {sum(map(len, groups.values()))} decisions. {len(additions)} new candidate rules. No asset changed.")


def run_matches(args, fixtures, directory, policy=None):
    command = [sys.executable, "-B", "-X", "utf8", str(ROOT / "Tools/run_background_ai.py"),
               str(fixtures.resolve()), str(directory.resolve()), "--baseline", args.baseline,
               "--jobs", str(args.jobs), "--detached-both"]
    if policy:
        command += ["--candidate-policy", str(policy.resolve())]
    subprocess.run(command, cwd=ROOT, check=True)


def focus_matches(decks, path, codes, seed, swap):
    # Preselect by deck composition only. Never filter on draws, decisions, or match outcomes.
    exposed = [deck for deck in decks if codes.intersection(deck["main"])]
    if not exposed:
        raise ValueError("No independent deck can exercise this proposal")
    rng = random.Random(seed)
    with path.open("x", encoding="utf-8") as batch:
        for i, deck in enumerate(exposed):
            choices = [d for d in decks if d["seriesIdx"] == deck["seriesIdx"] and d["charId"] != deck["charId"]]
            rival = rng.choice(choices)
            first, second = (rival, deck) if swap else (deck, rival)
            for seat in (0, 1):
                row = dict(Id=50000 + i, Seed=seed, Seat=seat, Era="GX" if first["seriesIdx"] == 1 else "5DS",
                           Rival="included", Method=0, First=first, Second=second, FirstTargets=[first["sigCard"]],
                           SecondTargets=[second["sigCard"]])
                batch.write(json.dumps(row, ensure_ascii=False, separators=(",", ":")) + "\n")


def evaluate(args):
    # Never compare a new table and new code at the same time. The rival uses the same
    # working-tree runtime with only the shipped policy. Seats are swapped on identical hands.
    model = load(args.proposal / "candidate.json")
    policy = load(POLICY)
    if {k: v for k, v in model.items() if k != "recovery"} != {k: v for k, v in policy.items() if k != "recovery"}:
        raise ValueError("Candidate changed weights outside the recovery table")
    installed = policy.get("recovery") or []
    proposed = model.get("recovery") or []
    if proposed[:len(installed)] != installed:
        raise ValueError("The proposal removed or reordered an installed rule")
    additions = proposed[len(installed):]
    if not additions:
        print("No candidate passed training. Keeping the included policy.")
        return
    training_seeds = set(load(args.proposal / "report.json")["trainingSeeds"])
    if len(set(args.seeds)) != len(args.seeds) or training_seeds.intersection(args.seeds):
        raise ValueError("Evaluation needs distinct unused seeds")
    test = [deck for deck in roster() if holdout(deck["id"])]
    out = args.output
    out.mkdir(parents=True, exist_ok=False)
    fixtures = out / "evaluation.jsonl"
    with fixtures.open("xb") as batch:
        for i, seed in enumerate(args.seeds):
            path = out / f"seed-{seed}.jsonl"
            if args.focus:
                focus_matches(test, path, {r["card"] for r in additions}, seed, i % 2)
            else:
                emit(test, path, seed, rival="included")
            batch.write(path.read_bytes())
    run_matches(args, fixtures, out / "matches", args.proposal / "candidate.json")
    result = assess(out / "matches", args.seeds, args.focus, additions)
    dump(out / "evaluation.json", result)
    print(result, "No installed policy was overwritten.")


def first_difference(pair):
    """Stop at the first different response. A later prompt is no longer a controlled comparison."""
    for index, (a, b) in enumerate(zip(pair[0]["replay"], pair[1]["replay"])):
        if a == b:
            continue
        if (any(a[k] != b[k] for k in ("turn", "phase", "player", "message", "hint")) or
                a["player"] not in (0, 1) or a["answer"] == b["answer"]):
            return None
        return dict(step=index, turn=a["turn"], player=a["player"], message=a["message"])
    return None


def compare(args):
    """Compare paired full games from one batch. Keep replay branches outside the training pool."""
    fixtures = {}
    for path in args.source.glob("fixtures-*.jsonl"):
        for f in lines(path):
            k = fixture_key(f)
            if (k in fixtures or f["Seat"] not in (0, 1) or f.get("Rival") != "previous" or
                    f.get("RecordedMatch") or f.get("ResumeAtInspection") or f.get("AlternateResponse")):
                raise ValueError(f"Expected unique, unforced matches against the previous AI at {k}")
            fixtures[k] = f
    pairs = defaultdict(dict)
    for row in records(args.source):
        k = key(row)
        f = fixtures.get(k)
        if (not f or row.get("openingOnly") or not row.get("replay") or len(row["sides"]) != 2 or
                row["era"] != f["Era"] or row["method"] != f["Method"] or
                any(side["deck"] != f[name]["id"] or not side.get("initial")
                    for side, name in zip(row["sides"], ("First", "Second")))):
            raise ValueError(f"Expected a full game matching the assigned decks at {k}")
        pairs[k[:2]][k[2]] = row
    if not pairs or len(fixtures) != 2 * len(pairs):
        raise ValueError("Missing games or unpaired fixtures")

    changes, branches = [], []
    for (matchup, seed), pair in sorted(pairs.items()):
        left = fixtures.get((matchup, seed, 0))
        if (set(pair) != {0, 1} or not left or dict(left, Seat=1) != fixtures.get((matchup, seed, 1)) or
                any(a["initial"] != b["initial"] for a, b in zip(pair[0]["sides"], pair[1]["sides"]))):
            raise ValueError(f"Different seats, decks or opening hands at {matchup}, {seed}")
        change = sum(row["winner"] == seat for seat, row in pair.items()) - 1
        diff = first_difference(pair)
        changes.append(dict(matchup=matchup, seed=seed, change=change, firstDifference=diff))
        # The native resume API accepts idle commands and card selections only.
        if change < 0 and diff and diff["message"] in (11, 15):
            seat = diff["player"]
            branches.append((fixtures[matchup, seed, seat], pair[seat], diff["step"]))

    stats = score(changes)
    stats.update(games=2 * len(pairs), candidateWins=len(pairs) + stats["net"],
                 split=len(pairs) - stats["gained"] - stats["lost"], recheckable=len(branches))
    args.output.mkdir(parents=True, exist_ok=False)
    dump(args.output / "comparison.json", dict(stats=stats, pairs=changes))
    if args.recheck and branches:
        tapes = args.output / "tapes"
        tapes.mkdir()
        with (args.output / "recheck.jsonl").open("x", encoding="utf-8") as out:
            for fixture, row, step in branches:
                tape = tapes / ("-".join(map(str, key(row))) + ".json")
                dump(tape, row)
                data = dict(fixture, RecordedMatch=str(tape.resolve()), InspectStep=step, ResumeAtInspection=True)
                out.write(json.dumps(data, ensure_ascii=False) + "\n")
    print(stats, "A first difference is a replay point, not proof of causation.")


def changed_end(pair, rules):
    # A timing difference can change a winner without ever exercising the table.
    # Count only the first divergence after identical native inputs, at an actual End
    # decision of the included controller. Both runs have the same acting player here.
    for step, (left, right) in enumerate(zip(pair[0]["replay"], pair[1]["replay"])):
        if left == right:
            continue
        player = left["player"]
        if left["message"] != 11 or any(left[k] != right[k] for k in ("turn", "phase", "player", "message", "hint")):
            return None
        candidate, control = (left, right) if player == 0 else (right, left)
        if control["answer"] != "07-00-00-00":
            return None
        action = int.from_bytes(bytes.fromhex(candidate["answer"].replace("-", "")), "little")
        for trace in pair[1 - player]["sides"][player]["unusedDevelopmentTraces"]:
            if trace["step"] != step or trace["monsters"]:
                continue
            for move in trace["options"]:
                rule = rule_key(move)
                if ((move["index"] << 16) | move["command"]) == action and rule in rules:
                    return rule
        return None
    return None


def assess(directory, seeds, focus, recovery):
    results = defaultdict(dict)
    for r in records(directory):
        results[(r["matchup"], r["seed"])][r["candidate"]] = r
    if {key[1] for key in results} != set(seeds):
        raise ValueError("Evaluation seed coverage changed")
    changes = []
    observed = {rule_key(r): [] for r in recovery}
    for pair in results.values():
        if set(pair) != {0, 1} or any((x["deck"], x["initial"]) != (y["deck"], y["initial"])
                                      for x, y in zip(pair[0]["sides"], pair[1]["sides"])):
            raise ValueError("Mismatched evaluation seats or hands")
        outcome = {"change": sum(int(row["winner"] == seat) for seat, row in pair.items()) - 1}
        changes.append(outcome)
        rule = changed_end(pair, observed)
        if rule is not None:
            observed[rule].append(outcome)
    evidence = [dict(card=card, command=command, location=location, **score(rows))
                for (card, command, location), rows in observed.items()]
    direct = score(list(chain.from_iterable(observed.values())))
    result = score(changes)
    result.update(decks=len({s["deck"] for pair in results.values() for s in pair[0]["sides"]}),
                  focus=focus, seeds=seeds, games=len(changes) * 2,
                  candidateWins=len(changes) + result["net"],
                  confirmedFirstChanges=direct, byRule=evidence,
                  validated=len(set(seeds)) >= 3 and result["net"] > 0 and result["oneSidedP"] <= .05 and
                  direct["oneSidedP"] <= .05 and all(rule["net"] > 0 for rule in evidence))
    return result


def cycle(args):
    root = args.output
    root.mkdir(parents=True, exist_ok=False)
    prepare(argparse.Namespace(source=args.source, output=root / "cases", heldout=False, rules=None))
    cases = root / "cases"
    if not load(cases / "index.json")["samples"]:
        print("No eligible samples. Keeping the included policy.")
        return
    for name in ("control", "alternative"):
        run_matches(args, cases / f"{name}.jsonl", root / name)
    fit(argparse.Namespace(cases=cases, control=root / "control", alternative=root / "alternative",
                           output=root / "proposal"))
    evaluate(argparse.Namespace(proposal=root / "proposal", output=root / "validation",
                                seeds=args.seeds, jobs=args.jobs, baseline=args.baseline, focus=args.focus))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(required=True)
    report = commands.add_parser("review", help="Summarize full-game losses by deck and verified replay step.")
    report.add_argument("source", type=Path, nargs="+")
    report.add_argument("--output", type=Path, required=True)
    report.add_argument("--both", action="store_true", help="Count both seats of a self-play collection.")
    report.set_defaults(run=review)
    comparison = commands.add_parser("compare", help="Compare both seats and locate the first different choice.")
    comparison.add_argument("source", type=Path, help="One clean previous-AI batch with swapped seats.")
    comparison.add_argument("--output", type=Path, required=True)
    comparison.add_argument("--recheck", action="store_true", help="Export supported lost pairs for native replay.")
    comparison.set_defaults(run=compare)
    games = commands.add_parser("fixtures", help="Create reproducible Free Duel inputs for run_background_ai.py.")
    games.add_argument("--pool", choices=("train", "holdout", "all", "pilots"), required=True)
    games.add_argument("--seeds", type=int, nargs="+", required=True)
    games.add_argument("--one-seat", action="store_true", help="Only for self-play collection on training decks.")
    games.add_argument("--output", type=Path, required=True)
    games.set_defaults(run=fixtures)
    generate = commands.add_parser("prepare", help="Build one-step interventions and fresh controls.")
    generate.add_argument("source", type=Path, nargs="+")
    generate.add_argument("--output", type=Path, required=True)
    generate.add_argument("--heldout", action="store_true", help="Only accept evaluation decks. Never fit these samples.")
    generate.add_argument("--rules", type=Path, help="Restrict interventions to an existing proposal.")
    generate.set_defaults(run=prepare)
    train = commands.add_parser("fit", help="Rank verified changes in match outcome using paired training games.")
    for name in ("cases", "control", "alternative", "output"):
        train.add_argument(name, type=Path)
    train.set_defaults(run=fit)
    test = commands.add_parser("evaluate", help="Test only the proposed table against the installed model.")
    test.add_argument("proposal", type=Path)
    test.set_defaults(run=evaluate)
    loop = commands.add_parser("cycle", help="Mine, replay, fit, and independently test a local proposal.")
    loop.add_argument("source", type=Path, nargs="+")
    loop.set_defaults(run=cycle)
    for sub in (test, loop):
        sub.add_argument("--output", type=Path, required=True)
        sub.add_argument("--jobs", type=int, default=4)
        sub.add_argument("--baseline", default="HEAD")
        sub.add_argument("--seeds", type=int, nargs="+", required=True)
        sub.add_argument("--focus", action="store_true", help="Pair each exposed holdout deck with an independent rival.")
    args = parser.parse_args()
    args.run(args)


if __name__ == "__main__":
    main()
