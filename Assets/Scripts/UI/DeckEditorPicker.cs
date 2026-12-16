using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YGOPortable.Core;

namespace YGOPortable.UI
{
    internal sealed class DeckRowFocus : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        internal System.Action Preview, Hover;
        public void OnPointerEnter(PointerEventData data) => Hover?.Invoke();
        public void OnSelect(BaseEventData data) => Preview?.Invoke();
    }

    public partial class DeckEditorUI
    {
        private RectTransform _deckPicker;
        private RectTransform _deckPickerRows;
        private ScrollRect _deckPickerScroll;
        private Text _deckPickerStatus;
        private Button _deckPickerNew;
        private Button _deckPickerFocus;

        private bool IsDeckPickerOpen => _deckPicker != null && _deckPicker.gameObject.activeSelf;

        private readonly CompositeCardView[] _featuredCards = new CompositeCardView[3];
        private readonly Text[] _pickerTotals = new Text[3];
        private readonly Text[] _pickerComposition = new Text[3];
        private readonly RectTransform[] _pickerSegments = new RectTransform[3];
        private Text _pickerTitle, _pickerName, _pickerReady, _pickerHint;
        private Button _pickerOpen;
        private int _featuredIndex;
        private Image _pickerActive;
        private readonly List<(RectTransform Slot, UserDeck Deck)> _pickerCovers = new();
        private float _pickerRowStep;
        private int _firstCover, _lastCover;

        private void RefreshVisibleCovers()
        {
            if (!IsDeckPickerOpen || _pickerRowStep <= 0f || _pickerCovers.Count == 0) return;
            float position = _deckPickerRows.anchoredPosition.y;
            int first = Mathf.Clamp(Mathf.FloorToInt(position / _pickerRowStep) - 1, 0, _pickerCovers.Count);
            int last = Mathf.Clamp(Mathf.CeilToInt((position + _deckPickerScroll.viewport.rect.height) / _pickerRowStep) + 1,
                first, _pickerCovers.Count);
            if (first == _firstCover && last == _lastCover) return;
            for (int i = _firstCover; i < _lastCover; i++)
                if (i < first || i >= last) _pickerCovers[i].Slot.gameObject.SetActive(false);
            for (int i = first; i < last; i++)
            {
                var (slot, deck) = _pickerCovers[i];
                slot.gameObject.SetActive(true);
                if (slot.childCount != 0) continue;
                var cover = ShowcaseCards(deck).FirstOrDefault();
                CreatePrintedDeckCard(slot, "Card").SetDeckCard(cover.Code, cover.Appearance);
            }
            _firstCover = first;
            _lastCover = last;
        }

        private void BuildDeckShowcase()
        {
            var preview = DeckEditorStyle.Panel(_deckPicker, "DeckShowcase", new Vector2(.473f, .046f), new Vector2(.975f, .888f));
            DeckEditorStyle.StudioPanel(preview);
            Text Label(string name, float x1, float y1, float x2, float y2, int size, Color color) =>
                DuelUiKit.AddFittedText(DeckArea(preview, name, x1, y1, x2, y2), "Text", "", size, 12,
                    TextAnchor.MiddleCenter, color, FontStyle.Bold);
            _pickerName = Label("FeaturedName", .035f, .89f, .965f, .975f, 34, Color.white);
            _pickerName.supportRichText = false;
            _pickerReady = Label("Availability", .025f, .831f, .975f, .89f, 17, DeckEditorStyle.Cyan);
            DeckCircuit.Add(DeckArea(preview, "Halo", .02f, .357f, .98f, .823f));
            // Put the ace in front of the two supporting cards.
            for (int i = 2; i >= 0; i--)
            {
                float shift = i == 0 ? 0f : i == 1 ? -.191f : .191f;
                var area = DeckArea(preview, $"Display_{i}", .326f + shift, i == 0 ? .389f : .396f,
                    .674f + shift, i == 0 ? .797f : .747f);
                area.localRotation = Quaternion.Euler(0f, 0f, -shift * 62f);
                _featuredCards[i] = CreatePrintedDeckCard(area, "Face", detailedOverlay: true);
                foreach (var graphic in area.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            }
            var rail = DeckArea(preview, "Composition", .072f, .232f, .928f, .243f);
            DeckEditorStyle.Fill(rail, DeckEditorStyle.Ink, false);
            for (int i = 0; i < 3; i++)
            {
                float left = .072f + i * .288f;
                _pickerTotals[i] = Label($"Section_{i}", left, .264f, left + .28f, .345f, 23, Color.white);
                _pickerComposition[i] = Label($"Type_{i}", left, .16f, left + .28f, .226f, 17, CompositionColors[i]);
                _pickerSegments[i] = DeckArea(rail, $"Type_{i}", 0f, 0f, 0f, 1f);
                DeckEditorStyle.Fill(_pickerSegments[i], CompositionColors[i], false);
            }
            _pickerOpen = DeckButton(preview, "Edit", "덱 편집", .07f, .039f, .93f, .135f,
                OpenFeaturedDeck, accent: true, fontSize: 24);
            DeckEditorStyle.StudioButton(_pickerOpen, true);
        }

        internal void OpenFeaturedDeck()
        {
            if (!IsDeckPickerOpen) return;
            if (_featuredIndex < 0) CreateNewUserDeck();
            else EnterDeckEditor(_featuredIndex);
        }

        private static (uint Code, DeckCardAppearance Appearance)[] ShowcaseCards(UserDeck deck)
        {
            // Keep special finishes. A marked card takes precedence, then high-ATK monsters.
            return deck.Copies().Where(copy => CardDatabase.Get(copy.Code) != null)
                .OrderByDescending(copy => copy.Appearance.destinyDraw)
                .ThenByDescending(copy => CardDatabase.Get(copy.Code).IsMonster)
                .ThenByDescending(copy => CardDatabase.Get(copy.Code).atk)
                .ThenByDescending(copy => CardDatabase.Get(copy.Code).level)
                .GroupBy(copy => DeckGroupKey(copy.Code)).Take(3).Select(group => group.First()).ToArray();
        }

        private void PreviewSavedDeck(int index, Image marker)
        {
            if (_featuredIndex == index) return;
            _featuredIndex = index;
            if (_pickerActive != null) _pickerActive.enabled = false;
            _pickerActive = marker;
            if (marker != null) marker.enabled = true;
            var deck = index < 0 ? null : DeckRepository.UserDecks[index];
            var cards = deck == null ? null : ShowcaseCards(deck);
            for (int i = 0; i < _featuredCards.Length; i++)
            {
                var face = _featuredCards[i];
                face.gameObject.SetActive(cards == null || cards.Length == 0 || i < cards.Length);
                if (cards == null || cards.Length == 0) face.SetCard(0, true);
                else if (i < cards.Length) face.SetDeckCard(cards[i].Code, cards[i].Appearance);
            }
            _pickerOpen.GetComponentInChildren<Text>().text = deck == null ? "첫 덱 만들기" : "덱 편집";
            _pickerName.text = deck?.name ?? "나만의 덱 만들기";
            string reason = "메인 덱에 카드 40~60장을 넣어 듀얼을 준비하세요.";
            bool playable = deck != null && GameAppController.CanStartWithDeck(deck, out reason);
            _pickerReady.text = playable ? "듀얼 가능" : reason;
            _pickerReady.color = playable ? DeckEditorStyle.Cyan : DeckEditorStyle.Amber;
            _pickerTotals[0].text = $"메인  {deck?.main.Count ?? 0}";
            _pickerTotals[1].text = $"엑스트라  {deck?.extra.Count ?? 0}";
            _pickerTotals[2].text = $"사이드  {deck?.side.Count ?? 0}";
            int[] counts = CountMainTypes(deck);
            string[] kinds = { "몬스터", "마법", "함정" };
            float start = 0f;
            for (int i = 0; i < 3; i++)
            {
                _pickerComposition[i].text = $"{kinds[i]}  {counts[i]}";
                _pickerSegments[i].anchorMin = new Vector2(start, 0);
                start += counts[i] / (float)Mathf.Max(1, deck?.main.Count ?? 0);
                _pickerSegments[i].anchorMax = new Vector2(start, 1);
            }
        }

        private void BuildDeckPicker(Transform parent)
        {
            _deckPicker = DuelUiKit.FillRect("DeckPicker", parent);
            DeckEditorStyle.Backdrop(_deckPicker);
            DeckEditorStyle.StudioTitle(_deckPicker, "덱 목록", .025f, .32f, .904f, .987f);
            var back = DeckButton(_deckPicker, "Back", "메인 메뉴", .833f, .912f, .975f, .978f,
                CloseDeckPickerToMenu, fontSize: _mobileLayout ? 22 : 17);
            DeckEditorStyle.StudioButton(back);
            BuildDeckShowcase();
            var panel = DeckEditorStyle.Panel(_deckPicker, "SavedDecks", new Vector2(.025f, .046f), new Vector2(.46f, .888f));
            DeckEditorStyle.StudioPanel(panel);
            var title = DeckArea(panel, "Title", .045f, .873f, .55f, .98f);
            _pickerTitle = DuelUiKit.AddFittedText(title, "Label", "", _mobileLayout ? 26 : 23, 16,
                TextAnchor.MiddleLeft, DuelUiKit.TextPrimary, FontStyle.Bold);
            _deckPickerNew = DeckButton(panel, "NewDeck", "+  새 덱", .641f, .887f, .96f, .967f,
                CreateNewUserDeck, fontSize: _mobileLayout ? 22 : 19);
            DeckEditorStyle.StudioButton(_deckPickerNew);
            _deckPickerNew.GetComponentInChildren<Text>().color = DeckEditorStyle.Cyan;
            var list = DeckArea(panel, "List", .023f, .081f, .977f, .857f);
            DeckEditorStyle.Fill(list, DeckEditorStyle.Ink);
            _pickerHint = DuelUiKit.AddFittedText(DeckArea(list, "Empty", .02f, .33f, .98f, .67f), "Text",
                "저장된 덱이 없습니다.\n새 덱을 만들어 시작하세요.", 22, 14, TextAnchor.MiddleCenter, DeckEditorStyle.Muted);
            var viewport = DuelUiKit.FillRect("Viewport", list, 6f);
            viewport.offsetMax = new Vector2(-20f, -6f);
            viewport.gameObject.AddComponent<RectMask2D>();
            _deckPickerRows = DuelUiKit.CreateRect("Rows", viewport, Vector2.up, Vector2.one, Vector2.zero, Vector2.zero);
            _deckPickerRows.pivot = new Vector2(.5f, 1f);
            var layout = _deckPickerRows.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 7f;
            layout.padding = new RectOffset(4, 4, 4, 4);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            _deckPickerRows.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _deckPickerScroll = list.gameObject.AddComponent<ScrollRect>();
            _deckPickerScroll.viewport = viewport;
            _deckPickerScroll.content = _deckPickerRows;
            _deckPickerScroll.horizontal = false;
            _deckPickerScroll.scrollSensitivity = 55f;
            _deckPickerScroll.onValueChanged.AddListener(_ => RefreshVisibleCovers());
            _deckPickerScroll.movementType = ScrollRect.MovementType.Clamped;
            _deckPickerScroll.verticalScrollbar = AddDeckScrollbar(list);
            _deckPickerScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            _deckPickerStatus = DuelUiKit.AddFittedText(DeckArea(panel, "Status", .035f, .026f, .962f, .089f),
                "Text", "", _mobileLayout ? 19 : 16, 12, TextAnchor.MiddleLeft, DuelUiKit.TextPrimary);
            _deckPicker.gameObject.SetActive(false);
        }

        private void ShowDeckPicker()
        {
            CancelDeckDrag();
            EndDeckTransfer();
            ClearCardVisual(ref _hoveredSlot);
            _pointerSlot = _inspectedSource = null;
            ClearHistory();
            _workingDeck = null;
            _padUi.Clear();
            _padCardFocus.Hide();
            _editorContent.SetActive(false);
            _pickerCovers.Clear();
            _firstCover = _lastCover = 0;
            _featuredIndex = -2;
            int total = DeckRepository.UserDecks.Count;
            _pickerTitle.text = $"저장된 덱   {total}";
            _pickerHint.gameObject.SetActive(total == 0);
            _deckPickerStatus.text = total == 0 ? "" : _mobileLayout ? "덱을 탭하면 편집을 시작합니다." : "덱을 선택하면 바로 편집할 수 있습니다.";
            _deckPickerStatus.color = DeckEditorStyle.Muted;
            for (int i = _deckPickerRows.childCount - 1; i >= 0; i--)
            {
                var child = _deckPickerRows.GetChild(i);
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                if (Application.isPlaying) Object.Destroy(child.gameObject);
                else Object.DestroyImmediate(child.gameObject);
            }

            _deckPicker.gameObject.SetActive(true);
            _deckPicker.SetAsLastSibling();
            _deckPickerFocus = _deckPickerNew;
            int current = _userDeckIdx >= 0 && _userDeckIdx < total ? _userDeckIdx : 0;
            if (total == 0) PreviewSavedDeck(-1, null);
            float rowHeight = _mobileLayout ? Mathf.Max(92f, MobileSafeArea.MinimumTouchSize(_deckPicker)) :
                Mathf.Clamp((_deckPickerScroll.viewport.rect.height - 36f) / 5f, 77f, 102f);
            _pickerRowStep = rowHeight + _deckPickerRows.GetComponent<VerticalLayoutGroup>().spacing;
            for (int i = 0; i < DeckRepository.UserDecks.Count; i++)
            {
                var deck = DeckRepository.UserDecks[i];
                string id = deck.id;
                var item = DeckEditorStyle.Button(_deckPickerRows, $"SavedDeck_{i}", "", () =>
                {
                    int index = DeckRepository.UserDecks.FindIndex(candidate => candidate.id == id);
                    if (index >= 0) EnterDeckEditor(index);
                    else ShowDeckPicker();
                });
                item.gameObject.AddComponent<LayoutElement>().preferredHeight = rowHeight;
                DeckEditorStyle.StudioButton(item);
                var marker = DeckEditorStyle.Fill(DeckArea(item.transform, "Marker", 0, .05f, .009f, .95f), DeckEditorStyle.Cyan, false);
                marker.enabled = false;
                DuelUiKit.AddFittedText(DeckArea(item.transform, "Number", .014f, .12f, .094f, .88f), "Text",
                    $"{i + 1:D2}", 17, 10, TextAnchor.MiddleCenter, DeckEditorStyle.Cyan, FontStyle.Bold);
                var slot = DeckArea(item.transform, "Cover", .10f, .065f, .23f, .935f);
                _pickerCovers.Add((slot, deck));
                DuelUiKit.AddFittedText(DeckArea(item.transform, "Name", .251f, .438f, .95f, .954f),
                    "Text", deck.name, _mobileLayout ? 24 : 22, 12, TextAnchor.MiddleLeft, Color.white, FontStyle.Bold).supportRichText = false;
                DuelUiKit.AddFittedText(DeckArea(item.transform, "Counts", .253f, .073f, .968f, .47f), "Text",
                    $"메인 {deck.main.Count}   ·   엑스트라 {deck.extra.Count}   ·   사이드 {deck.side.Count}",
                    _mobileLayout ? 17 : 16, 11, TextAnchor.MiddleLeft, DeckEditorStyle.Muted);
                int rowIndex = i;
                var focus = item.gameObject.AddComponent<DeckRowFocus>();
                focus.Preview = () => PreviewSavedDeck(rowIndex, marker);
                focus.Hover = () =>
                {
                    if (!_mobileLayout && EventSystem.current != null)
                    {
                        EventSystem.current.SetSelectedGameObject(item.gameObject);
                        _padUi.SyncSelectedFocus(_deckPicker);
                    }
                };
                if (i == current)
                {
                    _deckPickerFocus = item;
                    PreviewSavedDeck(i, marker);
                }
            }

            Canvas.ForceUpdateCanvases();
            _deckPickerScroll.StopMovement();
            _deckPickerScroll.verticalNormalizedPosition = 1f;
            UpdateDeckScrollbar(_deckPickerScroll);
            DeckPadUi.LimitKeyboardNavigation(_deckPicker);
            if (EventSystem.current != null) _padUi.FocusInScope(_deckPicker, _deckPickerFocus);
            DeckPadUi.ScrollTo(_deckPickerFocus);
            RefreshVisibleCovers();
        }

        private void UpdateDeckPicker()
        {
            var frame = _padInput.Read(Time.unscaledTime, includeRightTrigger: true);
            bool cancel = frame.Cancel || Input.GetKeyDown(KeyCode.Escape);
            if (!cancel && !frame.HasInput) return;
            _padUi.AdoptPointerFocus(_deckPicker);
            _padUi.Handle(_deckPicker, frame.Direction, frame.Submit, cancel, CloseDeckPickerToMenu, _deckPickerFocus);
        }

        private void ReturnToDeckPicker() => BeforeReplacingEdits(ShowDeckPicker);

        private void CloseDeckPickerToMenu() => _app?.CloseDeckEditor();
    }
}
