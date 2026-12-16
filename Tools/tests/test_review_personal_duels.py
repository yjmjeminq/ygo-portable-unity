from copy import deepcopy
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import review_personal_duels as local


class PersonalDuelReviewTests(unittest.TestCase):
    def setUp(self):
        self.deck = dict(id=50160, charId=16, title="Test", seriesIdx=2, main=[54, 38], extra=[17], sigCard=17)
        self.roster = {self.deck["id"]: self.deck}
        self.rows = [
            dict(kind="start", id="private-id", localOnly=True, schema=1, aiSeat=1, humanSeat=0, humanGoesFirst=True,
                 aiMain=[38, 54], aiExtra=[17], humanMain=[12345678], humanDeckId="private-label", seed=["private-seed"],
                 opponentDeck=50160, opponentCharacter=16),
            dict(kind="response", sequence=1, player=0, actor="human", turn=1, replayViaSession=True, prompt=dict(playerId=0), answer="private-choice"),
            dict(kind="response", sequence=2, player=1, actor="ai", prompt=dict(playerId=1, messageType=11, canEp=True,
                 summonable=[dict(controller=0, code=12345678)], spSummonable=[dict(controller=1, code=17)], mSetable=[]),
                 replayViaSession=True, answer="07-00-00-00", turn=2),
            dict(kind="response_result", sequence=2, accepted=True, retryDelta=0),
            dict(kind="response_result", sequence=1, accepted=True, retryDelta=0),
            dict(kind="end", status="finished", complete=True, protocolClean=True, responses=2, retries=0, nativeErrors=0,
                 pendingResponses=0, rejectedResponses=0, winner=0, turns=5),
        ]

    def test_nested_ack_and_no_unrelated_identities(self):
        result = local.analyze(self.rows, self.roster)
        self.assertEqual(result["moments"], [dict(turn=2, sequence=2, choices=1, ace=True, kind="end")])
        self.assertNotIn("12345678", json.dumps(result))
        self.assertNotIn("private", json.dumps(result))

    def test_normal_summon_ace_but_not_a_monster_set(self):
        for key in ("summonable", "spSummonable", "mSetable"):
            with self.subTest(key=key):
                rows = deepcopy(self.rows)
                prompt = rows[2]["prompt"]
                prompt[key] = prompt.pop("spSummonable")
                prompt.setdefault("spSummonable", [])
                moment, = local.analyze(rows, self.roster)["moments"]
                self.assertEqual(moment["ace"], key != "mSetable")

    def test_rejects_incomplete_surrendered_or_modified(self):
        for index, changes in [(-1, dict(status="surrender")), (-1, dict(complete=False)), (-1, dict(retries=1)),
                               (0, dict(localOnly=1)), (0, dict(schema=True)), (2, dict(turn="private-name")),
                               (-1, dict(turns="private-id")), (-1, dict(winner=False)), (2, dict(turn=6)),
                               (1, dict(turn=-1)), (2, dict(player=True)), (1, dict(sequence=True)),
                               (0, dict(aiMain=[38])), (0, dict(aiSeat=0)), (2, dict(actor="human")),
                               (4, dict(accepted=False)), (3, dict(sequence=1)), (4, dict(retryDelta=1))]:
            with self.subTest(changes=changes):
                data = deepcopy(self.rows)
                data[index].update(changes)
                with self.assertRaises(ValueError):
                    local.analyze(data, self.roster)
        with self.assertRaises(ValueError):
            local.analyze(self.rows[:4] + self.rows[-1:], self.roster)

    def test_attack_review_does_not_infer_lethal_or_log_winner(self):
        data = deepcopy(self.rows)
        data[2].update(prompt=dict(playerId=1, messageType=10, canM2=True,
                                   attackable=[dict(controller=1)]), answer="02-00-00-00")
        self.assertEqual(local.analyze(data, self.roster)["moments"],
                         [dict(turn=2, sequence=2, choices=1, kind="battle")])
        data[-1]["winner"] = 1
        self.assertEqual(local.analyze(data, self.roster)["moments"], [])

    def test_distinct_training_rival_with_no_recorded_secrets(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp)
            for label in ("a", "duplicate", "unfinished.partial"):
                (path / (label + ".jsonl")).write_text("\n".join(map(json.dumps, self.rows)), encoding="utf-8")
            (path / "bad.jsonl").write_text("[]", encoding="utf-8")
            rival = dict(self.deck, id=50010, charId=1)
            held = dict(self.deck, id=50162)
            with patch.object(local, "roster", return_value=[self.deck, rival, held]), \
                    patch.object(local, "read", return_value={"decks": []}):
                result = local.review(path, path / "out", [411, 412])
            self.assertEqual((result["npcLosses"], result["accepted"], result["excluded"], result["recheckGames"]),
                             (1, 1, 3, 2))
            f = list(local.lines(path / "out/recheck.jsonl"))
            self.assertEqual([x["First"]["id"] for x in f], [50160, 50010])
            self.assertEqual([x["Second"]["id"] for x in f], [50010, 50160])
            self.assertEqual([x[("First", "Second")[x["Seat"]]]["id"] for x in f], [50160, 50160])
            self.assertEqual(local.recheck([self.deck, held, rival], {50162}, [7], path / "never.jsonl"), 0)
            for item in (path / "out").iterdir():
                self.assertNotRegex(item.read_text(encoding="utf-8"), "private|12345678")


if __name__ == "__main__":
    unittest.main()
