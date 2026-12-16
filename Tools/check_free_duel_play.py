"""Run the live NPC in Unity Play Mode with isolated saves and scripted player inputs."""
import argparse
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import uuid


ROOT = Path(__file__).resolve().parents[1]


def main():
    version = (ROOT / "ProjectSettings/ProjectVersion.txt").read_text().splitlines()[0].split()[-1]
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--unity", type=Path, default=Path("C:/Program Files/Unity/Hub/Editor") / version / "Editor/Unity.exe")
    parser.add_argument("--decks", nargs="+", type=int, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--active-starter", help="Use Normal AI on the player's starter ID, e.g. archetype-00dd.")
    parser.add_argument("--player-first", action="store_true", help="Make the player go first and check the NPC as seat 1.")
    parser.add_argument("--capture-summons", action="store_true", help="Save gate, impact and landing frames in actual Free Duels.")
    parser.add_argument("--summon-mode", choices=("full", "first", "brief"), default="full",
                        help="Playback during the actual NPC match after any scripted checks.")
    parser.add_argument("--check-summon-modes", action="store_true",
                        help="Test settings, pause and native Pendulum into Xyz before each normal match.")
    parser.add_argument("--check-deck-editor", action="store_true",
                        help="Edit, undo, save, reopen and draw a test hand in the live deck editor before each match.")
    args = parser.parse_args()
    unity = args.unity.resolve(strict=True)
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=False)
    logs = ROOT / "Logs"
    logs.mkdir(exist_ok=True)
    failures = []
    with tempfile.TemporaryDirectory(prefix="FreeDuelCheck-", dir=logs) as folder:
        worker = Path(folder).resolve()
        if worker.parent != logs.resolve():
            raise ValueError("Unexpected Unity project destination")
        for name in ("Packages", "ProjectSettings", "Assets"):
            shutil.copytree(ROOT / name, worker / name, ignore=shutil.ignore_patterns("__pycache__"))
        shutil.copy2(ROOT / "Tools/AiEvaluation/FreeDuelPlayCheck.cs", worker / "Assets/Scripts/Editor")
        settings = worker / "ProjectSettings/ProjectSettings.asset"
        original = settings.read_text(encoding="utf-8")
        for deck in args.decks:
            profile = "FreeDuelQA-" + uuid.uuid4().hex
            text, products = re.subn(r"(?m)^  productName:.*$", "  productName: " + profile, original)
            text, companies = re.subn(r"(?m)^  companyName:.*$", "  companyName: YGO Portable QA", text)
            if products != 1 or companies != 1:
                raise ValueError("Could not isolate the QA profile")
            settings.write_text(text, encoding="utf-8")
            target = output / str(deck)
            target.mkdir()
            env = dict(os.environ, YGO_PLAYCHECK_OUTPUT=str(target), YGO_PLAYCHECK_PROFILE=profile,
                       YGO_PLAYCHECK_DECK=str(deck), YGO_PLAYCHECK_STARTER=args.active_starter or "",
                       YGO_PLAYCHECK_SUMMONS="1" if args.capture_summons else "0",
                       YGO_PLAYCHECK_PLAYBACK=args.summon_mode,
                       YGO_PLAYCHECK_EDITOR="1" if args.check_deck_editor else "0",
                       YGO_PLAYCHECK_MODES="1" if args.check_summon_modes else "0",
                       YGO_PLAYCHECK_FIRST="1" if args.player_first else "0")
            log = target / "unity.log"
            cmd = [str(unity), "-batchmode", "-force-d3d11", "-projectPath", str(worker),
                   "-executeMethod", "YGOPortable.Editor.FreeDuelPlayCheck.Run", "-logFile", str(log)]
            print(f"Checking {deck} in Play Mode. Log {log}", flush=True)
            # Unity helpers can outlive the editor on Windows and keep their inherited
            # working directory open. The project itself is selected by -projectPath.
            result = subprocess.run(cmd, cwd=logs, env=env, timeout=750, creationflags=subprocess.CREATE_NO_WINDOW)
            status = [line for line in log.read_text(encoding="utf-8-sig", errors="replace").splitlines()
                      if line.startswith("[FREE PLAY] completed")]
            expected = ["board.png", "result.png"]
            if args.check_deck_editor:
                expected.extend(["deck-list.png", "deck-workspace.png", "deck-zoom.png", "deck-edited.png", "deck-advice.png", "deck-hand.png"])
            if result.returncode or not status or not all((target / name).is_file() for name in expected):
                failures.append(deck)
                print(f"Deck {deck} failed (exit {result.returncode}). See {log}", flush=True)
                errors = target / "errors.txt"
                if errors.is_file():
                    print(errors.read_text(encoding="utf-8-sig").splitlines()[0], flush=True)
            else:
                print(status[-1], flush=True)
    if failures:
        raise SystemExit(f"Play Mode checks failed for {failures}. See {output}")


if __name__ == "__main__":
    main()
