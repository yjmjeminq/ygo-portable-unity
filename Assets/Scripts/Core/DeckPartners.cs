using System;
using System.Collections.Generic;
using System.Linq;

namespace YGOPortable.Core
{
    // Counts built-in recipes only. Copies, variant prints and identical main/extra lists
    // must not increase the strength of an association.
    internal sealed class DeckPartners
    {
        private static DeckPartners _instance;
        private readonly Dictionary<uint, List<uint[]>> _recipes = new();
        private int _total;

        internal static void Reset() => _instance = null;

        private DeckPartners()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var recipe in DeckRepository.PresetDecks)
            {
                if (recipe.main == null || recipe.main.Length == 0) continue;
                var keys = recipe.main.Concat(recipe.extra ?? Array.Empty<uint>())
                    .Where(code => CardDatabase.Get(code) != null)
                    .Select(CardDatabase.GetDeckPrintingKey).OrderBy(code => code).ToArray();
                if (!seen.Add(string.Join(",", keys))) continue;
                var members = keys.Distinct().ToArray();
                _total++;
                foreach (uint id in members)
                {
                    if (!_recipes.TryGetValue(id, out var rows)) _recipes.Add(id, rows = new List<uint[]>());
                    rows.Add(members);
                }
            }
        }

        internal static Dictionary<uint, int> Find(uint code, bool omitCommonSource = false)
        {
            var index = _instance ??= new DeckPartners();
            uint source = CardDatabase.GetDeckPrintingKey(code);
            var counts = new Dictionary<uint, int>();
            if (!index._recipes.TryGetValue(source, out var recipes) ||
                omitCommonSource && recipes.Count * 5 > index._total) return counts;
            foreach (var recipe in recipes)
                foreach (uint partner in recipe)
                {
                    if (partner == source) continue;
                    // Common staples are poor evidence of a particular pairing.
                    if (index._recipes[partner].Count * 5 > index._total) continue;
                    counts[partner] = counts.GetValueOrDefault(partner) + 1;
                }
            return counts;
        }

        internal static double Affinity(uint code, int shared)
        {
            if (shared == 0 || _instance == null || !_instance._recipes.TryGetValue(code, out var recipes)) return 0;
            // Dampen a one-off appearance, then discount cards that occur in many unrelated decks.
            return shared * (double)shared / (recipes.Count + 3);
        }
    }
}
