using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YGOPortable.Core;
using YGOPortable.UI;

namespace YGOPortable.Editor
{
    internal static class TestDeckEditorConvenience
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
        private const uint Magician = 46986414;
        private const uint BlueEyes = 89631139;
        private const uint Pot = 55144522;
        private const uint Ash = 14558127;
        private const uint MirrorForce = 44095762;
        private const uint DragonKnight = 41721210;
        private const uint Excel = 9674034;
        private const uint Diabellstar = 72270339;

        internal static void Run(string streaming)
        {
            bool previousAccess = CollectionProgress.AllDeckCardsAvailable;
            string save = Path.Combine(Path.GetTempPath(), "ygo-deck-qol-" + Guid.NewGuid().ToString("N"));
            DeckRepository.Load(streaming, save, seedDefaultDecks: false);
            DeckRepository.SaveUserDeck(new UserDeck { name = "QoL fixture", main = { Magician } });
            CollectionProgress.AllDeckCardsAvailable = true;
            var canvas = new GameObject("Deck convenience canvas", typeof(Canvas), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(1600, 900);
            var events = new GameObject("Deck convenience input", typeof(EventSystem)).GetComponent<EventSystem>();
            bool registeredForBatchMode = EventSystem.current == null;
            if (registeredForBatchMode) Call(events, "OnEnable");
            DeckEditorUI editor = null;
            DeckEditorUI mobile = null;
            try
            {
                var app = canvas.AddComponent<GameAppController>();
                editor = new DeckEditorUI(app, canvas.transform);
                TestDeckEditing.OpenSavedDeck(editor);
                VerifyDesktopLayout(editor);
                VerifyDesktopCardDescription(editor, (RectTransform)canvas.transform);
                VerifyIdentityBadges(editor);
                VerifyQuickSearch(editor);
                VerifyQuantitiesAndSort(editor);
                VerifyRecipeActions(editor);
                VerifyAdvice(editor);
                VerifyOpeningHandAndComposition(editor);
                editor.Close();

                mobile = new DeckEditorUI(app, canvas.transform, mobileLayout: true);
                TestDeckEditing.OpenSavedDeck(mobile);
                VerifyMobile(mobile, events);
            }
            finally
            {
                mobile?.Close();
                editor?.Close();
                if (registeredForBatchMode) Call(events, "OnDisable");
                UnityEngine.Object.DestroyImmediate(events.gameObject);
                UnityEngine.Object.DestroyImmediate(canvas);
                CollectionProgress.AllDeckCardsAvailable = previousAccess;
            }
            Debug.Log("[VERIFY DECK QOL] Desktop pane navigation, related cards, chips, quantities, autosort, recipe actions, test draws and mobile hit areas passed.");
        }

        private static void VerifyDesktopLayout(DeckEditorUI editor)
        {
            var details = (RectTransform)editor.Root.transform.Find("Editor/CardDetails");
            var deck = Field<RectTransform>(editor, "_deckPanel");
            var trunk = Field<RectTransform>(editor, "_trunkPanel");
            Require(details.anchorMax.x < deck.anchorMin.x && deck.anchorMax.x < trunk.anchorMin.x,
                "The desktop editor must place the inspector, deck, and collection in that order.");
            Require(Field<Text>(editor, "_dustBalance").text == $"제작 가루 {CollectionProgress.CraftDust:N0}",
                "The deck editor wallet did not show the shared crafting balance.");

            Call(editor, "NavigatePadCards", Vector2Int.left, false);
            Require(Field<object>(editor, "_padArea").ToString() == "Main",
                "Moving left from the collection did not focus the center deck.");
            Call(editor, "NavigatePadCards", Vector2Int.right, false);
            Require(Field<object>(editor, "_padArea").ToString() == "Trunk",
                "Moving right from the deck did not return to the collection.");
        }

        private static void VerifyDesktopCardDescription(DeckEditorUI editor, RectTransform canvas)
        {
            var scroll = Field<ScrollRect>(editor, "_previewScroll");
            var effect = Field<Text>(editor, "_previewDesc");
            var ownership = Field<Text>(editor, "_previewOwnership").transform.parent;
            var track = (RectTransform)scroll.verticalScrollbar.transform;
            var longCard = CardDatabase.AllCards.First(card => card.desc?.Length > 500);
            var originalSize = canvas.sizeDelta;
            uint originalCard = Field<uint>(editor, "_inspectedCode");
            try
            {
                foreach (var size in new[] { new Vector2(1600f, 900f), new Vector2(1280f, 720f) })
                {
                    canvas.sizeDelta = size;
                    Canvas.ForceUpdateCanvases();
                    Call(editor, "InspectCard", Magician);
                    Call(editor, "InspectCard", longCard.code);
                    Require(ownership.gameObject.activeInHierarchy && scroll.viewport.GetComponent<RectMask2D>() != null &&
                        scroll.viewport.rect.height >= 5f * effect.fontSize,
                        $"The effect preview did not have five lines of space with ownership shown at {size}.");
                    Require(track.offsetMax.y == scroll.viewport.offsetMax.y && track.offsetMin.y == scroll.viewport.offsetMin.y,
                        "The scrollbar did not align to the description below the ownership row.");
                    Require(effect.text == longCard.desc && scroll.verticalScrollbar.gameObject.activeInHierarchy,
                        "The full effect text was not available to scroll.");
                    scroll.verticalNormalizedPosition = 0f;
                    Require(scroll.content.anchoredPosition.y > 0f, "The effect preview could not scroll to its end.");
                    Call(editor, "InspectCard", Magician);
                    Require(Mathf.Approximately(scroll.content.anchoredPosition.y, 0f),
                        "Changing cards retained the previous card's scroll position.");
                }
            }
            finally
            {
                canvas.sizeDelta = originalSize;
                Canvas.ForceUpdateCanvases();
                Call(editor, "InspectCard", originalCard);
            }
            Debug.Log("[VERIFY DESKTOP DESCRIPTION] Long effects, ownership, and scrolling passed at 1600x900 and 1280x720.");
        }

        private static void VerifyIdentityBadges(DeckEditorUI editor)
        {
            uint previous = Field<uint>(editor, "_inspectedCode");
            var card = CardDatabase.Get(Magician);
            var race = DuelUiKit.GetRaceSprite(card.race);
            var attribute = DuelUiKit.GetAttributeSprite(card.attr);
            Call(editor, "InspectCard", Magician);
            Require(Field<Image>(editor, "_previewRaceIcon").sprite == race &&
                Field<Image>(editor, "_previewAttributeIcon").sprite == attribute && race != null && attribute != null,
                "The deck inspector did not show both card badges.");

            Call(editor, "OpenDetailedSearch");
            try
            {
                foreach (var (name, expected) in new[]
                {
                    ("Race", race), ("Attribute", attribute),
                    ("SpellTrap", DuelUiKit.GetSpellTrapSprite(YgoConstants.TYPE_TRAP | YgoConstants.TYPE_COUNTER)),
                })
                {
                    var facet = Field<Button[]>(editor, "_facetButtons").Single(button => button.transform.parent.name == name);
                    facet.onClick.Invoke();
                    var options = Field<List<Button>>(editor, "_optionButtons");
                    Require(expected != null && !options[0].transform.Find("Icon").GetComponent<Image>().enabled &&
                        options.Where(button => button.gameObject.activeInHierarchy).Any(button =>
                            button.transform.Find("Icon").GetComponent<Image>() is { enabled: true } icon &&
                            icon.sprite == expected), $"The {name} filter did not show the expected badge.");
                }
            }
            finally
            {
                Call(editor, "CloseDetailedSearch");
                Call(editor, "InspectCard", previous);
            }
            Debug.Log("[VERIFY DECK BADGES] Card details and race, attribute and subtype filters passed.");
        }

        private static void VerifyRelationTabs(DeckEditorUI editor, List<CardInfo> trunk)
        {
            var tabs = Field<RectTransform>(editor, "_relationBar");
            var back = Field<Button>(editor, "_showAllCards");
            var query = Field<InputField>(editor, "_searchInp");
            var sort = Field<Dropdown>(editor, "_sortFilter");
            var scroll = Field<ScrollRect>(editor, "_trunkScroll");
            void Tab(string name) => tabs.Find(name + "/Button").GetComponent<Button>().onClick.Invoke();
            bool Has(uint code) => trunk.Any(card => CardDatabase.GetDeckPrintingKey(card.code) == code);
            query.text = "드래곤";
            sort.value = 1;
            scroll.verticalNormalizedPosition = .45f;
            int length = trunk.Count;
            Call(editor, "FilterRelatedCards", 56733747u);
            Require(trunk.Count >= 3 && trunk[1].code == 89943723 && trunk.Take(9).Any(c => c.code == 35809262),
                "Named Neos and the Wingman material group were not promoted.");
            Tab("Named");
            Require(Has(89943723) && !Has(35809262), "Named material and quoted family were mixed.");
            Call(editor, "FilterRelatedCards", 70902743u);
            Tab("Partners");
            Require(trunk.Count > 0 && !Has(70902743) && !Has(Pot) && !Has(Ash),
                "Recipe co-occurrence included a staple or the source itself.");
            var partners = Field<Dictionary<uint, int>>(editor, "_partners");
            Require(trunk.All(card => partners[CardDatabase.GetDeckPrintingKey(card.code)] > 0),
                "A card without a matching recipe leaked into the partners list.");
            back.onClick.Invoke();
            Require(Has(89943723) && !Has(35809262), "Back did not return to the direct mention tab.");
            back.onClick.Invoke();
            Require(trunk.Count == length && sort.value == 1 && query.text == "드래곤" &&
                Mathf.Abs(scroll.verticalNormalizedPosition - .45f) < .01f, "Back lost the original search, sorting or scroll.");
            Call(editor, "FilterRelatedCards", 213326u);
            Require(trunk.Count > 6 && trunk.Skip(1).Take(5).All(c => c.IsMonster && !c.IsExtra),
                "A search from the Main Deck put Extra Deck monsters first.");
            Tab("Group");
            Require(Has(89943723) && Has(35809262), "An untagged search spell missed its named family.");
            Call(editor, "FilterRelatedCards", 2347477u);
            Tab("Group");
            Require(Has(74665150), "Micro Coder missed a Code Talker member.");
            Call(editor, "FilterRelatedCards", 63060238u);
            Tab("Named");
            Require(Has(24094653), "An explicit single copy of Polymerization was omitted.");
            Call(editor, "FilterRelatedCards", 70369116u);
            Tab("Named");
            Require(!Has(24094653), "A generic Fusion spell clause became a specific name.");
            Call(editor, "ResetTrunkFilters");
            Debug.Log("[VERIFY RELATIONS] Direct materials, quoted support, partners, nested history and search restoration passed.");
        }

        private static void VerifyQuickSearch(DeckEditorUI editor)
        {
            var trunk = Field<List<CardInfo>>(editor, "_trunkResults");
            var quotes = (System.Text.RegularExpressions.Regex)typeof(CardDatabase)
                .GetField("RelatedNameQuotes", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            Require(quotes.Matches("\"가디언 키메라\" 「블랙 매지션」 『영원의 혼』 “흑의 마도진”")
                .Cast<System.Text.RegularExpressions.Match>().Select(match => match.Groups["name"].Value)
                .SequenceEqual(new[] { "가디언 키메라", "블랙 매지션", "영원의 혼", "흑의 마도진" }),
                "Straight, Korean and curly quote pairs did not capture full card names.");
            var inspector = editor.Root.transform.Find("Editor/CardDetails");
            Call(editor, "InspectCard", Magician);
            inspector.Find("RelatedCards/Button").GetComponent<Button>().onClick.Invoke();
            Require(new[] { Magician, 47222536u, 48680970u, DragonKnight }.All(
                code => trunk.Any(card => CardDatabase.GetDeckPrintingKey(card.code) == code)),
                "Dark Magician scope missed its spell, trap or fusion support.");
            Require(trunk.All(card => card.code != 42006475 && card.code != 49702428) &&
                trunk.FindIndex(card => card.code == DragonKnight) < trunk.FindIndex(card => card.code == 48680970),
                "A quoted longer name matched Dark Magician or a quoted match ranked before the same setcode.");
            Call(editor, "FilterRelatedCards", 11321089u);
            Require(trunk.Any(card => card.code == 11321089) &&
                trunk.All(card => card.code is not (24094653 or 44362883 or 1845204)),
                "A generic quoted Fusion term contaminated Guardian Chimera's related cards.");
            Require(CardDatabase.GetRelatedCards(48680970).Any(card => card.code == Magician) &&
                CardDatabase.GetRelatedCards(19652159).All(card => card.code != 59197169),
                "A forward exact quote was missed, or a quoted attribute matched an unrelated field spell.");
            Call(editor, "FilterRelatedCards", Excel);
            Require(new[] { Excel, Diabellstar, 89023486u, 80845034u, 45663742u }.All(
                code => trunk.Any(card => CardDatabase.GetDeckPrintingKey(card.code) == code)),
                "Snake-Eye scope missed Diabellstar, Sinful Spoils or other Snake-Eye cards.");

            Call(editor, "ResetTrunkFilters");
            VerifyRelationTabs(editor, trunk);
            var chips = Field<Button[]>(editor, "_quickFilterButtons");
            chips[1].onClick.Invoke();
            Require(new[] { Ash, 23434538u, 10045474u, 97268402u, 27204311u }.All(code => trunk.Any(card => card.code == code)) &&
                trunk.All(card => !card.IsExtra), "Hand-trap quick filter is inaccurate.");
            chips[2].onClick.Invoke();
            Require(new[] { 25311006u, 15693423u, 14532163u, 18144506u }.All(code => trunk.Any(card => card.code == code)) &&
                !trunk.Any(card => card.code == Ash), "Board-breaker quick filter is inaccurate.");
            var types = new[] { YgoConstants.TYPE_TUNER, YgoConstants.TYPE_FUSION, YgoConstants.TYPE_SYNCHRO,
                YgoConstants.TYPE_XYZ, YgoConstants.TYPE_LINK };
            for (int i = 0; i < types.Length; i++)
            {
                chips[i + 3].onClick.Invoke();
                Require(trunk.Count > 0 && trunk.All(card => (card.type & types[i]) != 0),
                    $"Quick type filter {i} returned incorrect card types.");
            }

            VerifyExtraSummonBar(editor, chips);
            var pad = Field<DeckPadUi>(editor, "_padUi");
            pad.FocusInScope(editor.Root.transform, chips[4]);
            pad.Handle(editor.Root.transform, Vector2Int.right, false, false, null);
            Require(EventSystem.current.currentSelectedGameObject == chips[5].gameObject,
                "The controller could not move across the summon filters.");
            pad.Handle(editor.Root.transform, Vector2Int.zero, true, false, null);
            Require(trunk.Count > 0 && trunk.All(card => card.IsSynchro),
                "Controller submit did not apply the visible summon filter.");
            Call(editor, "ResetTrunkFilters");

            var trunkPanel = Field<RectTransform>(editor, "_trunkPanel");
            var search = Field<InputField>(editor, "_searchInp");
            search.text = Pot.ToString();
            var slots = Field<List<(RectTransform rt, CompositeCardView card, Text count, CardDragTrigger trigger)>>(editor, "_trunkPool");
            var view = slots.Single(slot => slot.card.CurrentCode == Pot && slot.rt.gameObject.activeInHierarchy).card;
            Require(trunkPanel.Find("RegulationLegend") == null &&
                view.transform.Find("AspectBox/Regulation") == null,
                "The trunk still showed an OCG reference block.");
            Call(editor, "ResetTrunkFilters");
        }

        private static void VerifyExtraSummonBar(DeckEditorUI editor, Button[] chips)
        {
            var bar = Field<RectTransform>(editor, "_extraSummonFilters");
            var results = Field<List<CardInfo>>(editor, "_trunkResults");
            Canvas.ForceUpdateCanvases();
            var methods = chips.Skip(4).Take(4).ToArray();
            Require(methods.Select(button => button.GetComponentInChildren<Text>().text.TrimStart('•', ' '))
                .SequenceEqual(new[] { "융합", "싱크로", "엑시즈", "링크" }), "Summon filter order changed.");
            var selectors = new Func<CardInfo, bool>[] { card => card.IsFusion, card => card.IsSynchro,
                card => card.IsXyz, card => card.IsLink };
            double slowest = 0;
            Call(editor, "ResetTrunkFilters");
            for (int index = 0; index < methods.Length; index++)
            {
                var button = methods[index];
                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(bar, button.transform);
                Require(button.gameObject.activeInHierarchy && button.transform.IsChildOf(bar) &&
                    bounds.min.x >= bar.rect.xMin - .1f && bounds.max.x <= bar.rect.xMax + .1f &&
                    bounds.min.y >= bar.rect.yMin - .1f && bounds.max.y <= bar.rect.yMax + .1f,
                    "A summon filter was clipped or required horizontal scrolling.");
                var watch = System.Diagnostics.Stopwatch.StartNew();
                button.onClick.Invoke();
                watch.Stop();
                slowest = Math.Max(slowest, watch.Elapsed.TotalMilliseconds);
                Require(results.Count > 0 && results.All(selectors[index]),
                    "An Extra Deck summon button left mixed summon methods in the results.");
            }
            Require(slowest < 1000, $"A summon filter took {slowest:F0} ms.");
            Call(editor, "ResetTrunkFilters");
            Debug.Log($"[VERIFY SUMMON FILTER BAR] Four visible methods refreshed the trunk within {slowest:F0} ms.");
        }

        private static void VerifyQuantitiesAndSort(DeckEditorUI editor)
        {
            var deck = Field<UserDeck>(editor, "_workingDeck");
            deck.main.Clear();
            deck.side.Clear();
            Call(editor, "RefreshDeckGrids");
            var search = Field<InputField>(editor, "_searchInp");
            search.text = Magician.ToString();
            var pool = Field<List<(RectTransform rt, CompositeCardView card, Text count, CardDragTrigger trigger)>>(editor, "_trunkPool");
            var trunk = pool.Single(slot => slot.rt.gameObject.activeInHierarchy && slot.card.CurrentCode == Magician);
            var max = Field<Button>(editor, "_deckQuantityMax");
            var plus = Field<Button>(editor, "_deckQuantityPlus");
            var minus = Field<Button>(editor, "_deckQuantityMinus");
            trunk.trigger.OnTouchClick();
            plus.onClick.Invoke();
            Require(deck.main.SequenceEqual(new[] { Magician }), "The trunk + did not add exactly one copy.");
            trunk.trigger.OnTouchClick();
            max.onClick.Invoke();
            Require(deck.main.Count == 3 && deck.main.All(code => code == Magician), "MAX did not add all available copies.");
            var main = Field<RectTransform>(editor, "_mainDeckSlotGrid");
            main.Find("Card_1").GetComponent<CardDragTrigger>().OnTouchClick();
            Require(!plus.interactable && !max.interactable && minus.interactable, "The same-name copy limit did not disable quantity buttons.");
            minus.onClick.Invoke();
            Require(deck.main.Count == 2, "The deck − did not remove one selected copy.");
            Call(editor, "MoveDeckCard", DragSourceType.DeckMain, 1, DragSourceType.DeckSide, -1, null);
            trunk.trigger.OnTouchClick();
            max.onClick.Invoke();
            Require(deck.main.Count == 2 && deck.side.Count == 1, "MAX did not count Side Deck copies.");
            Call(editor, "AddDeckCopies", Pot, DragSourceType.DeckMain, 3, null, null);
            Require(deck.main.Count(code => code == Pot) == 3,
                "MAX did not preserve the existing local three-copy rule.");
            var badge = main.Find($"Card_{deck.main.IndexOf(Pot)}/CardInset/Card/AspectBox/Regulation");
            Require(badge == null, "The deck card still showed an OCG reference badge.");
            var playable = new UserDeck
            {
                main = Enumerable.Repeat(Pot, 3).Concat(CardDatabase.AllCards.Where(card => !card.IsExtra &&
                    card.alias == 0 && card.code != Pot && CollectionProgress.IsCraftableCard(card))
                    .Select(card => card.code).Distinct().Take(37)).ToList(),
            };
            Require(CollectionProgress.CanUseDeck(playable, out string reason), $"The local deck could not duel. {reason}");
            playable.side.Add(Pot);
            Require(!CollectionProgress.CanUseDeck(playable, out reason) && reason.Contains("3장"),
                "The same-name cap did not include the Side Deck during duel validation.");

            uint AnyCard(uint flags) => CardDatabase.AllCards.First(card => card.alias == 0 &&
                (card.type & flags) == flags && CollectionProgress.IsCraftableCard(card)).code;
            var spellFlags = new[] { 0u, YgoConstants.TYPE_QUICKPLAY, YgoConstants.TYPE_CONTINUOUS,
                YgoConstants.TYPE_EQUIP, YgoConstants.TYPE_FIELD, YgoConstants.TYPE_RITUAL };
            uint[] spells = spellFlags.Select(flag => flag == 0 ? Pot : AnyCard(YgoConstants.TYPE_SPELL | flag)).ToArray();
            var trapFlags = new[] { 0u, YgoConstants.TYPE_CONTINUOUS, YgoConstants.TYPE_COUNTER };
            uint[] traps = trapFlags.Select(flag => flag == 0 ? MirrorForce : AnyCard(YgoConstants.TYPE_TRAP | flag)).ToArray();
            uint[] extra = { DragonKnight, AnyCard(YgoConstants.TYPE_SYNCHRO), AnyCard(YgoConstants.TYPE_XYZ),
                AnyCard(YgoConstants.TYPE_LINK) };
            uint[] cards = new[] { BlueEyes, Magician, 74677422u, Ash }.Concat(spells).Concat(traps).ToArray();
            deck.main = cards.Reverse().ToList();
            deck.extra = extra.Reverse().ToList();
            editor.Root.transform.Find("Editor/Deck/EditControls/AutoSort/Button").GetComponent<Button>().onClick.Invoke();
            Require(deck.main.SequenceEqual(DeckMainSorter.Order(cards, DeckMainSortMode.Frame)) &&
                deck.extra.SequenceEqual(DeckMainSorter.Order(extra, DeckMainSortMode.Frame)),
                "The automatic sort did not apply frame order.");
        }

        private static void VerifyAdvice(DeckEditorUI editor)
        {
            UserDeck Recipe(int character, int id)
            {
                var preset = OpponentDeckLevels.GetFreeDuelDecks(character).Single(d => d.id == id);
                return new UserDeck { main = preset.main.ToList(), extra = preset.extra.ToList() };
            }
            void Expect(int character, int id, uint result)
            {
                var deck = Recipe(character, id);
                var report = new DeckAdvice(deck);
                Require(report.Routes.Any(route => !route.IsPairing && route.Steps.Last().Code == result),
                    $"Missing advice for {id}, expected {result}.");
                Require(report.Routes.All(route => route.Five > 0 && route.Six > 0 &&
                    route.Five <= report.StarterChance(5) + 1e-9 && route.Six <= report.StarterChance(6) + 1e-9 &&
                    route.Steps.All(step => deck.main.Contains(step.Code) || deck.extra.Contains(step.Code))),
                    $"The odds or printing for {id} do not match the actual deck.");
            }
            Expect(16, 50160, 9753964);
            Expect(35, 50350, 77075360);
            Expect(1, 50010, 73580471);
            Expect(10, 50109, 10602628);
            Expect(3, 50030, 68989420);
            Expect(19, 50197, 38904695);
            Expect(119, 51199, 56733747);
            Expect(120, 51204, 83575471);
            Expect(120, 51200, 7093411);
            Expect(136, 51369, 80453041);
            Expect(137, 51379, 84058253);
            Expect(107, 51079, 3629090);
            Expect(109, 51099, 60461804);
            Expect(111, 51110, 30086349);
            Expect(143, 51431, 64211118);
            Expect(143, 51439, 64211118);
            Expect(181, 51812, 45462149);
            Expect(181, 51814, 1861629);
            Expect(181, 51811, 59054773);
            Expect(181, 51813, 36492575);

            var shortDeck = Recipe(16, 50160);
            shortDeck.extra.RemoveAll(id => id == 66141736);
            shortDeck.side.Add(66141736);
            var noRising = new DeckAdvice(shortDeck);
            Require(!noRising.Starters.Contains(62991792) && noRising.Notes.Any(x => x.Card == 66141736 && x.Text.Contains("레드 라이징") &&
                    x.Text.Contains("사이드에 1장") && x.Text.Contains("1장 부족")),
                "A side-deck copy was treated as an available Synchro bridge.");
            var broken = Recipe(120, 51200);
            broken.main.RemoveAll(id => id == 32710364);
            broken.main.Add(32731036);
            var missingRuby = new DeckAdvice(broken);
            Require(missingRuby.Notes.Any(n => n.Card == 32710364) && !missingRuby.Starters.Contains(9334391),
                "An unrelated monster was counted as a Crystal Beast.");
            var loneRuby = new DeckAdvice(new UserDeck { main = { 83575471 } });
            Require(loneRuby.Notes.Any(note => note.Card == 12644061 && note.Text.Contains("어드밴스드 다크")) && loneRuby.StarterCopies == 0 &&
                new DeckAdvice(new UserDeck()).StarterChance(5) == 0, "Bad advice for an incomplete deck.");

            var buster = new UserDeck { main = { 74644400, 3431737, 61257789 }, extra = { 44508094 } };
            buster.side.Add(80280737);
            var missingMode = new DeckAdvice(buster);
            Require(!missingMode.Starters.Contains(74644400) && missingMode.Notes.Count(n => n.Card == 80280737) == 1 &&
                missingMode.Notes.Any(n => n.Card == 80280737 && n.Text.Contains("사이드에 1장")),
                "An incomplete Assault Mode line was offered or its missing trap was not identified.");
            buster.side.Clear();
            buster.main.Add(80280737);
            Require(new DeckAdvice(buster).Routes.Any(r => !r.IsPairing && r.Steps.Last().Code == 61257789),
                "A complete Psychic Reflector line was not recognized.");
            buster.extra.Clear();
            buster.side.Add(44508094);
            var sideOnly = new DeckAdvice(buster);
            Require(sideOnly.Notes.Any(n => n.Card == 44508094 && n.Text.Contains("사이드")) &&
                !sideOnly.Starters.Contains(74644400), "A Synchro in the side deck entered the opening odds.");

            // Brute-force tiny decks independently of the runtime's grouped probability model.
            void Exhaustive(UserDeck deck, uint finish, Func<List<uint>, bool> canOpen)
            {
                var advice = new DeckAdvice(deck);
                var route = advice.Routes.Single(r => !r.IsPairing && r.Steps.Last().Code == finish);
                foreach (int n in new[] { 5, 6 })
                {
                    int total = 0, playable = 0;
                    for (int mask = 0; mask < 1 << deck.main.Count; mask++)
                    {
                        var hand = deck.main.Where((_, i) => (mask & (1 << i)) != 0).ToList();
                        if (hand.Count != n) continue;
                        total++;
                        if (canOpen(hand)) playable++;
                    }
                    Require(playable > 0 && playable < total &&
                        Math.Abs((double)playable / total - (n == 5 ? route.Five : route.Six)) < 1e-9,
                        $"Opening odds differ from enumerating actual hands of size {n} for {finish}.");
                }
            }
            var cyber = new UserDeck { main = { 23893227, 23893227, 63995093, 70095154, 70095154,
                Magician, BlueEyes, Pot, MirrorForce, Ash }, extra = { 58069384, 10443958 } };
            Exhaustive(cyber, 10443958, h => h.Contains(23893227) && h.Contains(63995093) && !h.Contains(70095154));
            cyber.main.Remove(70095154);
            Require(!new DeckAdvice(cyber).Starters.Contains(23893227), "Duplication without two targets.");
            var junk = new UserDeck { main = { 11069680, 63977008, 63977008, Ash, BlueEyes, Magician,
                Pot, MirrorForce, 18144506 }, extra = { 60800381 } };
            Exhaustive(junk, 60800381, h => h.Contains(11069680) && (h.Contains(Ash) || h.Contains(63977008)) &&
                h.Count(id => id == 63977008) < 2);
            var angels = new UserDeck { main = { 76103404, 77235086, 77235086, 3629090, 3629090,
                39996157, Pot, MirrorForce, Ash, BlueEyes } };
            Exhaustive(angels, 3629090, h => h.Contains(76103404) && h.Contains(39996157) &&
                (h.Contains(77235086) && h.Count(id => id == 3629090) < 2 ||
                 h.Contains(3629090) && h.Count(id => id == 77235086) < 2));

            var firewall = new UserDeck { main = { 57160136, 18789533, 63528891, 63528891, 20455229, 20455229,
                86605184, Pot, MirrorForce, Ash }, extra = { 52698008, 58036229, 64211118 } };
            Exhaustive(firewall, 64211118, h => h.Contains(57160136) && h.Contains(18789533) &&
                !h.Contains(86605184) && (h.Contains(63528891) && h.Count(id => id == 20455229) < 2 ||
                 h.Contains(20455229) && h.Count(id => id == 63528891) < 2));
            firewall.extra.Remove(58036229);
            Require(!new DeckAdvice(firewall).Starters.Contains(57160136),
                "The Firewall route counted an opening without its Link-3.");
            var reflector = new UserDeck { main = { 74644400, 3431737, 3431737, 80280737, 61257790,
                Pot, MirrorForce, Ash, BlueEyes, 18144506 }, extra = { 44508094 } };
            Exhaustive(reflector, 61257790, h => h.Contains(74644400) &&
                !h.Contains(80280737) && !h.Contains(61257790));
            reflector.main.RemoveAll(c => c == 3431737);
            Require(!new DeckAdvice(reflector).Starters.Contains(74644400), "Missing Beast counted as a direct discard.");

            var current = Field<UserDeck>(editor, "_workingDeck");
            var old = (current.main, current.extra, current.side);
            var original = Recipe(16, 50160);
            current.main = original.main.ToList();
            current.extra = original.extra.ToList();
            current.side = new List<uint>();
            Call(editor, "RefreshDeckGrids");
            Field<Button>(editor, "_openDrawButton").onClick.Invoke();
            var manual = Field<HashSet<uint>>(editor, "_markedStarters");
            manual.Add(CardDatabase.GetDeckPrintingKey(25784595));
            Field<Button>(editor, "_drawClose").onClick.Invoke();
            var button = Field<Button>(editor, "_adviceButton");
            Require(button.gameObject.activeInHierarchy, "Missing deck advice shortcut.");
            current.extra.RemoveAll(id => id == 66141736);
            current.side.Add(66141736);
            button.onClick.Invoke();
            var inspect = Field<Button>(editor, "_adviceInspect");
            var nextNote = Field<Button>(editor, "_adviceCycle");
            Require(inspect.gameObject.activeInHierarchy && nextNote.navigation.selectOnRight == inspect,
                "Keyboard focus cannot reach the missing card.");
            nextNote.onClick.Invoke();
            Require(!inspect.gameObject.activeInHierarchy && nextNote.navigation.selectOnRight != inspect,
                "The next note retained an inaccessible button.");
            nextNote.onClick.Invoke();
            Require(inspect.gameObject.activeInHierarchy && nextNote.navigation.selectOnRight == inspect,
                "The note did not restore its active controls.");
            inspect.onClick.Invoke();
            Require(Field<uint>(editor, "_expandedDeckCode") == 66141736 &&
                !current.extra.Contains(66141736u) && current.side.SequenceEqual(new[] { 66141736u }),
                "Opening a missing card changed the deck or opened another printing.");
            Field<Button>(editor, "_expandedDeckClose").onClick.Invoke();
            Field<Button>(editor, "_adviceClose").onClick.Invoke();
            current.side.Clear();
            current.extra = original.extra.ToList();
            button.onClick.Invoke();
            var sheet = Field<RectTransform>(editor, "_adviceOverlay");
            var title = Field<Text>(editor, "_adviceTitle");
            string before = title.text;
            Field<Button>(editor, "_adviceNext").onClick.Invoke();
            Require(sheet.gameObject.activeInHierarchy && before != title.text && title.text.Contains("레드 데몬즈"),
                "Deck advice did not navigate to the second route.");
            Field<Button>(editor, "_advicePrevious").onClick.Invoke();
            Require(title.text == before, "Previous advice did not restore the first route.");
            sheet.Find("Window/Step_0").GetComponent<Button>().onClick.Invoke();
            Require(Field<uint>(editor, "_expandedDeckCode") == 62991792, "Wrong card opened from advice.");
            Field<Button>(editor, "_expandedDeckClose").onClick.Invoke();
            Field<Button>(editor, "_adviceDraw").onClick.Invoke();
            Require(!sheet.gameObject.activeSelf && Field<RectTransform>(editor, "_deckDrawOverlay").gameObject.activeInHierarchy &&
                manual.IsSupersetOf(new uint[] { 25784595, 62991792, 34761841 }) &&
                current.main.SequenceEqual(original.main) && current.extra.SequenceEqual(original.extra),
                "Advice lost manual starters, changed a deck or hid the practice hand.");
            Field<Button>(editor, "_drawClose").onClick.Invoke();
            manual.Clear();
            (current.main, current.extra, current.side) = old;
            Call(editor, "RefreshDeckGrids");
            Debug.Log("[DECK ADVICE] 18 presets, restrictions, exact 5/6-card odds and practice navigation passed.");
        }

        private static void VerifyRecipeActions(DeckEditorUI editor)
        {
            var source = DeckRepository.UserDecks.Single();
            Call(editor, "OpenDeckTools");
            var tools = Field<RectTransform>(editor, "_deckToolsOverlay");
            tools.Find("Window/Duplicate/Button").GetComponent<Button>().onClick.Invoke();
            var copy = DeckRepository.UserDecks[1];
            Require(source.main.SequenceEqual(new[] { Magician }) && copy.id != source.id &&
                copy.main.Count > source.main.Count && copy.side.Count == 1 && copy.extra.Count == 4,
                "Duplicating did not preserve the saved original or all copied sections.");

            var working = Field<UserDeck>(editor, "_workingDeck");
            Require(DeckRecipe.TryImport(DeckRecipe.ExportText(copy), out var fromText, out string textError) &&
                fromText.main.SequenceEqual(copy.main) && fromText.extra.SequenceEqual(copy.extra) &&
                fromText.side.SequenceEqual(copy.side) && fromText.name == copy.name,
                $"Readable recipe export/import did not round-trip the source. {textError}");
            Require(DeckRecipe.TryImport(DeckRepository.ExportToYdk(copy), out var fromYdk, out _) &&
                fromYdk.main.SequenceEqual(copy.main) && fromYdk.extra.SequenceEqual(copy.extra) &&
                fromYdk.side.SequenceEqual(copy.side), "YDK recipe export/import did not round-trip the code sections.");
            Require(DeckRecipe.TryImport("메인 덱 (4장)\n2x 블랙 매지션\n푸른 눈의 백룡 × 2\n엑스트라 덱\n용기사 블랙 매지션",
                out var byName, out _) && byName.main.SequenceEqual(new[] { Magician, Magician, BlueEyes, BlueEyes }) &&
                byName.extra.SequenceEqual(new[] { DragonKnight }), "Community card names and quantity formats were not parsed.");
            Require(!DeckRecipe.TryImport("#main\n46986414\nDoes not exist", out var invalid, out _) && invalid == null,
                "A bad recipe returned a deck with only part of its cards.");
            Require(!DeckRecipe.TryImport("#extra\n46986414", out _, out _) &&
                !DeckRecipe.TryImport("#main\n61x 46986414", out _, out _),
                "A bad recipe ignored its section or maximum size.");

            Call(editor, "OpenDeckTools");
            tools.Find("Window/Clear/Button").GetComponent<Button>().onClick.Invoke();
            Require(working.main.Count > 0 && working.extra.Count > 0, "The clear action bypassed confirmation.");
            Field<Button>(editor, "_deckDialogCancel").onClick.Invoke();
            Require(working.main.Count > 0 && working.extra.Count > 0, "Cancelling clear changed the deck.");
            tools.Find("Window/Clear/Button").GetComponent<Button>().onClick.Invoke();
            Field<Button>(editor, "_deckDialogPrimary").onClick.Invoke();
            Require(working.main.Count == 0 && working.extra.Count == 0 && working.side.Count == 1 && copy.main.Count > 0,
                "Clearing cards affected the side deck or modified the saved copy before Save.");

            Call(editor, "OpenDeckTools");
            Field<InputField>(editor, "_deckRecipeInput").SetTextWithoutNotify(DeckRecipe.ExportText(copy));
            tools.Find("Window/Import/Button").GetComponent<Button>().onClick.Invoke();
            Field<Button>(editor, "_deckDialogSecondary").onClick.Invoke();
            var imported = Field<UserDeck>(editor, "_workingDeck");
            Require(DeckRepository.UserDecks.Count == 3 && imported.id != copy.id && imported.main.SequenceEqual(copy.main),
                "Importing with pending edits did not create a separate saved deck.");
            DeckRepository.ReloadUserDecks();
            var persisted = DeckRepository.UserDecks.Single(deck => deck.id == imported.id);
            Require(persisted.main.SequenceEqual(imported.main) && persisted.extra.SequenceEqual(imported.extra) &&
                persisted.side.SequenceEqual(imported.side) &&
                DeckRepository.UserDecks.Single(deck => deck.id == source.id).main.SequenceEqual(source.main),
                "The imported deck or its original changed when reading saved files back.");
        }

        private static void VerifyOpeningHandAndComposition(DeckEditorUI editor)
        {
            var deck = Field<UserDeck>(editor, "_workingDeck");
            const uint blueEyesPrinting = 89631140;
            var originals = new[] { BlueEyes, blueEyesPrinting, Magician, Ash, Pot, MirrorForce, 18144506u };
            deck.main = new List<uint>(originals);
            Call(editor, "RefreshDeckGrids");
            var counts = Field<Text[]>(editor, "_compositionCounts");
            var spans = Field<RectTransform[]>(editor, "_compositionSegments");
            Require(counts[0].text == "몬스터 4" && counts[1].text == "마법 2" && counts[2].text == "함정 1" &&
                Mathf.Abs(spans[0].anchorMax.x - 4f / 7f) < .001f && Mathf.Abs(spans[2].anchorMin.x - 6f / 7f) < .001f,
                "Deck composition labels or ratios did not reflect current edits.");
            Require(Field<Text>(editor, "_extraCountText").text.EndsWith("남은 11칸") &&
                Field<Text>(editor, "_sideCountText").text.EndsWith("남은 14칸"),
                "Extra and Side Deck capacity did not reflect current edits.");
            Field<Button>(editor, "_openDrawButton").onClick.Invoke();
            var deckDraw = Field<RectTransform>(editor, "_deckDrawOverlay");
            var cards = Field<Button[]>(editor, "_openingHandButtons");
            uint[] sample = Field<uint[]>(editor, "_openingHand").ToArray();
            Require(cards.Count(button => button.gameObject.activeSelf) == 5 && !cards[5].gameObject.activeSelf, "The first hand did not show five positions.");

            var odds = Field<Text>(editor, "_openingHandOdds");
            var standby = Field<Button>(editor, "_pickStartersButton");
            Require(odds.text == "초동을 고르면 확률을 표시합니다", "A deck without marked starters reported a misleading miss percentage.");
            standby.onClick.Invoke();
            var picker = Field<RectTransform>(editor, "_starterPickerOverlay");
            var starter = picker.Find("Window/Card_0").GetComponent<Button>();
            Require(picker.gameObject.activeInHierarchy && !deckDraw.gameObject.activeSelf &&
                starter.transform.Find("Caption/Text").GetComponent<Text>().text.EndsWith("2장"),
                "Alternate printings did not share one starter entry, or the starter picker did not open.");
            starter.onClick.Invoke();
            Require(Field<Text>(editor, "_starterPickerPageLabel").text.EndsWith($"미포함 {100d / 21d:0.0}%"),
                "Changing the starter selection did not update the percentage immediately.");
            Field<Button>(editor, "_starterPickerDone").onClick.Invoke();
            Require(!picker.gameObject.activeSelf && deckDraw.gameObject.activeInHierarchy &&
                EventSystem.current.currentSelectedGameObject == standby.gameObject &&
                odds.text.StartsWith($"초동 미포함 {100d / 21d:0.0}%"),
                "Selecting the two printed copies did not calculate the 5-of-7 miss rate or restore controller focus.");
            var shown = sample.Take(5).ToArray();
            Require(Enumerable.Range(0, 5).All(i => (cards[i].image.color == DuelUiKit.GoldAccent) ==
                (CardDatabase.GetDeckPrintingKey(shown[i]) == BlueEyes)), "The sampled hand did not highlight the marked starter copies.");
            deckDraw.Find("Window/Second/Button").GetComponent<Button>().onClick.Invoke();
            Require(cards.All(button => button.gameObject.activeSelf) &&
                Field<Text>(editor, "_openingHandDrawLabel").gameObject.activeSelf &&
                Field<uint[]>(editor, "_openingHand").SequenceEqual(sample),
                "Going second did not reveal the sixth card independently of the opening hand.");
            Require(odds.text.StartsWith($"초동 미포함 {0d:0.0}%") &&
                odds.text.EndsWith($"초동 {sample.Count(code => CardDatabase.GetDeckPrintingKey(code) == BlueEyes)}장"),
                "The sixth card was omitted from the second player's sample or miss rate.");
            for (int i = 0; i < 10; i++)
            {
                Field<Button>(editor, "_redrawButton").onClick.Invoke();
                var draw = Field<uint[]>(editor, "_openingHand");
                Require(draw.Length == 6 && draw.GroupBy(code => code).All(group =>
                    group.Count() <= originals.Count(code => code == group.Key)), "A sample drew more physical copies than the main deck contains.");
            }
            Require(deck.main.SequenceEqual(originals), "Sample draws changed the editor's current cards.");
            cards[0].onClick.Invoke();
            Require(Field<RectTransform>(editor, "_expandedDeckOverlay").gameObject.activeSelf,
                "A sample hand card did not open its expanded inspector.");
            Call(editor, "CloseExpandedDeckCard");
            Call(editor, "CloseDeckUtility");
            deck.main.Add(74677422u);
            Field<Button>(editor, "_openDrawButton").onClick.Invoke();
            standby.onClick.Invoke();
            var next = Field<Button>(editor, "_starterNext");
            Require(next.interactable && starter.transform.Find("Caption/Text").GetComponent<Text>().text.EndsWith("✓"),
                "Adding a seventh choice lost the preserved selection or did not enable paging.");
            next.onClick.Invoke();
            Require(!next.interactable && !picker.Find("Window/Card_1").gameObject.activeSelf &&
                starter.GetComponentInChildren<CompositeCardView>().CurrentCode == 74677422u,
                "The next page omitted the final choice or showed stale cards.");
            Call(editor, "CloseDeckUtility");
            Call(editor, "CloseDeckUtility");
        }

        private static void VerifyMobile(DeckEditorUI editor, EventSystem events)
        {
            var safe = (RectTransform)editor.Root.transform.Find("MobileSafeArea");
            var root = safe.Find("Editor");
            var layout = safe.GetComponent<MobileSafeArea>();
            var area = new Rect(112, 48, 1376, 812);
            layout.Reflow(area, new Vector2Int(1600, 900));
            Canvas.ForceUpdateCanvases();
            Call(editor, "LayoutMobileEditor");
            var deck = Field<UserDeck>(editor, "_workingDeck");
            deck.main.Clear();
            deck.side.Clear();
            deck.extra.Clear();
            deck.main.Add(Magician);
            deck.extra.Add(DragonKnight);
            deck.side.Add(Pot);
            Call(editor, "RefreshDeckGrids");
            Canvas.ForceUpdateCanvases();
            var main = Field<RectTransform>(editor, "_mainDeckSlotGrid");
            var mainGrid = Field<RectTransform>(editor, "_mainGridRect");
            var extraGrid = Field<RectTransform>(editor, "_extraGridRect");
            var sideGrid = Field<RectTransform>(editor, "_sideGridRect");
            var trunkPane = Field<RectTransform>(editor, "_trunkPanel");
            var deckPane = Field<RectTransform>(editor, "_deckPanel");
            Require(deckPane.gameObject.activeInHierarchy && trunkPane.gameObject.activeInHierarchy &&
                !root.Find("CardDetails").gameObject.activeInHierarchy, "The mobile editor did not show the trunk and deck together.");
            Require(mainGrid.gameObject.activeInHierarchy && extraGrid.gameObject.activeInHierarchy && sideGrid.gameObject.activeInHierarchy,
                "The mobile editor did not show all three deck sections by default.");
            var sections = Field<Button[]>(editor, "_mobileSectionButtons");
            sections[1].onClick.Invoke();
            Require(!extraGrid.gameObject.activeInHierarchy && mainGrid.gameObject.activeInHierarchy &&
                sideGrid.gameObject.activeInHierarchy, "Collapsing the Extra Deck changed the other sections.");
            sections[1].onClick.Invoke();
            Require(extraGrid.gameObject.activeInHierarchy, "The Extra Deck could not be reopened.");
            var canvas = (RectTransform)editor.Root.transform.parent;
            VerifyMobileOverview(editor, canvas, layout, safe, new Rect(92, 22, 1150, 698), new Vector2Int(1334, 750));
            VerifyMobileOverview(editor, canvas, layout, safe, new Rect(110, 41, 1546, 774), new Vector2Int(1766, 815));
            VerifyMobileOverview(editor, canvas, layout, safe, new Rect(0, 0, 1600, 900), new Vector2Int(1600, 900));
            VerifyMobileOverview(editor, canvas, layout, safe, area, new Vector2Int(1600, 900));
            Canvas.ForceUpdateCanvases();
            var deckArt = (RectTransform)main.Find("Card_0/CardInset/Card/AspectBox");
            Require(deckArt.Find("DeckCopies") == null, "The deck grid still covered its artwork with a duplicate count.");
            var finger = new PointerEventData(events)
            {
                pointerId = 0, button = PointerEventData.InputButton.Left, position = new Vector2(400, 270),
            };
            void Tap(CardDragTrigger trigger)
            {
                trigger.OnPointerDown(finger);
                trigger.OnPointerUp(finger);
                trigger.OnPointerClick(finger);
            }

            var sheet = Field<RectTransform>(editor, "_expandedDeckOverlay");
            var panel = Field<RectTransform>(editor, "_expandedDeckPanel");
            var effect = Field<Text>(editor, "_expandedDeckDescription");
            var actions = Field<GameObject>(editor, "_deckCardActions");
            var operations = panel.Find("Operations/Button").GetComponent<Button>();
            var close = Field<Button>(editor, "_expandedDeckClose");
            foreach (var (zone, grid, code) in new[]
            {
                (DragSourceType.DeckMain, main, Magician),
                (DragSourceType.DeckExtra, Field<RectTransform>(editor, "_extraDeckSlotGrid"), DragonKnight),
                (DragSourceType.DeckSide, Field<RectTransform>(editor, "_sideDeckSlotGrid"), Pot),
            })
            {
                Tap(grid.Find("Card_0").GetComponent<CardDragTrigger>());
                Require(sheet.gameObject.activeInHierarchy && !actions.activeSelf && effect.text == CardDatabase.Get(code).desc &&
                    Field<DragSourceType>(editor, "_mobileSelectedSource") == zone &&
                    deck.main.SequenceEqual(new[] { Magician }) && deck.extra.SequenceEqual(new[] { DragonKnight }) &&
                    deck.side.SequenceEqual(new[] { Pot }), "Tapping a deck card did not inspect its original zone without edits.");
                close.onClick.Invoke();
            }

            Tap(main.Find("Card_0").GetComponent<CardDragTrigger>());
            operations.onClick.Invoke();
            Require(actions.activeInHierarchy && !sheet.gameObject.activeSelf && deck.main.SequenceEqual(new[] { Magician }),
                "Opening deck operations did not preserve the selected copy.");
            Field<Button>(editor, "_deckCardActionAlternate").onClick.Invoke();
            Require(deck.main.Count == 0, "Explicitly removing the inspected card did not remove one copy.");
            Field<Button>(editor, "_undoButton").onClick.Invoke();
            Require(deck.main.SequenceEqual(new[] { Magician }), "Mobile undo did not restore the selected card.");
            Field<Button>(editor, "_redoButton").onClick.Invoke();
            Require(deck.main.Count == 0, "Mobile redo did not apply the removal.");

            var trunk = Field<RectTransform>(editor, "_trunkViewport");
            Require(deckPane.gameObject.activeInHierarchy && trunkPane.gameObject.activeInHierarchy,
                "Removing a card hid one of the two panes.");
            var chips = Field<Button[]>(editor, "_quickFilterButtons");
            VerifyExtraSummonBar(editor, chips);
            Button Chip(string label) => chips.Single(button => button.GetComponentInChildren<Text>().text.TrimStart('•', ' ') == label);
            var results = Field<List<CardInfo>>(editor, "_trunkResults");
            Chip("마법").onClick.Invoke();
            Require(results.Count > 0 && results.All(card => (card.type & YgoConstants.TYPE_SPELL) != 0), "Spell chip did not filter.");
            Chip("전체").onClick.Invoke();
            Chip("속성 어둠").onClick.Invoke();
            Chip("마법사족").onClick.Invoke();
            Require(results.Count > 0 && results.All(card => card.attr == YgoConstants.ATTRIBUTE_DARK &&
                card.race == YgoConstants.RACE_SPELLCASTER), "Attribute and race chips did not combine.");
            Chip("전체").onClick.Invoke();
            foreach (var (name, type) in new[] { ("함정", YgoConstants.TYPE_TRAP), ("융합", YgoConstants.TYPE_FUSION),
                ("싱크로", YgoConstants.TYPE_SYNCHRO), ("엑시즈", YgoConstants.TYPE_XYZ), ("링크", YgoConstants.TYPE_LINK) })
            {
                Chip(name).onClick.Invoke();
                Require(results.Count > 0 && results.All(card => (card.type & type) != 0), $"{name} chip did not filter.");
                Chip("전체").onClick.Invoke();
            }

            var keyboard = new Rect(0f, 0f, 1600f, 400f);
            Call(editor, "ApplyMobileKeyboardLayout", keyboard, area);
            Canvas.ForceUpdateCanvases();
            var searchRow = (RectTransform)trunkPane.Find("SearchRow");
            float SafeBottom(RectTransform rect) =>
                safe.InverseTransformPoint(rect.TransformPoint(new Vector3(rect.rect.xMin, rect.rect.yMin, 0f))).y;
            float keyboardTop = safe.rect.yMin + (keyboard.yMax - area.yMin) * safe.rect.height / area.height;
            Require(SafeBottom(trunk) >= keyboardTop && SafeBottom(searchRow) >= keyboardTop &&
                trunk.rect.height > 200f && !deckPane.gameObject.activeInHierarchy && trunkPane.rect.width > .9f * safe.rect.width,
                $"The keyboard top {keyboardTop:F1} crossed the list at {SafeBottom(trunk):F1} or search at {SafeBottom(searchRow):F1}.");
            Call(editor, "ApplyMobileKeyboardLayout", Rect.zero, area);
            Require(deckPane.gameObject.activeInHierarchy && trunkPane.rect.width < .5f * safe.rect.width,
                "Dismissing the keyboard did not restore both panes.");
            var search = Field<InputField>(editor, "_searchInp");
            search.text = Magician.ToString();
            var pool = Field<List<(RectTransform rt, CompositeCardView card, Text count, CardDragTrigger trigger)>>(editor, "_trunkPool");
            var tile = pool.First(slot => slot.rt.gameObject.activeInHierarchy && slot.card.CurrentCode == Magician);
            string available = tile.count.text;
            Tap(tile.trigger);
            Require(sheet.gameObject.activeInHierarchy && effect.text == CardDatabase.Get(Magician).desc &&
                Field<DragSourceType>(editor, "_mobileSelectedSource") == DragSourceType.Trunk &&
                deck.main.Count == 0 && tile.count.text == available,
                "A trunk tap changed deck ownership instead of opening card details.");
            var minus = Field<Button>(editor, "_sheetMinus");
            var plus = Field<Button>(editor, "_sheetPlus");
            Require(plus.interactable && !minus.interactable, "An empty deck should only allow adding.");
            plus.onClick.Invoke();
            Require(sheet.gameObject.activeSelf && deck.main.SequenceEqual(new[] { Magician }) &&
                Field<Text>(editor, "_sheetCount").text.Contains("1장"), "Sheet plus lost the count or closed the card.");
            deck.side.AddRange(new[] { Magician, Magician });
            Call(editor, "RefreshDeckGrids");
            Require(!plus.interactable && !Field<Button[]>(editor, "_mobileQuantity")[1].interactable,
                "Side deck copies did not disable excessive quantity targets.");
            deck.side.Clear();
            minus.onClick.Invoke();
            Require(!minus.interactable && deck.main.Count == 0, "Sheet minus did not remove its selected copy.");
            close.onClick.Invoke();
            var quick = Field<Button>(editor, "_quickEditButton");
            quick.onClick.Invoke();
            Tap(tile.trigger);
            Require(!sheet.gameObject.activeSelf && deck.main.Count == 0, "A quick tap must only select.");
            tile.trigger.OnTouchHold();
            Require(sheet.gameObject.activeSelf && deck.main.Count == 0, "Long press in quick mode lost the details.");
            close.onClick.Invoke();
            quick.onClick.Invoke();
            Tap(tile.trigger);
            operations.onClick.Invoke();
            Require(actions.activeInHierarchy && deck.main.Count == 0, "Opening trunk operations changed the deck.");
            Field<Button>(editor, "_deckCardActionMain").onClick.Invoke();
            Require(deck.main.SequenceEqual(new[] { Magician }) && tile.count.text == "×2",
                "Explicitly adding the inspected card did not update the remaining count.");
            var quantities = Field<Button[]>(editor, "_mobileQuantity");
            quantities[2].onClick.Invoke();
            Tap(tile.trigger);
            Require(sheet.gameObject.activeInHierarchy && deck.main.Count == 3,
                "Inspecting a card after increasing its quantity changed the number of copies.");
            for (int slotIndex = 0; slotIndex < 3; slotIndex++)
            {
                var copy = main.Find($"Card_{slotIndex}/CardInset/Card").GetComponent<CompositeCardView>();
                Require(copy.CurrentCode == Magician && copy.transform.Find("AspectBox/DeckCopies") == null,
                    "Copies should occupy separate deck slots without an artwork badge.");
            }
            close.onClick.Invoke();
            quantities[1].onClick.Invoke();
            Require(deck.main.Count == 2, "The two-copy stepper did not set the exact quantity.");
            quantities[3].onClick.Invoke();
            Require(deck.main.Count == 0, "The remove stepper did not clear the selected card.");
            quantities[0].onClick.Invoke();
            Require(deck.main.SequenceEqual(new[] { Magician }), "The one-copy stepper did not restore the selected card.");

            tile.trigger.OnPointerDown(finger);
            Require(!(bool)Call(tile.trigger, "TryCompleteTouchHold", 0, finger.position + Vector2.right * 80f,
                Field<float>(tile.trigger, "_touchPressAt") + .60f), "A swipe fired the long press.");
            tile.trigger.OnPointerUp(finger);
            tile.trigger.OnPointerDown(finger);
            Require((bool)Call(tile.trigger, "TryCompleteTouchHold", 0, finger.position,
                Field<float>(tile.trigger, "_touchPressAt") + .60f), "A stationary long press did not show card details.");
            Require(panel.anchoredPosition.y < -panel.rect.height && Mathf.Approximately(panel.anchoredPosition.x, 0f),
                "The mobile card sheet did not start below the viewport.");
            Call(editor, "UpdateExpandedDeckCard", .3f);
            Require(panel.anchoredPosition == Vector2.zero && effect.fontSize >= 30 && effect.text == CardDatabase.Get(Magician).desc,
                "The sheet did not rise with readable card details.");
            tile.trigger.OnPointerUp(finger);
            tile.trigger.OnPointerClick(finger);
            Require(deck.main.Count == 1 && panel.anchoredPosition == Vector2.zero,
                "Releasing a long press edited the deck or opened the details a second time.");
            panel.Find("Related/Button").GetComponent<Button>().onClick.Invoke();
            Require(Field<uint>(editor, "_relatedFilterCode") == Magician && trunkPane.gameObject.activeInHierarchy &&
                deckPane.gameObject.activeInHierarchy && results.Any(card => card.code == DragonKnight) &&
                Field<Text>(editor, "_mobileTrunkSort").text == "기본순",
                "Related-card search did not filter the trunk while leaving the deck visible.");

            Tap(pool[0].trigger);
            uint next = results[1].code;
            var swipe = panel.Find("Artwork/Swipe").GetComponent<DeckCardSwipe>();
            finger.pressPosition = finger.position;
            finger.position += new Vector2(-12, 270);
            swipe.OnEndDrag(finger);
            Require(Field<uint>(editor, "_expandedDeckCode") == Magician, "A vertical gesture advanced the card.");
            finger.position = finger.pressPosition + new Vector2(-350, 12);
            swipe.OnEndDrag(finger);
            Require(Field<uint>(editor, "_expandedDeckCode") == next &&
                Field<uint>(editor, "_mobileSelectedCode") == next && deck.main.Count == 1,
                "Horizontal swipe lost the current result or edited the deck.");
            close.onClick.Invoke();
            Field<Button>(editor, "_showAllCards").onClick.Invoke();
            Require(search.text == Magician.ToString(), "The mobile Back button did not restore the typed query.");
            deck.main.Clear();
            deck.main.AddRange(new[] { Pot, Magician, Ash, MirrorForce, Excel, Diabellstar });
            var expected = DeckMainSorter.Order(deck.main, DeckMainSortMode.Frame);
            root.Find("MobileToolbar/AutoSort/Button").GetComponent<Button>().onClick.Invoke();
            Require(deck.main.SequenceEqual(expected), "The top autosort did not order cards by frame.");
            var wholeSort = Field<Button>(editor, "_wholeSortButton");
            Require(wholeSort.gameObject.activeInHierarchy, "Mobile did not expose the sort menu.");
            wholeSort.onClick.Invoke();
            Field<Button[]>(editor, "_wholeSortOptions")[2].onClick.Invoke();
            Require(deck.main.SequenceEqual(DeckMainSorter.Order(expected, DeckMainSortMode.Tournament)),
                "Mobile did not apply the tournament sort.");
            root.Find("MobileToolbar/Save/Button").GetComponent<Button>().onClick.Invoke();
            Require(!(bool)Call(editor, "HasUnsavedChanges"), "The top save button did not persist the edited deck.");
            Field<Button>(editor, "_openDrawButton").onClick.Invoke();
            var hand = Field<Button[]>(editor, "_openingHandButtons");
            Require(Field<RectTransform>(editor, "_deckDrawOverlay").gameObject.activeInHierarchy &&
                hand.Count(button => button.gameObject.activeInHierarchy) == 5, "The top draw button did not show five cards.");
            var firstHand = Field<uint[]>(editor, "_openingHand");
            hand[0].onClick.Invoke();
            Require(sheet.gameObject.activeSelf && !minus.gameObject.activeInHierarchy &&
                !plus.gameObject.activeInHierarchy && !operations.gameObject.activeInHierarchy,
                "Test draw must remain read-only.");
            close.onClick.Invoke();
            Field<Button>(editor, "_redrawButton").onClick.Invoke();
            Require(!ReferenceEquals(firstHand, Field<uint[]>(editor, "_openingHand")) &&
                hand.Count(button => button.gameObject.activeInHierarchy) == 5, "The mobile first-hand tool did not redraw.");
            Call(editor, "CloseDeckUtility");
            Debug.Log("[VERIFY MOBILE DECK] Shared deck and trunk, compact card rows, touch inspection before explicit edits, keyboard inset, and top actions passed.");
        }

        private static void VerifyMobileOverview(DeckEditorUI editor, RectTransform canvas, MobileSafeArea layout,
            RectTransform safe, Rect area, Vector2Int display)
        {
            canvas.sizeDelta = (Vector2)display;
            layout.Reflow(area, display);
            Canvas.ForceUpdateCanvases();
            Call(editor, "LayoutMobileEditor");
            Canvas.ForceUpdateCanvases();
            var trunkPane = Field<RectTransform>(editor, "_trunkPanel");
            var deckPane = Field<RectTransform>(editor, "_deckPanel");
            var trunk = Field<RectTransform>(editor, "_trunkViewport");
            int trunkColumns = Field<int>(editor, "_trunkColumns");
            int mainColumns = Field<int>(editor, "_mainColumns");
            int rows = Mathf.FloorToInt(trunk.rect.height / Field<float>(editor, "_rowHeight"));
            float rightOfTrunk = safe.InverseTransformPoint(trunkPane.TransformPoint(new Vector3(trunkPane.rect.xMax, 0f))).x;
            float leftOfDeck = safe.InverseTransformPoint(deckPane.TransformPoint(new Vector3(deckPane.rect.xMin, 0f))).x;
            Require(rightOfTrunk < leftOfDeck && trunkPane.gameObject.activeInHierarchy && deckPane.gameObject.activeInHierarchy,
                $"{display} did not fit both mobile panes side by side.");
            var side = Field<RectTransform>(editor, "_sideGridRect");
            float sideBottom = deckPane.InverseTransformPoint(side.TransformPoint(new Vector3(0f, side.rect.yMin))).y;
            Require(sideBottom >= deckPane.rect.yMin, $"{display} side deck crossed the lower edge.");
            Require(trunkColumns >= 4 && rows >= 2 && mainColumns >= 7 &&
                Field<int>(editor, "_mainVisibleRows") == 3 && Field<int>(editor, "_extraVisibleRows") == 2,
                $"{display} showed only {trunkColumns}×{rows} trunk cards or {mainColumns} main-deck columns.");
            var trunkArt = (RectTransform)Field<RectTransform>(editor, "_trunkContent").Find("TrunkCard/CardInset/Card/AspectBox");
            Require(trunkArt.rect.width >= 88f, $"{display} trunk artwork became too small ({trunkArt.rect.width:F1}).");
            var mainArt = (RectTransform)Field<RectTransform>(editor, "_mainDeckSlotGrid").Find("Card_0/CardInset/Card/AspectBox");
            Require(mainArt.rect.width >= 44f, $"{display} deck artwork became too small ({mainArt.rect.width:F1}).");
        }

        private static T Field<T>(object source, string name) => (T)source.GetType().GetField(name, Instance).GetValue(source);

        private static object Call(object source, string name, params object[] arguments) =>
            source.GetType().GetMethod(name, Instance).Invoke(source, arguments);

        private static void Require(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException(message);
        }
    }
}
