using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using YGOPortable.AI;
using YGOPortable.Core;
using YGOPortable.UI;

namespace YGOPortable.Editor
{
    internal static class TestDuelRematch
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string LegacyDifficultyKey = "ygo.ai-difficulty.v1";

        internal static void Run()
        {
            var opponent = OpponentDeckLevels.GetDecks(CollectionProgress.AvailableOpponents.First().id).First();
            var player = OpponentDeckLevels.FreeDuelRoster.First(d => d.seriesIdx == 5 &&
                d.extra.Any(code => CardDatabase.Get(code)?.IsLink == true));
            var deck = new UserDeck { name = player.title, main = player.main.ToList(), extra = player.extra.ToList() };
            var canvas = new GameObject("Duel Rematch Verification", typeof(Canvas));
            DuelFieldUI field = null;
            bool hadDifficulty = PlayerPrefs.HasKey(LegacyDifficultyKey);
            int previousDifficulty = PlayerPrefs.GetInt(LegacyDifficultyKey);
            try
            {
                PlayerPrefs.SetInt(LegacyDifficultyKey, (int)AIDifficulty.Normal);
                ((RectTransform)canvas.transform).sizeDelta = new Vector2(1600, 900);
                var controller = canvas.AddComponent<GameAppController>();
                var modals = new DuelPromptModals(canvas.transform, code => field?.InspectCard(code),
                    _ => throw new InvalidOperationException("Rematch unexpectedly submitted a player response."));
                field = new DuelFieldUI(controller, canvas.transform, modals);
                FindField(controller, "_duelField").SetValue(controller, field);
                FindField(controller, "_modals").SetValue(controller, modals);

                VerifyDifficultySettings(controller, canvas.transform);
                var character = DeckRepository.GetCharacter(opponent.charId);
                controller.StartDuelMatch(character, opponent, deck, playerGoesFirst: false);
                var masterDuel = (DuelSession)FindField(controller, "_session").GetValue(controller);
                var masterAi = (TacticalAI)FindField(controller, "_ai").GetValue(controller);
                Require(masterAi.Difficulty == AIDifficulty.Master && masterAi.UsesTrainedPolicy && masterAi.HasLinkPolicy,
                    "The default gameplay opponent did not use Master and its included policies.");
                var active = (PresetDeckInfo)FindField(controller, "_activeOppDeck").GetValue(controller);
                Require(active == OpponentDeckLevels.GetFreeDuelDecks(character.id).First() &&
                    active != opponent && OpponentDeckLevels.IsEraRecipe(active) &&
                    masterDuel.OwnAce((byte)masterDuel.AiPlayerIndex) == active.sigCard &&
                    masterDuel.OwnCharacter((byte)masterDuel.AiPlayerIndex) == character.id &&
                    masterDuel.OwnCharacter((byte)masterDuel.HumanPlayerIndex) == 0 &&
                    masterDuel.StartingExtraCount((byte)masterDuel.HumanPlayerIndex) == player.extra.Length &&
                    deck.extra.SequenceEqual(player.extra),
                    "The game failed to substitute the NPC recipe or changed the unrestricted player's Extra Deck.");
                VerifyMainPhaseTiming(controller, masterDuel);

                if (GameAppController.OtherModesEnabled)
                {
                    var ranked = new RankedMatch(new RankedSave(), new RankedOpponent(character, opponent, 1), deck, true);
                    var rankedUi = new OfflineRankedUI(controller, canvas.transform);
                    FindField(controller, "_ranked").SetValue(controller, rankedUi);
                    FindField(controller, "_screen").SetValue(controller, AppScreen.Ranked);
                    FindField(rankedUi, "_match").SetValue(rankedUi, ranked);
                    rankedUi.Root.SetActive(true);
                    ((RectTransform)FindField(rankedUi, "_versus").GetValue(rankedUi)).gameObject.SetActive(true);
                    controller.StartRankedDuel(ranked);
                    var rankedAi = (TacticalAI)FindField(controller, "_ai").GetValue(controller);
                    Require(rankedAi != masterAi && rankedAi.Difficulty == AIDifficulty.Master && rankedAi.UsesTrainedPolicy,
                        "The ranked opponent did not use Master at the lowest rank.");
                    rankedUi.Close();
                    FindField(controller, "_activeRanked").SetValue(controller, null);
                    FindField(controller, "_screen").SetValue(controller, AppScreen.Duel);
                }

                controller.StartDuelMatch(character, opponent, deck, playerGoesFirst: false);
                var firstDuel = (DuelSession)FindField(controller, "_session").GetValue(controller);
                var firstAi = (TacticalAI)FindField(controller, "_ai").GetValue(controller);
                Require(firstDuel.NativePtr != IntPtr.Zero && !firstDuel.IsFinished && firstDuel.HumanPlayerIndex == 1,
                    "The first duel did not start with the AI going first.");
                Require(firstAi.Difficulty == AIDifficulty.Master, "A new free duel did not start with Master.");
                var effects = (Dictionary<string, int>)FindField(firstAi, "_effectCounts").GetValue(firstAi);
                effects[$"eyn:{firstDuel.TurnNumber}:{opponent.sigCard}:0"] = 3;

                Invoke(field, "OnPauseClicked");
                Require(field.IsPaused, "The pause menu did not enter its paused state.");
                firstDuel.Surrender(firstDuel.HumanPlayerIndex);
                Invoke(controller, "Update");
                Require(modals.ResultRoot.activeSelf, "The surrendered duel did not show its result.");
                modals.TriggerRematch();

                var rematch = (DuelSession)FindField(controller, "_session").GetValue(controller);
                var rematchAi = (TacticalAI)FindField(controller, "_ai").GetValue(controller);
                Require(rematch != firstDuel && firstDuel.NativePtr == IntPtr.Zero && rematch.NativePtr != IntPtr.Zero && !rematch.IsFinished,
                    "Rematching did not release and replace the old duel.");
                Require(rematch.HumanPlayerIndex == 1 && rematch.TurnNumber == firstDuel.TurnNumber && !field.IsPaused && !modals.ResultRoot.activeSelf,
                    "The rematch did not preserve player order with a cleared pause and result.");
                var rematchEffects = (Dictionary<string, int>)FindField(rematchAi, "_effectCounts").GetValue(rematchAi);
                Require(rematchAi != firstAi && rematchAi.Difficulty == AIDifficulty.Master && rematchEffects.Count == 0,
                    "The rematch did not create a fresh Master opponent.");
                Debug.Log("[VERIFY REMATCH] Surrender and same-turn rematch preserved turn order, released the old duel, and reset pause and AI state.");
            }
            finally
            {
                if (hadDifficulty) PlayerPrefs.SetInt(LegacyDifficultyKey, previousDifficulty);
                else PlayerPrefs.DeleteKey(LegacyDifficultyKey);
                field?.UnbindSession();
                UnityEngine.Object.DestroyImmediate(canvas);
            }
        }

        private static void VerifyDifficultySettings(GameAppController controller, Transform root)
        {
            var menu = new TitleAndMenuUI(controller, root);
            var panel = menu.SettingsRoot.transform.Find("SettingsWin");
            var speed = (RectTransform)panel.Find("AiRow");
            var replay = (RectTransform)panel.Find("PersonalReplay");
            Require(panel.Find("AiDiffRow") == null && speed != null && replay != null && speed.anchorMin.y > replay.anchorMax.y,
                "The disabled difficulty control was present or the remaining rows overlapped.");
        }

        private static void VerifyMainPhaseTiming(GameAppController controller, DuelSession duel)
        {
            var tick = typeof(GameAppController).GetMethod("AdvanceAiDecision", PrivateInstance);
            var idle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, playerId = (byte)duel.AiPlayerIndex };
            bool Tick(DuelPrompt prompt, float delta, double now) => (bool)tick.Invoke(controller, new object[] { prompt, delta, now });
            Require(!Tick(idle, 1f, 0), "Master did not wait before responding in the Main Phase.");
            Require(!Tick(idle, 1f, .599) && Tick(idle, 0f, .6), "The Master main-phase decision did not wait at least 0.6 real seconds.");
            var option = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_OPTION, playerId = idle.playerId };
            Require(Tick(option, 1f, .6), "The Master minimum also delayed a card's resolution prompt.");
            Debug.Log("[VERIFY MASTER TIMING] The 600 ms Main Phase floor passed.");
        }

        private static FieldInfo FindField(object owner, string name) => owner.GetType().GetField(name, PrivateInstance);
        private static void Invoke(object owner, string name) => owner.GetType().GetMethod(name, PrivateInstance).Invoke(owner, null);

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException($"[REMATCH] {message}");
        }
    }
}
