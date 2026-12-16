using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YGOPortable.Core;

namespace YGOPortable.UI
{
    public partial class DeckEditorUI
    {
        private const int HistoryLimit = 50;
        private readonly List<UserDeck> _changes = new();
        private int _currentChange = -1;
        private Button _undoButton, _redoButton;

        private void BuildHistoryButtons(Transform row)
        {
            _undoButton = DeckButton(row, "Undo", "되돌리기", 0f, 0f, .485f, 1f,
                () => StepHistory(-1), fontSize: _mobileLayout ? 19 : 16);
            _redoButton = DeckButton(row, "Redo", "다시 실행", .515f, 0f, 1f, 1f,
                () => StepHistory(1), fontSize: _mobileLayout ? 19 : 16);
        }

        private void ClearHistory()
        {
            _changes.Clear();
            _currentChange = -1;
        }

        private static bool SameCards(UserDeck a, UserDeck b)
        {
            bool EqualSection(List<uint> left, List<uint> right)
            {
                if (left.Count != right.Count) return false;
                for (int i = 0; i < left.Count; i++)
                {
                    if (left[i] != right[i]) return false;
                    var x = a.GetAppearance(left, i);
                    var y = b.GetAppearance(right, i);
                    if (x.artwork != y.artwork || x.overframe != y.overframe || x.destinyDraw != y.destinyDraw)
                        return false;
                }
                return true;
            }
            return EqualSection(a.main, b.main) && EqualSection(a.extra, b.extra) && EqualSection(a.side, b.side);
        }

        // Only record changes to card contents. A resize, ownership refresh or save must keep redo intact.
        private void RecordCardChanges()
        {
            if (_currentChange < 0 || !SameCards(_workingDeck, _changes[_currentChange]))
            {
                _changes.RemoveRange(_currentChange + 1, _changes.Count - _currentChange - 1);
                if (_changes.Count == HistoryLimit + 1) _changes.RemoveAt(0);
                _changes.Add(CopyDeck(_workingDeck));
                _currentChange = _changes.Count - 1;
            }
            SetAvailable(_undoButton, _currentChange > 0);
            SetAvailable(_redoButton, _currentChange + 1 < _changes.Count);

            static void SetAvailable(Button button, bool available)
            {
                if (button == null) return;
                button.interactable = available;
                button.GetComponentInChildren<Text>(true).color = available ? DeckEditorStyle.Cyan : new Color32(124, 143, 164, 255);
            }
        }

        private void HandleHistoryKeys()
        {
            if (CardDragManager.Instance?.IsDragging == true || _archModalRoot.activeSelf ||
                _cardFilterDialog.activeSelf || _searchInp.isFocused ||
                _deckNameInput.isFocused || EventSystem.current?.currentSelectedGameObject?.GetComponent<InputField>() != null)
                return;
            if (Input.GetKeyDown(KeyCode.Z))
                StepHistory(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? 1 : -1);
            else if (Input.GetKeyDown(KeyCode.Y)) StepHistory(1);
        }

        private void StepHistory(int direction)
        {
            int next = _currentChange + direction;
            if (_workingDeck == null || next < 0 || next >= _changes.Count) return;
            var entry = _changes[next];
            if (_workingDeck.id != entry.id) return;
            CancelDeckDrag();
            EndDeckTransfer();
            ClearCardVisual(ref _hoveredSlot);
            _pointerSlot = null;
            _padReorderOrigin = -1;
            // Preserve the working deck identity used by test-draw starter selection, and the name in the text field.
            void Restore(List<uint> section, List<uint> source)
            {
                section.Clear();
                section.AddRange(source);
                var appearances = _workingDeck.Appearances(section);
                appearances.Clear();
                appearances.AddRange(entry.Appearances(source));
            }
            _currentChange = next;
            Restore(_workingDeck.main, entry.main);
            Restore(_workingDeck.extra, entry.extra);
            Restore(_workingDeck.side, entry.side);
            RefreshDeckGrids();
            UpdateVirtualTrunkSlots(_lastFirstRow, force: true);
            if (_inspectedSource?.GetComponent<CardDragTrigger>()?.CardCodeGetter?.Invoke() != _inspectedCode)
                _inspectedSource = null;
            InspectCard(_inspectedCode);
            if (_padMode && _padArea != PadArea.Controls) DrawPadCardFocus();
            ShowToast(direction < 0 ? "이전 구성으로 되돌렸습니다." : "카드 편집을 다시 적용했습니다.");
        }
    }
}
