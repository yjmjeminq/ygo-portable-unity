using System.Linq;
using YGOPortable.Core;
using UnityEngine;
using UnityEngine.UI;

namespace YGOPortable.UI
{
    public partial class DeckEditorUI
    {
        private const int OverviewColumns = 10;
        private const int OverviewRows = 4;
        private static readonly Color[] SectionTints = { DeckEditorStyle.Cyan, DeckEditorStyle.Violet, DeckEditorStyle.Amber };
        private Button _densityButton;
        private Text _readiness;
        private void RefreshReadiness(int missing)
        {
            _adviceButton.gameObject.SetActive(missing == 0);
            if (missing != 0) return;
            int main = _workingDeck.main.Count;
            bool ready = GameAppController.CanStartWithDeck(_workingDeck, out _);
            _readiness.color = ready ? DeckEditorStyle.Cyan : DeckEditorStyle.Amber;
            _readiness.text = ready ? "덱 진단 · 듀얼 가능" : main < 40 ? $"덱 진단 · {40 - main}장 필요" :
                main > 60 ? $"덱 진단 · {main - 60}장 초과" : "덱 진단 · 구성 확인";
        }
        private readonly Text[] _emptySections = new Text[3];

        private Button _unpin, _decrease, _increase, _fillCopies;
        private Text _inspectorCount;
        private DragSourceType _copyZone;
        private bool _pinned;

        private void BuildCopyControls(Transform panel, RectTransform name)
        {
            _unpin = DeckButton(name, "Unpin", "고정 해제", .73f, .01f, 1f, .99f,
                () => SetPinned(false), fontSize: 13);
            _unpin.GetComponentInChildren<Text>().color = DeckEditorStyle.Cyan;
            _unpin.gameObject.SetActive(false);
            var row = DuelUiKit.CreateRect("Copies", panel, new Vector2(0f, .014f), new Vector2(1f, .071f),
                new Vector2(13f, 0f), new Vector2(-13f, 0f));
            _decrease = DeckButton(row, "Minus", "−", 0f, 0f, .163f, 1f, DecreaseCopies, fontSize: 23);
            _inspectorCount = DuelUiKit.AddFittedText(DeckArea(row, "Quantity", .173f, 0f, .56f, 1f), "Text", "", 16, 10,
                TextAnchor.MiddleCenter, DeckEditorStyle.Cyan, FontStyle.Bold);
            _increase = DeckButton(row, "Plus", "+", .568f, 0f, .731f, 1f,
                () => AddDeckCopies(_inspectedCode, _copyZone, 1), fontSize: 23);
            _fillCopies = DeckButton(row, "Max", "최대", .75f, 0f, 1f, 1f,
                () => AddDeckCopies(_inspectedCode, _copyZone, CollectionProgress.DeckCopyLimit), fontSize: 16);
        }

        private void SetPinned(bool pin)
        {
            if (_unpin == null || pin == _pinned) return;
            _pinned = pin;
            _unpin.gameObject.SetActive(pin);
            _previewName.rectTransform.anchorMax = new Vector2(pin ? .72f : .982f, .965f);
        }

        private void RefreshCopyControls()
        {
            if (_inspectorCount == null || _workingDeck == null) return;
            var info = CardDatabase.Get(_inspectedCode);
            var list = GetDeckList(_copyZone);
            if (list == null || info == null)
            {
                _increase.interactable = _fillCopies.interactable = _decrease.interactable = false;
                _inspectorCount.text = "카드 선택";
                return;
            }
            uint key = CollectionProgress.GetDeckCopyKey(_inspectedCode);
            int count = list.Count(code => CollectionProgress.GetDeckCopyKey(code) == key);
            string section = _copyZone == DragSourceType.DeckSide ? "사이드" : info.IsExtra ? "엑스트라" : "메인";
            _inspectorCount.text = $"{section}  {count}장";
            _decrease.interactable = count > 0;
            _increase.interactable = _fillCopies.interactable = CanPlaceCard(info, _copyZone, list, showReason: false) &&
                FindAddableCardCopy(_inspectedCode, showReason: false) != 0;
        }

        private void DecreaseCopies()
        {
            var list = GetDeckList(_copyZone);
            if (list == null) return;
            var (section, index) = InspectedDeckSlot(_inspectedCode);
            if (section != list) index = list.LastIndexOf(_inspectedCode);
            if (index < 0)
            {
                uint key = CollectionProgress.GetDeckCopyKey(_inspectedCode);
                index = list.FindLastIndex(code => CollectionProgress.GetDeckCopyKey(code) == key);
            }
            if (index >= 0) RemoveDeckCard(_copyZone, index);
        }

        private static string InspectorStats(CardInfo card)
        {
            if (card == null) return "";
            if (!card.IsMonster) return card.FormatStatsLineKR();
            YgoConstants.RaceNamesKR.TryGetValue(card.race, out string race);
            YgoConstants.AttributeNamesKR.TryGetValue(card.attr, out string attribute);
            if ((card.type & YgoConstants.TYPE_TOKEN) != 0)
            {
                var parts = new System.Collections.Generic.List<string>();
                if (!string.IsNullOrEmpty(race)) parts.Add(race);
                if (!string.IsNullOrEmpty(attribute)) parts.Add(attribute);
                if (card.level > 0) parts.Add($"★{card.level}");
                parts.Add("토큰");
                return string.Join("  ·  ", parts);
            }
            string rating = card.IsLink ? $"LINK {card.level}" : card.IsXyz ? $"랭크 {card.level}" : $"★{card.level}";
            string scale = card.IsPendulum ? $"  스케일 {card.lscale}" : "";
            return $"{race}  ·  {attribute}  ·  {rating}{scale}\n{YgoConstants.GetTypeTagKR(card.type)}";
        }

        private void ToggleCardSize()
        {
            bool enlarge = _mainColumns == OverviewColumns;
            CancelDeckDrag();
            EndDeckTransfer();
            int first = Mathf.RoundToInt(_mainDeckScroll.content.anchoredPosition.y * _mainVisibleRows /
                Mathf.Max(1f, _mainDeckScroll.viewport.rect.height)) * _mainColumns;
            _mainVisibleRows = enlarge ? MainDeckVisibleRows : OverviewRows;
            _mainColumns = enlarge ? DeckColumns : OverviewColumns;
            _densityButton.GetComponentInChildren<Text>().text = enlarge ? "40장 보기" : "카드 확대";
            SetSlotLayout(_mainSlots, _mainColumns);
            RefreshDeckGrids();
            _mainDeckScroll.StopMovement();
            float height = _mainDeckScroll.viewport.rect.height;
            float limit = Mathf.Max(0f, _mainDeckScroll.content.rect.height - height);
            _mainDeckScroll.content.anchoredPosition = new Vector2(0f, Mathf.Clamp(
                first / _mainColumns * height / _mainVisibleRows, 0f, limit));
            if (_padMode && _padArea == PadArea.Main) DrawPadCardFocus();
        }

        private void FinishWorkspace(Transform root)
        {
            _adviceButton = DeckEditorStyle.Button(_deckShortageButton.transform.parent, "Readiness", "", OpenDeckAdvice, 17);
            _readiness = _adviceButton.GetComponentInChildren<Text>(true);
            DeckEditorStyle.StudioPanel(_deckPanel);
            DeckEditorStyle.StudioPanel(_trunkPanel);
            var detail = (RectTransform)root.Find("CardDetails");
            DeckEditorStyle.StudioPanel(detail);
            if (!_mobileLayout)
            {
                var halo = DeckArea(detail, "InspectionHalo", .013f, .553f, .987f, .924f);
                halo.SetAsFirstSibling();
                DeckCircuit.Add(halo);
                detail.Find("Description").GetComponent<Image>().color = DeckEditorStyle.Ink;
                detail.Find("Stats").GetComponent<Image>().color = DeckEditorStyle.Slate;
                detail.Find("Name").GetComponent<Image>().color = Color.clear;
                _previewName.color = DeckEditorStyle.Amber;
                _deckHeaderText.color = DeckEditorStyle.Cyan;
                _deckNameInput.textComponent.fontStyle = FontStyle.Bold;
                _deckNameInput.textComponent.fontSize = 18;
                _deckNameInput.GetComponent<Image>().color = DeckEditorStyle.Ink;
            }

            var grids = new[] { _mainGridRect, _extraGridRect, _sideGridRect };
            string[] hints = _mobileLayout
                ? new[] { "보관함에서 메인 덱 카드를 선택하세요.", "엑스트라 덱 카드가 없습니다.", "사이드 덱 카드가 없습니다." }
                : new[] { "보관함의 카드를 여기로 끌어오거나 우클릭하세요.", "엑스트라 덱 카드를 여기로 끌어오세요.", "사이드 덱에 넣을 카드를 여기로 끌어오세요." };
            for (int i = 0; i < grids.Length; i++)
            {
                grids[i].GetComponent<Image>().color = DeckEditorStyle.Ink;
                var hint = DeckArea(grids[i], "EmptyHint", .03f, .05f, .97f, .95f);
                _emptySections[i] = DuelUiKit.AddFittedText(hint, "Text", hints[i], 16, 11,
                    TextAnchor.MiddleCenter, DeckEditorStyle.Muted);
                _emptySections[i].raycastTarget = false;
                if (_mobileLayout) AddSectionStripe(_mobileSectionButtons[i].transform, SectionTints[i]);
            }
            _trunkCountText.resizeTextMinSize = 9;
            _trunkCountText.resizeTextMaxSize = _mobileLayout ? 15 : 17;
            _searchInp.GetComponent<Image>().color = DeckEditorStyle.Ink;
            _searchInp.GetComponent<Outline>().effectColor = new Color32(64, 137, 150, 255);
            _deckPanel.Find("DeckControls/Delete/Button/Label").GetComponent<Text>().color = new Color32(255, 158, 156, 255);
            Transform toolbar = _mobileLayout ? _mobileToolbar : root.Find("History");
            foreach (var button in root.GetComponentsInChildren<Button>(true))
            {
                // Dialog buttons have their own confirmation and cancellation roles.
                if (!button.transform.IsChildOf(_deckPanel) && !button.transform.IsChildOf(_trunkPanel) &&
                    !button.transform.IsChildOf(detail) && !button.transform.IsChildOf(toolbar) &&
                    button.transform.parent?.parent != root) continue;
                // Preserve the hit areas over card faces.
                if (button.transition != Selectable.Transition.SpriteSwap || button.image == null) continue;
                DeckEditorStyle.StudioButton(button, button.transform == _saveButtonText.transform.parent);
            }
        }

        private static void AddSectionStripe(Transform parent, Color tint)
        {
            var stripe = DeckArea(parent, "Stripe", 0f, .07f, 0f, .93f);
            stripe.offsetMax = new Vector2(4f, 0f);
            DeckEditorStyle.Fill(stripe, tint, false);
        }
    }
}
