"""Run the native AI benchmark without starting the Unity Editor or game."""

import argparse
from collections import defaultdict
from concurrent.futures import ThreadPoolExecutor
import hashlib
import io
import json
import os
from pathlib import Path
import re
import subprocess
import tarfile

from benchmark_duel_ai import summarize


ROOT = Path(__file__).resolve().parents[1]
SCRIPTS = ROOT / "Assets/Scripts"
DRIVER = ROOT / "Tools/AiEvaluation/BackgroundMatchDriver.cs"
CARD_LOADER = ROOT / "Tools/AiEvaluation/BackgroundCardDatabase.cs"
POLICIES = ("DuelAiPolicy.json", "LinkComboPolicy.json")
CARD_INPUTS = ("cards_kr.json", "cards_prop.bin", "cardscripts.pack",
               "deck_effect_categories.bin", "duel_effect_labels_ko.tsv")


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def quoted(path):
    return f'"{path.as_posix()}"'


def compile_sources(compiler, response, options):
    response.write_text("\n".join(options) + "\n", encoding="utf-8")
    log = response.with_suffix(".compile.log")
    with log.open("wb") as stream:
        result = subprocess.run([*compiler, "/utf8output", "@" + str(response)], cwd=ROOT, stdout=stream,
                                stderr=subprocess.STDOUT, creationflags=subprocess.CREATE_NO_WINDOW)
    if result.returncode != 0:
        raise RuntimeError(log.read_text(encoding="utf-8-sig", errors="replace"))


def snapshot_previous(revision, work):
    commit = subprocess.check_output(["git", "rev-parse", "--verify", revision + "^{commit}"],
                                     cwd=ROOT, text=True).strip()
    inputs = [f"Assets/Resources/{name}" for name in POLICIES]
    archive = subprocess.check_output(["git", "archive", commit, "Assets/Scripts/AI", *inputs], cwd=ROOT)
    previous = work / "previous"
    previous.mkdir()
    sources = []
    with tarfile.open(fileobj=io.BytesIO(archive)) as bundle:
        for entry in bundle:
            if not entry.isfile():
                continue
            name = Path(entry.name).name
            if entry.name in inputs:
                (previous / name).write_bytes(bundle.extractfile(entry).read())
            elif name.endswith(".cs"):
                text = bundle.extractfile(entry).read().decode("utf-8-sig")
                target = previous / name
                target.write_text(text.replace("namespace YGOPortable.AI", "namespace YGOPortable.BenchmarkPrevious"),
                                  encoding="utf-8", newline="")
                sources.append(target)
    return commit, previous, sorted(sources)


def build_runtime(unity, bee_response, work, previous_sources, *, detached_previous=False, control_commit=None):
    baseline_control = control_commit is not None
    runtime = work / "Assembly-CSharp.dll"
    compiler = [str(unity / "NetCoreRuntime/dotnet.exe"), str(unity / "DotNetSdkRoslyn/csc.dll")]
    options = [line for line in bee_response.read_text(encoding="utf-8-sig").splitlines()
               if not line.startswith(("-out:", "-refout:", '"Assets/'))]
    # No result screens are shown by a console match. In particular, an older A/A pilot
    # may not expose the latest public-deck labels used by the Unity recap.
    options.append("/define:YGO_HEADLESS_AI")
    baseline_sources = {path.name: path for path in previous_sources} if baseline_control else {}
    sources = sorted(path for path in SCRIPTS.rglob("*.cs")
                     if not baseline_control or path.parent != SCRIPTS / "AI")
    sources.extend(SCRIPTS / "AI" / name for name in sorted(baseline_sources))
    source_hashes = {}
    snapshots = []
    for path in [*sources, DRIVER, CARD_LOADER]:
        if path.parent == SCRIPTS / "AI" and baseline_control:
            contents = baseline_sources[path.name].read_bytes().replace(
                b"namespace YGOPortable.BenchmarkPrevious", b"namespace YGOPortable.AI")
        elif baseline_control and path in (SCRIPTS / "Editor/TestDuelAiTactics.cs",
                                            SCRIPTS / "Editor/DuelAiTraining.cs"):
            # These helpers use revision-specific AI internals (including the training policy
            # factory). Keep the actual match evaluator and the common engine current.
            contents = subprocess.check_output(
                ["git", "show", f"{control_commit}:{path.relative_to(ROOT).as_posix()}"], cwd=ROOT)
        else:
            contents = path.read_bytes()
        relative = path.relative_to(ROOT)
        snapshot = work / "source" / relative
        snapshot.parent.mkdir(parents=True, exist_ok=True)
        snapshot.write_bytes(contents)
        source_hashes[relative.as_posix()] = hashlib.sha256(contents).hexdigest()
        if path not in (DRIVER, CARD_LOADER):
            snapshots.append(snapshot)
    runtime_sources = [path for path in snapshots if "Editor" not in path.relative_to(work / "source").parts]
    compile_sources(compiler, work / "runtime.rsp",
                    [*options, f"-out:{quoted(runtime)}", *(quoted(path) for path in runtime_sources + previous_sources)])

    shared = max((unity / "NetCoreRuntime/shared/Microsoft.NETCore.App").iterdir())
    editor_sources = [path for path in snapshots if "Editor" in path.relative_to(work / "source").parts]
    evaluator = []
    for path in editor_sources:
        if path.name not in ("AiMatchBenchmark.cs", "AiBattleProbe.cs"):
            evaluator.append(path)
            continue
        text = path.read_text(encoding="utf-8-sig")
        # Bind engine-free logging and the already loaded policy in the console host.
        text = text.replace("using Debug = UnityEngine.Debug;", "using Debug = YGOPortable.Editor.BackgroundLog;")
        text = text.replace("DuelAiPolicy.LoadIncluded()", "BackgroundMatchDriver.Policy")
        text = text.replace("LinkComboPolicy.LoadIncluded()", "BackgroundMatchDriver.Links")
        text = text.replace("JsonUtility.", "BackgroundMatchDriver.")
        target = work / path.name
        target.write_text(text, encoding="utf-8")
        evaluator.append(target)
    runner = work / "Assembly-CSharp-Editor.dll"
    editor_template = bee_response.with_name("Assembly-CSharp-Editor.rsp")
    engine_refs = [line for line in editor_template.read_text(encoding="utf-8-sig").splitlines()
                   if line.startswith("-r:") and "UnityReferenceAssemblies/" not in line
                   and "/Assembly-CSharp.ref.dll" not in line]
    framework_refs = sorted(path for path in shared.glob("*.dll") if
                            path.name in ("netstandard.dll", "mscorlib.dll") or
                            (path.name.startswith(("System.", "Microsoft.")) and ".Native" not in path.name))
    runner_defines = ["/define:YGO_BENCH_DETACHED_PREVIOUS"] if detached_previous else []
    compile_sources(compiler, work / "runner.rsp", ["/nologo", "/nostdlib+", "/optimize+", *runner_defines,
                    f"/out:{quoted(runner)}", "/main:YGOPortable.Editor.BackgroundMatchDriver",
                    "/r:" + quoted(runtime), *engine_refs,
                    *("/r:" + quoted(path) for path in framework_refs), *(quoted(path) for path in evaluator),
                    *(quoted(work / "source" / path.relative_to(ROOT)) for path in (DRIVER, CARD_LOADER))])
    runner.with_suffix(".runtimeconfig.json").write_text(json.dumps({
        "runtimeOptions": {"framework": {"name": "Microsoft.NETCore.App", "version": shared.name}},
    }), encoding="utf-8")
    return runner, source_hashes


def run_worker(index, jobs, fixtures, command, output, worker_env):
    worker_fixtures = output / f"fixtures-{index}.jsonl"
    worker_fixtures.write_text("\n".join(fixtures[index::jobs]) + "\n", encoding="utf-8")
    path = output / f"matches-{index}.jsonl"
    with path.open("wb") as matches, path.with_suffix(".stderr").open("wb") as errors:
        worker = subprocess.Popen([*command[:-1], str(worker_fixtures), command[-1]], cwd=output,
                                  stdout=matches, stderr=errors, env=worker_env, creationflags=subprocess.CREATE_NO_WINDOW)
        print(f"Worker {index}: PID {worker.pid}, {path}", flush=True)
        if worker.wait() != 0:
            raise RuntimeError(f"Worker {index} exited {worker.returncode}; see {errors.name}")
    return [json.loads(line) for line in path.read_bytes().splitlines()]


def describe_invalid_match(row, rival):
    candidate = row["candidate"]
    replay = row.get("replay") or []
    detail = {
        "matchup": row["matchup"], "seed": row["seed"], "candidate": candidate, "rival": rival,
        "turns": row.get("turns"), "responses": len(replay), "capped": bool(row.get("capped")),
        "nativeErrors": row.get("nativeErrors", 0), "error": row.get("error"),
        "retries": [side["retries"] for side in row.get("sides") or []],
    }
    if detail["capped"]:
        fields = ("player", "turn", "phase", "message", "hint", "answer")
        tail = [tuple(move.get(field) for field in fields) for move in replay[-32:]]
        for period in range(1, len(tail) // 4 + 1):
            cycle = tail[-period:]
            if tail[-4 * period:] != cycle * 4:
                continue
            seats = sorted({move[0] for move in cycle})
            detail["repeatedTail"] = {"period": period, "seats": seats,
                                      "messages": [move[3] for move in cycle]}
            break
    return detail


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("fixtures", type=Path, help="JSONL with Id, Seed, Seat, Era, Rival, Method, First, Second")
    parser.add_argument("output", type=Path, help="Fresh output directory")
    parser.add_argument("--baseline", default="HEAD", help="Git revision of the previous Master AI")
    parser.add_argument("--candidate-policy", type=Path, help="Test a local policy on the candidate seat only")
    parser.add_argument("--baseline-control", action="store_true",
                        help="Compile the baseline AI in both seats with the working-tree engine and benchmark")
    parser.add_argument("--jobs", type=int, choices=range(1, 9), default=3)
    parser.add_argument("--unity-data", type=Path, help="Unity Editor Data directory")
    parser.add_argument("--assets", type=Path, default=ROOT / "Assets/StreamingAssets",
                        help="StreamingAssets snapshot with its sibling Resources policy directory")
    parser.add_argument("--bee-response", type=Path, help="Existing current Unity Assembly-CSharp.rsp template")
    planning = parser.add_mutually_exclusive_group()
    planning.add_argument("--detached-candidate", action="store_true",
                          help="Use the gameplay planning worker for the candidate with 60 Hz polling")
    planning.add_argument("--detached-both", action="store_true",
                          help="Use both revisions' gameplay planning workers with the same 60 Hz polling; requires Rival=previous")
    args = parser.parse_args()
    output = args.output.resolve()
    fixture_path = args.fixtures.resolve(strict=True)
    fixtures = [line for line in fixture_path.read_text(encoding="utf-8-sig").splitlines() if line.strip()]
    expected = {(row["Id"], row["Seed"], row["Seat"]): row["Rival"] for row in map(json.loads, fixtures)}
    if not fixtures or len(expected) != len(fixtures) or any(seat not in (0, 1) for _, _, seat in expected):
        parser.error("Select nonempty fixtures with unique (Id, Seed, Seat) keys and seats 0 or 1.")
    if args.detached_both and set(expected.values()) not in ({"previous"}, {"included"}):
        parser.error("--detached-both requires one consistent previous or included rival.")
    if args.candidate_policy and args.baseline_control:
        parser.error("A baseline control cannot use a candidate policy.")
    if args.baseline_control and set(expected.values()) != {"previous"}:
        parser.error("--baseline-control requires Rival=previous in every fixture.")
    output.mkdir(parents=True)
    templates = sorted((path for path in (ROOT / "Library/Bee/artifacts").glob("*.dag/Assembly-CSharp.rsp")
                        if path.with_name("Assembly-CSharp-Editor.rsp").is_file()),
                       key=lambda path: path.stat().st_mtime, reverse=True)
    response = args.bee_response or next(iter(templates), None)
    if response is None:
        parser.error("A previously generated editor Assembly-CSharp.rsp is required.")
    project_version = (ROOT / "ProjectSettings/ProjectVersion.txt").read_text(encoding="utf-8-sig")
    version = re.search(r"^m_EditorVersion: (\S+)", project_version, re.MULTILINE)[1]
    unity = args.unity_data or Path(r"C:\Program Files\Unity\Hub\Editor") / version / "Editor/Data"
    commit, previous, sources = snapshot_previous(args.baseline, output)
    if args.detached_both and not any(path.name == "DetachedAiPlanning.cs" for path in sources):
        parser.error(f"--detached-both needs a baseline with detached planning. {commit[:12]} has no DetachedAiPlanning.cs.")
    assets = args.assets.resolve(strict=True)
    if args.baseline_control and any(json.loads((assets.parent / "Resources" / name).read_text(encoding="utf-8-sig")) !=
                                     json.loads((previous / name).read_text(encoding="utf-8-sig")) for name in POLICIES):
        parser.error("--baseline-control needs baseline and current policy assets to be identical.")
    runner, current = build_runtime(unity, response, output, sources, detached_previous=args.detached_both,
                                    control_commit=commit if args.baseline_control else None)
    print(f"Compiled Windows runtime and benchmark runner in {output}", flush=True)
    native = ROOT / "Assets/Plugins/x86_64/ygoengine.dll"
    worker_env = os.environ.copy()
    worker_env.pop("YGO_BENCH_CANDIDATE_POLICY", None)
    if args.candidate_policy:
        path = args.candidate_policy.resolve(strict=True)
        # Freeze the input before starting any workers. Never write to the game's Resources directory.
        proposed = output / "candidate-policy.json"
        proposed.write_bytes(path.read_bytes())
        worker_env["YGO_BENCH_CANDIDATE_POLICY"] = str(proposed)
    detached_candidate = args.detached_candidate or args.detached_both
    worker_env["YGO_BENCH_DETACHED_PLANNING"] = "1" if detached_candidate else "0"
    worker_env["YGO_BENCH_DETACHED_PREVIOUS"] = "1" if args.detached_both else "0"
    if detached_candidate:
        worker_env["YGO_BENCH_FRAME_RATE"] = "60"
    inputs = [native, *(assets / name for name in CARD_INPUTS), *(assets.parent / "Resources" / name for name in POLICIES)]
    (output / "manifest.json").write_text(json.dumps({
        "baselineCommit": commit, "candidateCommit": commit if args.baseline_control else None,
        "candidatePolicySha256": sha256(proposed) if args.candidate_policy else None,
        "unityVersion": version, "fixtureSha256": sha256(fixture_path),
        "fixtures": len(fixtures), "engine": "project OCGCore", "sources": current,
        "candidatePlanning": "detached" if detached_candidate else "synchronous",
        "rivalPlanning": "detached" if args.detached_both else "synchronous",
        "planningPollRate": int(worker_env.get("YGO_BENCH_FRAME_RATE", "0") or "0"),
        "inputs": {(path.relative_to(ROOT) if path.is_relative_to(ROOT) else path).as_posix():
                   sha256(path) for path in inputs},
        "runtimeSha256": sha256(output / "Assembly-CSharp.dll"), "runnerSha256": sha256(runner),
    }, indent=2), encoding="utf-8")
    command = [str(unity / "NetCoreRuntime/dotnet.exe"), str(runner), str(assets), str(unity / "Managed"),
               str(native), str(previous)]
    jobs = min(args.jobs, len(fixtures))
    with ThreadPoolExecutor(max_workers=jobs) as pool:
        tasks = [pool.submit(run_worker, index, jobs, fixtures, command, output, worker_env) for index in range(jobs)]
        matches = [row for task in tasks for row in task.result()]
    actual = {(row["matchup"], row["seed"], row["candidate"]) for row in matches}
    if actual != expected.keys() or len(actual) != len(matches):
        raise RuntimeError("Native benchmark output has missing or duplicate fixture keys.")
    openings = {}
    for row in matches:
        if "sides" not in row:
            continue
        key = row["matchup"], row["seed"]
        opening = [(side["deck"], side["initial"]) for side in row["sides"]]
        if openings.setdefault(key, opening) != opening:
            raise RuntimeError(f"A policy swap changed the ordered decks or opening hands for {key}.")
    compared = defaultdict(list)
    invalid = []
    invalid_details = []
    for row in matches:
        key = row["matchup"], row["seed"], row["candidate"]
        if (row.get("error") or row.get("capped") or row.get("nativeErrors") or row.get("winner", -1) < 0 or
                any(side["retries"] for side in row.get("sides", []))):
            invalid.append(key)
            invalid_details.append(describe_invalid_match(row, expected[key]))
        else:
            compared[expected[key]].append(row)
    (output / "summary.json").write_text(json.dumps({
        "scheduled": len(expected), "finishedCleanly": len(matches) - len(invalid),
        "invalidMatches": sorted(invalid),
        "invalidDetails": sorted(invalid_details, key=lambda entry: (entry["matchup"], entry["seed"], entry["candidate"])),
        "byOpponent": {rival: summarize(rows) for rival, rows in compared.items()},
    }, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"{len(matches) - len(invalid)}/{len(matches)} finished without native errors or retries.", flush=True)
    return bool(invalid)


if __name__ == "__main__":
    raise SystemExit(main())
