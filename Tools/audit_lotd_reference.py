"""Validate the local LOTD reference roster without starting the game."""

import argparse
import hashlib
import json
from pathlib import Path
import struct

from build_opponent_deck_levels import (
    ROOT, STREAMING, archive_metadata, load_json, read_originals,
)
from modernize_opponents import available_scripts
from prepare_unity_assets import parse_toc, read_ascii


CHARACTER = struct.Struct("<8i3Q")
DECK = struct.Struct("<6i4Q")
DUEL = struct.Struct("<11i6Q")
ARCHIVE_ENTRY = struct.Struct(">II56s")


def records(data, layout):
    count = struct.unpack_from("<Q", data)[0]
    if 8 + count * layout.size > len(data):
        raise ValueError(f"{layout.format} table extends past its archive entry")
    return [layout.unpack_from(data, 8 + index * layout.size) for index in range(count)]


def audit(source, include_cases=False):
    toc = parse_toc(source / "YGO_2020.toc")
    members = ("main/chardata_E.bin", "main/deckdata_E.bin", "main/dueldata_E.bin", "decks.zib", "bin/CARD_Genre.bin")
    with (source / "YGO_2020.dat").open("rb") as archive:
        def read(name):
            offset, length = toc[name]
            archive.seek(offset)
            data = archive.read(length)
            if len(data) != length:
                raise ValueError(f"Incomplete archive entry {name}")
            return data

        character_data, deck_data, duel_data, deck_archive, card_genres = map(read, members)

    characters = {row[0]: row for row in records(character_data, CHARACTER)}
    deck_rows = records(deck_data, DECK)
    deck_by_id = {row[0]: row for row in deck_rows}
    deck_filenames = {row[0]: read_ascii(deck_data, row[6]).strip().lower() + ".ydc" for row in deck_rows}
    duels = records(duel_data, DUEL)

    staged = ROOT / "Assets" / "Data" / "Decks" / "Original"
    available = set()
    exact_staged = set()
    first_payload = struct.unpack_from(">I", deck_archive)[0]
    for index in range(first_payload // ARCHIVE_ENTRY.size):
        offset, length, raw_name = ARCHIVE_ENTRY.unpack_from(deck_archive, index * ARCHIVE_ENTRY.size)
        name = raw_name.split(b"\0", 1)[0].decode("ascii")
        if Path(name).name != name or not name.lower().endswith(".ydc"):
            raise ValueError(f"Unexpected deck archive entry {name!r}")
        # The first stored offset carries a low alignment bit in the Link Evolution archive.
        offset &= ~3
        if offset < (first_payload & ~3) or offset + length > len(deck_archive):
            raise ValueError(f"Deck archive entry {name} is outside its payload area")
        available.add(name.lower())
        local = staged / name
        if local.is_file() and local.read_bytes() == deck_archive[offset:offset + length]:
            exact_staged.add(name.lower())

    selectable = [row for row in characters.values() if row[3] == 1]
    owners_with_defaults = {
        row[0] for row in selectable
        if row[2] in deck_by_id and deck_by_id[row[2]][4] == row[0] and deck_filenames[row[2]] in available
    }
    unresolved_story = [row[0] for row in duels if any(
        character not in characters or deck not in deck_by_id or deck_filenames[deck] not in available
        for character, deck in ((row[3], row[5]), (row[4], row[6]))
    )]
    resolved_story = [row for row in duels if row[0] not in unresolved_story]
    primary_pairs = {(row[0], row[2]) for row in selectable if row[0] in owners_with_defaults}
    story_pairs = {(row[4], row[6]) for row in resolved_story}
    # Eligibility is inferred from campaign order. The actual menu requires a runtime check.
    reverse_candidates = [row for row in resolved_story if row[2] > 1]
    reverse_pairs = {(row[3], row[5]) for row in reverse_candidates}
    lotd_cards, character_ids, presets = archive_metadata(source)
    mapped = read_originals(staged, lotd_cards, character_ids, presets)
    eligible = [(stem, deck) for group in mapped.values() for stem, deck in group
                if stem + ".ydc" in exact_staged]
    scripts = available_scripts(STREAMING / "cardscripts.pack")
    cards = {row["code"]: row for row in load_json(STREAMING / "cards_kr.json")["cards"]}
    main_extra = {code for _, deck in eligible for section in ("main", "extra") for code in deck[section]}
    missing_scripts = sorted(code for code in main_extra if code not in cards or
                             (code not in scripts and cards[code].get("alias") not in scripts and
                              cards[code]["type"] & 0x11 != 0x11))
    modlist = source / "Mods" / "modlist.json"
    manifest = load_json(modlist) if modlist.is_file() else {"mods": []}
    report = {
        "installation": str(source),
        "archive_member_sha256": {name: hashlib.sha256(data).hexdigest() for name, data in
                                  zip(members, (character_data, deck_data, duel_data, deck_archive, card_genres))},
        "card_genre_records": len(card_genres) // 8,
        "enabled_mods": [mod["id"] for mod in manifest["mods"] if mod.get("enabled")],
        "character_records": len(characters),
        "selectable_with_verified_default_deck": len(owners_with_defaults),
        "deck_metadata_records": len(deck_rows),
        "deck_metadata_without_payload": [
            {"id": identifier, "file": name} for identifier, name in deck_filenames.items() if name not in available
        ],
        "deck_payloads": len(available),
        "byte_identical_staged_decks": len(exact_staged),
        "story_records": len(duels),
        "story_opponent_character_ids": len({row[4] for row in duels}),
        "story_opponent_deck_ids": len({row[6] for row in duels}),
        "story_records_with_unresolved_links": unresolved_story,
        "verified_default_and_story_opponent_deck_pairs": len(primary_pairs | story_pairs),
        "inferred_reverse_story_records": len(reverse_candidates),
        "distinct_opponent_deck_pairs_including_reverse_candidates": len(primary_pairs | story_pairs | reverse_pairs),
        "project_mapped_decks": len(eligible),
        "project_mapped_by_exact_metadata_filename": sum(stem in presets for stem, _ in eligible),
        "project_distinct_main_extra_passcodes": len(main_extra),
        "project_passcodes_without_card_or_script": missing_scripts,
        "project_decks_with_invalid_main_extra_size": [
            stem for stem, deck in eligible if not 40 <= len(deck["main"]) <= 60 or len(deck["extra"]) > 15
        ],
    }
    if include_cases:
        report["cases"] = [
            {"mode": "challenge", "opponent_character_id": character, "opponent_deck_id": deck,
             "deck_file": deck_filenames[deck]}
            for character, deck in sorted(primary_pairs)
        ]
        for mode, rows, character_index, deck_index in (
            ("story", resolved_story, 4, 6), ("reverse_candidate", reverse_candidates, 3, 5),
        ):
            report["cases"].extend(
                {"mode": mode, "duel_id": row[0], "opponent_character_id": row[character_index],
                 "opponent_deck_id": row[deck_index], "deck_file": deck_filenames[row[deck_index]]}
                for row in rows
            )
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("installation", type=Path)
    parser.add_argument("--include-cases", action="store_true", help="include all resolved opponent matchups")
    args = parser.parse_args()
    print(json.dumps(audit(args.installation.resolve(), args.include_cases), ensure_ascii=False, indent=2))
