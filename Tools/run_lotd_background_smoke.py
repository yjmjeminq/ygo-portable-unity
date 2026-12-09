"""Run project Master AI on two verified LOTD decks without launching Unity or LOTD."""

import argparse
import hashlib
import json
from pathlib import Path
import re
import shutil
import subprocess
import tempfile

from audit_lotd_reference import audit
from build_opponent_deck_levels import ROOT, STREAMING, archive_metadata, read_originals


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("installation", type=Path)
    parser.add_argument("assembly", type=Path, help="explicitly select the compiled project Assembly-CSharp.dll")
    parser.add_argument("--unity-data", type=Path, help="Unity Editor Data directory containing Roslyn and reference libraries")
    parser.add_argument("--decks", nargs=2, default=("1classic_01a_yugimuto", "1classic_01b_joey"))
    args = parser.parse_args()
    installation = args.installation.resolve(strict=True)
    assembly = args.assembly.resolve(strict=True)
    if assembly.name != "Assembly-CSharp.dll":
        parser.error("assembly must be the compiled project Assembly-CSharp.dll")

    version_file = (ROOT / "ProjectSettings" / "ProjectVersion.txt").read_text(encoding="utf-8")
    version = re.search(r"^m_EditorVersion: (\S+)", version_file, re.MULTILINE)[1]
    unity = args.unity_data or Path(r"C:\Program Files\Unity\Hub\Editor") / version / "Editor/Data"
    runtime = unity / "NetCoreRuntime"
    dotnet = runtime / "dotnet.exe"
    shared = max((runtime / "shared/Microsoft.NETCore.App").iterdir())
    managed = unity / "Managed"

    report = audit(installation)
    if report["deck_payloads"] != report["byte_identical_staged_decks"]:
        parser.error("project staged decks do not match the LOTD archive")
    ids, characters, metadata = archive_metadata(installation)
    roster = read_originals(ROOT / "Assets/Data/Decks/Original", ids, characters, metadata)
    all_decks = {name: deck for decks in roster.values() for name, deck in decks}
    if any(name not in all_decks or name not in metadata for name in args.decks):
        parser.error("both deck names must match archive metadata")

    native = ROOT / "Assets/Plugins/x86_64/ygoengine.dll"
    print(json.dumps({
        "engine": "project OCGCore",
        "pilots": ["project Master", "project Master"],
        "policy_sha256": {
            name: hashlib.sha256((ROOT / "Assets/Resources" / name).read_bytes()).hexdigest()
            for name in ("DuelAiPolicy.json", "LinkComboPolicy.json")
        },
        "assembly_sha256": hashlib.sha256(assembly.read_bytes()).hexdigest(),
        "native_sha256": hashlib.sha256(native.read_bytes()).hexdigest(),
        "decks": args.decks,
    }), flush=True)
    with tempfile.TemporaryDirectory(prefix="ygo-lotd-background-") as directory:
        work = Path(directory)
        shutil.copyfile(assembly, work / assembly.name)
        runner = work / "Assembly-CSharp-Editor.dll"
        fixture = work / "decks.json"
        fixture.write_text(json.dumps([{"name": name, **all_decks[name]} for name in args.decks]), encoding="utf-8")
        runner.with_suffix(".runtimeconfig.json").write_text(json.dumps({
            "runtimeOptions": {"framework": {"name": "Microsoft.NETCore.App", "version": shared.name}}
        }), encoding="utf-8")
        reduced_refs = ("System.Private.CoreLib", "System.Runtime", "System.Console", "System.Runtime.Loader",
                        "System.Runtime.InteropServices", "System.Text.Json", "System.Memory", "System.Collections",
                        "System.IO.FileSystem", "System.Linq", "netstandard")
        subprocess.run([str(dotnet), str(unity / "DotNetSdkRoslyn/csc.dll"), "/nologo", "/noconfig", "/nostdlib+",
                        f"/out:{runner}", f"/r:{assembly}",
                        f"/r:{managed / 'UnityEngine/UnityEngine.CoreModule.dll'}",
                        *(f"/r:{shared / (ref + '.dll')}" for ref in reduced_refs),
                        str(Path(__file__).with_name("LotdBackgroundSmoke.cs")),
                        str(Path(__file__).with_name("AiEvaluation") / "BackgroundCardDatabase.cs")], check=True, timeout=30)
        subprocess.run([str(dotnet), str(runner), str(STREAMING), str(managed), str(native), str(fixture)],
                       cwd=work, check=True, timeout=180)


if __name__ == "__main__":
    main()
