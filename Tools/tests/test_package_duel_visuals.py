"""Regression checks for local duel visual packs."""
from pathlib import Path
import sys
import tempfile
import unittest
import zipfile

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from package_duel_visuals import package_visuals


class SummonMediaTests(unittest.TestCase):
    def test_only_supported_visuals_survive(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp) / "source"
            kept = {"Effects/Summon.png", "Effects/Break.PNG", "Audio/SpecialSummon.wav", "Hud/SummonLevel.png",
                    "CutIns/variant.jpg", "cardart.pack"}
            omitted = {"Effects/Fusion_Vortex.png", "Effects/Synchro_Rings.PNG", "Effects/Xyz_Galaxy.png",
                       "Effects/Link_Circuit.png", "Effects/Link.mp4", "Effects/Fusion.MP4", "CutIns/obsolete.mp4"}
            for name in kept | omitted:
                file = root / name
                file.parent.mkdir(parents=True, exist_ok=True)
                file.write_bytes(b"fixture")
            output = Path(tmp) / "DuelVisuals.zip"
            self.assertEqual(package_visuals(root, output), len(kept))
            with zipfile.ZipFile(output) as pack:
                self.assertEqual(set(pack.namelist()), {"DuelVisuals/" + key for key in kept})
            self.assertTrue(all((root / file).exists() for file in kept | omitted))

    def test_obsolete_effects_cannot_make_an_empty_pack(self):
        with tempfile.TemporaryDirectory() as tmp:
            source = Path(tmp) / "Effects"
            source.mkdir()
            (source / "Synchro.mp4").write_bytes(b"fixture")
            output = source.parent / "DuelVisuals.zip"
            with self.assertRaises(ValueError):
                package_visuals(source.parent, output)
            self.assertFalse(output.exists())
