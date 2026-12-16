using System;
using UnityEngine;
using UnityEngine.UI;
using YGOPortable.Core;

namespace YGOPortable.UI
{
    public partial class DeckEditorUI
    {
        private bool _quickEdit;
        private Button _quickEditButton, _sheetMinus, _sheetPlus, _sheetActions;
        private Text _sheetCount, _sheetReason;
        private int _mobileCopies;

        private void ToggleQuickEdit()
        {
            _quickEdit = !_quickEdit;
            DeckEditorStyle.StudioButton(_quickEditButton, _quickEdit);
            var label = _quickEditButton.GetComponentInChildren<Text>();
            label.text = _quickEdit ? "빠른 편집 ON" : "빠른 편집";
            label.color = _quickEdit ? DeckEditorStyle.Ink : DeckEditorStyle.Muted;
            if (!_padMode) _deckHelpLabel.text = MobileTouchHelp;
            RefreshMobileCardSelection();
        }

        private string MobileTouchHelp => _quickEdit
            ? "탭으로 선택   아래에서 장수 변경   길게 눌러 효과 보기"
            : "탭으로 효과 보기   상세 화면에서 장수 변경   빠른 편집으로 연속 선택";

        private int TrunkBrowseIndex() => CanEditFromSheet && _mobileSelectedSource == DragSourceType.Trunk &&
            _trunkResults.Count > 1 ? _trunkResults.FindIndex(x => x.code == _expandedDeckCode) : -1;

        private void BrowseTrunkCard(int delta)
        {
            int index = TrunkBrowseIndex();
            if (index < 0 || index + delta < 0 || index + delta >= _trunkResults.Count) return;
            index += delta;
            EnsureTrunkPadVisible(index, true);
            int slot = index - _lastFirstRow * _trunkColumns;
            uint code = _trunkResults[index].code;
            if (slot < 0 || slot >= _trunkPool.Count || _trunkPool[slot].card.CurrentCode != code) return;
            _inspectedSource = _trunkPool[slot].rt;
            RememberMouseCard(PadArea.Trunk, index);
            SelectMobileCard(code, DragSourceType.Trunk);
            ShowExpandedDeckContent(CardDatabase.Get(code));
        }

        private void BuildTouchControls(RectTransform parent)
        {
            var swipe = DuelUiKit.FillRect("Swipe", parent.Find("Artwork"));
            DuelUiKit.AddImage(swipe.gameObject, DuelUiKit.WhiteSprite, Color.clear);
            swipe.gameObject.AddComponent<DeckCardSwipe>().Browse = BrowseTrunkCard;
            _sheetMinus = DeckButton(parent, "Minus", "−", .386f, .044f, .46f, .2f,
                () => StepMobileQuantity(-1), fontSize: 40);
            _sheetPlus = DeckButton(parent, "Plus", "+", .569f, .044f, .643f, .2f,
                () => StepMobileQuantity(1), fontSize: 40);
            _sheetCount = DuelUiKit.AddFittedText(DeckArea(parent, "Count", .462f, .044f, .567f, .2f),
                "Label", "", 24, 13, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
            _sheetActions = DeckButton(parent, "Operations", "카드 조작", .814f, .044f, .952f, .2f,
                OpenMobileCardActions, fontSize: 23);
            _sheetReason = DuelUiKit.AddFittedText(DeckArea(parent, "Reason", .034f, .04f, .375f, .152f),
                "Label", "", 23, 14, TextAnchor.MiddleCenter, DeckEditorStyle.Cyan, FontStyle.Bold);
            _sheetReason.supportRichText = false;
            DeckEditorStyle.StudioPanel(parent);
            foreach (var button in new[] { _sheetMinus, _sheetPlus, _sheetActions, _expandedDeckClose, _expandedDeckArtwork })
                DeckEditorStyle.StudioButton(button);
        }

        private bool CanEditFromSheet => _workingDeck != null && _utilityOverlay == null &&
            !_archModalRoot.activeSelf && _expandedDeckCode == _mobileSelectedCode &&
            _expandedDeckOverlay.gameObject.activeSelf;

        private void StepMobileQuantity(int delta)
        {
            if (!CanEditFromSheet || !(delta > 0 ? _sheetPlus : _sheetMinus).interactable) return;
            SetMobileCardQuantity(_mobileCopies + delta);
            RefreshExpandedDeckArtwork();
        }

        private int AvailableMobileCopies(int copies, out string limit)
        {
            limit = "";
            var target = GetDeckList(_mobileSelectedZone);
            int capacity = _mobileSelectedZone == DragSourceType.DeckMain ? MainDeckCapacity : OtherDeckCapacity;
            long remaining = GetRemainingTrunkCopies(_mobileSelectedCode, out long owned, out int inDeck);
            // Ownership groups alternative illustrations. The copy limit also covers aliases.
            if (!CollectionProgress.AllDeckCardsAvailable) inDeck = CountInWorkingDeck(_mobileSelectedCode);
            int room = Math.Min(capacity - target.Count, CollectionProgress.DeckCopyLimit - inDeck);
            if (CollectionProgress.RequiresOwnedCardsForDecks) room = (int)Math.Min(room, remaining);
            if (target.Count >= capacity) limit = "덱 가득 참";
            else if (inDeck >= CollectionProgress.DeckCopyLimit) limit = "수량 한도";
            else if (CollectionProgress.RequiresOwnedCardsForDecks && remaining == 0)
                limit = owned == 0 ? "미보유" : "보유분 사용";
            if (room <= 0 || !CanPlaceCard(CardDatabase.Get(_mobileSelectedCode), _mobileSelectedZone, target, false))
                return copies;
            return copies + room;
        }

        private void RefreshTouchControls(int copies, int maximum, string limit)
        {
            _mobileCopies = copies;
            if (_sheetCount == null || !_expandedDeckOverlay.gameObject.activeSelf) return;
            bool edit = CanEditFromSheet;
            _sheetMinus.gameObject.SetActive(edit);
            _sheetPlus.gameObject.SetActive(edit);
            _sheetActions.gameObject.SetActive(edit);
            _sheetCount.gameObject.SetActive(edit);
            _sheetMinus.interactable = copies > 0;
            _sheetPlus.interactable = copies < maximum;
            _sheetMinus.GetComponentInChildren<Text>(true).color = copies > 0 ? Color.white : DeckEditorStyle.Muted;
            _sheetPlus.GetComponentInChildren<Text>(true).color = copies < maximum ? DeckEditorStyle.Cyan : DeckEditorStyle.Muted;
            string zone = _mobileSelectedZone == DragSourceType.DeckSide ? "사이드" :
                _mobileSelectedZone == DragSourceType.DeckExtra ? "엑스트라" : "메인";
            _sheetCount.text = $"{zone} {copies}장" + (limit.Length == 0 ? "" : "\n" + limit);
            int index = TrunkBrowseIndex();
            var reason = edit ? RelationLabel(_expandedDeckCode, false) : "";
            var browse = index < 0 ? "" : $"좌우로 넘기기   {index + 1} / {_trunkResults.Count}";
            _sheetReason.text = reason + (reason.Length > 0 && browse.Length > 0 ? "\n" : "") + browse;
            bool split = _expandedDeckArtwork.gameObject.activeSelf && _sheetReason.text.Length > 0;
            ((RectTransform)_expandedDeckArtwork.transform.parent).anchorMax = new Vector2(split ? .192f : .361f, .149f);
            ((RectTransform)_sheetReason.transform.parent).anchorMin = new Vector2(split ? .2f : .034f, .04f);
        }
    }
}
