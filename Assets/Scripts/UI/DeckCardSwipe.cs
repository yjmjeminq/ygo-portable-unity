using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace YGOPortable.UI
{
    // Only the printed card consumes horizontal swipes. The rules pane owns vertical scrolling.
    internal sealed class DeckCardSwipe : MonoBehaviour, IDragHandler, IEndDragHandler
    {
        internal Action<int> Browse;

        public void OnDrag(PointerEventData data) { }

        public void OnEndDrag(PointerEventData data)
        {
            var area = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, data.pressPosition, data.pressEventCamera, out var start) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(area, data.position, data.pressEventCamera, out var end))
                return;
            var distance = end - start;
            if (Mathf.Abs(distance.x) >= Mathf.Max(area.rect.width * .18f, Mathf.Abs(distance.y) * 1.4f))
                Browse?.Invoke(distance.x < 0 ? 1 : -1);
        }
    }
}
