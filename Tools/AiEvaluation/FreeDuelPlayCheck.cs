using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YGOPortable.AI;
using YGOPortable.Core;
using YGOPortable.UI;

namespace YGOPortable.Editor
{
    // Compiled only in the disposable project created by check_free_duel_play.py.
    [InitializeOnLoad]
    internal static class FreeDuelPlayCheck
    {
        private const string Active = "FreeDuelPlayCheck";
        private static string Output => Environment.GetEnvironmentVariable("YGO_PLAYCHECK_OUTPUT");
        private static double _deadline, _next, _captureResultAt;
        private static GameAppController _app;
        private static UserDeck _player;
        private static System.Collections.IEnumerator _playbackTests, _deckEditorTests;
        private static DuelSession _match;
        private static TacticalAI _human;
        private static DuelPrompt _previous;
        private static int _npcPrompts, _playerInputs, _peakBoard;
        private static bool _captured, _activePlayer;
        private static readonly bool CaptureSummons = Environment.GetEnvironmentVariable("YGO_PLAYCHECK_SUMMONS") == "1";
        private static readonly System.Collections.Generic.HashSet<string> CapturedSummons = new();
        private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        static FreeDuelPlayCheck() => EditorApplication.playModeStateChanged += StateChanged;

        public static void Run()
        {
            if (string.IsNullOrWhiteSpace(Output) || !PlayerSettings.productName.StartsWith("FreeDuelQA-") ||
                PlayerSettings.productName != Environment.GetEnvironmentVariable("YGO_PLAYCHECK_PROFILE"))
                throw new InvalidOperationException("A fresh isolated QA profile is required.");
            SessionState.SetBool(Active, true);
            SessionState.SetBool(Active + ".error", false);
            SessionState.SetInt(Active + ".result", 1);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Free Duel Check", typeof(GameAppController));
            new GameObject("QA listener", typeof(AudioListener));
            EditorApplication.delayCall += EditorApplication.EnterPlaymode;
        }

        private static void StateChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Active, false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                _deadline = EditorApplication.timeSinceStartup + 365;
                EditorApplication.update += Step;
                Application.logMessageReceived += Log;
            }
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(Active, false);
                EditorApplication.Exit(SessionState.GetInt(Active + ".result", 1));
            }
        }

        private static void Log(string message, string trace, LogType type)
        {
            if (type is LogType.Exception or LogType.Error or LogType.Assert)
            {
                SessionState.SetBool(Active + ".error", true);
                File.AppendAllText(Path.Combine(Output, "errors.txt"), $"{type} {message}\n{trace}\n");
            }
        }

        private static T Field<T>(string field) => (T)typeof(GameAppController).GetField(field, Private).GetValue(_app);

        private static void Step()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now < _next) return;
            _next = now + .04;
            try
            {
                if (now > _deadline) throw new TimeoutException($"Play Mode timeout at turn {_match?.TurnNumber}.");
                if (Path.GetFileName(Application.persistentDataPath) != Environment.GetEnvironmentVariable("YGO_PLAYCHECK_PROFILE"))
                    throw new InvalidOperationException("Unexpected save directory.");
                _app ??= UnityEngine.Object.FindFirstObjectByType<GameAppController>();
                if (_app == null || !CollectionProgress.Initialized) return;
                if (_match == null)
                {
                    if (_player == null)
                    {
                        string starter = Environment.GetEnvironmentVariable("YGO_PLAYCHECK_STARTER");
                        _activePlayer = !string.IsNullOrWhiteSpace(starter);
                        if (!_activePlayer) starter = CollectionProgress.Starters[0].Id;
                        if (!CollectionProgress.TryChooseStarter(starter, out _player, out string error))
                            throw new InvalidOperationException(error);
                        if (Environment.GetEnvironmentVariable("YGO_PLAYCHECK_EDITOR") == "1")
                            _deckEditorTests = VerifyDeckEditor();
                        if (Environment.GetEnvironmentVariable("YGO_PLAYCHECK_MODES") == "1")
                            _playbackTests = VerifyPlayback();
                    }
                    if (_deckEditorTests != null && _deckEditorTests.MoveNext()) return;
                    if (_playbackTests != null && _playbackTests.MoveNext()) return;
                    var player = _player;
                    var playback = Environment.GetEnvironmentVariable("YGO_PLAYCHECK_PLAYBACK");
                    if (Enum.TryParse<SummonPlayback>(playback, true, out var mode) && mode != _app.SummonMode)
                        _app.SetSummonMode(mode);
                    int id = int.Parse(Environment.GetEnvironmentVariable("YGO_PLAYCHECK_DECK"));
                    var deck = OpponentDeckLevels.FreeDuelRoster.First(d => d.id == id);
                    _app.ShowScreen(AppScreen.MainMenu);
                    bool first = Environment.GetEnvironmentVariable("YGO_PLAYCHECK_FIRST") == "1";
                    _app.StartDuelMatch(DeckRepository.GetCharacter(deck.charId), deck, player, playerGoesFirst: first);
                    _match = Field<DuelSession>("_session");
                    if (_app.SummonMode != CardAnimationManager.Instance.SummonMode)
                        throw new InvalidOperationException("Playback setting lost on match launch.");
                    Debug.Log($"[PLAYBACK] Match {_app.SummonMode}");
                    var ai = Field<TacticalAI>("_ai");
                    if (_match == null || ai?.Difficulty != AIDifficulty.Master || !ai.UsesTrainedPolicy ||
                        _match.AiPlayerIndex != (first ? 1 : 0) ||
                        _match.OwnCharacter((byte)_match.AiPlayerIndex) != deck.charId ||
                        _match.OwnCharacter((byte)_match.HumanPlayerIndex) != 0 ||
                        _match.OwnAce((byte)_match.AiPlayerIndex) != deck.sigCard ||
                        deck.seriesIdx is 1 or 2 && !OpponentDeckLevels.IsEraRecipe(Field<PresetDeckInfo>("_activeOppDeck")))
                        throw new InvalidOperationException("Wrong live NPC profile or free duel recipe.");
                    _human = new TacticalAI { Difficulty = AIDifficulty.Normal };
                    Debug.Log($"[FREE PLAY] deck={id} char={deck.charId} series={deck.seriesIdx} master={ai.Difficulty} " +
                        $"player={player.name} first={first} active={_activePlayer}.");
                    return;
                }

                if (_match.RetryCount != 0) throw new InvalidOperationException("Native retry.");
                var field = Field<DuelFieldUI>("_duelField");
                if (field.IsPresenting)
                {
                    var animator = CardAnimationManager.Instance;
                    if (_app.SummonMode == SummonPlayback.Brief &&
                        (animator.GetComponentInChildren<SummonStage>() != null ||
                         animator.GetComponentInChildren<DuelCutInCinematic>() != null ||
                         animator.GetComponentInChildren<DuelistEntrance>() != null))
                        throw new InvalidOperationException("Unexpected full-screen summon in brief mode.");
                    if (CaptureSummons) CheckSummon(_match);
                    return;
                }
                if (_match.IsFinished)
                {
                    if (!Field<bool>("_resultShown")) return;
                    // The result panel uses final LP immediately. The field still counts down.
                    if (_captureResultAt == 0) _captureResultAt = now + 1;
                    if (now < _captureResultAt) return;
                    Capture("result");
                    CheckTurnReview();
                    Debug.Log($"[FREE PLAY] completed turns={_match.TurnNumber} winner={_match.Winner} " +
                        $"npc={_match.AiPlayerIndex} prompts={_npcPrompts} playerInputs={_playerInputs} " +
                        $"peakBoard={_peakBoard} retries={_match.RetryCount}.");
                    Finish(_npcPrompts > 0 && _peakBoard > 0 && _captured && !SessionState.GetBool(Active + ".error", false) ? 0 : 1);
                    return;
                }
                var prompt = _match.ActivePrompt;
                if (prompt == null || ReferenceEquals(_previous, prompt)) return;
                _previous = prompt;
                var monsters = _match.Players[_match.AiPlayerIndex].mzone;
                int count = monsters.Count(m => m != null);
                _peakBoard = Math.Max(count, _peakBoard);
                if (!_captured && count > 0 && (prompt.playerId == _match.HumanPlayerIndex ||
                    prompt.messageType == YgoConstants.MSG_SELECT_BATTLECMD))
                {
                    Capture("board");
                    _captured = true;
                }
                if (prompt.playerId == _match.AiPlayerIndex)
                {
                    // The actual game controls every NPC response and all timing.
                    _npcPrompts++;
                    if (prompt.messageType is YgoConstants.MSG_SELECT_IDLECMD or YgoConstants.MSG_SELECT_BATTLECMD)
                    {
                        var board = monsters.Where(m => m?.IsFaceUp == true)
                            .Select(m => $"{m.code}/{m.attack}{(m.IsAttack ? "A" : "D")}");
                        var legal = prompt.canBp ? prompt.repositionable : prompt.attackable;
                        string label = prompt.canBp ? "move" : "attack";
                        Debug.Log($"[FREE PLAY] T{_match.TurnNumber} phase={_match.CurrentPhase} " +
                            $"rivalLP={_match.Players[_match.HumanPlayerIndex].lp} {string.Join(",", board)} " +
                            $"{label}={string.Join(",", legal.Select(c => c.sequence))}");
                    }
                    return;
                }
                // This checks integration, not competitive performance. Default to a passive player.
                byte[] answer = !_activePlayer && prompt.messageType == YgoConstants.MSG_SELECT_IDLECMD && prompt.canEp
                    ? BitConverter.GetBytes(7)
                    : !_activePlayer && prompt.messageType == YgoConstants.MSG_SELECT_CHAIN && !prompt.forced
                        ? BitConverter.GetBytes(-1) : _human.ComputeResponse(_match, prompt);
                if ((bool)typeof(GameAppController).GetMethod("TrySubmitHumanModalResponse", Private)
                    .Invoke(_app, new object[] { _match, prompt, answer })) _playerInputs++;
                else _previous = null;
            }
            catch (Exception error) { Debug.LogException(error); Finish(1); }
        }

        private static void Press(Button button)
        {
            if (button == null || !button.isActiveAndEnabled || !button.IsInteractable())
                throw new InvalidOperationException("Missing or disabled button " + button?.transform.parent.name);
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var pointer = new PointerEventData(EventSystem.current)
                { position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)) };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            if (hits.Count == 0 || hits[0].gameObject.GetComponentInParent<Button>() != button)
                throw new InvalidOperationException("Covered " + button.transform.parent.name +
                    " at " + pointer.position + " hits=" + string.Join(",", hits.Select(h => h.gameObject.name)));
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static void CheckTurnReview()
        {
            var root = Field<DuelPromptModals>("_modals").ResultRoot.transform;
            Button At(string path) => root.Find(path + "/B").GetComponent<Button>();
            var summary = root.Find("ResultSummary").gameObject;
            var review = root.Find("TurnReview").gameObject;
            if (!summary.activeSelf || review.activeSelf) throw new InvalidOperationException("Wrong default result view.");
            Press(At("Review"));
            if (!review.activeInHierarchy || summary.activeSelf) throw new InvalidOperationException("Missing turn recap.");
            Text Label(string key) => root.Find("TurnReview/" + key + "/Text").GetComponent<Text>();
            string title = Label("Turn").text;
            if (!title.Contains("/ " + _match.TurnNumber + "턴") || Label("Advice").text.Length < 5)
                throw new InvalidOperationException("Missing turn or public advice.");
            Capture("turn-review");
            Capture("turn-review-phone", 1766, 815);
            if (_match.TurnNumber > 1)
            {
                var previous = At("TurnReview/Previous");
                var next = At("TurnReview/Next");
                bool back = previous.IsInteractable();
                var input = EventSystem.current;
                input.SetSelectedGameObject((back ? previous : next).gameObject);
                Press(back ? previous : next);
                if (Label("Turn").text == title) throw new InvalidOperationException("Did not change the review turn.");
                Capture("turn-review-other");
                input.SetSelectedGameObject((back ? next : previous).gameObject);
                Press(back ? next : previous);
                if (!previous.IsInteractable() && input.currentSelectedGameObject != next.gameObject ||
                    !next.IsInteractable() && input.currentSelectedGameObject != previous.gameObject)
                    throw new InvalidOperationException("Review lost focus at a turn boundary.");
                if (Label("Turn").text != title) throw new InvalidOperationException("Did not return to the highlight.");
            }
            EventSystem.current.SetSelectedGameObject(null);
            Field<DuelPromptModals>("_modals").TriggerRematch();
            if (!review.activeInHierarchy || EventSystem.current.currentSelectedGameObject != At("Review").gameObject)
                throw new InvalidOperationException("Unfocused submit restarted the duel.");
            Press(At("Review"));
            if (!summary.activeInHierarchy || review.activeSelf) throw new InvalidOperationException("Result not restored.");
            Press(At("Review"));
            Field<DuelPromptModals>("_modals").TriggerMenu();
            if (!summary.activeInHierarchy || review.activeSelf) throw new InvalidOperationException("Back left the duel.");
            Debug.Log("[FREE PLAY] Turn review, adjacent turns and return passed.");
        }

        // This prelude runs only under an isolated QA profile. Both runs have the same native
        // opening, choices and placements. The normal Free Duel below still uses its real decks.
        private static System.Collections.IEnumerator VerifyDeckEditor()
        {
            var menu = Field<TitleAndMenuUI>("_titleAndMenu");
            var editor = Field<DeckEditorUI>("_deckEditor");
            var root = editor.Root.transform;
            T Member<T>(string key) => (T)typeof(DeckEditorUI).GetField(key, Private).GetValue(editor);
            Button At(string path) => root.Find("Editor/" + path + "/Button").GetComponent<Button>();
            _app.ShowScreen(AppScreen.MainMenu);
            _next += .65;
            yield return null;
            Press((Button)typeof(TitleAndMenuUI).GetField("_deckEditorButton", Private).GetValue(menu));
            _next += .65;
            yield return null;
            Capture("deck-list");
            Press(Member<Button>("_pickerOpen"));
            _next += .55;
            yield return null;
            var working = Member<UserDeck>("_workingDeck");
            if (working == null || working.id != _player.id) throw new InvalidOperationException("Wrong starter deck opened");
            var before = working.main.ToArray();
            Capture("deck-workspace");
            Press(At("Density"));
            yield return null;
            Capture("deck-zoom");
            Press(At("Density"));
            var slot = Member<RectTransform>("_mainDeckSlotGrid").Find("Card_0").GetComponent<CardDragTrigger>();
            var click = new PointerEventData(EventSystem.current) { pointerId = -1, button = PointerEventData.InputButton.Left };
            slot.OnPointerDown(click);
            slot.OnPointerUp(click);
            ExecuteEvents.Execute(slot.gameObject, click, ExecuteEvents.pointerClickHandler);
            if (!Member<bool>("_pinned") || Member<uint>("_inspectedCode") != before[0])
                throw new InvalidOperationException("Failed to select the first main card.");
            Press(At("CardDetails/RelatedCards"));
            if (Member<uint>("_relatedFilterCode") != before[0])
                throw new InvalidOperationException("Related search lost the pinned card.");
            Capture("deck-related");
            Press(Member<Button>("_showAllCards"));
            Press(At("CardDetails/Copies/Minus"));
            if (working.main.Count != before.Length - 1) throw new InvalidOperationException("Minus did not remove one copy.");
            _next += .55;
            yield return null;
            Capture("deck-edited");
            Press(At("History/Undo"));
            if (!working.main.SequenceEqual(before)) throw new InvalidOperationException("Undo changed card order");
            Press(At("History/Redo"));
            if (working.main.Count != before.Length - 1) throw new InvalidOperationException("Redo failed");
            Press(At("History/Undo"));
            var name = Member<InputField>("_deckNameInput");
            name.text = "덱 편집 검증";
            Press(At("Deck/DeckControls/Save"));
            Press(At("Back"));
            _next += .35;
            yield return null;
            Press(Member<RectTransform>("_deckPickerRows").Find("SavedDeck_0").GetComponent<Button>());
            _next += .48;
            yield return null;
            working = Member<UserDeck>("_workingDeck");
            if (working.name != "덱 편집 검증" || !working.main.SequenceEqual(before) ||
                Member<Button>("_undoButton").interactable || Member<Button>("_redoButton").interactable)
                throw new InvalidOperationException("Return to picker did not preserve the saved deck and clear history.");
            _player = DeckRepository.UserDecks.Single(deck => deck.id == working.id);
            Press(Member<Button>("_adviceButton"));
            _next += .5;
            yield return null;
            if (!Member<RectTransform>("_adviceOverlay").gameObject.activeInHierarchy ||
                !working.main.SequenceEqual(before)) throw new InvalidOperationException("Deck advice failed to open safely.");
            Capture("deck-advice");
            Press(Member<Button>("_adviceDraw"));
            _next += .45;
            yield return null;
            if (!Member<RectTransform>("_deckDrawOverlay").gameObject.activeInHierarchy ||
                Member<RectTransform>("_adviceOverlay").gameObject.activeInHierarchy ||
                !working.main.SequenceEqual(before)) throw new InvalidOperationException("Deck advice changed the deck or lost focus.");
            Press(Member<Button>("_drawClose"));
            _next += .35;
            yield return null;
            Press(At("OpenTestDraw"));
            _next += .5;
            yield return null;
            Capture("deck-hand");
            Press(Member<Button>("_drawClose"));
            _next += .35;
            yield return null;
            Press(At("Back"));
            _next += .4;
            yield return null;
            Press(root.Find("DeckPicker/Back/Button").GetComponent<Button>());
            if (!menu.MenuRoot.activeInHierarchy) throw new InvalidOperationException("Could not return from the deck screen.");
            Debug.Log("[DECK PLAY] Menu, picker, density, pin, related, removal, undo, redo, save, reopen, test draw and return passed.");

            // Force the phone layout only in this isolated Editor harness. Real UI updates and
            // raycasts run through the normal controller. Leave its recorded starter intact.
            var desktop = editor;
            var editorField = typeof(GameAppController).GetField("_deckEditor", Private);
            editor = new DeckEditorUI(_app, root.parent, mobileLayout: true);
            editorField.SetValue(_app, editor);
            _app.ShowScreen(AppScreen.DeckEditor);
            _next += .65;
            yield return null;
            Press(Member<Button>("_pickerOpen"));
            _next += .5;
            yield return null;
            working = Member<UserDeck>("_workingDeck");
            slot = Member<RectTransform>("_mainDeckSlotGrid").Find("Card_0").GetComponent<CardDragTrigger>();
            void Tap()
            {
                var box = (RectTransform)slot.transform;
                var touch = new PointerEventData(EventSystem.current)
                    { pointerId = 0, position = RectTransformUtility.WorldToScreenPoint(null, box.TransformPoint(box.rect.center)) };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(touch, hits);
                if (hits.Count == 0 || hits[0].gameObject.GetComponentInParent<CardDragTrigger>() != slot)
                    throw new InvalidOperationException("Phone card tap was obstructed.");
                ExecuteEvents.Execute(slot.gameObject, touch, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(slot.gameObject, touch, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(slot.gameObject, touch, ExecuteEvents.pointerClickHandler);
            }
            Tap();
            _next += .65;
            yield return null;
            // Keep the render target at the current display size. Replacing it with 1600x900
            // mid-frame resizes the canvas before the next mobile reflow.
            Capture("deck-phone-card", Screen.width, Screen.height);
            Press(Member<Button>("_sheetMinus"));
            _next += .45;
            yield return null;
            if (working.main.Count != before.Length - 1) throw new InvalidOperationException("Phone minus failed.");
            Press(Member<Button>("_sheetPlus"));
            _next += .45;
            yield return null;
            if (!working.main.OrderBy(x => x).SequenceEqual(before.OrderBy(x => x)))
                throw new InvalidOperationException("Phone plus failed to restore the removed card.");
            Press(Member<RectTransform>("_expandedDeckPanel").Find("Related/Button").GetComponent<Button>());
            _next += .4;
            yield return null;
            var panel = Member<RectTransform>("_deckPanel");
            var side = Member<RectTransform>("_sideGridRect");
            var corners = new Vector3[4];
            side.GetWorldCorners(corners);
            float margin = panel.InverseTransformPoint(corners[0]).y - panel.rect.yMin;
            if (margin < 0f) throw new InvalidOperationException("Live side deck extended below the editor.");
            Debug.Log($"[PHONE GEOMETRY] {Screen.width}x{Screen.height} panel={panel.rect.size} bottomMargin={margin:F1}");
            Capture("deck-phone-related", Screen.width, Screen.height, side);
            Press(Member<Button>("_trunkOwnershipToggle"));
            if (!Member<Button>("_trunkOwnershipToggle").GetComponentInChildren<Text>().text.Contains("보유 카드만"))
                throw new InvalidOperationException("Phone ownership toggle did not select owned cards.");
            Press(Member<Button>("_trunkOwnershipToggle"));
            Press(Member<RectTransform>("_relationBar").Find("Partners/Button").GetComponent<Button>());
            Press(Member<Button>("_showAllCards"));
            Press(Member<Button>("_quickEditButton"));
            Tap();
            if (Member<RectTransform>("_expandedDeckOverlay").gameObject.activeSelf ||
                Member<uint>("_mobileSelectedCode") != working.main[0])
                throw new InvalidOperationException("Phone quick edit did not select the first card.");
            if (!DeckRepository.UserDecks.Single(deck => deck.id == _player.id).main.SequenceEqual(before))
                throw new InvalidOperationException("Phone edits overwrote the saved starter.");
            _app.ShowScreen(AppScreen.MainMenu);
            editorField.SetValue(_app, desktop);
            Debug.Log("[PHONE PLAY] Forced mobile layout, raycast tap, minus, plus, related, partners, back, quick edit and saved starter passed.");
        }

        private static System.Collections.IEnumerator VerifyPlayback()
        {
            void Press(GameObject root, string label, bool checkRaycast = false)
            {
                var button = root.GetComponentsInChildren<Button>().Single(b =>
                    b.GetComponentsInChildren<Text>().Any(t => t.GetComponentInParent<Button>() == b &&
                        t.text.StartsWith(label, StringComparison.Ordinal)));
                if (!button.IsInteractable()) throw new InvalidOperationException("Blocked " + label);
                if (checkRaycast)
                {
                    Canvas.ForceUpdateCanvases();
                    var rect = (RectTransform)button.transform;
                    var pointer = new PointerEventData(EventSystem.current)
                        { position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)) };
                    var hits = new System.Collections.Generic.List<RaycastResult>();
                    EventSystem.current.RaycastAll(pointer, hits);
                    if (hits.Count == 0 || hits[0].gameObject.GetComponentInParent<Button>() != button)
                        throw new InvalidOperationException("Covered button " + label + " hits=" +
                            string.Join(",", hits.Select(h => h.gameObject.name)));
                }
                ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
            }

            void CheckMode(SummonPlayback expected)
            {
                if (_app.SummonMode != expected || CardAnimationManager.Instance.SummonMode != expected ||
                    GameAppController.LoadSummonMode() != expected)
                    throw new InvalidOperationException("Incorrect playback setting for " + expected);
            }

            var menu = Field<TitleAndMenuUI>("_titleAndMenu");
            var field = Field<DuelFieldUI>("_duelField");
            CheckMode(SummonPlayback.Full);
            _app.ShowScreen(AppScreen.MainMenu);
            Press(menu.MenuRoot, "환경 설정");
            Press(menu.SettingsRoot, "처음만");
            CheckMode(SummonPlayback.First);
            _next += .55;
            yield return null;
            Capture("Playback-settings");
            Capture("Playback-wide", 1920, 864);
            Capture("Playback-tablet", 1200, 900);
            Press(menu.SettingsRoot, "닫기");

            const uint low = 15146890, high = 51531505, levelFour = 20721928, xyz = 12014404;
            var main = Enumerable.Repeat(low, 10).Concat(Enumerable.Repeat(high, 10))
                .Concat(Enumerable.Repeat(levelFour, 20)).ToArray();
            var enemy = Enumerable.Repeat(89631139u, 40).ToArray();
            string baseline = null;
            foreach (var mode in new[] { SummonPlayback.First, SummonPlayback.Brief })
            {
                CheckMode(mode);
                var ai = new TacticalAI();
                using var duel = YgoProjectBuilder.StartSeedMatching("Playback", main, new[] { xyz }, enemy,
                    Array.Empty<uint>(), true, session =>
                    {
                        var hand = session.Players[session.HumanPlayerIndex].hand;
                        return hand.Count(c => c.code == levelFour) >= 2 &&
                            hand.Any(c => c.code == low) && hand.Any(c => c.code == high);
                    });
                foreach (uint code in new[] { high, low })
                {
                    int scale = duel.ActivePrompt.activatable.FindIndex(c => c.code == code);
                    if (scale < 0) throw new InvalidOperationException("Unable to place the scale.");
                    duel.SubmitResponseInt((scale << 16) | 5);
                    YgoProjectBuilder.DriveUntilIdle(duel, ai);
                }
                _app.ShowScreen(AppScreen.Duel);
                field.BindSession(duel, null, null);
                _next += .35;
                yield return null;
                foreach (var method in new[] { DuelEffectKind.Pendulum, DuelEffectKind.Xyz })
                {
                    bool pendulum = method == DuelEffectKind.Pendulum;
                    int summon = duel.ActivePrompt.spSummonable.FindIndex(c =>
                        pendulum ? c.location == YgoConstants.LOCATION_SZONE : c.code == xyz);
                    if (summon < 0) throw new InvalidOperationException("Missing native option for " + method);
                    duel.SubmitResponseInt((summon << 16) | 1);
                    YgoProjectBuilder.DriveUntilIdle(duel, ai, p =>
                    {
                        if (pendulum && p.messageType == YgoConstants.MSG_SELECT_UNSELECT_CARD)
                        {
                            if (p.unselectCandidates.Count == 2) return BitConverter.GetBytes(-1);
                            int index = p.candidates.FindIndex(c => c.code == levelFour);
                            if (index < 0) throw new InvalidOperationException("Missing Pendulum material.");
                            return BitConverter.GetBytes(1).Concat(BitConverter.GetBytes(index)).ToArray();
                        }
                        if (p.messageType == YgoConstants.MSG_SELECT_CARD)
                            return p.min == 2 ? DuelSession.PackCardSelection(0, 1) : DuelSession.PackCardSelection(0);
                        return null;
                    });
                    field.Refresh();
                    if (duel.RetryCount != 0 || duel.ActivePrompt?.messageType != YgoConstants.MSG_SELECT_IDLECMD ||
                        !field.IsPresenting) throw new InvalidOperationException("Unresolved summon " + method);
                    double start = EditorApplication.timeSinceStartup;
                    bool gate = false, caption = false, checkedPause = false;
                    while (field.IsPresenting)
                    {
                        var animator = CardAnimationManager.Instance;
                        var stage = animator.GetComponentInChildren<SummonStage>();
                        if (stage != null)
                        {
                            if (stage.Method != method || mode == SummonPlayback.Brief)
                                throw new InvalidOperationException("Unexpected gate " + stage.Method);
                            if (pendulum && !checkedPause && stage.Progress >= .34f)
                            {
                                checkedPause = true;
                                Press(field.Root, "일시 정지");
                                _next += .3;
                                yield return null;
                                float frozen = stage.Progress;
                                Capture("Playback-paused-gate");
                                stage.OnPointerDown(new PointerEventData(EventSystem.current)
                                    { button = PointerEventData.InputButton.Left });
                                yield return null;
                                if (stage == null || stage.Skipped || stage.Progress != frozen)
                                    throw new InvalidOperationException("The paused summon advanced.");
                                Press(field.Root, "계속하기", checkRaycast: true);
                            }
                            gate = true;
                            CheckSummon(duel, "Fixture-");
                        }
                        var banner = animator.GetComponentInChildren<SummonBanner>();
                        if (mode == SummonPlayback.Brief && !caption && banner != null &&
                            banner.GetComponentInParent<CanvasGroup>().alpha >= .95f)
                        {
                            caption = true;
                            Capture("Fixture-" + method + "-brief", check: banner.rectTransform);
                            Capture("Fixture-" + method + "-brief-wide", 1920, 864, banner.rectTransform);
                            Capture("Fixture-" + method + "-brief-tablet", 1200, 900, banner.rectTransform);
                        }
                        yield return null;
                    }
                    var board = duel.Players[duel.HumanPlayerIndex].mzone.Where(c => c != null).ToArray();
                    if (gate != (mode == SummonPlayback.First) || caption != (!pendulum && mode == SummonPlayback.Brief) ||
                        checkedPause != (pendulum && mode == SummonPlayback.First) ||
                        (pendulum ? board.Count(c => c.code == levelFour) != 2 :
                         board.Length != 1 || board[0].code != xyz || board[0].overlayCodes.Count != 2) ||
                        field.Root.GetComponentsInChildren<DuelZoneImage>().Any(zone => zone.SummonReserved))
                        throw new InvalidOperationException("Bad handoff " + mode + " " + method);
                    string result = string.Join(",", board.Select(c => $"{c.code}/{c.sequence}/{c.position}/{c.overlayCodes.Count}"));
                    Debug.Log($"[PLAYBACK] {mode} {method} {result} retries={duel.RetryCount} " +
                        $"elapsed={EditorApplication.timeSinceStartup - start:F2} (includes captures)");
                    if (!pendulum)
                    {
                        baseline ??= result;
                        if (result != baseline) throw new InvalidOperationException("Board changed with playback speed.");
                    }
                    Capture($"Fixture-{method}-{mode}-field");
                }
                Press(field.Root, "일시 정지");
                _next += .30;
                yield return null;
                if (!field.IsPaused || !CardAnimationManager.Instance.Paused)
                    throw new InvalidOperationException("Did not pause.");
                Press(field.Root, "소환 연출", checkRaycast: true);
                CheckMode(mode == SummonPlayback.First ? SummonPlayback.Brief : SummonPlayback.Full);
                if (mode == SummonPlayback.First) Capture("Playback-pause");
                Press(field.Root, "계속하기");
                if (field.IsPaused || CardAnimationManager.Instance.Paused) throw new InvalidOperationException("Did not resume.");
                field.UnbindSession();
                _app.ShowScreen(AppScreen.MainMenu);
            }
            Debug.Log("[PLAYBACK] Settings, pause, native Pendulum and Xyz, brief and first passed.");
        }

        private static void CheckSummon(DuelSession match, string prefix = "")
        {
            var entrance = CardAnimationManager.Instance.GetComponentInChildren<DuelistEntrance>();
            if (entrance != null && entrance.Progress is > .24f and < .82f)
            {
                string pilotFrame = $"pilot-{entrance.Character}-" + (entrance.Progress < .56f ? "charge" : "reveal");
                if (CapturedSummons.Add(pilotFrame))
                {
                    Capture(pilotFrame);
                    Debug.Log($"[SUMMON LIVE] {pilotFrame} turn={match.TurnNumber} player={match.TurnPlayer}.");
                }
            }
            var stage = UnityEngine.Object.FindFirstObjectByType<SummonStage>();
            if (stage == null)
            {
                if (prefix.Length == 0 && _app.SummonMode != SummonPlayback.Full &&
                    CardAnimationManager.Instance.GetComponentInChildren<SummonBanner>() is { } plate &&
                    plate.GetComponentInParent<CanvasGroup>().alpha > .95f && CapturedSummons.Add("brief"))
                {
                    Capture("brief", check: plate.rectTransform);
                    Debug.Log($"[SUMMON LIVE] brief turn={match.TurnNumber} player={match.TurnPlayer}");
                }
                return;
            }
            string frame = stage.Progress switch
            {
                >= .30f and < .53f => "gate",
                >= .57f and < .71f => "burst",
                >= .83f and < .94f => "arrival",
                _ => null
            };
            if (frame == null) return;
            string key = prefix + stage.Method + "-" + frame;
            if (!CapturedSummons.Add(key)) return;
            Capture(key);
            Debug.Log($"[SUMMON LIVE] {key} t={stage.Progress:F3} turn={match.TurnNumber}");
        }

        private static void Finish(int code)
        {
            EditorApplication.update -= Step;
            Application.logMessageReceived -= Log;
            SessionState.SetInt(Active + ".result", code);
            EditorApplication.ExitPlaymode();
        }

        private static void Capture(string name, int width = 1600, int height = 900, RectTransform check = null)
        {
            GameAppController.CaptureUiFrame(Path.Combine(Output, name + ".png"), width, height, camera =>
            {
                if (check == null) return;
                var corners = new Vector3[4];
                check.GetWorldCorners(corners);
                if (corners.Select(camera.WorldToViewportPoint).Any(p =>
                        p.x < .01f || p.x > .99f || p.y < .01f || p.y > .99f))
                    throw new InvalidOperationException("Clipped heading in " + name);
            });
        }
    }
}
