using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace YGOPortable.Core
{
    public static class OpponentDeckLevels
    {
        [Serializable]
        private class OpponentLevels
        {
            public int charId;
            public PresetDeckInfo classic;
            public int[] advancedIds;
            public int[] deckIds;
        }

        [Serializable]
        private class LevelCatalog
        {
            public OpponentLevels[] opponents;
        }

        private const string FileName = "opponent_deck_levels.json";
        private static Dictionary<int, OpponentLevels> _catalog;

        private static readonly Dictionary<int, PresetDeckInfo> FreeDuelRecipes = new();

        // Campaign/ranked modes and player deck imports keep the original presets. Preserve IDs for saves.
        internal static void LoadFreeDuelRecipes(string streamingAssetsPath)
        {
            FreeDuelRecipes.Clear();
            _catalog = null;
            string path = Path.Combine(streamingAssetsPath, "free_duel_decks.json");
            try
            {
                var data = JsonUtility.FromJson<OpponentsDbWrapper>(File.ReadAllText(path));
                foreach (var deck in data?.decks ?? Array.Empty<PresetDeckInfo>())
                {
                    if (deck == null || !IsEraRecipe(deck) || FreeDuelRecipes.ContainsKey(deck.id))
                    {
                        Debug.LogError($"Invalid Free Duel recipe {deck?.id}.");
                        continue;
                    }
                    FreeDuelRecipes.Add(deck.id, deck);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                Debug.LogError($"Could not load Free Duel recipes: {ex.Message}");
            }
        }

        internal static bool IsEraRecipe(PresetDeckInfo deck)
        {
            if (deck.seriesIdx is not (1 or 2) || deck.main?.Length is not (>= 40 and <= 60) ||
                deck.extra?.Length is not (>= 0 and <= 15) || deck.side?.Length is not (>= 0 and <= 15) ||
                CardDatabase.Get(deck.sigCard)?.IsMonster != true ||
                !deck.main.Contains(deck.sigCard) && !deck.extra.Contains(deck.sigCard)) return false;
            uint forbidden = YgoConstants.TYPE_XYZ | YgoConstants.TYPE_PENDULUM | YgoConstants.TYPE_LINK;
            if (deck.seriesIdx == 1) forbidden |= YgoConstants.TYPE_SYNCHRO;
            bool Allowed(uint code, bool? extra) => CardDatabase.Get(code) is { } card &&
                (card.type & forbidden) == 0 && (!extra.HasValue || card.IsExtra == extra.Value);
            return deck.main.All(code => Allowed(code, false)) && deck.extra.All(code => Allowed(code, true)) &&
                deck.side.All(code => Allowed(code, null));
        }

        public static IReadOnlyList<PresetDeckInfo> GetFreeDuelDecks(int charId)
        {
            var levels = GetDecks(charId);
            var character = DeckRepository.GetCharacter(charId);
            if (character?.seriesIdx is not (1 or 2)) return levels;
            var result = new List<PresetDeckInfo>(levels.Count);
            foreach (var level in levels)
                if (FreeDuelRecipes.TryGetValue(level.id, out var deck) && deck.charId == charId &&
                    deck.seriesIdx == character.seriesIdx) result.Add(deck);
            // Missing or invalid data must never silently restore a later summon mechanic.
            return result;
        }

        internal static IEnumerable<PresetDeckInfo> FreeDuelRoster =>
            CollectionProgress.AvailableOpponents.SelectMany(character => GetFreeDuelDecks(character.id));

        public static IReadOnlyList<PresetDeckInfo> GetDecks(int charId)
        {
            var roster = DeckRepository.GetDecksForCharacter(charId);
            if (roster.Count == 0) return roster;
            _catalog ??= LoadCatalog();
            if (!_catalog.TryGetValue(charId, out var levels)) return roster;

            if (levels.deckIds != null && levels.deckIds.Length > 0)
            {
                var ordered = new List<PresetDeckInfo>(levels.deckIds.Length);
                var seenIds = new HashSet<int>();
                foreach (int id in levels.deckIds)
                {
                    var deck = roster.Find(candidate => candidate.id == id);
                    if (deck != null && seenIds.Add(id)) ordered.Add(deck);
                }
                if (ordered.Count > 0) return ordered;
            }

            var decks = new List<PresetDeckInfo>(roster.Count + 1) { levels.classic };
            var seen = new HashSet<int> { levels.classic.id };
            foreach (int id in levels.advancedIds)
            {
                var deck = roster.Find(candidate => candidate.id == id);
                if (deck != null && seen.Add(id)) decks.Add(deck);
            }
            // A roster update can add a preset before the level catalog is rebuilt.
            foreach (var deck in roster.OrderBy(candidate => candidate.id))
                if (seen.Add(deck.id)) decks.Add(deck);
            return decks;
        }

        public static int GetLevel(int charId, int deckId)
        {
            var decks = GetDecks(charId);
            for (int i = 0; i < decks.Count; i++)
                if (decks[i].id == deckId) return i + 1;
            return 0;
        }

        private static Dictionary<int, OpponentLevels> LoadCatalog()
        {
            var result = new Dictionary<int, OpponentLevels>();
            string path = Path.Combine(Application.streamingAssetsPath, FileName);
            try
            {
                var data = JsonUtility.FromJson<LevelCatalog>(File.ReadAllText(path));
                if (data?.opponents == null) return result;
                foreach (var entry in data.opponents)
                {
                    bool hasDeckIds = entry.deckIds != null && entry.deckIds.Length > 0;
                    bool hasClassic = entry.classic?.main?.Length >= 40 && entry.classic.main.Length <= 60 &&
                        entry.classic.charId == entry.charId &&
                        entry.classic.extra != null && entry.classic.side != null && entry.advancedIds != null;
                    if (!hasDeckIds && !hasClassic)
                        continue;
                    result[entry.charId] = entry;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                Debug.LogWarning($"[OpponentDeckLevels] Could not read {FileName}: {ex.Message}");
            }
            return result;
        }
    }
}
