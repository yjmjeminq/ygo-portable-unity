import argparse
import hashlib
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import learn_duel_recovery as learn


class RecoveryTrainingTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.args = argparse.Namespace(**{name: self.root / name for name in
                                         ("cases", "control", "alternative", "output")})
        self.policy = self.root / "included.json"
        learn.dump(self.policy, {"version": 2, "weights": [1, 2]})
        policy = patch.object(learn, "POLICY", self.policy)
        policy.start()
        self.addCleanup(policy.stop)

    def branches(self, *, heldout=False, before="07-00-00-00", mismatched=False):
        args = self.args
        args.cases.mkdir()
        seeds = [101, 103, 107]
        alternative = "05-00-00-00"
        move = dict(card=213326, command=5, location=2)
        cases = [dict(case=[7, seed, 0], move=move, answer=alternative, step=1, name="E") for seed in seeds]
        learn.dump(args.cases / "index.json", dict(heldout=heldout, samples=cases))
        for folder, winner, answer in [(args.control, 1, before), (args.alternative, 0, alternative)]:
            folder.mkdir()
            fixture = args.cases / (folder.name + ".jsonl")
            fixture.write_text(answer)
            learn.dump(folder / "manifest.json", dict(fixtureSha256=hashlib.sha256(fixture.read_bytes()).hexdigest()))
            learn.dump(folder / "summary.json", dict(finishedCleanly=3, scheduled=3, invalidMatches=0))
            with (folder / "matches-0.jsonl").open("w") as stream:
                for seed in seeds:
                    sides = [dict(deck=i, initial=[12], retries=0) for i in (100, 101)]
                    replay = [dict(answer="different" if mismatched and winner == 1 else "same"), dict(answer=answer)]
                    stream.write(json.dumps(dict(seed=seed, matchup=7, candidate=0, winner=winner, sides=sides,
                                                 nativeErrors=0, replay=replay)) + "\n")

    def test_proposal_is_offline_and_preserves_weights(self):
        self.branches()
        before = self.policy.read_bytes()
        learn.fit(self.args)
        proposed = learn.load(self.args.output / "candidate.json")
        self.assertEqual(proposed.pop("recovery"), [dict(card=213326, command=5, location=2)])
        self.assertEqual(proposed, learn.load(self.policy))
        self.assertEqual(self.policy.read_bytes(), before)
        args = argparse.Namespace(proposal=self.args.output, seeds=[101, 202], output=self.root / "test")
        with self.assertRaisesRegex(ValueError, "unused seeds"):
            learn.evaluate(args)
        self.assertFalse(args.output.exists())

    def test_loss_review_deduplicates_flags_and_verifies_the_native_end(self):
        trace = dict(step=0, turn=3, monsters=0, interruptions=1, life=3000, attackTotal=0,
                     options=[dict(card=14, command=1), dict(card=14, command=1)])
        side = dict(deck=90, unusedDevelopmentTraces=[trace],
                    provenMissedBattleWins=0, uncompensatedAceTrades=0, linkMaterialDowngrades=0,
                    emptyMonsterEndTurns=1, selfDestructionWithoutEquipRuleLoss=0, wastedHandtraps=0)
        row = dict(sides=[side], matchup=6, seed=12, candidate=0, turns=4,
                   replay=[dict(player=0, turn=3, message=11, answer="07-00-00-00")])
        fixture = dict(First=dict(id=90, sigCard=14, title="test"))
        report = learn.loss_summary(row, fixture, 0)
        self.assertEqual(report["flags"], ["ace", "empty", "recovery", "stopped"])
        self.assertEqual(report["events"][0]["options"], [14])
        trace["options"] = [dict(card=14, command=5)]
        self.assertNotIn("ace", learn.loss_summary(row, fixture, 0)["flags"])
        row["replay"][0]["player"] = 1
        with self.assertRaisesRegex(ValueError, "End prompt"):
            learn.loss_summary(row, fixture, 0)
        trace["step"] = -1
        with self.assertRaisesRegex(ValueError, "Missing"):
            learn.loss_summary(row, fixture, 0)

    def test_review_excludes_playback_partial_and_unrecorded_matches(self):
        source = self.root / "source"
        source.mkdir()
        self.args.source = [source]
        for origin, result in [({"RecordedMatch": "tape"}, {}), ({"ResumeAtInspection": True}, {}),
                               ({"AlternateResponse": "01"}, {}), ({}, {"openingOnly": True}),
                               ({}, {"replay": []}), ({}, {"replay": None})]:
            with self.subTest(origin=origin, result=result):
                fixture = dict(Id=6, Seed=12, Seat=0, **origin)
                (source / "fixtures-0.jsonl").write_text(json.dumps(fixture), encoding="utf-8")
                row = dict(matchup=6, seed=12, candidate=0, replay=[{}])
                row.update(result)
                with patch.object(learn, "records", return_value=[row]), self.assertRaisesRegex(ValueError, "unforced"):
                    learn.review(self.args)
                self.assertFalse(self.args.output.exists())

    def test_all_character_pairs_swap_pilots_on_identical_decks(self):
        def sample(k):
            return dict(id=50000 + k, sigCard=10 + k, charId=k,
                        seriesIdx=5 if k in learn.VRAINS_RIVALS else 1 if 100 <= k <= 140 else 2)
        decks = [sample(k) for k in learn.PILOTS]
        rows = list(learn.pilot_pairs(decks, [23, 61]))
        self.assertEqual(rows, list(learn.pilot_pairs(decks, [23, 61])))
        self.assertEqual(len(rows), 12 * len(learn.PILOTS))
        self.assertEqual(len(rows), len({learn.fixture_key(r) for r in rows}))
        for left, right in zip(rows[::2], rows[1::2]):
            self.assertEqual(left["Seat"], 0)
            self.assertEqual(right, dict(left, Seat=1))
            first, second = left["First"], left["Second"]
            self.assertNotEqual(first["charId"], second["charId"])
            self.assertIn(learn.PILOTS[(left["Id"] - 76000) // 3], (first["charId"], second["charId"]))
            self.assertEqual(left["Era"] == "mixed", first["seriesIdx"] != second["seriesIdx"])

    def test_paired_loss_resumes_the_acting_seat_after_identical_prefix(self):
        source = self.root / "games"
        source.mkdir()
        self.args.source, self.args.recheck = source, True
        learn.dump(source / "summary.json", dict(scheduled=2, finishedCleanly=2, invalidMatches=[]))
        fixtures = [dict(Id=7, Seed=5, Era="GX", Method=0, Seat=i, Rival="previous",
                         First=dict(id=1, main=[15]), Second=dict(id=2, main=[14])) for i in range(2)]
        rows = []
        prompt = dict(turn=2, phase=4, player=1, message=15, hint=4, answer="00")
        for seat in (0, 1):
            sides = [dict(deck=i, initial=[10 + i], retries=0) for i in (1, 2)]
            rows.append(dict(sides=sides, seed=5, matchup=7, era="GX", method=0, nativeErrors=0, candidate=seat,
                             winner=1 - seat, replay=[prompt, dict(prompt, answer=str(seat))]))

        def run():
            for label, data in (("fixtures", fixtures), ("matches", rows)):
                (source / f"{label}-0.jsonl").write_text("".join(json.dumps(r) + "\n" for r in data), encoding="utf-8")
            learn.compare(self.args)

        fixtures[1]["Second"]["main"] = [7]
        with self.assertRaisesRegex(ValueError, "opening hands"):
            run()
        fixtures[1]["Second"]["main"] = [14]
        rows[0]["sides"][1]["initial"] = [999]
        with self.assertRaisesRegex(ValueError, "opening hands"):
            run()
        rows[0]["sides"][1]["initial"] = [12]
        run()
        report = learn.load(self.args.output / "comparison.json")
        self.assertEqual((report["stats"]["lost"], report["stats"]["recheckable"]), (1, 1))
        branch, = learn.lines(self.args.output / "recheck.jsonl")
        self.assertEqual((branch["Seat"], branch["InspectStep"]), (1, 1))
        self.assertTrue(branch["ResumeAtInspection"])
        self.assertEqual(learn.load(Path(branch["RecordedMatch"])), rows[1])

    def test_skip_incomparable_or_identical_decisions(self):
        base = dict(turn=1, phase=4, player=0, message=11, hint=0, answer="05")
        for other in (base, dict(base, player=1), dict(base, hint=2, answer="07")):
            pair = [dict(replay=[base]), dict(replay=[other])]
            self.assertIsNone(learn.first_difference(pair))
        pair = [dict(replay=[base, base]), dict(replay=[dict(base, phase=8), dict(base, answer="07")])]
        self.assertIsNone(learn.first_difference(pair))

    def test_controller_already_recovered(self):
        self.branches(before="01-00-00-00")
        self.assertEqual(list(learn.paired(self.args)), [])

    def test_training_preserves_previous_rules_and_reserves_all_source_seeds(self):
        self.branches()
        installed = dict(card=84941194, command=5, location=2)
        self.policy.write_text(json.dumps({"version": 2, "recovery": [installed]}))
        path = self.args.cases / "index.json"
        path.write_text(json.dumps(dict(learn.load(path), sourceSeeds=[101, 103, 107, 109])))
        learn.fit(self.args)
        model = learn.load(self.args.output / "candidate.json")
        self.assertEqual(model["recovery"][0], installed)
        self.assertEqual(len(model["recovery"]), 2)
        args = argparse.Namespace(proposal=self.args.output, seeds=[109, 210], output=self.root / "test")
        with self.assertRaisesRegex(ValueError, "unused seeds"):
            learn.evaluate(args)
        model["recovery"].reverse()
        (self.args.output / "candidate.json").write_text(json.dumps(model))
        with self.assertRaisesRegex(ValueError, "reordered"):
            learn.evaluate(args)

    def test_holdout_requires_seat_swaps(self):
        with self.assertRaisesRegex(ValueError, "swaps"):
            learn.fixtures(argparse.Namespace(pool="holdout", seeds=[37], one_seat=True))

    def test_rejects_holdout_training(self):
        self.branches(heldout=True)
        with self.assertRaisesRegex(ValueError, "matched training"):
            learn.fit(self.args)

    def test_rejects_divergent_prefix(self):
        self.branches(mismatched=True)
        with self.assertRaisesRegex(ValueError, "Prefix"):
            learn.fit(self.args)

    def test_rejects_changed_build(self):
        self.branches()
        path = self.args.control / "manifest.json"
        path.write_text(json.dumps(dict(learn.load(path), sources={"controller": "changed"})))
        with self.assertRaisesRegex(ValueError, "sources"):
            learn.fit(self.args)

    def test_rejects_a_match_played_entirely_in_fallback(self):
        self.branches()
        path = self.args.control / "matches-0.jsonl"
        matches = list(learn.lines(path))
        for side in matches[0]["sides"]:
            side.update(detachedRequested=16, detachedAccepted=0)
        path.write_text("".join(json.dumps(row) + "\n" for row in matches))
        with self.assertRaisesRegex(ValueError, "No planning result"):
            learn.fit(self.args)

    def test_requires_a_matching_end_option_on_the_correct_seat(self):
        move = dict(index=1, card=213326, command=5, location=2)
        rule = learn.rule_key(move)
        trace = dict(step=0, monsters=0, options=[move])
        for player in (0, 1):
            pair = {}
            for seat in (0, 1):
                action = "05-00-01-00" if player == seat else "07-00-00-00"
                replay = [dict(player=player, turn=1, phase=4, message=11, hint=0, answer=action)]
                sides = [dict(unusedDevelopmentTraces=[]) for _ in range(2)]
                if player != seat:
                    sides[player]["unusedDevelopmentTraces"] = [trace]
                pair[seat] = dict(replay=replay, sides=sides)
            self.assertEqual(learn.changed_end(pair, {rule}), rule)
            self.assertIsNone(learn.changed_end(pair, set()))
            pair[player]["replay"][0]["answer"] = "05-00-02-00"
            self.assertIsNone(learn.changed_end(pair, {rule}))

    def test_unrelated_wins_cannot_validate_an_unused_table(self):
        seeds = list(range(8))
        games = [dict(matchup=1, seed=seed, candidate=seat, winner=seat, replay=[],
                      sides=[dict(deck=d, initial=[1]) for d in (7, 12)])
                 for seed in seeds for seat in (0, 1)]
        with patch.object(learn, "records", return_value=games):
            result = learn.assess(None, seeds, False, [dict(card=213326, command=5, location=2)])
        self.assertLess(result["oneSidedP"], .05)
        self.assertFalse(result["validated"])

    def test_score_counts_harm_and_ignores_unchanged_pairs_in_sign_test(self):
        result = learn.score([dict(change=c) for c in [1, 1, 1, 0, 0, -1]])
        self.assertEqual(result, dict(comparisons=6, gained=3, lost=1, net=2, oneSidedP=5 / 16))
        self.assertEqual(learn.score([])["oneSidedP"], 1)


if __name__ == "__main__":
    unittest.main()
