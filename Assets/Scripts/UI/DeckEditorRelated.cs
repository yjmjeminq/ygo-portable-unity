using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using YGOPortable.Core;

namespace YGOPortable.UI
{
    public partial class DeckEditorUI
    {
        private enum RelationTab { Recommended, Named, Group, Partners }
        private static readonly string[] RelationNames = { "추천", "직접 언급", "카드군", "함께 사용" };
        private readonly List<Text> _relationBadges = new();
        private readonly List<TrunkPage> _previousPages = new();
        private readonly Text[] _relationLabels = new Text[4];
        private RelationTab _relationTab;
        private RectTransform _relationBar;
        private CardRelations _relations;
        private Dictionary<uint, int> _partners;

        private sealed class TrunkPage
        {
            internal string Search, Effect;
            internal uint Source;
            internal ArchetypeInfo Archetype;
            internal RelationTab Tab;
            internal int Sort, Kind, Quick, Frame, Attribute, Race, PadIndex;
            internal int[] Facets;
            internal int?[] Stats;
            internal (int Rarity, int Ownership, int Edition) Collection;
            internal bool? Owned;
            internal float Position, Chips;
        }

        private void RememberTrunkPage()
        {
            if (_previousPages.Count == 12) _previousPages.RemoveAt(1);
            _previousPages.Add(new TrunkPage
            {
                Source = _relatedFilterCode, Archetype = _activeArchetypeFilter, Tab = _relationTab,
                Search = _searchInp.text, Effect = _savedEffectText, Kind = _kindFilter.value, Sort = _sortFilter.value,
                Quick = _quickFilter, Frame = _mobileFrameFilter, Attribute = _mobileAttributeFilter, Race = _mobileRaceFilter,
                Facets = (int[])_savedFacets.Clone(), Stats = (int?[])_savedStats.Clone(),
                Collection = _trunkCollectionFilters.Selection, Owned = _trunkOwnedOnly,
                Position = Mathf.Clamp01(_trunkScroll.verticalNormalizedPosition),
                Chips = Mathf.Clamp01(_quickFilterScroll.horizontalNormalizedPosition), PadIndex = _padIndices[(int)PadArea.Trunk],
            });
        }

        private void SetRelationSource(uint code, RelationTab tab = RelationTab.Recommended)
        {
            _relatedFilterCode = code;
            _relations = code == 0 ? null : CardDatabase.RelationsFor(code);
            _partners = code == 0 ? null : DeckPartners.Find(code);
            _relationTab = tab;
        }

        private bool RestoreTrunkPage()
        {
            if (_relatedFilterCode == 0 || _previousPages.Count == 0) return false;
            int index = _previousPages.Count - 1;
            var page = _previousPages[index];
            _previousPages.RemoveAt(index);
            SetRelationSource(page.Source, page.Tab);
            _activeArchetypeFilter = page.Archetype;
            _searchInp.SetTextWithoutNotify(_queryBeforeFilters = page.Search);
            _sortFilter.SetValueWithoutNotify(page.Sort);
            _kindFilter.SetValueWithoutNotify(page.Kind);
            _savedEffectText = page.Effect;
            page.Facets.CopyTo(_savedFacets, 0);
            page.Stats.CopyTo(_savedStats, 0);
            _trunkOwnedOnly = page.Owned;
            _trunkCollectionFilters.Selection = _savedCollectionFilters = page.Collection;
            _quickFilter = page.Quick;
            _mobileFrameFilter = page.Frame;
            _mobileAttributeFilter = page.Attribute;
            _mobileRaceFilter = page.Race;
            RefreshQuickFilterChips();
            RefreshTrunkFilter();
            _padIndices[(int)PadArea.Trunk] = Mathf.Clamp(page.PadIndex, 0, Mathf.Max(0, _trunkResults.Count - 1));
            _trunkScroll.verticalNormalizedPosition = page.Position;
            _trunkScrollbar.SetValueWithoutNotify(page.Position);
            _quickFilterScroll.horizontalNormalizedPosition = page.Chips;
            OnTrunkScrolled();
            return true;
        }

        private void BuildRelationBar(RectTransform panel, Vector2 left, Vector2 right)
        {
            _relationBar = DuelUiKit.CreateRect("Relations", panel, new Vector2(0f, .748f), new Vector2(1f, .8f), left, right);
            for (int i = 0; i < _relationLabels.Length; i++)
            {
                var tab = (RelationTab)i;
                var button = DeckButton(_relationBar, tab.ToString(), RelationNames[i],
                    i * .25f + .004f, 0f, (i + 1) * .25f - .004f, 1f, () =>
                    {
                        if (_relationTab == tab) return;
                        _relationTab = tab;
                        _sortFilter.SetValueWithoutNotify(0);
                        RefreshTrunkFilter();
                    }, fontSize: _mobileLayout ? 21 : 15);
                _relationLabels[i] = button.GetComponentInChildren<Text>();
            }
            _relationBar.gameObject.SetActive(false);
        }

        private void RefreshRelationBar()
        {
            bool active = _relatedFilterCode != 0;
            _quickFilterScroll.gameObject.SetActive(!active);
            _relationBar.gameObject.SetActive(active);
            _showAllCards.GetComponentInChildren<Text>(true).text = active ? "이전" : "전체 카드";
            for (int i = 0; i < _relationLabels.Length; i++)
            {
                bool selected = (int)_relationTab == i;
                _relationLabels[i].text = (selected ? "• " : "") + RelationNames[i];
                _relationLabels[i].color = selected ? DeckEditorStyle.Cyan : DuelUiKit.TextPrimary;
            }
        }

        private IEnumerable<CardInfo> RelatedResults()
        {
            var source = CardDatabase.Get(_relatedFilterCode);
            if (source == null) return Array.Empty<CardInfo>();
            IEnumerable<CardInfo> Partners() => _partners.Keys.OrderByDescending(key => DeckPartners.Affinity(key, _partners[key]))
                .ThenByDescending(key => _partners[key]).ThenBy(key => key).Select(CardDatabase.Get);
            if (_relationTab == RelationTab.Partners) return Partners();
            if (_relationTab == RelationTab.Recommended && _relations.Cards.Count == 0)
                return Partners().Take(12).Prepend(source);

            bool Match(CardInfo card)
            {
                var reason = _relations.Reason(card.code);
                if (_relationTab == RelationTab.Recommended)
                    return reason != CardRelation.ParentGroup || _partners.ContainsKey(card.code);
                return (reason & (_relationTab == RelationTab.Named ? CardRelation.Direct : CardRelation.Group)) != 0;
            }
            var matches = _relations.Cards.Where(Match).OrderBy(card => _relations.Rank(card.code))
                .ThenByDescending(card => DeckPartners.Affinity(card.code, _partners.GetValueOrDefault(card.code)));
            return _relationTab == RelationTab.Recommended ? matches.Prepend(source) : matches;
        }

        private string RelationLabel(uint code, bool brief)
        {
            if (_relatedFilterCode == 0) return "";
            uint key = DeckGroupKey(code);
            if (key == DeckGroupKey(_relatedFilterCode)) return "기준 카드";
            if ((_relationTab == RelationTab.Partners || _relations.Cards.Count == 0) &&
                _partners.TryGetValue(key, out int count))
                return brief ? $"{count}덱" : $"예시 덱 {count}개에 함께 사용";
            var reason = _relations.Reason(code);
            if (_relationTab == RelationTab.Group) reason &= CardRelation.Group;
            if ((reason & CardRelation.Named) != 0) return brief ? "지정" : "기준 카드가 이름을 직접 언급";
            if ((reason & CardRelation.NamesSource) != 0) return brief ? "언급" : "기준 카드의 이름을 직접 언급";
            if ((reason & CardRelation.QuotedGroup) != 0) return brief ? "소속" : "기준 카드가 언급한 카드군";
            if ((reason & CardRelation.SharedGroup) != 0) return brief ? "카드군" : "같은 카드군";
            if ((reason & CardRelation.SupportsGroup) != 0) return brief ? "지원" : "기준 카드의 카드군을 언급";
            if ((reason & CardRelation.Theme) != 0) return brief ? "테마" : "연관 테마";
            if ((reason & CardRelation.ParentGroup) != 0) return brief ? "상위군" : "같은 상위 카드군";
            return "";
        }

        private void AddRelationBadge(RectTransform slot)
        {
            var area = DeckArea(slot, "Relation", .025f, .032f, .975f, .215f);
            DeckEditorStyle.Fill(area, new Color32(8, 28, 44, 248), false);
            _relationBadges.Add(DuelUiKit.AddFittedText(area, "Label", "", _mobileLayout ? 17 : 14, 8,
                TextAnchor.MiddleCenter, DeckEditorStyle.Cyan, FontStyle.Bold));
            area.gameObject.SetActive(false);
        }

        private void BindRelationBadge(int index, uint code, RectTransform count)
        {
            bool active = _relatedFilterCode != 0;
            var label = _relationBadges[index];
            var area = (RectTransform)label.transform.parent;
            area.gameObject.SetActive(active);
            count.anchorMin = new Vector2(active ? .555f : .24f, .032f);
            count.anchorMax = new Vector2(active ? .975f : .76f, .215f);
            if (!active) return;
            area.anchorMax = new Vector2(count.gameObject.activeSelf ? .55f : .975f, .215f);
            label.text = RelationLabel(code, true);
            label.color = DeckGroupKey(_relatedFilterCode) == DeckGroupKey(code) ? DeckEditorStyle.Amber :
                _relationTab == RelationTab.Partners ? DeckEditorStyle.Violet : DeckEditorStyle.Cyan;
        }
    }
}
