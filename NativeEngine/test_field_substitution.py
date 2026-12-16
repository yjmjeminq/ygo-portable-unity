"""Run a manual field replacement and union-substitute controls in bounded subprocesses."""

import argparse
import ctypes as ct
from pathlib import Path
import struct
import subprocess
import sys
from tempfile import TemporaryDirectory

from test_chain_limit import PROJECT, load_engine, make_fixture_pack, messages, uint


SIN = 1710476
GEAR = 42940404
WORLD = 27564031
DARK_HOLE = 53129443
FIELD = 47679935
CASES = ("unprotected", "other-field", "dark-hole", "last-field")


def scenario(engine, assets, pack, case):
    equip = case != "unprotected"
    other = case == "other-field"
    spell = DARK_HOLE if case == "dark-hole" else WORLD
    fixture = f"""
Debug.AddCard({FIELD},0,0,LOCATION_SZONE,5,POS_FACEUP)
Debug.AddCard({SIN},0,0,LOCATION_MZONE,0,POS_FACEUP_ATTACK,true)
Debug.AddCard({spell},0,0,LOCATION_HAND,0,POS_FACEDOWN)
"""
    if equip:
        fixture += f"Debug.AddCard({GEAR},0,0,LOCATION_MZONE,1,POS_FACEUP_ATTACK)\n"
    if other:
        fixture += f"Debug.AddCard({FIELD},1,1,LOCATION_SZONE,5,POS_FACEUP)\n"
    make_fixture_pack(assets / "cardscripts.pack", pack, fixture)
    assert engine.YGO_Init(str(assets / "cards_prop.bin").encode(), str(pack).encode()) == 0
    duel = engine.YGO_CreateDuel((ct.c_uint64 * 4)(1, 2, 3, 4), 0x2E800, 8000, 0, 0, 8000, 0, 0)
    assert duel
    identity = engine.YGO_QueryCardIdentity
    identity.restype = ct.c_uint32
    identity.argtypes = (ct.c_void_p, ct.c_uint8, ct.c_uint32, ct.c_uint32)

    def at(zone, seq):
        return identity(duel, 0, zone, seq)

    def spells():
        return [at(8, i) for i in range(5)]

    try:
        assert engine.YGO_LoadBaseScripts(duel)
        engine.YGO_StartDuel(duel)
        actions = [GEAR, spell] if equip else [spell]
        initial = None
        for _ in range(160):
            status = engine.YGO_Process(duel)
            packet = list(messages(engine, duel))
            assert all(m[0] != 1 for m in packet), "Illegal input"
            assert status != 0, "Duel finished prematurely"
            if status != 1:
                continue
            prompt = packet[-1]
            kind = prompt[0]
            if kind == 11:
                if initial is None:
                    initial = at(4, 0), at(4, 1), at(8, 5), at(2, 0)
                    monster, union, field, activation = initial
                    assert monster and field and activation and bool(union) == equip, initial
                if not actions:
                    assert at(8, 5) == (field if spell == DARK_HOLE else activation)
                    assert at(4, 0) == (monster if other or spell == DARK_HOLE else 0)
                    assert not at(4, 1)
                    assert [c for c in spells() if c] == ([union] if other else [])
                    grave = {at(16, i) for i in range(5)}
                    if equip and not other:
                        assert union in grave
                    if not other and spell != DARK_HOLE:
                        assert monster in grave
                    print(f"{case} passed", flush=True)
                    return
                code = actions.pop(0)
                if equip and code == spell:
                    assert at(4, 0) == monster and union in spells() and not at(4, 1)
                offset = 2
                for width in (10, 10, 7, 10, 10):
                    offset += 4 + uint(prompt, offset) * width
                codes = [uint(prompt, offset + 4 + 19 * i) for i in range(uint(prompt, offset))]
                assert code in codes, (code, codes)
                response = struct.pack("<i", (codes.index(code) << 16) | 5)
                print(f"{case} activating {code}", flush=True)
            elif kind == 16:
                response = struct.pack("<i", -1)
            elif kind == 15:
                assert uint(prompt, 11) == 1 and uint(prompt, 15) == SIN, prompt.hex()
                response = struct.pack("<IIB", 2, 1, 0)
            elif kind == 18:
                mask = uint(prompt, 3)
                zone = next(i for i in range(6) if not (mask & (1 << (i + 8))))
                response = bytes((0, 8, zone))
            elif kind in (12, 13):
                response = struct.pack("<i", 0)
            else:
                raise AssertionError(prompt.hex())
            engine.YGO_SetResponse(duel, response, len(response))
        raise AssertionError("No return to the Main Phase")
    finally:
        engine.YGO_DestroyDuel(duel)
        engine.YGO_Shutdown()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dll", type=Path, default=PROJECT / "Assets/Plugins/x86_64/ygoengine.dll")
    parser.add_argument("--assets", type=Path, default=PROJECT / "Assets/StreamingAssets")
    parser.add_argument("--case", choices=CASES)
    parser.add_argument("--worker", action="store_true", help=argparse.SUPPRESS)
    args = parser.parse_args()
    if args.worker:
        with TemporaryDirectory() as folder:
            scenario(load_engine(args.dll.resolve()), args.assets.resolve(), Path(folder) / "test.pack", args.case)
        return
    for case in [args.case] if args.case else CASES:
        subprocess.run([sys.executable, "-B", __file__, "--case", case, "--dll", str(args.dll),
                        "--assets", str(args.assets), "--worker"], check=True, timeout=6)


if __name__ == "__main__":
    main()
