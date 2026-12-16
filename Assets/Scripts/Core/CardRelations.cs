using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace YGOPortable.Core
{
    [Flags]
    internal enum CardRelation
    {
        None = 0, Named = 1, NamesSource = 2, SharedGroup = 4, ParentGroup = 8,
        Theme = 16, QuotedGroup = 32, SupportsGroup = 64,
        Direct = Named | NamesSource,
        Group = SharedGroup | ParentGroup | Theme | QuotedGroup | SupportsGroup
    }

    internal sealed class CardRelations
    {
        internal readonly Dictionary<uint, CardRelation> Reasons = new();
        internal bool SearchesMainDeckMonster;
        internal readonly List<CardInfo> Cards = new();

        internal CardRelation Reason(uint code) =>
            Reasons.GetValueOrDefault(CardDatabase.GetDeckPrintingKey(code));

        internal int Rank(uint code)
        {
            var flags = Reason(code);
            if ((flags & CardRelation.Named) != 0) return 0;
            if ((flags & CardRelation.NamesSource) != 0)
                return (flags & CardRelation.SharedGroup) != 0 ? 1 : 2;
            if ((flags & CardRelation.QuotedGroup) != 0)
            {
                // A relevance hint only. The rules engine decides legal targets during play.
                if (SearchesMainDeckMonster && CardDatabase.Get(code) is { IsMonster: true, IsExtra: false }) return 3;
                return 4;
            }
            if ((flags & CardRelation.SharedGroup) != 0) return 5;
            if ((flags & CardRelation.SupportsGroup) != 0) return 6;
            if ((flags & CardRelation.Theme) != 0) return 7;
            return 8;
        }
    }

    public static partial class CardDatabase
    {
        private static RelatedIndex _relations;

        // The reverse lookup is built once. Querying a second card does not scan every description again.
        private sealed class RelatedIndex
        {
            private readonly Dictionary<string, List<uint>> _byName = new(StringComparer.OrdinalIgnoreCase);
            private readonly Dictionary<string, List<uint>> _mentions = new(StringComparer.OrdinalIgnoreCase);
            private readonly Dictionary<uint, HashSet<string>> _terms = new();
            private readonly Dictionary<ushort, List<uint>> _members = new();
            private readonly List<uint> _snakeEyes = new();
            private readonly Dictionary<uint, CardRelations> _cache = new();
            private readonly Queue<uint> _recent = new();

            private static void Add<TKey>(Dictionary<TKey, List<uint>> index, TKey key, uint id)
            {
                if (!index.TryGetValue(key, out var entries)) index.Add(key, entries = new List<uint>());
                entries.Add(id);
            }

            internal RelatedIndex()
            {
                foreach (var card in _allCards)
                {
                    if ((card.type & YgoConstants.TYPE_TOKEN) != 0) continue;
                    uint id = GetDeckPrintingKey(card.code);
                    string name = StripRuby(card.name);
                    if (name.Length > 0) Add(_byName, name, id);
                    if (IsSnakeEyeFamily(name)) _snakeEyes.Add(id);
                    if (card.setcode != 0)
                        foreach (ushort set in ExtractSetcodes(card.setcode)) Add(_members, set, id);
                    if (string.IsNullOrEmpty(card.desc) || card.desc.IndexOfAny(QuoteStarts) < 0) continue;
                    foreach (Match match in RelatedNameQuotes.Matches(card.desc))
                    {
                        string text = StripRuby(match.Groups["name"].Value);
                        if (text.Length < 2) continue;
                        int end = match.Index + match.Length;
                        // "융합" 1장 refers to a specific spell, unlike "융합" 마법 카드.
                        if (GenericKeywordsBlacklist.Contains(text) &&
                            !(text == "융합" && SingleCopy.IsMatch(card.desc, end))) continue;
                        if (GroupQualifier.IsMatch(card.desc, end))
                        {
                            if (!_groupSupport.TryGetValue(text, out var group)) _groupSupport[text] = group = new();
                            group.Add(id);
                            continue;
                        }
                        if (!_terms.TryGetValue(id, out var words))
                            _terms.Add(id, words = new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                        if (words.Add(text)) Add(_mentions, text, id);
                    }
                }
                ConnectGroups();
            }

            private static readonly Regex GroupQualifier = new(
                @"\G\s*(?:몬스터|카드|마법|함정|튜너|일반|효과|융합|싱크로|엑시즈|링크|의식|펜듈럼|필드 마법|속공 마법|지속 (?:마법|함정))",
                RegexOptions.CultureInvariant);
            private static readonly Regex MainDeckSearch = new(
                @"(?<!엑스트라 )덱에서\s*(?:레벨\s*\d+\s*이하의\s*)?[""“「『][^""”」』\r\n]+[""”」』]\s*몬스터",
                RegexOptions.CultureInvariant);
            private static readonly Regex SingleCopy = new(@"\G\s*1장", RegexOptions.CultureInvariant);
            private readonly Dictionary<string, HashSet<uint>> _groupSupport = new(StringComparer.OrdinalIgnoreCase);
            // Reference one set per group instead of materializing the product of every pair.
            private readonly Dictionary<uint, List<HashSet<uint>>> _groupTargets = new();
            private readonly Dictionary<uint, List<HashSet<uint>>> _supportingCards = new();

            // A spell without a setcode can still explicitly search a named family.
            // Require the quoted qualifier, matching names and a shared family ID.
            private void ConnectGroups()
            {
                var prefixes = _groupSupport.Keys.ToLookup(s => char.ToUpperInvariant(s[0]));
                var candidates = new Dictionary<string, HashSet<uint>>(StringComparer.OrdinalIgnoreCase);
                foreach (var (name, ids) in _byName)
                {
                    for (int i = 0; i < name.Length; i++)
                        foreach (var term in prefixes[char.ToUpperInvariant(name[i])])
                        {
                            if (i + term.Length > name.Length ||
                                string.Compare(name, i, term, 0, term.Length, StringComparison.OrdinalIgnoreCase) != 0) continue;
                            if (!candidates.TryGetValue(term, out var matches)) candidates[term] = matches = new();
                            matches.UnionWith(ids);
                        }
                }

                foreach (var (term, ids) in candidates)
                {
                    if (ids.Count < 2) continue;
                    var families = ids.SelectMany(id => ExtractSetcodes(Get(id).setcode))
                        .GroupBy(set => set).OrderByDescending(group => group.Count())
                        .ThenBy(group => _members[group.Key].Count).FirstOrDefault();
                    if (families == null || families.Count() < 2 || families.Count() * 2 < ids.Count) continue;
                    ids.IntersectWith(_members[families.Key]);
                    foreach (uint supporter in _groupSupport[term])
                    {
                        if (!_groupTargets.TryGetValue(supporter, out var targets)) _groupTargets[supporter] = targets = new();
                        targets.Add(ids);
                    }
                    foreach (uint id in ids)
                    {
                        if (!_supportingCards.TryGetValue(id, out var links)) _supportingCards[id] = links = new();
                        links.Add(_groupSupport[term]);
                    }
                }
                _groupSupport.Clear();
            }

            private static readonly char[] QuoteStarts = { '"', '“', '「', '『' };

            internal CardRelations Lookup(CardInfo target)
            {
                uint id = GetDeckPrintingKey(target.code);
                if (_cache.TryGetValue(id, out var result)) return result;
                result = new CardRelations { SearchesMainDeckMonster = MainDeckSearch.IsMatch(target.desc ?? "") };
                void Include(uint key, CardRelation reason)
                {
                    if (key == id) return;
                    result.Reasons[key] = result.Reasons.GetValueOrDefault(key) | reason;
                }

                string name = StripRuby(target.name);
                if (_terms.TryGetValue(id, out var terms))
                    foreach (string text in terms)
                        if (_byName.TryGetValue(text, out var named))
                            foreach (uint other in named) Include(other, CardRelation.Named);
                if (_mentions.TryGetValue(name, out var references))
                    foreach (uint other in references) Include(other, CardRelation.NamesSource);

                if (_groupTargets.TryGetValue(id, out var targets))
                    foreach (var group in targets)
                        foreach (uint other in group) Include(other, CardRelation.QuotedGroup);
                if (_supportingCards.TryGetValue(id, out var supporters))
                    foreach (var group in supporters)
                        foreach (uint other in group) Include(other, CardRelation.SupportsGroup);

                // Never equate different subfamilies solely because their low 12 bits agree.
                // Keep those results available behind the specific family and explicit references.
                for (int shift = 0; shift < 64; shift += 16)
                {
                    ushort set = (ushort)(target.setcode >> shift);
                    if (set == 0) continue;
                    if (_members.TryGetValue(set, out var close))
                        foreach (uint other in close) Include(other, CardRelation.SharedGroup);
                    ushort parent = (ushort)(set & 0xfff);
                    if (parent != set && _members.TryGetValue(parent, out var loose))
                        foreach (uint other in loose) Include(other, CardRelation.ParentGroup);
                }
                if (IsSnakeEyeFamily(name))
                    foreach (uint other in _snakeEyes) Include(other, CardRelation.Theme);

                foreach (uint key in result.Reasons.Keys.OrderBy(result.Rank).ThenBy(value => value))
                    result.Cards.Add(Get(key));
                // Bound the cache even when browsing many cards on a phone.
                if (_recent.Count == 96) _cache.Remove(_recent.Dequeue());
                _recent.Enqueue(id);
                _cache.Add(id, result);
                return result;
            }
        }

        internal static CardRelations RelationsFor(uint code)
        {
            if (code == 0 || _allCards == null || Get(code) is not { } card) return new CardRelations();
            return (_relations ??= new RelatedIndex()).Lookup(card);
        }

        public static List<CardInfo> GetRelatedCards(uint code) => RelationsFor(code).Cards;
    }
}
