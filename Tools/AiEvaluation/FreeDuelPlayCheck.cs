using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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
                    string starter = Environment.GetEnvironmentVariable("YGO_PLAYCHECK_STARTER");
                    _activePlayer = !string.IsNullOrWhiteSpace(starter);
                    if (!_activePlayer) starter = CollectionProgress.Starters[0].Id;
                    if (!CollectionProgress.TryChooseStarter(starter, out var player, out string error))
                        throw new InvalidOperationException(error);
                    int id = int.Parse(Environment.GetEnvironmentVariable("YGO_PLAYCHECK_DECK"));
                    var deck = OpponentDeckLevels.FreeDuelRoster.First(d => d.id == id);
                    _app.ShowScreen(AppScreen.MainMenu);
                    bool first = Environment.GetEnvironmentVariable("YGO_PLAYCHECK_FIRST") == "1";
                    _app.StartDuelMatch(DeckRepository.GetCharacter(deck.charId), deck, player, playerGoesFirst: first);
                    _match = Field<DuelSession>("_session");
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
                    if (CaptureSummons) CheckSummon();
                    return;
                }
                if (_match.IsFinished)
                {
                    if (!Field<bool>("_resultShown")) return;
                    // The result panel uses final LP immediately. The field still counts down.
                    if (_captureResultAt == 0) _captureResultAt = now + 1;
                    if (now < _captureResultAt) return;
                    Capture("result");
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

        private static void CheckSummon()
        {
            var stage = UnityEngine.Object.FindFirstObjectByType<SummonStage>();
            if (stage == null) return;
            string frame = stage.Progress switch
            {
                >= .30f and < .53f => "gate",
                >= .59f and < .68f => "burst",
                >= .849f and < .90f => "arrival",
                _ => null
            };
            if (frame == null) return;
            string key = stage.Method + "-" + frame;
            if (!CapturedSummons.Add(key)) return;
            Capture(key);
            Debug.Log($"[SUMMON LIVE] {key} t={stage.Progress:F3} turn={_match.TurnNumber}");
        }

        private static void Finish(int code)
        {
            EditorApplication.update -= Step;
            Application.logMessageReceived -= Log;
            SessionState.SetInt(Active + ".result", code);
            EditorApplication.ExitPlaymode();
        }

        private static void Capture(string name)
        {
            var canvas = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).First(item => item.isRootCanvas);
            var camera = new GameObject("QA camera", typeof(Camera)).GetComponent<Camera>();
            var target = RenderTexture.GetTemporary(1600, 900, 24);
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            var oldCamera = canvas.worldCamera;
            var mode = canvas.renderMode;
            try
            {
                camera.targetTexture = target;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                canvas.worldCamera = camera;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                File.WriteAllBytes(Path.Combine(Output, name + ".png"), pixels.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode = mode;
                canvas.worldCamera = oldCamera;
                RenderTexture.active = previous;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(pixels);
                UnityEngine.Object.DestroyImmediate(camera.gameObject);
            }
        }
    }
}
