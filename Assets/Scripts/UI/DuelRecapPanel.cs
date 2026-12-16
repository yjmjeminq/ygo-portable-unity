using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using YGOPortable.Core;

namespace YGOPortable.UI
{
    internal sealed class DuelRecapPanel
    {
        private readonly GameObject _summary, _detail;
        private readonly Text _turn, _advice, _toggleLabel;
        private readonly Text[] _mine, _rival;
        private readonly Button _previous, _next;
        private readonly CanvasGroup _previousState, _nextState;
        internal readonly Button Toggle;
        private DuelRecap _recap;
        private int _index, _focus;
        private bool _won;

        internal bool Showing => _detail.activeSelf;

        internal DuelRecapPanel(Transform root, GameObject summary)
        {
            _summary = summary;
            var pane = DuelUiKit.FillRect("TurnReview", root);
            _detail = pane.gameObject;
            _detail.SetActive(false);

            RectTransform Area(string name, float a, float b, float c, float d) =>
                DuelUiKit.CreateRect(name, pane, new Vector2(a, b), new Vector2(c, d), Vector2.zero, Vector2.zero);
            Text Label(string name, float a, float b, float c, float d, int size, Color color, string content = "") =>
                DuelUiKit.AddFittedText(Area(name, a, b, c, d), "Text", content, size, 12,
                    TextAnchor.MiddleCenter, color, FontStyle.Bold);
            void Rule(string name, float x, float y, float end, Color color)
            {
                var rect = Area(name, x, y, end, y);
                rect.sizeDelta = new Vector2(0, 2);
                DuelUiKit.AddImage(rect.gameObject, DuelUiKit.WhiteSprite, color, false, false);
            }
            Text[] Column(string key, string side, float x, Color color)
            {
                float right = x + .288f;
                Label(key + "Name", x, .623f, right, .668f, 21, color, side);
                Rule(key + "Line", x, .618f, right, color);
                return new[]
                {
                    Label(key + "Life", x, .548f, right, .615f, 30, DuelUiKit.TextPrimary),
                    Label(key + "Source", x, .505f, right, .554f, 18, DuelStyle.Muted),
                    Label(key + "Actions", x, .449f, right, .502f, 19, DuelUiKit.TextPrimary),
                    Label(key + "Arrival", x, .396f, right, .451f, 18, color)
                };
            }

            _previous = DuelUiKit.CreateRpgButton(Area("Previous", .205f, .705f, .343f, .776f), "B", "이전 턴", () => Jump(-1), 18);
            _next = DuelUiKit.CreateRpgButton(Area("Next", .657f, .705f, .795f, .776f), "B", "다음 턴", () => Jump(1), 18);
            _previousState = _previous.transform.parent.gameObject.AddComponent<CanvasGroup>();
            _nextState = _next.transform.parent.gameObject.AddComponent<CanvasGroup>();
            _turn = Label("Turn", .346f, .686f, .654f, .804f, 24, DuelStyle.Gold);
            _mine = Column("Player", "나", .2f, DuelStyle.Player);
            _rival = Column("Opponent", "상대", .512f, DuelStyle.Opponent);
            Rule("Footer", .2f, .392f, .8f, DuelStyle.Muted);
            _advice = Label("Advice", .192f, .316f, .808f, .387f, 18, DuelStyle.Gold);

            var host = DuelUiKit.CreateRect("Review", root, new Vector2(.386f, .249f), new Vector2(.614f, .315f),
                Vector2.zero, Vector2.zero);
            Toggle = DuelUiKit.CreateRpgButton(host, "B", "듀얼 복기", Switch, 20);
            _toggleLabel = Toggle.GetComponentInChildren<Text>(true);
            Toggle.gameObject.SetActive(false);
        }

        internal void Bind(DuelRecap recap, DuelSession duel, bool won)
        {
            _detail.SetActive(false);
            _summary.SetActive(true);
            _toggleLabel.text = "듀얼 복기";
            _recap = recap;
            _won = won;
            _index = _focus = recap?.Focus(won) ?? -1;
            bool ready = _index >= 0 && duel != null;
            Toggle.gameObject.SetActive(ready);
            _advice.text = ready ? "상대 경향 추정  ·  " + DuelRecap.Advice(duel) : "";
        }

        internal void Switch()
        {
            if (_recap == null || _index < 0) return;
            bool open = !Showing;
            _summary.SetActive(!open);
            _detail.SetActive(open);
            _toggleLabel.text = open ? "결과로 돌아가기" : "듀얼 복기";
            if (open) Jump(0);
            EventSystem.current?.SetSelectedGameObject(Toggle.gameObject);
        }

        private void Jump(int delta)
        {
            _index = Mathf.Clamp(_index + delta, 0, _recap.Turns.Count - 1);
            var t = _recap.Turns[_index];
            string title = _index == _focus && (_won ? t.Rival : t.Mine).Damage > 0
                ? (_won ? "상대가 가장 큰 피해를 받은 턴" : "내가 가장 큰 피해를 받은 턴") : "듀얼 복기";
            _turn.text = $"{title}\n{t.Number} / {_recap.Turns.Count}턴  ·  {(t.MyTurn ? "내 턴" : "상대 턴")}";
            var events = EventSystem.current;
            var focused = events?.currentSelectedGameObject;
            _previous.interactable = _index > 0;
            _next.interactable = _index + 1 < _recap.Turns.Count;
            _previousState.alpha = _previous.interactable ? 1 : .4f;
            _nextState.alpha = _next.interactable ? 1 : .4f;
            if (focused == _previous.gameObject && !_previous.interactable)
                events.SetSelectedGameObject(_next.interactable ? _next.gameObject : Toggle.gameObject);
            if (focused == _next.gameObject && !_next.interactable)
                events.SetSelectedGameObject(_previous.interactable ? _previous.gameObject : Toggle.gameObject);
            Render(_mine, t.Mine);
            Render(_rival, t.Rival);
        }

        private static void Render(Text[] labels, DuelRecap.Activity side)
        {
            labels[0].text = $"받은 피해  {side.Damage:N0}";
            string detail = side.Damage == 0 ? "" :
                side.Battle == side.Damage ? "전투" : side.Effect == side.Damage ? "효과" :
                side.Battle + side.Effect == side.Damage ? "전투 + 효과" : "";
            labels[1].text = (detail == "" ? "" : detail + "  ·  ") + $"LP 지불 {side.Cost:N0}  ·  회복 {side.Heal:N0}";
            labels[2].text = $"앞면 등장 {side.Arrivals}회  ·  공격 선언 {side.Attacks}회";
            labels[3].text = side.Highlight == 0 ? "" :
                (side.Ace ? "에이스  ·  " : "마지막 등장  ·  ") + CardDatabase.GetName(side.Highlight);
        }
    }
}
