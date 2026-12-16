using UnityEngine;
using UnityEngine.UI;
using YGOPortable.Core;

namespace YGOPortable.UI
{
    public partial class DeckEditorUI
    {
        private RectTransform _adviceOverlay;
        private Button _adviceButton, _adviceClose, _adviceDraw, _advicePrevious, _adviceNext, _adviceCycle, _adviceInspect;
        private Text _adviceCheck, _adviceFirst, _adviceSecond, _adviceOdds, _adviceTip, _adviceScope;
        private Text _adviceTitle, _adviceNeed, _advicePage, _adviceHelp;
        private readonly (Button Hit, CompositeCardView Art, Text Name, Text Action)[] _adviceRows =
            new (Button, CompositeCardView, Text, Text)[3];
        private DeckAdvice _advice;
        private int _adviceRoute, _adviceNote;

        private void BuildDeckAdvice(Transform root)
        {
            _adviceOverlay = BuildDeckOverlay(root, "DeckAdvice", out var panel);
            DeckEditorStyle.StudioPanel(panel);
            Text Label(Transform anchor, string name, float x1, float y1, float x2, float y2,
                int size, Color color, bool bold = false, TextAnchor align = TextAnchor.MiddleLeft) =>
                DuelUiKit.AddFittedText(DeckArea(anchor, name, x1, y1, x2, y2), "Text", "", size, 13,
                    align, color, bold ? FontStyle.Bold : FontStyle.Normal);
            void Rule(Transform anchor, float y) =>
                DeckEditorStyle.Fill(DeckArea(anchor, "Rule", .05f, y, .95f, y + .0025f), DeckEditorStyle.FocusTrack, false);

            DeckEditorStyle.StudioTitle(panel, "덱 진단", .046f, .254f, .852f, .958f);
            _adviceCheck = Label(panel, "Status", .268f, .847f, .759f, .959f, 21, DeckEditorStyle.Cyan, true);
            _adviceClose = DeckButton(panel, "Close", "닫기", .792f, .851f, .954f, .958f, CloseDeckUtility, fontSize: 21);
            Rule(panel, .83f);
            var left = DeckArea(panel, "Opening", .046f, .192f, .341f, .807f);
            DeckEditorStyle.Fill(left, DeckEditorStyle.Inset, false);
            _adviceOdds = Label(left, "Count", .045f, .816f, .957f, .981f, 20, DeckEditorStyle.Cyan, true);
            _adviceFirst = Label(left, "First", .045f, .70f, .957f, .82f, 23, DuelUiKit.TextPrimary, true);
            _adviceSecond = Label(left, "Second", .045f, .583f, .957f, .703f, 23, DuelUiKit.TextPrimary, true);
            _adviceScope = Label(left, "Scope", .045f, .464f, .957f, .579f, 16, DeckEditorStyle.Muted);
            Rule(left, .457f);
            _adviceTip = Label(left, "Tip", .045f, .149f, .957f, .444f, 20, DuelUiKit.TextPrimary);
            _adviceCycle = DeckButton(left, "More", "다음 진단", .044f, .017f, .956f, .142f, () => ShowAdviceNote(_adviceNote + 1));
            _adviceInspect = DeckButton(left, "Inspect", "카드 보기", .529f, .017f, .956f, .142f, () =>
            {
                uint code = _advice.Notes[_adviceNote].Card;
                if (code != 0) OpenExpandedDeckCard(code);
            }, fontSize: 18);
            _adviceDraw = DeckButton(panel, "Practice", "", .046f, .046f, .341f, .159f, StartAdviceDraw, true, 20);

            _adviceTitle = Label(panel, "Combo", .365f, .725f, .956f, .821f, 27, DeckEditorStyle.Amber, true);
            _adviceNeed = Label(panel, "Requirement", .365f, .632f, .956f, .73f, 20, DuelUiKit.TextPrimary);
            _adviceHelp = Label(panel, "NoRoute", .38f, .32f, .94f, .605f, 23, DeckEditorStyle.Muted, false, TextAnchor.MiddleCenter);
            for (int i = 0; i < _adviceRows.Length; i++)
            {
                int slot = i;
                float top = .619f - i * .147f;
                var row = DeckArea(panel, $"Step_{i}", .373f, top - .136f, .954f, top);
                var surface = DuelUiKit.AddImage(row.gameObject, DuelUiKit.WhiteSprite, DeckEditorStyle.Slate);
                var hit = row.gameObject.AddComponent<Button>();
                hit.targetGraphic = surface;
                hit.onClick.AddListener(() => OpenExpandedDeckCard(_advice.Routes[_adviceRoute].Steps[slot].Code));
                DeckEditorStyle.Fill(DeckArea(row, "Edge", 0, .05f, .005f, .95f), SectionTints[i], false);
                var art = CompositeCardView.Create(DeckArea(row, "Art", .012f, .025f, .114f, .975f), "Card");
                var name = Label(row, "CardName", .124f, .563f, .992f, .995f, 20, SectionTints[i], true);
                var action = Label(row, "Action", .124f, .01f, .992f, .57f, 19, DuelUiKit.TextPrimary);
                _adviceRows[i] = (hit, art, name, action);
            }
            _advicePrevious = DeckButton(panel, "Previous", "이전", .373f, .046f, .509f, .159f,
                () => ShowAdviceRoute(_adviceRoute - 1), fontSize: 21);
            _adviceNext = DeckButton(panel, "Next", "다음", .818f, .046f, .954f, .159f,
                () => ShowAdviceRoute(_adviceRoute + 1), fontSize: 21);
            _advicePage = Label(panel, "Page", .513f, .047f, .815f, .158f, 20, DeckEditorStyle.Muted, true, TextAnchor.MiddleCenter);
        }

        private void OpenDeckAdvice()
        {
            _advice = new DeckAdvice(_workingDeck);
            bool ready = string.IsNullOrEmpty(_advice.Check);
            _adviceCheck.text = ready ? $"듀얼 가능    메인 {_workingDeck.main.Count}  /  엑스트라 {_workingDeck.extra.Count}  /  사이드 {_workingDeck.side.Count}" : _advice.Check;
            _adviceCheck.color = ready ? DeckEditorStyle.Cyan : DeckEditorStyle.Amber;
            bool known = _advice.StarterCopies > 0;
            _adviceDraw.interactable = _advice.MainSize != 0;
            _adviceDraw.GetComponentInChildren<Text>(true).text = known ? "초동 추가 후 테스트 드로우" : "테스트 드로우";
            OpenDeckUtility(_adviceOverlay, _adviceClose);
            ShowAdviceNote(0);
            ShowAdviceRoute(0);
        }

        private void ShowAdviceNote(int index)
        {
            _adviceNote = index % _advice.Notes.Count;
            var note = _advice.Notes[_adviceNote];
            bool inspect = note.Card != 0, cycle = _advice.Notes.Count > 1;
            _adviceTip.text = note.Text;
            _adviceTip.color = inspect ? DeckEditorStyle.Amber : DuelUiKit.TextPrimary;
            _adviceInspect.gameObject.SetActive(inspect);
            _adviceCycle.gameObject.SetActive(cycle);
            ((RectTransform)_adviceCycle.transform.parent).anchorMax = new Vector2(inspect ? .505f : .956f, .142f);
            ((RectTransform)_adviceInspect.transform.parent).anchorMin = new Vector2(cycle ? .529f : .044f, .017f);
            string prefix = inspect ? "다음" : "다음 진단";
            _adviceCycle.GetComponentInChildren<Text>(true).text = $"{prefix}   {_adviceNote + 1} / {_advice.Notes.Count}";
            DeckPadUi.LimitKeyboardNavigation(_adviceOverlay);
        }

        private void ShowAdviceRoute(int page)
        {
            int count = _advice.Routes.Count;
            _adviceRoute = count == 0 ? 0 : (page + count) % count;
            var route = count == 0 ? null : _advice.Routes[_adviceRoute];
            bool known = route != null && !route.IsPairing;
            string Odds(int n, double path)
            {
                if (_advice.MainSize < n) return "카드 부족";
                string percent = path > 0 && path < .0005 ? "<0.1%" : $"{path * 100:F1}%";
                return $"{_advice.StarterChance(n) * 100:F1}%     /     {percent}";
            }
            _adviceOdds.text = known ? $"초동 {_advice.StarterCopies}장 중 1장 이상   /   이 경로" : "초동 후보 직접 선택";
            _adviceFirst.text = known ? "선공  5장     " + Odds(5, route.Five) : "테스트 드로우에서";
            _adviceSecond.text = known ? "후공  6장     " + Odds(6, route.Six) : "초동 카드를 골라 보세요.";
            _adviceScope.text = known ? "패와 덱 조건만 계산 · 상대 필드와 견제 제외" : "";
            _adviceTitle.text = route?.Title ?? "연계 추천";
            _adviceNeed.text = route?.Requirement ?? "";
            _adviceHelp.text = route == null ? "현재 구성과 일치하는 연계 예시가 없습니다.\n덱 편집에서 카드를 선택하고 연관 카드를 확인해 보세요." : "";
            _advicePage.text = count == 0 ? "" : (route.IsPairing ? "채용 예시" : "추천 콤보") + $"   {_adviceRoute + 1} / {count}";
            _advicePrevious.gameObject.SetActive(count > 1);
            _adviceNext.gameObject.SetActive(count > 1);
            for (int i = 0; i < _adviceRows.Length; i++)
            {
                var row = _adviceRows[i];
                bool visible = route != null && i < route.Steps.Length;
                row.Hit.gameObject.SetActive(visible);
                if (!visible) continue;
                var step = route.Steps[i];
                row.Art.SetCard(step.Code);
                row.Name.text = (route.IsPairing ? "" : $"0{i + 1}    ") + CardDatabase.GetName(step.Code);
                row.Action.text = step.Action;
            }
            DeckPadUi.LimitKeyboardNavigation(_adviceOverlay);
        }

        private void StartAdviceDraw()
        {
            if (_workingDeck.main.Count == 0) return;
            OpenTestDraw();
            _markedStarters.UnionWith(_advice.Starters);
            RefreshOpeningHand();
        }
    }
}
