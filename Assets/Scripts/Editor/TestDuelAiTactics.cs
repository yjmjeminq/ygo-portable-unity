using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using YGOPortable.AI;
using YGOPortable.Core;

namespace YGOPortable.Editor
{
    internal static class TestDuelAiTactics
    {
        private const uint Ash = 14558127, Upstart = 70368879, OriginalSpoils = 89023486, SnakeEyeAsh = 9674034;
        private const uint Stratos = 40044918, Reinforcement = 32807846, Baronne = 84815190;
        private const uint Nibiru = 27204311, LinkSpider = 98978921, Dandylion = 15341821;
        private const uint Foolish = 81439173, Passcode = 93104632, Imperm = 10045474, GeminiElf = 69140098;
        private const uint Merrli = 74078255, Sulliek = 74920585;
        private const uint BrandedFusion = 44362883;
        private static readonly uint[] Empty = Array.Empty<uint>();

        public static void RunHeadless()
        {
            int exit = 1;
            int scriptErrors = 0;
            try
            {
                string streaming = Application.streamingAssetsPath;
                Require(YgoNativeBridge.Initialize(streaming, (kind, message) =>
                {
                    if (kind != 0) return;
                    scriptErrors++;
                    Debug.LogError(message);
                }) == 0, "Could not initialize the duel engine.");
                CardDatabase.Load(streaming);
                TestChainChooser.Run();
                Run();
                AiBattleProbe.VerifyFixtures();
                string replayOutput = Environment.GetEnvironmentVariable("YGO_TEST_REPLAY_OUTPUT");
                if (!string.IsNullOrEmpty(replayOutput)) VerifyPersonalReplay(streaming, replayOutput);
                Require(scriptErrors == 0, $"Native AI test script errors: {scriptErrors}");
                exit = 0;
            }
            catch (Exception error) { Debug.LogException(error); }
            finally
            {
                YgoNativeBridge.Shutdown();
                if (Application.isBatchMode) EditorApplication.Exit(exit);
            }
        }

        // Exercise the actual opt-in format in an isolated directory. The scripted seat
        // deliberately passes with legal summons so the review tool has known test cases.
        private static void VerifyPersonalReplay(string streaming, string output)
        {
            string profile = Path.Combine(output, "profile");
            string directory = Path.Combine(profile, "PersonalReplays");
            Require(!Directory.Exists(directory), "Choose an empty personal-replay test directory.");
            DeckRepository.Load(streaming, profile, seedDefaultDecks: false);
            var deck = OpponentDeckLevels.GetFreeDuelDecks(16).First(d => d.id == 50160);
            foreach (bool first in new[] { false, true })
            {
                using var tape = new LocalDuelReplayRecorder(profile, "scripted-test", deck.charId,
                    deck.id, "Scripted", "Auto");
                using var duel = new DuelSession(false, tape);
                uint[] attackers = Enumerable.Repeat(GeminiElf, 40).ToArray();
                Require(duel.StartNewDuel(attackers, Empty, deck.main, deck.extra, first,
                    seed: new ulong[] { first ? 889UL : 887UL, 17, 121, 89 }), "Recorder test did not start.");
                var basic = new TacticalAI();
                duel.SetAiProfiles(null, deck);
                for (int i = 0; i < 1000 && !duel.IsFinished && duel.RetryCount == 0; i++)
                {
                    var prompt = duel.ActivePrompt;
                    if (prompt == null) { duel.StepUntilPrompt(); continue; }
                    if (prompt.playerId == duel.AiPlayerIndex && prompt.messageType == YgoConstants.MSG_SELECT_IDLECMD &&
                        prompt.canEp) duel.SubmitResponseInt(7);
                    else if (prompt.messageType == YgoConstants.MSG_SELECT_CHAIN && !prompt.forced) duel.SubmitResponseInt(-1);
                    else duel.SubmitResponse(basic.ComputeResponse(duel, prompt));
                }
                Require(duel.IsFinished && duel.Winner == duel.HumanPlayerIndex && duel.RetryCount == 0,
                    "Recorder fixture did not finish with a clean scripted loss.");
            }
            Require(Directory.GetFiles(directory, "*.jsonl").Length == 2 &&
                Directory.GetFiles(directory, "*.partial.jsonl").Length == 0, "Recorder did not finalize two test files.");
            Debug.Log("[LOCAL REVIEW] Completed two scripted native losses, one on each seat.");
        }

        internal static void Run()
        {
            VerifyWeakMonsterPositioning();
            VerifyBlockedLethalPositioning();
            VerifyFinishingPositionChange();
            VerifyFlipOpeningAgainstSetMonster();
            VerifyTemporaryBattleTricks();
            VerifyReadyBoardValue();
            VerifyPublicCounterCosts();
            VerifyMasterChoosesOneNegation();
            VerifyPublicMatchupDecisions();
            VerifyAceRouteGuards();
            VerifyNativeAceRoutes();
            VerifyNativeRainbowDark();
            VerifyFollowupChoices();
            VerifyMaterialRewardHistory();
            VerifyNativeMulcharmyReadiness();
            VerifyUnconfirmedLethalScore();
            VerifyNativeFieldDrawPlanning();
            VerifyNativeBattlePlanningSlices();
            VerifyIronWolfDirectLethal();
            VerifyPublicRitualAttackNegation();
            VerifyLethalOnFinalPlanningResponse();
            VerifyNativeFlambergeBattleWin();
            VerifyNativeAccesscodeBattleWin();
            VerifyMasterInterruptionTiming();
            VerifyMatchupSignals();
            VerifyInfinityChainBudget();
            VerifyPublicPlanningNegation();
            VerifyCuratedDevelopmentAudit();
            VerifyNativeArmedDragonRecruit();
            VerifyDetachedPlanningReplay();
            VerifySlowNativeReplayGuard();
            VerifyCostedBreakerPriority();
            VerifyNegationTargets();
            VerifyNativeFieldNegation(Imperm);
            VerifyNativeFieldNegation(DuelTactics.EffectVeiler);
            VerifyTriggerOrder();
            VerifyNativeTriggerProtection();
            VerifyJunkArmorWheelContinuation();
            VerifyJunkBerserkerBattleCost();
            VerifyAshCommitment();
            VerifyNativeGracefulAshTiming();
            VerifyBaitAgainstBaronne();
            VerifySummonBudget();
            VerifyRevealedSweeper();
            VerifyAquaDolphinSelfDamage();
            VerifySamsaraLotusRevivalBudget();
            VerifyFavoriteActivationAgainstCandina();
            VerifyAruruTargetsLethalNarkissus();
            VerifyRedEyesBurnSimultaneousDamage();
            VerifyMeklordAssemblyDestruction();
            VerifyGxResponses();
            VerifyGxSummonChoices();
            VerifyNativeBentenSearch();
            VerifyNativeVishnuLethal();
            VerifyNativeRitualAcePreservation();
            VerifyNativeRitualWithSpareMaterials();
            VerifyNativeExtraDeckAceTrades();
            VerifyNativeHeroFlameShootOpening();
            VerifyNativeCyberDragonDuplication();
            VerifyNativeInfinityAbsorptionTargets();
            VerifyMaleficParadigmPlacesSupportingField();
            VerifyMaleficFieldReplacement();
            VerifyHorusBattleResponses();
            VerifySkyIrisKeepsOpeningRitualScale();
            VerifyAdditionalRitualAces();
            VerifyGxSelfDamageAndDestruction();
            VerifySearchedReplacementProof();
            VerifyVolcanicEmperorSiege();
            VerifyDddContractRescueSearch();
            VerifyDddContractRescueAlternatives();
            VerifyLamiaPaysInactiveContract();
            VerifyDddContractPlacement();
            VerifyNativeMillenniumShieldOrdering();
            VerifyNativeZeroKingContractPlacement();
            VerifyNativeZeroMachinexContractPlacement();
            VerifyDuplicateGateKeepsOneUpkeep();
            VerifyAttacksBeforeThirdContract();
            VerifyNativeEntitiesPayoff();
            VerifyMachinexBeforeEnd();
            VerifyNativeMachinexUpkeepPayment();
            VerifySolemnStrikeKeepsContractLife();
            VerifyDifferentDimensionContractEmergency();
            VerifyFieldAceEffects();
            VerifyDrytronAceCosts();
            VerifyAccesscodeCosts();
            VerifyGxBattlePriority();
            VerifyOptionalFieldFusionWithNativeAce();
            VerifyBrandedRedChimeraResolvesCompetingFusion();
            VerifyLacrimosaKeepsRextremendeProtection();
            VerifyChickenGameKeepsLastLifePoint();
            VerifyIpMasquerenaProtectsEstablishedLink();
            VerifyIpMasquerenaDoesNotReplaceOnlySafeAce();
            VerifyNightmarePainDefenseLethal();
            VerifyCompulsoryReflectionSummonPosition();
            VerifyFirstAttackerAgainstLovingDefender();
            VerifyGeistgrinderAgainstYubel();
            VerifyCompulsoryBattleWithdrawal();
            VerifyCompulsoryReflectionNormalSummon();
            VerifyCompulsoryReflectionLinkRescue();
            VerifyCompulsoryReflectionRemoval();
            VerifyBulletTrainAttackCosts();
            VerifyGuardedBattleFusion();
            VerifyBlindTributeAndNegation();
            VerifyRecoveryWithEqualAttackers();
            VerifyRedEyesExceedDestructionSource();
            VerifyRecoveryFinishWithSettableCards();
            VerifyInterruptedRestart();
            VerifyEndAgainstMultipleAttackers();
            VerifyAdvancedCrystalBeasts();
            VerifyEmptyFieldSpells();
            VerifyRecoveryPolicyBoundary();
            VerifyIncludedImsetyRecovery();
            VerifyDuelistPlans();
            VerifyPilotPreparations();
            VerifyFirewallOpening();
            VerifyFirewallInteractions();
            VerifyFollowUpCosts();
            VerifyDuelRecap();
            VerifyNativeCharacterTie();
            Debug.Log("[VERIFY AI TACTICS] Ash conservation, Baronne bait, summon budget, revealed sweeper and chain ordering passed. Retry=0");
        }

        private static void VerifyWeakMonsterPositioning()
        {
            const uint skullServant = 32274490, yubel = 78371393, tourGuide = 10802915, spiritReaper = 23205979;
            const int attack = (int)YgoConstants.POS_FACEUP_ATTACK;
            const int defense = (int)YgoConstants.POS_FACEUP_DEFENSE;
            foreach (var difficulty in new[] { AIDifficulty.Normal, AIDifficulty.Master })
            {
                using var duel = new DuelSession();
                var opponent = duel.Players[1];
                opponent.deckCount = 30;
                var ai = new TacticalAI(null) { Difficulty = difficulty };
                var position = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_POSITION,
                    promptCardCode = skullServant, allowedPositions = attack | defense };
                var end = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, canEp = true };
                var weakOnField = FieldMonster(skullServant, 1);
                var weakOnHand = new SelectableCardItem { code = skullServant, location = YgoConstants.LOCATION_HAND };
                int Respond(DuelPrompt prompt) => Read(ai.ComputeResponse(duel, prompt));

                SetPhase(1, YgoConstants.PHASE_MAIN1);
                Require(Respond(position) == defense, $"{difficulty}: A fragile monster opened in Attack Position.");
                end.summonable.Add(weakOnHand);
                end.mSetable.Add(weakOnHand);
                Require(Respond(end) == 3, $"{difficulty}: A low-ATK Normal Monster with no follow-up was summoned instead of Set.");
                end.summonable[0] = end.mSetable[0] = new SelectableCardItem { code = tourGuide, location = YgoConstants.LOCATION_HAND };
                Require(Respond(end) == 0, $"{difficulty}: A real low-ATK starter was Set.");
                end.summonable.Clear();
                end.mSetable.Clear();

                SetPhase(2, YgoConstants.PHASE_MAIN1);
                Require(Respond(position) == defense, $"{difficulty}: Minor direct damage exposed a fragile monster to the next turn.");
                opponent.lp = weakOnField.attack;
                Require(Respond(position) == attack, $"{difficulty}: A small attacker that can finish the duel was kept in Defense Position.");
                opponent.lp = 8000;
                opponent.mzone[0] = FieldMonster(skullServant);
                opponent.mzone[0].attack = 100;
                Require(Respond(position) == attack, $"{difficulty}: A small attacker that can remove a monster was kept in Defense Position.");
                opponent.mzone[0] = FieldMonster(spiritReaper);
                opponent.mzone[0].position = YgoConstants.POS_FACEUP_DEFENSE;
                Require(Respond(position) == defense, $"{difficulty}: A battle-immune defender drew out a weak attacker.");
                opponent.mzone[0] = FieldMonster(Baronne);
                Require(Respond(position) == defense, $"{difficulty}: A stronger public attacker was ignored.");
                position.allowedPositions = attack;
                Require(Respond(position) == attack, $"{difficulty}: The AI chose an unoffered position.");

                SetPhase(2, YgoConstants.PHASE_MAIN2);
                opponent.mzone[0] = null;
                var own = duel.Players[0];
                own.mzone[0] = FieldMonster(yubel);
                weakOnField.attack = 1000;
                weakOnField.defense = 0;
                own.mzone[1] = weakOnField;
                own.mzone[2] = FieldMonster(LinkSpider, 2);
                end.repositionable.Add(FieldOption(yubel, 0));
                end.repositionable.Add(FieldOption(skullServant, 1));
                Require(Respond(end) == ((1 << 16) | 2), $"{difficulty}: End Phase left an exposed low-ATK card or moved Yubel instead.");
                end.repositionable.RemoveAt(1);
                Require(Respond(end) == 7, $"{difficulty}: End Phase repositioned a monster without an offered action.");

                void SetPhase(int turn, int phase)
                {
                    typeof(DuelSession).GetProperty(nameof(DuelSession.TurnNumber)).SetValue(duel, turn);
                    typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(duel, phase);
                }
            }

            static SelectableCardItem FieldOption(uint code, uint sequence) =>
                new() { code = code, sequence = sequence, location = YgoConstants.LOCATION_MZONE };
        }

        private static void VerifyFinishingPositionChange()
        {
            const uint skullServant = 32274490, monsterReborn = 83764718, blueEyes = 89631139, sanctuary = 17418744;
            foreach (int bodies in new[] { 1, 2 })
            {
                using var duel = new DuelSession(recordPlanningReplay: true);
                var setup = new[] { Foolish, monsterReborn, GeminiElf, skullServant, blueEyes, blueEyes, blueEyes, blueEyes };
                if (bodies == 2)
                {
                    setup[4] = Foolish;
                    setup[5] = monsterReborn;
                    setup[6] = skullServant;
                }
                int life = 1900 + 300 * bodies;
                Require(duel.StartNewDuel(setup, Empty, Deck(GeminiElf), Empty, startingLp: life,
                    seed: new[] { 3UL, 23UL, 37UL, 67UL }), "Could not start the finishing position fixture.");
                Drive(duel, IsIdle);
                for (int i = 0; i < bodies; i++)
                {
                    SubmitIdle(duel, 5, Foolish);
                    Drive(duel, IsIdle, skullServant);
                    SubmitIdle(duel, 5, monsterReborn);
                    Drive(duel, p => p.messageType == YgoConstants.MSG_SELECT_POSITION, skullServant);
                    duel.SubmitResponseInt((int)YgoConstants.POS_FACEUP_DEFENSE);
                    Drive(duel, IsIdle);
                }
                PassToThirdTurn(duel);
                SubmitIdle(duel, 0, GeminiElf);
                var idle = Drive(duel, IsIdle);
                Require(duel.TurnNumber == 3 && idle.canBp && duel.Players[1].lp == life &&
                    !DuelCombat.CanCloseBattleFromMain(duel, 0), "Expected an open field with only 1900 ready.");
                var master = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
                for (int i = 0; i < bodies; i++)
                {
                    int move = idle.repositionable.FindIndex(c => c.code == skullServant);
                    while (!master.AdvanceComboPlanning(duel, idle)) { }
                    byte[] response = master.ComputeWithoutSpeculation(duel, idle);
                    Require(move >= 0 && Read(response) == ((move << 16) | 2),
                        $"Master left the last {life - 1900 - 300 * i} damage in Defense Position. Command {Read(response)}.");
                    duel.SubmitResponse(response);
                    idle = Drive(duel, IsIdle);
                }
                for (int step = 0; step < 32 && !duel.IsFinished; step++)
                {
                    if (duel.ActivePrompt == null) duel.StepUntilPrompt();
                    if (duel.ActivePrompt is not { } next) break;
                    duel.SubmitResponse(next.playerId == 0 ? master.ComputeResponse(duel, next) : BitConverter.GetBytes(-1));
                }
                Require(duel.IsFinished && duel.Winner == 0 && duel.TurnNumber == 3 && duel.RetryCount == 0,
                    "Master failed to win with Gemini Elf and Skull Servant after changing position.");
            }

            // Both Photon Tokens may change position on turn 3, but neither is allowed to attack.
            using var blocked = new DuelSession(recordPlanningReplay: true);
            Require(blocked.StartNewDuel(Deck(sanctuary), Empty, Deck(GeminiElf), Empty, startingLp: 4000,
                seed: new[] { 3UL, 23UL, 37UL, 67UL }), "Could not start the Photon Token fixture.");
            Drive(blocked, IsIdle);
            SubmitIdle(blocked, 5, sanctuary);
            Drive(blocked, IsIdle);
            PassToThirdTurn(blocked);
            var main = blocked.ActivePrompt;
            var advisor = TacticalAI.CreateMasterOpponent(null, null);
            Require(DuelCombat.ChooseFinishingReposition(blocked, main) is int change &&
                !DuelCombat.VerifyEffectWin(blocked, main, change, advisor, allowBattle: true),
                "A change of position was mistaken for permission to attack.");

            static void PassToThirdTurn(DuelSession match)
            {
                match.SubmitResponseInt(7);
                Drive(match, IsIdle);
                match.SubmitResponseInt(7);
                Drive(match, IsIdle);
            }
        }

        private static void VerifyBlockedLethalPositioning()
        {
            const uint skullServant = 32274490, yubel = 78371393, blueEyes = 89631139, mysticalElf = 15025844;
            const int attack = (int)YgoConstants.POS_FACEUP_ATTACK, defense = (int)YgoConstants.POS_FACEUP_DEFENSE;
            using var duel = new DuelSession();
            typeof(DuelSession).GetProperty(nameof(DuelSession.TurnNumber)).SetValue(duel, 2);
            typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(duel, YgoConstants.PHASE_MAIN1);
            var own = duel.Players[0];
            var rival = duel.Players[1];
            rival.deckCount = 30;
            var position = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_POSITION, promptCardCode = skullServant,
                allowedPositions = attack | defense };
            var idle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, canBp = true, canEp = true };
            var weak = new SelectableCardItem { code = skullServant, location = YgoConstants.LOCATION_HAND };
            idle.summonable.Add(weak);
            idle.mSetable.Add(weak);
            var master = new TacticalAI(null) { Difficulty = AIDifficulty.Master };

            own.mzone[0] = FieldMonster(blueEyes);
            rival.mzone[0] = FieldMonster(yubel);
            rival.lp = 3200;
            RequireDefender("The ATK total counted a blocked attack into Yubel as lethal.");

            own.mzone[0] = FieldMonster(Stratos);
            own.mzone[1] = FieldMonster(Stratos, 1);
            rival.mzone[0] = FieldMonster(mysticalElf);
            rival.mzone[0].position = YgoConstants.POS_FACEUP_DEFENSE;
            rival.lp = 1900;
            RequireDefender("The ATK total counted a blocker none of the attackers could destroy.");

            own.mzone[0] = FieldMonster(blueEyes);
            rival.lp = 2000;
            Require(Read(master.ComputeResponse(duel, position)) == attack &&
                DuelTactics.ChooseDefensiveSet(duel, idle, weak, followupUnproven: true) == null,
                "The AI missed that Blue-Eyes could remove the blocker and leave enough damage for Skull Servant and Stratos.");

            rival.mzone[0] = null;
            RequireDefender("The AI exposed the weak monster even though Blue-Eyes already had direct lethal.");

            void RequireDefender(string message) => Require(Read(master.ComputeResponse(duel, position)) == defense &&
                DuelTactics.ChooseDefensiveSet(duel, idle, weak, followupUnproven: true) == 0, message);
        }

        private static void VerifyFlipOpeningAgainstSetMonster()
        {
            const uint galeLizard = 77491079, tourGuide = 10802915;
            using var duel = new DuelSession();
            typeof(DuelSession).GetProperty(nameof(DuelSession.TurnNumber)).SetValue(duel, 2);
            typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(duel, YgoConstants.PHASE_MAIN1);
            var own = duel.Players[0];
            var rival = duel.Players[1];
            rival.deckCount = 35;
            rival.mzone[2] = new LiveCardState { position = YgoConstants.POS_FACEDOWN_DEFENSE };
            var idle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, canBp = true, canEp = true };
            var lizardInHand = new SelectableCardItem { code = galeLizard, location = YgoConstants.LOCATION_HAND };
            idle.summonable.Add(lizardInHand);
            idle.mSetable.Add(lizardInHand);
            var master = new TacticalAI(null) { Difficulty = AIDifficulty.Master };

            Require(Read(master.ComputeResponse(duel, idle)) == 3 && master.ComboMainOptions(duel, idle).Contains(3) &&
                DuelTactics.ChooseDefensiveSet(duel, idle, lizardInHand, followupUnproven: true, lethalOnly: true) == 0,
                "Gale Lizard did not preserve its Flip effect against a lone unknown set without a follow-up.");

            own.mzone[0] = FieldMonster(galeLizard);
            var battle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_BATTLECMD, canM2 = true };
            battle.attackable.Add(new SelectableCardItem { code = galeLizard, location = YgoConstants.LOCATION_MZONE });
            Require(!TacticalAI.HasWorthwhileAttack(duel, 0) && DuelCombat.ChooseAttacker(duel, battle, false) == -1,
                "The main phase offered a battle the optional attacker would immediately decline.");
            own.mzone[0].attack = 1700;
            Require(TacticalAI.HasWorthwhileAttack(duel, 0) && DuelCombat.ChooseAttacker(duel, battle, false) == 0,
                "A stronger attacker lost a legal probe against an unknown set.");
            own.mzone[0] = null;

            idle.summonable.Add(new SelectableCardItem { code = tourGuide, location = YgoConstants.LOCATION_HAND, sequence = 1 });
            Require(DuelTactics.ChooseDefensiveSet(duel, idle, lizardInHand, followupUnproven: true) == null,
                "A Flip Set displaced the available development plan.");
            idle.summonable.RemoveAt(1);
            rival.mzone[2] = null;
            rival.lp = 1400;
            Require(Read(master.ComputeResponse(duel, idle)) == 0,
                "A Flip Set replaced a Normal Summon that could win with a direct attack.");
        }

        private static void VerifyCompulsoryReflectionSummonPosition()
        {
            const uint pain = 65261141, phantom = 80453041, monsterReborn = 83764718, blueEyes = 89631139;
            foreach (int life in new[] { 3000, 6000 })
            {
                using var duel = new DuelSession(recordPlanningReplay: true);
                var setup = Deck(GeminiElf, Foolish, monsterReborn).Append(blueEyes).ToArray();
                ulong seed = 16;
                do
                {
                    Require(duel.StartNewDuel(setup, Empty, Deck(GeminiElf), new[] { phantom }, p0GoesFirst: false,
                        seed: new[] { ++seed, 29UL, 71UL, 97UL },
                        opponentOpening: new DuelOpening(8000, 0, pain, deckMonster: phantom),
                        playerOpening: new DuelOpening(life, 7, 0)),
                        "Could not start the compulsory Nightmare Pain fixture.");
                    Require(seed <= 40, "Could not draw the compulsory Nightmare Pain fixture's opening.");
                } while (!new[] { GeminiElf, Foolish, monsterReborn }.All(code =>
                    duel.Players[duel.HumanPlayerIndex].hand.Any(card => card.code == code)) ||
                    duel.Players[duel.HumanPlayerIndex].hand.Any(card => card.code == blueEyes));

                Drive(duel, IsIdle);
                duel.SubmitResponseInt(7);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 0, GeminiElf);
                var idle = Drive(duel, IsIdle);
                byte player = idle.playerId;
                Require(duel.MainPhaseRequiresBattle && idle.canBp && !idle.canEp &&
                    !DuelCombat.HasCompulsoryReflectionLethal(duel, player) &&
                    DuelCombat.HasCompulsoryReflectionLethal(duel, player, 3000) == (life == 3000),
                    "Native Main Phase did not require the expected, currently survivable battle.");
                if (life == 3000)
                {
                    var bareSummon = new SelectableCardItem { code = GeminiElf, controller = player,
                        location = YgoConstants.LOCATION_HAND, sequence = 4 };
                    var idleWithSet = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, playerId = player, canBp = true };
                    idleWithSet.mSetable.Add(bareSummon);
                    Require(DuelTactics.ChooseDefensiveSet(duel, idleWithSet, bareSummon) == 0,
                        "A bare Normal Summon was preferred to its legal Set even though it made reflection lethal.");
                }

                SubmitIdle(duel, 5, Foolish);
                Drive(duel, IsIdle, blueEyes);
                SubmitIdle(duel, 5, monsterReborn);
                var position = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_POSITION, blueEyes);
                var master = TacticalAI.CreateMasterOpponent(null, null);
                int expected = (int)(life == 3000 ? YgoConstants.POS_FACEUP_DEFENSE : YgoConstants.POS_FACEUP_ATTACK);
                if (life == 3000)
                {
                    const BindingFlags privateFields = BindingFlags.Instance | BindingFlags.NonPublic;
                    var plan = (ComboSearch)typeof(TacticalAI).GetField("_comboSearch", privateFields).GetValue(master);
                    typeof(ComboSearch).GetField("_turn", privateFields).SetValue(plan, duel.TurnNumber);
                    var targets = (System.Collections.IList)typeof(ComboSearch).GetField("_selectedTargets", privateFields).GetValue(plan);
                    ulong fingerprint = ComboSearch.Fingerprint(duel, position);
                    targets.Add(Activator.CreateInstance(typeof(ComboSearch).GetNestedType("SelectionOverride", BindingFlags.NonPublic),
                        privateFields, null, new object[] { fingerprint, (int)YgoConstants.POS_FACEUP_ATTACK, 0 }, null));
                    Require(Read(master.ComputeResponse(duel, position)) == expected && targets.Count == 0,
                        "The unsafe cached Attack Position bypassed the compulsory reflection guard.");
                    typeof(ComboSearch).GetProperty(nameof(ComboSearch.ClearsBattleLethal), privateFields).SetValue(plan, true);
                    Require(Read(master.ComputeResponse(duel, position)) == expected,
                        "A plan that survived by choosing defense lost that default on the live prompt.");
                }
                Require(Read(master.ComputeResponse(duel, position)) == expected,
                    "The AI did not avoid exactly the additional lethal reflected damage.");

                var target = duel.Players[1 - player].mzone.Single(card => card?.code == phantom);
                var nightmarePain = duel.Players[1 - player].szone.Single(card => card?.code == pain);
                target.position = YgoConstants.POS_FACEUP_DEFENSE;
                Require(DuelTactics.ChooseCompulsoryReflectionPosition(duel, position) == null,
                    "The reflection guard assumed battle damage into a Defense Position Phantom.");
                target.position = YgoConstants.POS_FACEUP_ATTACK;
                nightmarePain.effectsDisabled = true;
                Require(DuelTactics.ChooseCompulsoryReflectionPosition(duel, position) == null,
                    "The reflection guard treated a disabled Nightmare Pain as active.");
                nightmarePain.effectsDisabled = false;

                duel.SubmitResponseInt(expected);
                Drive(duel, IsIdle);
                duel.SubmitResponseInt(6);
                var battle = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_BATTLECMD);
                Require(!battle.canEp && !battle.canM2 && battle.attackable.Count == (life == 3000 ? 1 : 2),
                    "The native forced battle still included the defender or excluded a legal attacker.");
                for (int step = 0; step < 14 && duel.ActivePrompt is { } prompt &&
                    duel.TurnNumber == 2 && duel.CurrentPhase is not (YgoConstants.PHASE_MAIN2 or YgoConstants.PHASE_END) &&
                    !duel.IsFinished; step++)
                    duel.SubmitResponse(master.ComputeResponse(duel, prompt));
                Require(!duel.IsFinished && duel.RetryCount == 0 &&
                    duel.Players[player].lp == life - (life == 3000 ? 1900 : 4900),
                    "The native compulsory reflection did not match the selected position and surviving LP.");
            }
        }

        private static void VerifyCompulsoryBattleWithdrawal()
        {
            const uint pain = 65261141, phantom = 80453041, blueEyes = 89631139, reborn = 83764718;
            using var duel = new DuelSession(recordPlanningReplay: true);
            var setup = new[] { Foolish, reborn, GeminiElf, blueEyes, blueEyes, blueEyes, blueEyes, blueEyes };
            Require(duel.StartNewDuel(setup, Empty, Deck(blueEyes), new[] { phantom },
                seed: new[] { 3UL, 23UL, 37UL, 67UL }, opponentOpening: new DuelOpening(8000, 0, pain, deckMonster: phantom),
                playerOpening: new DuelOpening(400, 5, 0)), "Could not start the two-attacker withdrawal.");
            Drive(duel, IsIdle);
            SubmitIdle(duel, 5, Foolish);
            Drive(duel, IsIdle, blueEyes);
            SubmitIdle(duel, 5, reborn);
            Drive(duel, p => p.messageType == YgoConstants.MSG_SELECT_POSITION, blueEyes);
            duel.SubmitResponseInt((int)YgoConstants.POS_FACEUP_ATTACK);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 0, GeminiElf);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            var master = TacticalAI.CreateMasterOpponent(null, null);
            for (int count = 2; count > 0; count--)
            {
                var main = Drive(duel, IsIdle);
                Require(main.canBp && !main.canEp && main.repositionable.Count == count &&
                    DuelCombat.HasCompulsoryReflectionLethal(duel, 0),
                    "Expected a mandatory losing battle with movable attackers.");
                int move = Read(master.ComputeWithoutSpeculation(duel, main));
                Require((move & 0xffff) == 2, $"Master entered a losing battle with {count} movable attackers. Command {move}.");
                duel.SubmitResponseInt(move);
            }
            var safe = Drive(duel, IsIdle);
            Require(safe.canEp && Read(master.ComputeWithoutSpeculation(duel, safe)) == 7 &&
                duel.Players[0].lp == 400 && duel.RetryCount == 0, "Master reopened the compulsory battle after withdrawing.");
        }

        private static void VerifyGeistgrinderAgainstYubel()
        {
            const uint pain = 65261141, spirit = 90829280, golem = 26913989, blueEyes = 89631139, reborn = 83764718;
            using var duel = new DuelSession(recordPlanningReplay: true);
            var setup = new[] { Foolish, reborn, pain, spirit, blueEyes, blueEyes, blueEyes, blueEyes };
            Require(duel.StartNewDuel(setup, Empty, Deck(blueEyes).Append(golem).ToArray(), Empty,
                seed: new[] { 3UL, 23UL, 37UL, 67UL }, opponentOpening: new DuelOpening(8000, 0, 0, deckMonster: golem)),
                "Could not start the Geistgrinder control.");
            Drive(duel, IsIdle);
            SubmitIdle(duel, 5, pain);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 5, Foolish);
            Drive(duel, IsIdle, spirit);
            SubmitIdle(duel, 5, reborn);
            Drive(duel, p => p.messageType == YgoConstants.MSG_SELECT_POSITION, spirit);
            duel.SubmitResponseInt((int)YgoConstants.POS_FACEUP_DEFENSE);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            var main = Drive(duel, IsIdle);
            int index = main.repositionable.FindIndex(c => c.code == golem);
            Require(main.playerId == 1 && main.canBp && !main.canEp && index >= 0 &&
                DuelCombat.ForcesReflectorTargets(duel.Players[0]), "Expected a forced battle against Spirit of Yubel.");

            var live = duel.Players[1].mzone.Single(c => c != null);
            var enchantment = duel.Players[0].szone.Single(c => c?.code == pain);
            live.effectsDisabled = true;
            Require(!DuelCombat.GivesForcedYubelHeal(live, duel.Players[0]), "Ignored a disabled Golem.");
            live.effectsDisabled = false;
            enchantment.effectsDisabled = true;
            Require(!DuelCombat.GivesForcedYubelHeal(live, duel.Players[0]), "An inactive Pain forced a Golem attack.");
            enchantment.effectsDisabled = false;
            using var control = duel.ReplayForPlanning(() => false);
            Require(control != null, "The forced Golem replay was unavailable.");
            control.SubmitResponseInt(6);
            var battle = Drive(control, p => p.messageType == YgoConstants.MSG_SELECT_BATTLECMD);
            var master = TacticalAI.CreateMasterOpponent(null, null);
            int forced = Read(master.ComputeResponse(control, battle));
            Require((forced & 0xffff) == 1, "An unavoidable attack still needs a legal answer.");
            control.SubmitResponseInt(forced);
            Drive(control, p => IsIdle(p) || p.messageType == YgoConstants.MSG_SELECT_BATTLECMD);
            Require(control.Players[0].lp == 11000 && control.RetryCount == 0,
                $"Geistgrinder's attack should give the Yubel player 3000 LP, got {control.Players[0].lp}.");

            master = TacticalAI.CreateMasterOpponent(null, null);
            int move = Read(master.ComputeResponse(duel, main));
            Require(move == (index << 16 | 2), $"Master allowed the avoidable Golem heal. Command {move}.");
            duel.SubmitResponseInt(move);
            var safe = Drive(duel, IsIdle);
            Require(safe.canEp && duel.Players[0].lp == 8000 && duel.RetryCount == 0 &&
                Read(master.ComputeResponse(duel, safe)) == 7, "The Golem failed to stay in Defense Position.");
            duel.SubmitResponseInt(7);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            var later = Drive(duel, IsIdle);
            Require(later.repositionable.Any(c => c.code == golem) && Read(master.ComputeResponse(duel, later)) == 7 &&
                duel.Players[0].lp == 8000 && duel.RetryCount == 0,
                "Master reopened the Golem attack on the next turn.");
        }

        private static void VerifyFirstAttackerAgainstLovingDefender()
        {
            const uint pain = 65261141, defender = 47172959, monsterReborn = 83764718;
            const uint blueEyes = 89631139, vennominon = 72677437;
            using var duel = new DuelSession(recordPlanningReplay: true);
            var setup = new[] { Foolish, monsterReborn, GeminiElf, blueEyes, vennominon, vennominon, blueEyes, blueEyes };
            Require(duel.StartNewDuel(setup, Empty, Deck(GeminiElf), new[] { defender },
                seed: new[] { 3UL, 23UL, 37UL, 67UL }, opponentOpening: new DuelOpening(8000, 0, pain, deckMonster: defender),
                playerOpening: new DuelOpening(1900, 5, 0)), "Could not start Loving Defender's damage fixture.");
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 2, defender);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            var opening = Drive(duel, IsIdle);
            var target = duel.Players[1].mzone.Single(c => c != null);
            Require(target.IsDefense && opening.canBp && opening.canEp &&
                DuelTactics.ChooseDefensiveSet(duel, opening, opening.summonable.First(c => c.code == GeminiElf)) != null,
                "The first attacker's summon can make battle compulsory even when End Phase is currently allowed.");
            target.effectsDisabled = true;
            Require(!DuelCombat.HasCompulsoryReflectionLethal(duel, 0, 1900),
                "A disabled Loving Defender in Defense Position does not inflict effect damage.");
            target.effectsDisabled = false;

            SubmitIdle(duel, 5, Foolish);
            Drive(duel, IsIdle, blueEyes);
            SubmitIdle(duel, 5, monsterReborn);
            var position = Drive(duel, p => p.messageType == YgoConstants.MSG_SELECT_POSITION, blueEyes);
            Require(DuelTactics.ChooseCompulsoryReflectionPosition(duel, position) == YgoConstants.POS_FACEUP_DEFENSE,
                "A first attacker was exposed to lethal effect damage during a forced Battle Phase.");
            duel.SubmitResponseInt((int)YgoConstants.POS_FACEUP_DEFENSE);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 3, GeminiElf);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            var main = Drive(duel, IsIdle);
            Require(main.canEp && main.canBp && main.repositionable.Any(c => c.code == blueEyes) &&
                main.summonable.Any(c => c.code == vennominon && DuelTactics.NeedsTributeProjection(duel, main, c)),
                "A Tribute into an unmeasured forced battle should need projection.");
            var master = TacticalAI.CreateMasterOpponent(null, null);
            int move = main.summonable.FindIndex(c => c.code == vennominon) << 16;
            int response = Read(master.ComputeComboResponse(duel, main, move));
            Require(response == 7 && duel.RetryCount == 0,
                $"An unverified Tribute or position change forced a losing battle. Command {response}.");
            using var risk = duel.ReplayForPlanning(() => false);
            Require(risk != null, "Could not replay the exposed attacker control.");
            SubmitIdle(risk, 2, blueEyes);
            var forced = Drive(risk, IsIdle);
            Require(!forced.canEp && forced.canBp, "The first attacker should remove the End Phase action.");
            risk.SubmitResponseInt(6);
            for (int step = 0; step < 20 && !risk.IsFinished; step++)
            {
                if (risk.ActivePrompt == null) risk.StepUntilPrompt();
                if (risk.ActivePrompt is not { } next) break;
                risk.SubmitResponse(master.ComputeResponse(risk, next));
            }
            Require(risk.IsFinished && risk.Winner == 1 && risk.TurnNumber == 5 && risk.RetryCount == 0,
                "The control did not reproduce lethal effect damage into a defending Loving Defender.");
        }

        private static void VerifyCompulsoryReflectionNormalSummon()
        {
            const uint pain = 65261141, phantom = 80453041, soprano = 62895219;
            using var duel = new DuelSession(recordPlanningReplay: true);
            var onlyOneExistingAttacker = Deck(soprano).Append(GeminiElf).ToArray();
            ulong seed = 16;
            do
            {
                Require(duel.StartNewDuel(onlyOneExistingAttacker, Empty, Deck(GeminiElf), new[] { phantom },
                    seed: new[] { ++seed, 29UL, 71UL, 97UL },
                    opponentOpening: new DuelOpening(8000, 0, pain, deckMonster: phantom),
                    playerOpening: new DuelOpening(3000, 5, 0)),
                    "Could not start the compulsory reflection Normal Summon fixture.");
                Require(seed <= 96, "Could not draw the compulsory reflection fixture's existing attacker.");
            } while (!duel.Players[duel.HumanPlayerIndex].hand.Any(card => card.code == GeminiElf));

            Drive(duel, IsIdle);
            SubmitIdle(duel, 0, GeminiElf);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            var prompt = Drive(duel, IsIdle);
            int normalIndex = prompt.summonable.FindIndex(card => card.code == soprano);
            Require(duel.TurnNumber == 3 && normalIndex >= 0 && prompt.canBp && !prompt.canEp &&
                ComboSearch.CanDevelopFromCard(CardDatabase.Get(soprano)),
                "Expected a development-tagged Normal Summon against compulsory Nightmare Pain.");
            var normal = prompt.summonable[normalIndex];
            int? setIndex = DuelTactics.ChooseDefensiveSet(duel, prompt, normal, followupUnproven: true);
            Require(setIndex is int safe && prompt.mSetable[safe].sequence == normal.sequence &&
                DuelTactics.ChooseDefensiveSet(duel, prompt, normal) == null,
                "Development tags overrode the lethal reflection guard or prevented proven follow-up.");

            var master = TacticalAI.CreateMasterOpponent(null, null);
            var options = master.ComboMainOptions(duel, prompt);
            Require(options.Contains(normalIndex << 16) && options.Contains((setIndex.Value << 16) | 3),
                "The planner lost the ordinary Normal Summon branch or the proven safe Set branch.");
            int choose = Read(master.ComputeWithoutSpeculation(duel, prompt));
            Require((choose & 0xffff) == 3 || choose == 6,
                "Master chose a bare Normal Summon that adds the final lethal reflected attack.");
            duel.SubmitResponseInt(choose);
            if ((choose & 0xffff) == 3)
            {
                Drive(duel, IsIdle);
                duel.SubmitResponseInt(6);
            }
            var battle = Drive(duel, next => next.messageType == YgoConstants.MSG_SELECT_BATTLECMD);
            Require(!battle.canM2 && !battle.canEp && battle.attackable.Count == 1 && battle.attackable[0].code == GeminiElf,
                "The protected Normal Summon added a second attacker to the compulsory battle.");
            for (int step = 0; step < 10 && duel.ActivePrompt is { } next && duel.TurnNumber == 3 &&
                duel.CurrentPhase is not (YgoConstants.PHASE_MAIN2 or YgoConstants.PHASE_END) && !duel.IsFinished; step++)
                duel.SubmitResponse(master.ComputeResponse(duel, next));
            Require(!duel.IsFinished && duel.RetryCount == 0 && duel.Players[prompt.playerId].lp == 1100,
                "The safe Normal Summon decision did not survive the compulsory battle.");
        }

        private static void VerifyBulletTrainAttackCosts()
        {
            const uint liebe = 26096328;
            using var duel = new DuelSession();
            typeof(DuelSession).GetProperty(nameof(DuelSession.TurnNumber)).SetValue(duel, 2);
            typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(duel, YgoConstants.PHASE_BATTLE_START);
            var player = duel.Players[0];
            var rival = duel.Players[1];
            player.mzone[0] = FieldMonster(DuelCombat.BulletTrain);
            player.mzone[1] = FieldMonster(liebe, 1);
            player.mzone[1].attack = 6000;
            rival.mzone[0] = FieldMonster(GeminiElf);
            rival.mzone[0].attack = 2500;
            rival.lp = 2000;

            var battle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_BATTLECMD, canEp = true };
            battle.attackable.Add(new SelectableCardItem { code = DuelCombat.BulletTrain, location = YgoConstants.LOCATION_MZONE });
            battle.attackable.Add(new SelectableCardItem { code = liebe, location = YgoConstants.LOCATION_MZONE, sequence = 1 });
            var master = new TacticalAI(null) { Difficulty = AIDifficulty.Master };
            Require(Read(master.ComputeResponse(duel, battle)) == ((1 << 16) | 1),
                "The AI chose Bullet Train's two-card attack cost when Liebe could win without paying it.");

            battle.attackable.RemoveAt(1);
            rival.mzone[0] = null;
            battle.attackable[0].directAttackable = true;
            Require(Read(master.ComputeResponse(duel, battle)) == 1, "Bullet Train did not declare a winning direct attack.");
            var cost = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_UNSELECT_CARD,
                finishable = true, cancelable = true, min = 0, max = 2, SelectionHint = DuelTactics.SendToGrave };
            cost.candidates.Add(new SelectableCardItem { code = Imperm, location = YgoConstants.LOCATION_SZONE });
            cost.candidates.Add(new SelectableCardItem { code = DuelTactics.CalledBy, location = YgoConstants.LOCATION_SZONE, sequence = 1 });
            var first = master.ComputeResponse(duel, cost);
            Require(first.Length == 8 && Read(first) == 1, "The AI canceled Bullet Train's attack before selecting its cost.");
            int selected = BitConverter.ToInt32(first, 4);
            cost.unselectCandidates.Add(cost.candidates[selected]);
            cost.candidates.RemoveAt(selected);
            var second = master.ComputeResponse(duel, cost);
            Require(second.Length == 8 && Read(second) == 1 && BitConverter.ToInt32(second, 4) == 0,
                "The AI canceled Bullet Train's attack after selecting only one card.");
        }

        private static void VerifyCompulsoryReflectionLinkRescue()
        {
            const uint pain = 65261141, phantom = 80453041, monsterReborn = 83764718, blueEyes = 89631139;
            const uint lan = 77637979;
            using var duel = new DuelSession(recordPlanningReplay: true);
            var setup = new[] { Foolish, monsterReborn, blueEyes, blueEyes, blueEyes }
                .Concat(Enumerable.Repeat(GeminiElf, 35)).ToArray();
            ulong seed = 16;
            do
            {
                Require(duel.StartNewDuel(setup, new[] { lan }, Deck(GeminiElf), new[] { phantom }, p0GoesFirst: false,
                    seed: new[] { ++seed, 29UL, 71UL, 97UL },
                    opponentOpening: new DuelOpening(8000, 0, pain, deckMonster: phantom),
                    playerOpening: new DuelOpening(3000, 7, 0)),
                    "Could not start the compulsory Link rescue fixture.");
                Require(seed <= 256, "Could not draw the compulsory Link rescue fixture's opening.");
            } while (!new[] { GeminiElf, Foolish, monsterReborn }.All(code =>
                duel.Players[duel.HumanPlayerIndex].hand.Any(card => card.code == code)) ||
                duel.Players[duel.HumanPlayerIndex].hand.Count(card => card.code == GeminiElf) < 2 ||
                duel.Players[duel.HumanPlayerIndex].hand.Any(card => card.code == blueEyes));

            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 3, GeminiElf);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 5, Foolish);
            Drive(duel, IsIdle, blueEyes);
            SubmitIdle(duel, 5, monsterReborn);
            Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_POSITION, blueEyes);
            duel.SubmitResponseInt((int)YgoConstants.POS_FACEUP_DEFENSE);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 0, GeminiElf);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 2, GeminiElf);

            var idle = Drive(duel, IsIdle);
            byte player = idle.playerId;
            var own = duel.Players[player];
            int summon = idle.spSummonable.FindIndex(card => card.code == lan);
            Require(idle.canBp && !idle.canEp && summon >= 0 && DuelCombat.HasCompulsoryReflectionLethal(duel, player),
                "The native fixture did not offer an alternative to lethal reflection.");

            var master = TacticalAI.CreateMasterOpponent(null, null);
            for (int slice = 0; !master.AdvanceComboPlanning(duel, idle); slice++)
                Require(slice < 128, "The compulsory battle planning worker did not finish.");
            var response = master.ComputeResponse(duel, idle);
            Require(Read(response) == ((summon << 16) | 1), "The AI failed to plan the survivable Link Summon.");

            duel.SubmitResponse(response);
            for (int step = 0; step < 42 && duel.TurnNumber == 4 &&
                duel.CurrentPhase is not (YgoConstants.PHASE_MAIN2 or YgoConstants.PHASE_END) && !duel.IsFinished; step++)
            {
                if (duel.ActivePrompt is { } prompt)
                    duel.SubmitResponse(prompt.playerId == player ? master.ComputeResponse(duel, prompt) : BitConverter.GetBytes(-1));
                else duel.StepUntilPrompt();
            }

            Require(!duel.IsFinished && duel.RetryCount == 0 && own.lp == 1800 && duel.CurrentPhase == YgoConstants.PHASE_MAIN2 &&
                own.mzone.Any(card => card?.code == blueEyes && card.IsDefense) &&
                own.mzone.All(card => card?.code != GeminiElf),
                $"The native Link rescue stopped at turn {duel.TurnNumber}, phase {duel.CurrentPhase}, LP {own.lp}, " +
                $"retries {duel.RetryCount}, field {string.Join(',', own.mzone.Where(card => card != null).Select(card => $"{card.code}/{card.position}"))}.");
        }

        private static void VerifyCompulsoryReflectionRemoval()
        {
            const uint pain = 65261141, phantom = 80453041, nobleAngel = 37683441, tourGuide = 10802915;
            using var duel = new DuelSession();
            typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(duel, YgoConstants.PHASE_MAIN1);
            typeof(DuelSession).GetProperty(nameof(DuelSession.MainPhaseRequiresBattle), BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(duel, true);
            var own = duel.Players[0];
            var rival = duel.Players[1];
            own.lp = 3000;
            own.mzone[0] = FieldMonster(GeminiElf);
            own.mzone[1] = FieldMonster(GeminiElf, 1);
            rival.szone[2] = new LiveCardState { code = pain, position = YgoConstants.POS_FACEUP_ATTACK };
            rival.mzone[5] = FieldMonster(phantom, 5);
            var removal = new ChainLinkInfo { code = nobleAngel, triggerPlayer = 0 };
            duel.CurrentChain.Add(removal);

            var target = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, SelectionHint = DuelTactics.Destroy, min = 1, max = 1 };
            target.candidates.Add(new SelectableCardItem { code = tourGuide, controller = 1, location = YgoConstants.LOCATION_MZONE });
            target.candidates.Add(new SelectableCardItem { code = pain, controller = 1, location = YgoConstants.LOCATION_SZONE, sequence = 2 });
            Require(DuelCombat.ChooseCompulsoryReflectionRemoval(duel, target) == 1,
                "The AI left the continuous Spell that made the entire battle lethal.");

            var forcedBattle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_BATTLECMD };
            forcedBattle.attackable.Add(new SelectableCardItem { sequence = 0 });
            forcedBattle.attackable.Add(new SelectableCardItem { sequence = 1 });
            Require(DuelCombat.IsLethalCompulsoryBattlePrompt(duel, forcedBattle),
                "The two native mandatory attackers would lose to the visible reflector.");
            forcedBattle.canM2 = true;
            Require(!DuelCombat.IsLethalCompulsoryBattlePrompt(duel, forcedBattle),
                "The planner ignored the engine's legal exit from battle.");

            removal.PublicTargets = new[] { (Controller: (byte)1, Location: YgoConstants.LOCATION_SZONE, Sequence: 2u) };
            var chain = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CHAIN, playerId = 1 };
            var response = new SelectableCardItem { code = phantom, controller = 1, location = YgoConstants.LOCATION_MZONE, sequence = 5 };
            Require(DuelCombat.IsOptionalPhantomAgainstPainRemoval(duel, chain, 0, response),
                "The optional counter would Tribute the only forced target.");
            chain.forced = true;
            Require(!DuelCombat.IsOptionalPhantomAgainstPainRemoval(duel, chain, 0, response),
                "A compulsory response was mistaken for a speculative pass.");
            chain.forced = false;
            rival.mzone[4] = FieldMonster(phantom, 4);
            Require(!DuelCombat.IsOptionalPhantomAgainstPainRemoval(duel, chain, 0, response),
                "Another forced target would still remain after the counter's cost.");
            own.lp = 4000;
            Require(DuelCombat.ChooseCompulsoryReflectionRemoval(duel, target) == null,
                "A survivable battle displaced ordinary removal targeting.");
        }

        private static void VerifyGuardedBattleFusion()
        {
            const uint favoriteWingman = 13243124, littleKnight = 29301450, wakeUp = 32828466;
            using var duel = new DuelSession();
            var own = duel.Players[0];
            own.mzone[0] = FieldMonster(favoriteWingman);
            own.mzone[1] = FieldMonster(littleKnight, 1);
            own.extra.Add(new LiveCardState { code = wakeUp, location = YgoConstants.LOCATION_EXTRA });
            var battle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_BATTLECMD, canEp = true };
            battle.activatable.Add(new SelectableCardItem { code = favoriteWingman, location = YgoConstants.LOCATION_MZONE,
                description = ((ulong)favoriteWingman << 20) | 1 });
            Require(DuelAiPolicy.NeedsAceFusionProjection(own, battle.activatable[0]),
                "The battle Fusion did not identify the established field materials at risk.");
            var master = new TacticalAI(null, searchCombos: true) { Difficulty = AIDifficulty.Master };
            Require(Read(master.ComputeResponse(duel, battle)) == 3,
                "The AI activated a battle Fusion without proving the established ace investment.");
        }

        private static void VerifyBlindTributeAndNegation()
        {
            const uint gabrion = 6616912, metaion = 74530899, michion = 7733560, silvia = 38511382;
            using var duel = new DuelSession();
            for (uint zone = 0; zone < 2; zone++)
            {
                var monster = FieldMonster(zone == 0 ? gabrion : metaion, zone);
                monster.attack = 4000;
                duel.Players[0].mzone[zone] = monster;
            }
            var idle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, canEp = true };
            var tribute = new SelectableCardItem { code = michion, location = YgoConstants.LOCATION_HAND };
            idle.summonable.Add(tribute);
            idle.mSetable.Add(tribute);
            Require(DuelTactics.NeedsTributeProjection(duel, idle, tribute),
                "High-ATK monsters with zero DEF were treated as disposable tribute material.");
            var master = new TacticalAI(null) { Difficulty = AIDifficulty.Master };
            Require(Read(master.ComputeResponse(duel, idle)) == 7,
                "Master accepted an unproven two-ace tribute or Set.");

            var battle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_BATTLECMD, canEp = true };
            var effect = new SelectableCardItem { code = silvia, location = YgoConstants.LOCATION_SZONE,
                description = (ulong)silvia << 20 };
            battle.activatable.Add(effect);
            Require(!DuelTactics.CanActivate(duel, battle, effect) && Read(master.ComputeResponse(duel, battle)) == 3,
                "Silvia paid its cost to negate an allied card on an empty opposing field.");
            duel.Players[1].mzone[0] = FieldMonster(Baronne);
            Require(DuelTactics.CanActivate(duel, battle, effect), "Silvia refused to disable a live opposing effect.");
        }

        private static void VerifyRecoveryWithEqualAttackers()
        {
            const uint blueEyes = 89631139, skullServant = 32274490;
            using var duel = new DuelSession();
            var own = duel.Players[0];
            own.mzone[0] = FieldMonster(blueEyes);
            duel.Players[1].mzone[0] = FieldMonster(GeminiElf);
            var held = new ComboSearch.Position(duel, 0, canBattle: false);
            own.mzone[1] = FieldMonster(skullServant, 1);
            Require(!new ComboSearch.Position(duel, 0, canBattle: false).ImprovesOn(held),
                "An extra body too weak to defeat the public blocker counted as recovery.");
            own.mzone[1] = FieldMonster(blueEyes, 1);
            Require(new ComboSearch.Position(duel, 0, canBattle: false).ImprovesOn(held),
                "Restoring a second attacker was rejected because the highest ATK had not changed.");
        }

        private static void VerifyNativeCharacterTie()
        {
            const uint emergencyCall = 213326;
            using var duel = YgoProjectBuilder.StartSeedMatching("Duelist opening priority",
                Deck(Reinforcement, emergencyCall, Stratos), Empty, Deck(GeminiElf), Empty, true,
                d => d.Players[0].hand.Any(c => c.code == Reinforcement) &&
                     d.Players[0].hand.Any(c => c.code == emergencyCall) &&
                     d.Players[0].hand.All(c => c.code != Stratos) &&
                     Drive(d, IsIdle).activatable.FirstOrDefault()?.code == Reinforcement);
            var prompt = Drive(duel, IsIdle);
            var policy = DuelAiPolicy.LoadIncluded();
            var links = LinkComboPolicy.LoadIncluded();
            int Choose(int id)
            {
                duel.SetAiProfiles(new PresetDeckInfo { charId = id }, null);
                return Read(TacticalAI.CreateMasterOpponent(policy, links).ComputeWithoutSpeculation(duel, prompt));
            }
            int neutral = Choose(0);
            Require((neutral & 0xffff) == 5 && prompt.activatable[neutral >> 16].code == Reinforcement,
                "The generic search control no longer has equivalent first and second choices.");
            int choice = Choose(119);
            Require((choice & 0xffff) == 5 && prompt.activatable[choice >> 16].code == emergencyCall,
                "Master did not use Judai's search preference in the shipped no-search fallback.");
            duel.SubmitResponseInt(choice);
            Drive(duel, IsIdle, Stratos);
            Require(duel.RetryCount == 0 && duel.Players[0].hand.Any(c => c.code == Stratos),
                "Judai's chosen opening did not resolve as a valid HERO search.");
        }

        private static void VerifyDuelRecap()
        {
            using var duel = new DuelSession();
            duel.PreparePlayerIndices(false);
            var review = new UI.DuelRecap(duel, 79856792);
            Require(review.Focus(false) == -1, "An empty duel has no review turn.");
            review.Begin(1, 0);
            var turn = review.Turns.Single();
            var move = new CardMoveEvent { code = 79856792, fromLoc = YgoConstants.LOCATION_HAND,
                toCon = 0, toLoc = YgoConstants.LOCATION_MZONE, toPos = YgoConstants.POS_FACEDOWN_DEFENSE };
            review.Move(move);
            Require(!turn.MyTurn && turn.Rival.Highlight == 0, "A hidden ace leaked into the recap.");
            move.fromLoc = YgoConstants.LOCATION_MZONE;
            move.fromPos = move.toPos;
            move.toPos = YgoConstants.POS_FACEUP_ATTACK;
            review.Move(move);
            move.fromPos = move.toPos;
            move.toPos = YgoConstants.POS_FACEUP_DEFENSE;
            review.Move(move);
            move.fromCon = 1;
            move.fromPos = YgoConstants.POS_FACEDOWN_DEFENSE;
            review.Move(move);
            Require(turn.Rival.Arrivals == 1 && turn.Rival.Ace, "Face-up attack changes or transfers counted as new arrivals.");
            move.fromLoc = YgoConstants.LOCATION_HAND;
            move.fromCon = 0;
            move.code = GeminiElf;
            review.Move(move);
            Require(turn.Rival.Ace && turn.Rival.Highlight == 79856792 && turn.Rival.Arrivals == 2,
                "Public ace was displaced or assigned to the wrong side.");
            turn.Mine.Life(-2000, LifePointChangeKind.Payment);
            turn.Mine.Life(-4000, LifePointChangeKind.Adjustment);
            turn.Mine.Life(500, LifePointChangeKind.Recovery);
            turn.Rival.Life(-500, LifePointChangeKind.EffectDamage);
            review.Begin(2, 1);
            review.Turns[1].Mine.Life(-800, LifePointChangeKind.BattleDamage);
            Require(turn.Mine.Damage == 0 && turn.Mine.Cost == 2000 && turn.Mine.Heal == 500 &&
                turn.Rival.Effect == 500 && review.Turns[1].Mine.Battle == 800 && review.Turns[1].MyTurn &&
                review.Focus(false) == 1 && review.Focus(true) == 0, "Review confused costs, healing, damage or seats.");
            Debug.Log("[MATCHUP] Turn review keeps public aces, separates LP costs and selects the losing seat.");
        }

        private static void VerifyFirewallOpening()
        {
            var database = JsonUtility.FromJson<OpponentsDbWrapper>(File.ReadAllText(
                Path.Combine(Application.streamingAssetsPath, "opponents_db.json")));
            var preset = database.decks.Single(deck => deck.id == 51431);
            VerifyFirewallHand(preset, 38, false, true);
            VerifyFirewallHand(preset, 430, true, false);
            VerifyFirewallHand(preset, 642, true, true);
        }

        private static void VerifyFirewallHand(PresetDeckInfo preset, ulong seed, bool hasDefenser, bool hasSecretary)
        {
            const uint mining = 57160136, dotscaper = 18789533, defender = 20455229, guardian = 86605184,
                secretary = 63528891, tempest = LinkComboPolicy.NeoTempest;
            using var duel = new DuelSession(recordPlanningReplay: true);
            var main = preset.main.ToArray();
            var extra = preset.extra;
            bool tight = hasDefenser && hasSecretary;
            if (tight)
            {
                // Stress the last Guardian with a single deck copy and no Linguriboh.
                main[Array.IndexOf(main, guardian)] = GeminiElf;
                extra = extra.Where(c => c != 24842059).ToArray();
            }
            bool Open(uint[] options) => duel.StartNewDuel(Deck(GeminiElf), Empty, main, options, p0GoesFirst: false,
                seed: new[] { seed, 29UL, 71UL, 97UL });
            if (tight)
            {
                Require(Open(extra.Where(c => c != 58036229).ToArray()), "Missing-Link fixture failed.");
                duel.SetAiProfiles(null, preset);
                Require(LinkComboPolicy.PrepareFirewall(duel, Drive(duel, IsIdle), (_, _) => true) == null,
                    "Spent Mining for a route missing its Link-3.");
            }
            Require(Open(extra), "Cannot start Firewall opening.");
            var own = duel.Players[0];
            var prompt = Drive(duel, IsIdle);
            Require(own.hand.Any(c => c.code == mining) && own.hand.Any(c => c.code == dotscaper) &&
                own.hand.Any(c => c.code == defender) == hasDefenser && own.hand.Any(c => c.code == secretary) == hasSecretary &&
                (!tight || duel.CountOwnDeckCopies(0, guardian) == 1), $"Firewall test hand changed at seed {seed}.");
            Require(LinkComboPolicy.PrepareFirewall(duel, prompt, (_, _) => true) == null,
                "A player with no Firewall plan was committed to Cyberse.");
            duel.SetAiProfiles(null, preset);
            Require(LinkComboPolicy.PrepareFirewall(duel, prompt, (_, c) => c.code != mining) == null,
                "The opening bypassed a restricted activation.");
            var ai = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
            var route = new List<uint>();
            bool done = false;
            for (int step = 0; step < 140 && !duel.IsFinished && duel.TurnNumber <= 1 && duel.RetryCount == 0; step++)
            {
                var p = duel.ActivePrompt;
                if (p == null) { duel.StepUntilPrompt(); continue; }
                var response = ai.ComputeResponse(duel, p);
                if (p.messageType == YgoConstants.MSG_SELECT_IDLECMD)
                {
                    int action = Read(response), index = action >> 16, cmd = action & 65535;
                    if (cmd == 7) done = true;
                    route.Add(cmd == 0 ? p.summonable[index].code : cmd == 1 ? p.spSummonable[index].code :
                        cmd == 5 ? p.activatable[index].code : 0);
                }
                duel.SubmitResponse(response);
            }
            Require(done && duel.TurnNumber == 2 && duel.RetryCount == 0 && route.FirstOrDefault() == mining && route.Contains(defender) &&
                route.Contains(58036229) && route.Contains(secretary) && own.mzone.Any(c => c is
                    { code: tempest, IsFaceUp: true, attack: >= 5500 }),
                $"Mining did not turn Dotscaper, Defenser, Guardian and Secretary into a live Neo Tempest. {string.Join(",", route)}");
            Debug.Log($"[FIREWALL] Seed {seed} handed over to turn 2 with Neo Tempest at 5500 ATK. {string.Join(",", route)}");
        }

        private static void VerifyFollowUpCosts()
        {
            const uint winds = 15177750, close = 2339825;
            using var duel = new DuelSession();
            var own = duel.Players[0];
            own.lp = duel.Players[1].lp = 8000;
            own.deckCount = 17;
            var response = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CHAIN };
            var send = Effect(winds, 1, YgoConstants.LOCATION_SZONE);
            var recycle = Effect(winds, 2, YgoConstants.LOCATION_SZONE);
            var revive = Effect(winds, 3, YgoConstants.LOCATION_SZONE);
            response.candidates.AddRange(new[] { send, recycle, revive });
            own.szone[0] = FieldMonster(winds);
            own.mzone[0] = FieldMonster(73167098);
            own.grave.Add(FieldMonster(79656239));
            bool Allows(SelectableCardItem c) => DuelTactics.CanActivate(duel, response, c);
            Require(!Allows(send) && Allows(recycle) && !Allows(revive), "Winds spent Magnolia or the LP lead.");
            own.mzone[0] = null;
            own.hand.Add(FieldMonster(29177818));
            Require(!Allows(send) && !Allows(recycle) && Allows(revive), "Winds traded away the last defender.");
            own.lp = 1500;
            duel.Players[1].mzone[0] = FieldMonster(DuelTactics.VolcanicEmperor);
            Require(!Allows(revive) && Allows(recycle), "Winds paid into lethal burn.");
            own.lp = 8000;
            own.deckCount = 1;
            Require(!Allows(revive) && Allows(recycle), "Winds ignored deck exhaustion.");
            own.mzone[0] = FieldMonster(73167098);
            own.mzone[1] = FieldMonster(29177818, 1);
            response.candidates.Clear();
            response.candidates.Add(send);
            own.mzone[1].type |= YgoConstants.TYPE_TOKEN;
            Require(!Allows(send), "A Plant token exposed Magnolia as the only payable cost.");
            own.mzone[0] = FieldMonster(GeminiElf);
            Require(!Allows(send), "A token could not actually reach the Graveyard.");
            own.mzone[1].type = YgoConstants.TYPE_PENDULUM | YgoConstants.TYPE_MONSTER;
            Require(!Allows(send), "A field Pendulum was treated as a cost sent to the Graveyard.");
            own.mzone[1] = FieldMonster(29177818, 1);
            Require(Allows(send), "Winds rejected a usable spare Plant.");
            own.mzone[0] = FieldMonster(73167098);
            var cost = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, min = 1, max = 1,
                SelectionHint = DuelTactics.SendToGrave };
            cost.candidates.Add(new SelectableCardItem { code = 73167098, location = YgoConstants.LOCATION_MZONE });
            cost.candidates.Add(new SelectableCardItem { code = 29177818, location = YgoConstants.LOCATION_MZONE, sequence = 1 });
            Require(DuelTactics.WindsCost(duel, cost, winds) == 1 && DuelTactics.WindsCost(duel, cost, 0) == null,
                "Winds did not distinguish a spare plant from a boss.");
            own.mzone[0] = own.mzone[1] = null;
            own.lp = 1000;
            own.deckCount = 8;
            own.grave.Clear();
            typeof(DuelSession).GetProperty(nameof(DuelSession.HasActiveAttack)).SetValue(duel, true);
            duel.AttackerCon = 1;
            duel.AttackerLoc = YgoConstants.LOCATION_MZONE;
            duel.TargetLoc = 0;
            var attacker = duel.Players[1].mzone[0] = FieldMonster(GeminiElf);
            attacker.attack = 1200;
            cost.candidates.Clear();
            cost.candidates.Add(new SelectableCardItem { code = 29177818, location = YgoConstants.LOCATION_HAND });
            Require(Allows(send) && DuelTactics.WindsCost(duel, cost, winds) == 0, "A hand Plant could save 300 LP.");
            response.candidates.Add(recycle);
            Require(!Allows(send) && Allows(recycle), "Winds wasted a hand card despite free healing.");
            response.candidates.Remove(recycle);
            attacker.attack = 1500;
            Require(!Allows(send), "Healing to exactly the incoming damage does not save the player.");
            attacker.attack = 999;
            Require(!Allows(send), "Winds spent the last hand Plant on a nonlethal attack.");

            using var tg = new DuelSession();
            typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(tg, YgoConstants.PHASE_MAIN1);
            typeof(DuelSession).GetProperty(nameof(DuelSession.TurnPlayer)).SetValue(tg, 0);
            tg.SetAiAces(0, 0, 3, 3);
            var field = tg.Players[0];
            field.szone[0] = FieldMonster(54573517);
            tg.CurrentChain.Add(new ChainLinkInfo { triggerPlayer = 0, code = 28189908, triggerLoc = YgoConstants.LOCATION_SZONE });
            var discard = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, min = 1, max = 1,
                SelectionHint = DuelTactics.Discard };
            foreach (uint code in new uint[] { close, 48633301, 14878871 })
            {
                field.hand.Add(FieldMonster(code));
                discard.candidates.Add(new SelectableCardItem { code = code, location = YgoConstants.LOCATION_HAND });
            }
            Require(DuelistPlan.LimiterDiscard(tg, discard) == 2, "Lost the only Close or the free extender.");
            field.szone[0].effectsDisabled = true;
            Require(DuelistPlan.LimiterDiscard(tg, discard) == null, "Disabled All Clear enabled Close.");
            field.szone[0].effectsDisabled = false;
            field.hand.Add(FieldMonster(close));
            Require(DuelistPlan.LimiterDiscard(tg, discard) == null, "A duplicate Close was protected unnecessarily.");
            Debug.Log("[FOLLOW-UP] Blessed Winds conserved the last plant and reserved safe revival. Limiter preserved a live Close.");
        }

        private static void VerifyFirewallInteractions()
        {
            using var duel = new DuelSession();
            var own = duel.Players[1];
            var boss = own.mzone[0] = FieldMonster(LinkComboPolicy.Darkfluid);
            bool Ready() => DuelAiPolicy.HasReadyMonsterInteraction(duel, 1, boss, CardDatabase.Get(boss.code), false);
            var answer = new DuelPrompt { playerId = 1, messageType = YgoConstants.MSG_SELECT_CHAIN };
            var negate = Effect(boss.code, 1, YgoConstants.LOCATION_MZONE);
            negate.controller = 1;
            answer.candidates.Add(negate);
            duel.CurrentChain.Add(new ChainLinkInfo { code = Stratos, triggerPlayer = 0, triggerLoc = YgoConstants.LOCATION_MZONE });
            boss.Counters = new (ushort, ushort)[] { (0x147, 1) };
            Require(!Ready() && DuelTactics.FindPublicPlanningNegate(duel, answer, 0) < 0,
                "An unrelated counter enabled Darkfluid.");
            boss.Counters = new (ushort, ushort)[] { (0x14c, 1) };
            Require(Ready() && DuelTactics.FindPublicPlanningNegate(duel, answer, 0) == 0, "Darkfluid could not negate.");
            var used = new HashSet<(uint, uint, ulong)> { (boss.code, 0, negate.description) };
            Require(DuelTactics.FindPublicPlanningNegate(duel, answer, 0, used) == 0, "Unused second counter was ignored.");
            boss.Counters = Array.Empty<(ushort, ushort)>();
            Require(DuelTactics.FindPublicPlanningNegate(duel, answer, 0, used) < 0, "Empty Darkfluid could negate twice.");
            boss = own.mzone[0] = FieldMonster(LinkComboPolicy.Singularity);
            own.mzone[1] = FieldMonster(16926971, 1);
            own.mzone[1].position = YgoConstants.POS_FACEDOWN_DEFENSE;
            own.grave.Add(FieldMonster(58036229));
            own.grave.Add(FieldMonster(39996157));
            Require(!Ready(), "Singularity counted a hidden Synchro, a Link or a Ritual Spell.");
            own.mzone[1].position = YgoConstants.POS_FACEUP_ATTACK;
            Require(Ready(), "Singularity ignored a public Synchro.");
            own.mzone[1] = null;
            own.grave.Add(FieldMonster(21065189));
            Require(Ready(), "Singularity ignored an Xyz in the Graveyard.");
            Debug.Log("[FIREWALL] Public counters, concealed Synchro, Ritual Spell and Xyz readiness passed.");
        }

        private static void VerifyPilotPreparations()
        {
            void Check(int pilot, uint setup, uint other, uint[] cards, uint[] extra)
            {
                using var duel = new DuelSession(recordPlanningReplay: true);
                OpenGxAiFixture(duel, Deck(cards), extra, 8000, 0,
                    f => f.hand.Any(c => c.code == setup) && f.hand.Any(c => c.code == other) &&
                        (pilot != 111 || f.hand.All(c => c.code != 6172122)));
                Drive(duel, IsIdle);
                var prompt = duel.ActivePrompt;
                int index = prompt.activatable.FindIndex(item => item.code == setup);
                Require(index >= 0 && prompt.activatable.Any(item => item.code == other),
                    $"Missing native opening choices for pilot {pilot}.");
                Require(DuelistPlan.PrepareOpening(duel, prompt, (_, _) => true) == null, "Unrelated pilot inherited a route.");
                duel.SetAiProfiles(null, new PresetDeckInfo { charId = pilot, sigCard = extra[0] });
                Require(DuelistPlan.PrepareOpening(duel, prompt, (_, _) => true) == (index << 16 | 5) &&
                    DuelistPlan.PrepareOpening(duel, prompt, (_, c) => c.code != setup) == null &&
                    DuelistPlan.PrepareOpening(duel, prompt, (_, c) => c.code != other) == null,
                    $"Wrong order or skipped a safety guard for pilot {pilot}.");
                SubmitIdle(duel, 5, setup);
                Require(duel.RetryCount == 0, "Native opening rejected.");
                if (pilot != 111) return;
                foreach (uint expected in new uint[] { 27657173, 6172122 })
                {
                    var choice = Drive(duel, p => p.messageType == YgoConstants.MSG_SELECT_CARD);
                    int selection = DuelistPlan.InsightChoice(duel, choice) ?? -1;
                    Require(selection >= 0 && choice.candidates[selection].code == expected,
                        $"Insight did not preserve fusion materials for {expected}, hint={choice.SelectionHint}.");
                    if (expected == 27657173)
                        Require(choice.candidates[selection].location == YgoConstants.LOCATION_DECK,
                            "Spent a Black Meteor in hand despite an equivalent copy in the deck.");
                    duel.SubmitResponse(DuelSession.PackCardSelection(selection));
                }
                var ready = Drive(duel, IsIdle);
                Require(duel.RetryCount == 0 && ready.activatable.Any(item => item.code == 6172122),
                    "The Red-Eyes line committed an incompatible summon before the fusion spell.");
            }

            Check(3, 54573517, 28189908, new uint[] { 54573517, 28189908, 77392987, 11234702, 1315120 },
                new uint[] { 97836203 });
            Check(111, 92353449, 27657173, new uint[] { 92353449, 27657173, 74677422, 64271667, 6556909, 6172122 },
                new uint[] { 30086349 });
            // Each normal summon is still legal when the only available Insight cost would
            // break the fusion. A second Black Meteor, by contrast, can pay and leave a material.
            foreach (int copies in new[] { 1, 2 })
            {
                using var duel = new DuelSession(recordPlanningReplay: true);
                var sample = Deck(92353449, GeminiElf, GeminiElf, GeminiElf);
                sample[1] = 74677422;
                sample[2] = 6172122;
                sample[3] = 27657173;
                if (copies > 1) sample[5] = 27657173;
                OpenGxAiFixture(duel, sample, new uint[] { 30086349 }, 8000, 0,
                    f => f.hand.Count(c => c.code == 27657173) == 1 && f.hand.Any(c => c.code == 92353449) &&
                        !f.hand.Any(c => c.code == 6172122));
                duel.SetAiProfiles(null, new PresetDeckInfo { charId = 111, sigCard = 30086349 });
                var prompt = Drive(duel, IsIdle);
                Require(prompt.activatable.Any(c => c.code == 27657173) && prompt.activatable.Any(c => c.code == 92353449) &&
                    DuelistPlan.PrepareOpening(duel, prompt, (_, _) => true).HasValue == (copies > 1),
                    $"Insight spent its sole material or ignored an extra one, copies={copies}.");
                if (copies == 1) continue;
                SubmitIdle(duel, 5, 92353449);
                var cost = Drive(duel, p => p.messageType == YgoConstants.MSG_SELECT_CARD);
                int slot = DuelistPlan.InsightChoice(duel, cost) ?? -1;
                Require(slot >= 0 && cost.candidates[slot].code == 27657173 &&
                    cost.candidates[slot].location == YgoConstants.LOCATION_DECK, "Did not preserve one Meteor for fusion.");
            }
            Debug.Log("[MATCHUP] Native All Clear before Limiter and Insight before Meteor passed.");
        }

        private static void VerifyDuelistPlans()
        {
            using var duel = new DuelSession();
            using var before = new DuelSession();
            var own = duel.Players[0];
            void Assign(int id) => duel.SetAiProfiles(new PresetDeckInfo { charId = id }, null);
            bool Established() => DuelistPlan.Established(before, duel, 0);

            foreach (var (id, code) in new (int, uint)[]
                { (119, 213326), (137, 60600126), (107, 96729612), (136, 62318994), (35, 96363153),
                  (16, 23008320), (1, 48686504), (10, 91351370), (19, 99177923), (3200, 56209279),
                  (120, 9334391), (109, 52947044), (111, 92353449), (3, 77392987), (32, 19642774),
                  (143, 16188701), (181, 91953000) })
            {
                Assign(id);
                Require(DuelistPlan.Prefers(duel, 0, code) && !DuelistPlan.Prefers(duel, 1, code) &&
                    !DuelistPlan.Prefers(duel, 0, GeminiElf), $"Wrong opening preference for character {id}.");
            }
            var prompt = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, playerId = 0, canEp = true };
            foreach (uint code in new uint[] { Reinforcement, 213326 })
                prompt.activatable.Add(new SelectableCardItem { code = code, location = YgoConstants.LOCATION_HAND });
            var policy = new DuelAiPolicy(DuelAiPolicy.InitialWeights(), DuelAiPolicy.Decisions.Both);
            Assign(119);
            Require(policy.ChooseMainAction(duel, prompt, false, false, (_, _) => true) == 5 &&
                policy.ChooseMainAction(duel, prompt, false, false, (_, _) => true, useCharacter: true) == ((1 << 16) | 5) &&
                policy.ChooseMainAction(duel, prompt, false, false, (_, item) => item.code != 213326, useCharacter: true) == 5,
                "A duelist preference was ignored at a tie or overrode the legal-action filter.");
            own.mzone[0] = FieldMonster(22908820);
            Require(!Established(), "A lone HERO incorrectly counted as a follow-up.");
            own.hand.Add(new LiveCardState { code = 45906428 });
            Require(Established(), "A HERO Fusion with Miracle Fusion was not recognized.");
            Assign(137);
            own.mzone[0] = FieldMonster(74157028);
            Require(Established(), "Cyber Twin was not recognized.");
            Assign(107);
            own.mzone[0] = FieldMonster(78316184);
            own.grave.Add(new LiveCardState { code = DuelAiPolicy.MachineAngelRitual });
            Require(Established(), "A protected ritual monster was not recognized.");
            Assign(136);
            own.mzone[0] = FieldMonster(80453041);
            own.szone[2] = new LiveCardState { code = 65261141, position = YgoConstants.POS_FACEUP_ATTACK };
            Require(Established(), "Nightmare Pain with a Yubel monster was not recognized.");
            own.szone[2].effectsDisabled = true;
            Require(!Established(), "Disabled Nightmare Pain still earned a preference.");
            Assign(35);
            own.mzone[0] = FieldMonster(44508094);
            own.hand[0].code = 63977008;
            Require(Established(), "Synchro with a follow-up was not recognized.");
            Assign(16);
            own.mzone[0] = FieldMonster(9753964);
            Require(Established(), "Red Dragon Archfiend Abyss was not recognized.");
            Assign(1);
            before.Players[0].hand.Add(new LiveCardState { code = 48686504 });
            before.Players[1].mzone[0] = FieldMonster(GeminiElf);
            before.Players[1].mzone[1] = FieldMonster(GeminiElf, 1);
            Require(Established(), "A profitable reset with follow-up was not recognized.");
            own.mzone[0] = null;
            Require(!Established(), "A reset that left the board empty earned a preference.");
            Assign(10);
            own.mzone[0] = FieldMonster(2009101);
            own.mzone[1] = FieldMonster(49003716, 1);
            Require(Established(), "Blackwing pressure was not recognized.");
            Assign(19);
            own.hand.Clear();
            Require(!Established(), "An empty hand with no Infernity payoff earned a preference.");
            own.mzone[0] = FieldMonster(99177923);
            own.szone[0] = new LiveCardState { code = 9059700, position = YgoConstants.POS_FACEDOWN_DEFENSE };
            Require(Established(), "A live Infernity Barrier was not recognized.");
            Assign(3200);
            own.mzone[0] = FieldMonster(46263076);
            Require(!Established(), "An unsupported Earthbound Immortal earned a preference.");
            own.szone[YgoConstants.FIELD_ZONE_SEQUENCE] = new LiveCardState { code = 44710391, position = YgoConstants.POS_FACEUP_ATTACK };
            Require(Established(), "A field-supported Earthbound Immortal was not recognized.");
            Assign(120);
            own.mzone[0] = FieldMonster(71620241);
            own.mzone[1] = FieldMonster(72843899, 1);
            own.szone[0] = FieldMonster(83575471);
            Require(!Established() && !DuelistPlan.Prefers(duel, 0, 71620241), "Unsupported Crystal Beasts earned a preference.");
            own.szone[YgoConstants.FIELD_ZONE_SEQUENCE] = FieldMonster(12644061);
            Require(Established() && DuelistPlan.Prefers(duel, 0, 71620241), "Johann did not recognize a supported swarm.");
            own.szone[0] = FieldMonster(71620241);
            Require(!Established(), "Repeated Beast names were counted twice.");
            own.mzone[2] = FieldMonster(79856792, 2);
            Require(!Established(), "Ultimate Crystal counted as a third Crystal Beast name.");
            own.mzone[2] = FieldMonster(69937550, 2);
            Require(Established(), "A regular Crystal Beast did not complete the three-name follow-up.");
            Assign(143);
            own.mzone[0] = FieldMonster(1861629);
            Require(!Established(), "A lone Code Talker with no follow-up earned a preference.");
            own.szone[0] = new LiveCardState { code = 7403341, position = YgoConstants.POS_FACEDOWN_DEFENSE };
            Require(Established(), "An active Code Talker and set Cynet Conflict were ignored.");
            Assign(181);
            Require(!Established(), "Playmaker's plan leaked to another Cyberse pilot.");
            own.mzone[0] = FieldMonster(5524387);
            own.hand.Add(FieldMonster(36492575));
            Require(Established(), "A Marincess Link with follow-up was ignored.");
            Assign(3);
            own.mzone[0] = FieldMonster(68989420);
            own.mzone[1] = FieldMonster(11234702, 1);
            Require(Established(), "TG Synchro extension was ignored.");
            Assign(109);
            own.mzone[0] = FieldMonster(60461804);
            own.grave.Add(FieldMonster(9411399));
            Require(Established(), "A Destiny HERO fusion with a graveyard extender was ignored.");
            Assign(111);
            own.mzone[0] = FieldMonster(30086349);
            own.grave.Add(FieldMonster(74677422));
            Require(Established(), "Red-Eyes follow-up was ignored.");
            Assign(32);
            own.mzone[0] = FieldMonster(45037489);
            Require(Established(), "Fleur with a follow-up was ignored.");
        }

        private static void VerifyIncludedImsetyRecovery()
        {
            const uint imsety = 84941194, sarcophagus = 16528181;
            var deck = Enumerable.Repeat(GeminiElf, 34).Concat(Enumerable.Repeat(imsety, 3))
                .Concat(Enumerable.Repeat(sarcophagus, 3)).ToArray();
            using var duel = YgoProjectBuilder.StartSeedMatching("Imsety as the last action", deck, Empty,
                Deck(GeminiElf), Empty, true, d => d.Players[0].hand.Count(c => c.code == imsety) == 1 &&
                    d.Players[0].hand.All(c => c.code != sarcophagus));
            var prompt = Drive(duel, IsIdle);
            var ai = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
            int choice = Read(ai.ComputeComboResponse(duel, prompt, 7));
            Require((choice & 0xffff) == 5 && prompt.activatable[choice >> 16].code == imsety,
                "The installed policy ended with a legal Imsety restart available.");
            duel.SubmitResponseInt(choice);
            Drive(duel, IsIdle, sarcophagus);
            Require(duel.Players[0].hand.Any(c => c.code == sarcophagus) &&
                duel.Players[0].grave.Any(c => c.code == imsety),
                "Imsety did not resolve the search for King's Sarcophagus.");
            // Prove the recovered resource is playable using the native continuation.
            SubmitIdle(duel, 5, sarcophagus);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 1, imsety);
            Drive(duel, IsIdle);
            Require(duel.RetryCount == 0 && duel.Players[0].mzone.Any(c => c?.code == imsety && c.IsFaceUp),
                "The Imsety recovery did not reach its native revival.");
        }

        private static void VerifyRecoveryPolicyBoundary()
        {
            var policy = DuelAiPolicy.FromModel(new DuelAiPolicy.Model
            {
                version = 2, weights = DuelAiPolicy.InitialWeights(), decisions = DuelAiPolicy.Decisions.Chains,
                recovery = new[] { new DuelAiPolicy.RecoveryChoice
                    { command = 5, card = Reinforcement, location = YgoConstants.LOCATION_HAND } }
            });
            using var duel = YgoProjectBuilder.StartSeedMatching("Learned recovery fallback", Deck(Reinforcement, Stratos),
                Empty, Deck(GeminiElf), Empty, true, current => current.Players[0].hand.Any(c => c.code == Reinforcement));
            var idle = Drive(duel, IsIdle);
            Require(policy.ChooseLearnedRecovery(duel, idle, (_, _) => false) == null,
                "A learned rule bypassed the current legal action filter.");
            var tuned = DuelAiPolicy.ForTraining(policy.CopyWeights(), DuelAiPolicy.Decisions.Both, policy);
            var restored = DuelAiPolicy.FromModel(JsonUtility.FromJson<DuelAiPolicy.Model>(tuned.ToJson()));
            Require(restored?.ChooseLearnedRecovery(duel, idle, (_, _) => true) != null,
                "Weight training or serialization discarded the active recovery rule.");
            var master = TacticalAI.CreateMasterOpponent(policy, null);
            int choice = Read(master.ComputeComboResponse(duel, idle, 7));
            Require((choice & 0xffff) == 5 && idle.activatable[choice >> 16].code == Reinforcement,
                "The recovery policy did not check the actual prompt before End.");
            duel.SubmitResponseInt(choice);
            var next = Drive(duel, IsIdle, Stratos);
            Require(duel.RetryCount == 0 && Read(master.ComputeComboResponse(duel, next, 7)) == 7,
                "The same fallback ran more than once in a turn.");
        }

        private static void VerifyEndAgainstMultipleAttackers()
        {
            using var duel = new DuelSession();
            typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(duel, YgoConstants.PHASE_MAIN2);
            typeof(DuelSession).GetProperty(nameof(DuelSession.TurnPlayer)).SetValue(duel, (byte)0);
            duel.Players[0].lp = 3100;
            var prompt = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, playerId = 0, canEp = true };
            foreach (uint code in new uint[] { 19665973, Ash, GeminiElf })
                prompt.mSetable.Add(new SelectableCardItem { code = code, location = YgoConstants.LOCATION_HAND });
            var rival = duel.Players[1];
            for (uint i = 0; i < 2; i++)
                rival.mzone[i] = new LiveCardState { controller = 1, code = GeminiElf, sequence = i, attack = 1900,
                    position = YgoConstants.POS_FACEUP_ATTACK };
            Require(DuelTactics.ChooseEmergencySet(duel, prompt, (_, _) => true) == 2,
                "Two attackers with enough combined damage did not prompt an expendable Set.");
            Require(DuelTactics.ChooseEmergencySet(duel, prompt, (_, c) => c.code == 19665973) == null,
                "The emergency defense spent Battle Fader instead of keeping its direct-attack response.");
            var master = TacticalAI.CreateMasterOpponent(null, null);
            Require(Read(master.ComputeComboResponse(duel, prompt, 7)) == ((2 << 16) | 3),
                "The final end command bypassed the open-field defense.");
            rival.mzone[1].position = YgoConstants.POS_FACEDOWN_DEFENSE;
            Require(DuelTactics.ChooseEmergencySet(duel, prompt, (_, _) => true) == null,
                "Unrevealed defense was counted as direct attack damage.");
            rival.mzone[1].position = YgoConstants.POS_FACEUP_ATTACK;
            duel.Players[0].mzone[1] = new LiveCardState { code = GeminiElf, position = YgoConstants.POS_FACEDOWN_DEFENSE };
            Require(DuelTactics.ChooseEmergencySet(duel, prompt, (_, _) => true) == null,
                "A held defender triggered an empty-field emergency Set.");

            duel.Players[0].mzone[1] = null;
            duel.Players[0].lp = 8000;
            rival.mzone[0].attack = 1300;
            rival.mzone[1].position = YgoConstants.POS_FACEUP_DEFENSE;
            prompt.mSetable[2] = new SelectableCardItem { code = 18847598, location = YgoConstants.LOCATION_HAND };
            Require(DuelTactics.ChooseCoverSet(duel, prompt, (command, _) => command == 3) == 2 &&
                Read(master.ComputeComboResponse(duel, prompt, 7)) == ((2 << 16) | 3),
                "The AI passed with a free defender facing a second visible threat.");
            Require(DuelTactics.ChooseCoverSet(duel, prompt, (_, c) => c.code != 18847598) == null,
                "Nonlethal defense bypassed a rejected Set or spent a hand response.");
            rival.mzone[1].position = YgoConstants.POS_FACEDOWN_DEFENSE;
            Require(DuelTactics.ChooseCoverSet(duel, prompt, (_, _) => true) == null,
                "A hidden card inflated the threat estimate.");
            rival.mzone[0].attack = 2500;
            prompt.mSetable.Add(new SelectableCardItem { code = 83445539, location = YgoConstants.LOCATION_HAND });
            Require(DuelTactics.ChooseCoverSet(duel, prompt, (_, c) => c.code != 18847598) == 3,
                "The AI declined to shield against a significant direct hit.");
            duel.Players[0].mzone[1] = new LiveCardState { position = YgoConstants.POS_FACEDOWN_DEFENSE };
            Require(DuelTactics.ChooseCoverSet(duel, prompt, (_, _) => true) == null,
                "Cover defense spent a second monster while already protected.");

            duel.Players[0].mzone[1] = null;
            prompt.mSetable.Clear();
            prompt.activatable.Add(new SelectableCardItem { code = Upstart, location = YgoConstants.LOCATION_HAND });
            duel.Players[0].deckCount = 3;
            Require(DuelTactics.ChooseOpeningRefill(duel, prompt, (_, _) => true) == null, "An empty field encouraged deck-out.");
            duel.Players[0].deckCount = 30;
            Require(Read(master.ComputeComboResponse(duel, prompt, 7)) == 5 &&
                Read(master.ComputeComboResponse(duel, prompt, 7)) == 7,
                "An empty-field pass skipped a draw or attempted the same recovery twice.");

            const uint mining = 57160136, smallWorld = 89558743;
            var cost = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, playerId = 0, min = 1, max = 1,
                SelectionHint = DuelTactics.SendToGrave };
            cost.candidates.Add(new SelectableCardItem { code = Ash, location = YgoConstants.LOCATION_HAND });
            cost.candidates.Add(new SelectableCardItem { code = smallWorld, location = YgoConstants.LOCATION_HAND });
            duel.Players[0].hand.Add(new LiveCardState { code = smallWorld });
            Require(LinkComboPolicy.MiningChoice(duel, cost, mining) == null, "A unique spell was marked as a spare.");
            duel.Players[0].hand.Add(new LiveCardState { code = smallWorld });
            Require(LinkComboPolicy.MiningChoice(duel, cost, mining) == 1, "Mining missed a duplicate spell.");
            cost.SelectionHint = DuelTactics.AddToHand;
            cost.candidates.Add(new SelectableCardItem { code = LinkComboPolicy.LadyDebug, location = YgoConstants.LOCATION_DECK });
            Require(LinkComboPolicy.MiningChoice(duel, cost, mining) == 2, "Mining missed a legal starter.");
        }

        private static void VerifyAdvancedCrystalBeasts()
        {
            using var duel = new DuelSession();
            var own = duel.Players[0];
            var prompt = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, playerId = 0, canEp = true };
            var eagle = new SelectableCardItem { code = 45236142, description = 45236142ul << 20, location = YgoConstants.LOCATION_HAND };
            prompt.summonable.Add(eagle);
            Require(SignatureTurnPlan.CanSearchAdvancedDark(duel, prompt, eagle), "A necessary Field Spell search was blocked.");
            prompt.activatable.Add(new SelectableCardItem { code = 12644061, location = YgoConstants.LOCATION_HAND });
            Require(!SignatureTurnPlan.CanSearchAdvancedDark(duel, prompt, eagle),
                "Cobalt Eagle paid the last summonable body for a redundant Field Spell.");
            prompt.summonable.Add(new SelectableCardItem { code = 71620241, location = YgoConstants.LOCATION_HAND, sequence = 1 });
            Require(!SignatureTurnPlan.CanSearchAdvancedDark(duel, prompt, eagle),
                "Having a second summonable monster made Eagle waste itself on a duplicate Field Spell.");
            eagle.description++;
            Require(SignatureTurnPlan.CanSearchAdvancedDark(duel, prompt, eagle), "Eagle's recovery effect was blocked.");
            prompt.activatable.Clear();
            var bridge = new SelectableCardItem { code = 10938846, description = (10938846ul << 20) | 1 };
            prompt.activatable.Add(new SelectableCardItem { code = 36795102, location = YgoConstants.LOCATION_SZONE });
            Require(!SignatureTurnPlan.CanUseBridgeSearch(own, prompt, bridge),
                "Bridge would destroy the only Crystal Beast before it could summon a defender.");
            Require(!SignatureTurnPlan.CanNormalSummonCrystal(duel, 71620241) &&
                SignatureTurnPlan.CanNormalSummonCrystal(duel, GeminiElf),
                "The missing Field Spell check did not distinguish Advanced Crystal Beasts.");
            duel.CurrentChain.Add(new ChainLinkInfo { code = 79571449, triggerPlayer = 0 });
            var discard = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD,
                SelectionHint = DuelTactics.Discard, min = 2, max = 2 };
            foreach (uint id in new uint[] { 79407975, 72843899, 72843899, 79856792, 87259933 })
                discard.candidates.Add(new SelectableCardItem { code = id, location = YgoConstants.LOCATION_HAND });
            Require(SignatureTurnPlan.ChooseCrystalDiscards(duel, discard)?.SequenceEqual(new[] { 0, 1 }) == true,
                "Charity failed to keep a live trap and one Ultimate Crystal.");
            discard.candidates.RemoveAt(3);
            Require(SignatureTurnPlan.ChooseCrystalDiscards(duel, discard) == null,
                "The last Ultimate Crystal was treated as a spare.");
            discard.candidates.Add(new SelectableCardItem { code = 5611760, location = YgoConstants.LOCATION_HAND });
            Require(SignatureTurnPlan.ChooseCrystalDiscards(duel, discard)?.SequenceEqual(new[] { 4, 1 }) == true,
                "Charity missed the graveyard search.");
            duel.CurrentChain.Clear();

            duel.CurrentChain.Add(new ChainLinkInfo { code = 9334391, triggerPlayer = 0 });
            own.hand.Add(new LiveCardState { code = 45236142 });
            own.hand.Add(new LiveCardState { code = 71620241 });
            var setup = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, SelectionHint = 527, min = 1, max = 1 };
            setup.candidates.Add(new SelectableCardItem { code = 83575471, location = YgoConstants.LOCATION_DECK });
            setup.candidates.Add(new SelectableCardItem { code = 36795102, location = YgoConstants.LOCATION_DECK });
            Require(SignatureTurnPlan.ChooseCrystalSetup(duel, setup) == 0, "Bond failed to prepare Ruby for Pegasus.");
            duel.Players[1].szone[1] = new LiveCardState { position = YgoConstants.POS_FACEDOWN_DEFENSE };
            Require(SignatureTurnPlan.ChooseCrystalSetup(duel, setup) == 1, "Bond left no backup if Eagle gets stopped.");
            own.hand.Add(new LiveCardState { code = 12644061 });
            Require(SignatureTurnPlan.ChooseCrystalSetup(duel, setup) == 0, "The backup displaced Ruby with the field already in hand.");
            duel.Players[1].szone[1] = null;
            own.hand.Clear();
            duel.CurrentChain.Clear();
            var dark = new LiveCardState { code = 12644061, position = YgoConstants.POS_FACEDOWN_DEFENSE };
            duel.Players[1].szone[YgoConstants.FIELD_ZONE_SEQUENCE] = dark;
            Require(!SignatureTurnPlan.CanNormalSummonCrystal(duel, 71620241), "A hidden Field Spell enabled Pegasus.");
            dark.position = YgoConstants.POS_FACEUP_ATTACK;
            Require(SignatureTurnPlan.CanNormalSummonCrystal(duel, 71620241), "An active opposing Advanced Dark was ignored.");
            own.mzone[0] = new LiveCardState { code = 18847598, position = YgoConstants.POS_FACEUP_ATTACK };
            own.hand.Add(new LiveCardState { code = 79856792 });
            Require(!SignatureTurnPlan.CanUseBridgeSearch(own, prompt, bridge),
                "An Ultimate Crystal card in hand was counted as a replacement cost.");
            own.hand.Add(new LiveCardState { code = 71620241 });
            Require(SignatureTurnPlan.CanUseBridgeSearch(own, prompt, bridge),
                "The Bridge search was blocked despite a spare Advanced Crystal Beast.");

            prompt.activatable.Clear();
            prompt.activatable.Add(new SelectableCardItem { code = 83575471, location = YgoConstants.LOCATION_SZONE });
            own.szone[0] = new LiveCardState { code = 83575471, position = YgoConstants.POS_FACEUP_ATTACK };
            Require(SignatureTurnPlan.ChooseCrystalAction(duel, prompt, (_, _) => true) == (1 << 16),
                "Ruby was spent before Pegasus could load another beast.");
            own.szone[1] = new LiveCardState { code = 72843899, position = YgoConstants.POS_FACEUP_ATTACK };
            prompt.activatable.Add(new SelectableCardItem { code = 95326659, location = YgoConstants.LOCATION_HAND });
            Require(SignatureTurnPlan.ChooseCrystalAction(duel, prompt, (_, _) => true) == ((1 << 16) | 5) &&
                SignatureTurnPlan.ChooseCrystalAction(duel, prompt, (_, _) => false) == null,
                "The Crystal Beacon window or a tactical restriction was ignored.");
            prompt.activatable.RemoveAt(1);
            prompt.summonable.Clear();
            Require(SignatureTurnPlan.ChooseCrystalAction(duel, prompt, (_, _) => true) == 5,
                "Ruby did not summon the prepared board.");

            duel.CurrentChain.Add(new ChainLinkInfo { code = 71620241, triggerPlayer = 0 });
            var placement = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, SelectionHint = 527, min = 1, max = 1 };
            placement.candidates.Add(new SelectableCardItem { code = 71620241, location = YgoConstants.LOCATION_DECK });
            placement.candidates.Add(new SelectableCardItem { code = 72843899, location = YgoConstants.LOCATION_DECK });
            var enemy = duel.Players[1].mzone[0] = new LiveCardState { attack = 3000, position = YgoConstants.POS_FACEDOWN_DEFENSE };
            Require(SignatureTurnPlan.ChooseCrystalSetup(duel, placement) == null, "A hidden attacker influenced the choice of a second Tiger.");
            enemy.position = YgoConstants.POS_FACEUP_ATTACK;
            Require(SignatureTurnPlan.ChooseCrystalSetup(duel, placement) == 1, "A public 3000 ATK threat did not change the choice.");
            duel.CurrentChain.Clear();
            var reveal = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_YESNO,
                promptDesc = (ulong)SignatureTurnPlan.Awakening << 20 };
            var master = TacticalAI.CreateMasterOpponent(null, null);
            Require(Read(master.ComputeResponse(duel, reveal)) == 0, "Awakening unnecessarily revealed a card and locked out the combined effect.");
            var modes = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_OPTION };
            modes.options.Add((12877076UL << 20) | 1);
            modes.options.Add((12877076UL << 20) | 2);
            own.hand.Add(new LiveCardState { code = 9334391 });
            Require(SignatureTurnPlan.ChooseAwakeningMode(duel, modes) == 1, "Awakening searched for an existing Bond.");
            modes.options.Insert(0, (12877076UL << 20) | 3);
            Require(SignatureTurnPlan.ChooseAwakeningMode(duel, modes) == 0, "Awakening missed the combined option.");
            var extra = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_YESNO,
                promptDesc = (83575471UL << 20) | 1 };
            enemy.code = DuelTactics.VolcanicEmperor;
            own.lp = 400;
            Require(Read(master.ComputeResponse(duel, extra)) == 0,
                "Ruby agreed to a second summon with lethal burn pending.");
            enemy.effectsDisabled = true;
            Require(Read(master.ComputeResponse(duel, extra)) == 1, "A disabled Emperor stopped a safe swarm.");
        }

        private static void VerifyEmptyFieldSpells()
        {
            using var duel = new DuelSession();
            typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(duel, YgoConstants.PHASE_MAIN2);
            typeof(DuelSession).GetProperty(nameof(DuelSession.TurnPlayer)).SetValue(duel, 0);
            var own = duel.Players[0];
            own.lp = 900;
            own.deckCount = 19;
            own.hand.Add(new LiveCardState { code = 45906428 });
            own.grave.Add(new LiveCardState { code = 89943723 });
            own.grave.Add(new LiveCardState { code = 40044918 });
            duel.Players[1].mzone[0] = new LiveCardState { code = 80666118, controller = 1, attack = 3000,
                position = YgoConstants.POS_FACEUP_ATTACK };
            var prompt = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, canEp = true };
            prompt.activatable.Add(new SelectableCardItem { code = 16169772, location = YgoConstants.LOCATION_HAND });
            Require(DuelTactics.ChooseEmptyFieldPlay(duel, prompt, (_, _) => true) == null,
                "An unaffordable Instant Contact was selected.");
            prompt.activatable.Add(new SelectableCardItem { code = 45906428, location = YgoConstants.LOCATION_HAND });
            Require(DuelTactics.ChooseEmptyFieldPlay(duel, prompt, (_, _) => false) == null &&
                DuelTactics.ChooseEmptyFieldPlay(duel, prompt, (_, _) => true) == ((1 << 16) | 5),
                "The empty-field rescue missed a Fusion or bypassed a tactical veto.");
            var master = TacticalAI.CreateMasterOpponent(null, null);
            Require(Read(master.ComputeComboResponse(duel, prompt, 7)) == ((1 << 16) | 5) &&
                Read(master.ComputeComboResponse(duel, prompt, 7)) == 7,
                "The end command skipped a graveyard Fusion or retried the same rescue.");

            prompt.activatable.Clear();
            prompt.activatable.Add(new SelectableCardItem { code = 34010534, location = YgoConstants.LOCATION_HAND });
            Require(DuelTactics.ChooseEmptyFieldPlay(duel, prompt, (_, _) => true) == null,
                "Optimization was spent without a Cyberse normal summon.");
            own.hand.Add(new LiveCardState { code = 36211150 });
            Require(DuelTactics.ChooseEmptyFieldPlay(duel, prompt, (_, _) => true) == 5,
                "Optimization was not used to recover a Cyberse normal summon.");
            own.mzone[0] = FieldMonster(GeminiElf);
            Require(DuelTactics.ChooseEmptyFieldPlay(duel, prompt, (_, _) => true) == null,
                "The empty-field recovery fired on an occupied field.");
        }

        private static void VerifyInterruptedRestart()
        {
            using var duel = new DuelSession(recordPlanningReplay: true);
            bool opened = false;
            for (ulong seed = 1; seed <= 12 && !opened; seed++)
            {
                Require(duel.StartNewDuel(Deck(Ash), Empty, Deck(Upstart, Reinforcement, Stratos), Empty,
                    p0GoesFirst: false, seed: new[] { seed, 29UL, 71UL, 97UL }), "Recovery fixture failed to start.");
                var hand = duel.Players[duel.AiPlayerIndex].hand;
                opened = hand.Any(c => c.code == Upstart) && hand.Any(c => c.code == Reinforcement);
            }
            Require(opened, "The opening needed both a draw and an independent search.");
            var opening = Drive(duel, IsIdle);
            Require(DuelTactics.ChooseRecoveryRestart(duel, opening, (_, _) => true) == null,
                "A normal opening triggered the recovery-only fallback.");
            SubmitIdle(duel, 5, Upstart);
            var chain = Drive(duel, prompt => IncludesChainEffect(prompt, Ash));
            duel.SubmitResponseInt(chain.candidates.FindIndex(card => card.code == Ash));
            var idle = Drive(duel, IsIdle);
            var advisor = TacticalAI.CreateMasterOpponent(null, null);
            Require(duel.TurnInterruptions > 0 && DuelTactics.ChooseRecoveryRestart(duel, idle, (_, _) => false) == null,
                "An unavailable search bypassed the normal action filters.");
            int command = Read(advisor.ComputeComboResponse(duel, idle, ComboSearch.KeepSetup));
            Require((command & 0xffff) == 5 && idle.activatable[command >> 16].code == Reinforcement,
                "Master stopped on an empty board despite a legal recovery search.");
            var player = duel.Players[idle.playerId];
            int before = player.hand.Count(card => card.code == Stratos);
            duel.SubmitResponseInt(command);
            Drive(duel, IsIdle, Stratos);
            Require(duel.RetryCount == 0 && player.hand.Count(card => card.code == Stratos) == before + 1,
                "Recovery did not resolve the search on the live engine.");
        }

        private static void VerifyRecoveryFinishWithSettableCards()
        {
            const uint blueEyes = 89631139;
            using var duel = new DuelSession(recordPlanningReplay: true);
            bool opened = false;
            for (ulong seed = 1; seed <= 12 && !opened; seed++)
            {
                Require(duel.StartNewDuel(Deck(Ash), Empty, Deck(Upstart, Upstart, Imperm), Empty, p0GoesFirst: false,
                    seed: new[] { seed, 29UL, 71UL, 97UL }, opponentOpening: new DuelOpening(8000, 5, blueEyes)),
                    "Could not start the established recovery fixture.");
                var own = duel.Players[duel.AiPlayerIndex];
                opened = own.hand.Count(card => card.code == Upstart) >= 2 && own.hand.Any(card => card.code == Imperm);
            }
            Require(opened, "The recovery fixture could not draw an expendable Normal Spell and usable backrow.");
            Drive(duel, IsIdle);
            SubmitIdle(duel, 5, Upstart);
            var interruption = Drive(duel, prompt => IncludesChainEffect(prompt, Ash));
            duel.SubmitResponseInt(interruption.candidates.FindIndex(card => card.code == Ash));
            var held = Drive(duel, IsIdle);
            Require(DuelTactics.ChooseRecoveryRestart(duel, held, (_, _) => true) == null,
                "Empty-board recovery tried to replace an established monster.");
            var advisor = TacticalAI.CreateMasterOpponent(null, null);
            Require(duel.TurnInterruptions > 0 && new ComboSearch.Position(duel, held.playerId, held.canBp).HasSetup &&
                held.sSetable.Any(card => card.code == Upstart) && !advisor.ComboMainOptions(duel, held).Contains(7),
                "The recovery fixture did not reproduce the excluded End action.");

            var planner = new ComboSearch();
            int set = held.sSetable.FindIndex(card => card.code == Imperm);
            Require(set >= 0 && planner.Choose(duel, held, advisor) == ((set << 16) | 4) && planner.SimulatedBranches >= 2,
                "The planner did not compare keeping its established board and Setting Infinite Impermanence.");
            duel.SubmitResponseInt((set << 16) | 4);
            Drive(duel, IsIdle);
            Require(duel.RetryCount == 0 && duel.Players[held.playerId].mzone.Any(card => card?.code == blueEyes) &&
                duel.Players[held.playerId].szone.Any(card => card?.code == Imperm),
                "The verified recovery finish could not legally keep and protect its board.");
        }

        private static void VerifyRedEyesExceedDestructionSource()
        {
            const uint wizard = 40235813, exceed = 17242022;
            using var duel = YgoProjectBuilder.StartSeedMatching("Red-Eyes Black Dragon Exceed",
                Deck(GeminiElf), Empty, Deck(wizard, GeminiElf), new[] { exceed }, false,
                current => current.Players[0].hand.Any(card => card.code == wizard) &&
                    current.Players[0].hand.Any(card => card.code == GeminiElf));
            Drive(duel, IsIdle);
            SubmitIdle(duel, 0, GeminiElf);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 0, GeminiElf);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);

            var before = Drive(duel, IsIdle);
            Require(!before.spSummonable.Any(card => card.code == exceed),
                "Red-Eyes Black Dragon Exceed was offered before Dark Time Wizard destroyed anything.");
            SubmitIdle(duel, 5, wizard);
            var after = Drive(duel, IsIdle);
            Require(after.spSummonable.Any(card => card.code == exceed),
                "Dark Time Wizard's destruction did not open the alternate Red-Eyes summon.");
            SubmitIdle(duel, 1, exceed);
            Drive(duel, IsIdle);
            Require(duel.RetryCount == 0 && duel.Players[0].mzone.Any(card => card?.code == exceed),
                "The native alternate Red-Eyes summon did not resolve.");
        }

        private static void VerifyHorusBattleResponses()
        {
            const uint sarcophagus = 16528181;
            const ulong battle = ((ulong)sarcophagus << 20) | 1;
            using var duel = new DuelSession();
            var prompt = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CHAIN, playerId = 0, speCount = 0x7f };
            prompt.candidates.Add(new SelectableCardItem { code = sarcophagus, description = battle,
                controller = 0, location = YgoConstants.LOCATION_SZONE, sequence = 1 });
            var ai = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
            duel.CurrentChain.Add(new ChainLinkInfo { code = sarcophagus, triggerPlayer = 1, description = battle });
            Require(Read(ai.ComputeResponse(duel, prompt)) == 0,
                "An opposing King's Sarcophagus must not consume our own activation.");
            duel.CurrentChain.Add(new ChainLinkInfo { code = sarcophagus, triggerPlayer = 0, description = battle });
            prompt.candidates[0].sequence = 3;
            Require(Read(ai.ComputeResponse(duel, prompt)) == -1,
                "A second King's Sarcophagus would send the same opposing battler.");
            duel.CurrentChain[1].negated = true;
            Require(DuelTactics.CanSpendMasterInterruption(duel, prompt, prompt.candidates[0]),
                "A negated copy should not preclude a valid backup.");
            duel.CurrentChain.RemoveAt(1);
            Require(Read(ai.ComputeResponse(duel, prompt)) == 0,
                "The other copy must still work in a new battle at the same chain depth.");
            duel.CurrentChain.Clear();
            typeof(DuelSession).GetProperty(nameof(DuelSession.HasActiveAttack)).SetValue(duel, true);
            duel.AttackerCon = 0;
            duel.TargetCon = 1;
            duel.AttackerLoc = duel.TargetLoc = YgoConstants.LOCATION_MZONE;
            duel.Players[0].mzone[0] = FieldMonster(84941194);
            duel.Players[1].mzone[0] = FieldMonster(60764609);
            duel.Players[1].lp = 700;
            Require(!DuelTactics.CanSpendMasterInterruption(duel, prompt, prompt.candidates[0]),
                "Sending a weaker monster before damage would lose visible lethal.");
            duel.Players[1].mzone[0] = FieldMonster(78371393);
            Require(DuelTactics.CanSpendMasterInterruption(duel, prompt, prompt.candidates[0]),
                "A reflecting target must not be counted as ordinary lethal damage.");
        }

        private static void VerifyMaleficFieldReplacement()
        {
            using var duel = new DuelSession();
            var ai = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
            var own = duel.Players[0];
            var prompt = new DuelPrompt { playerId = 0, messageType = YgoConstants.MSG_SELECT_IDLECMD, canEp = true };
            prompt.activatable.Add(new SelectableCardItem { code = 27564031, location = YgoConstants.LOCATION_HAND });
            own.szone[YgoConstants.FIELD_ZONE_SEQUENCE] = new LiveCardState
                { code = 47679935, position = YgoConstants.POS_FACEUP_ATTACK, effectsDisabled = true };
            own.szone[0] = new LiveCardState { code = 42940404, position = YgoConstants.POS_FACEUP_ATTACK };
            own.mzone[0] = FieldMonster(1710476);
            Require(!ai.ComboMainOptions(duel, prompt).Contains(5),
                "A field replacement exposed an equipped Malefic Cyber End to self-destruction.");
            own.mzone[0] = FieldMonster(46263076);
            Require(!ai.ComboMainOptions(duel, prompt).Contains(5),
                "An Earthbound Immortal lost its only field support.");
            duel.Players[1].szone[YgoConstants.FIELD_ZONE_SEQUENCE] = new LiveCardState
                { code = 47679935, position = YgoConstants.POS_FACEUP_ATTACK };
            Require(ai.ComboMainOptions(duel, prompt).Contains(5),
                "A separate active Field Spell should allow a safe field replacement.");
            own.mzone[0] = FieldMonster(8310162);
            own.szone[YgoConstants.FIELD_ZONE_SEQUENCE].code = 27564031;
            prompt.activatable[0].code = 47679935;
            Require(!ai.ComboMainOptions(duel, prompt).Contains(5),
                "Malefic Paradox Dragon needs Malefic World even when the rival has a different Field Spell.");
            duel.Players[1].szone[YgoConstants.FIELD_ZONE_SEQUENCE].code = 27564031;
            Require(ai.ComboMainOptions(duel, prompt).Contains(5),
                "The opponent's face-up Malefic World should also maintain the environment.");
        }

        private static void VerifyMaleficParadigmPlacesSupportingField()
        {
            const uint shift = 5125629, world = 27564031, truth = 37115575, meltdown = 47679935;
            ulong placeWorld = ((ulong)shift << 20) | 3;
            foreach (bool fieldAlreadyActive in new[] { false, true })
            {
                using var duel = new DuelSession();
                Require(duel.StartNewDuel(Deck(shift, world, truth), Empty, Deck(GeminiElf), Empty,
                    seed: new[] { 17UL, 29UL, 71UL, 97UL },
                    opponentOpening: new DuelOpening(8000, 5, fieldAlreadyActive ? meltdown : 0)),
                    "Could not start the native Malefic Paradigm Shift duel.");
                var activation = Drive(duel, prompt => IncludesChainEffect(prompt, shift));
                duel.SubmitResponseInt(activation.candidates.FindIndex(item => item.code == shift));
                var destination = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_OPTION &&
                    prompt.options.Contains(placeWorld), selected: world);
                int choice = Read(TacticalAI.CreateMasterOpponent(null, null).ComputeResponse(duel, destination));
                Require((destination.options[choice] == placeWorld) != fieldAlreadyActive,
                    "Paradigm Shift failed to place its needed Field Spell or replaced an already sufficient field.");
                duel.SubmitResponseInt(choice);
                Drive(duel, IsIdle, selected: truth);

                var own = duel.Players[duel.HumanPlayerIndex];
                Require(duel.RetryCount == 0 && own.mzone.Any(card => card is { code: truth, IsDefense: true }) &&
                    (fieldAlreadyActive ? own.hand.Any(card => card.code == world) :
                        own.szone[YgoConstants.FIELD_ZONE_SEQUENCE] is { code: world, IsFaceUp: true }),
                    "Malefic Truth Dragon did not survive its native summon with the selected Field Spell destination.");
            }
        }

        private static void VerifyJunkArmorWheelContinuation()
        {
            const uint armor = 91215724, synchron = 63977008, wheel = 60283232, speeder = 77075360;
            const uint macroCosmos = 30241314;
            const ulong wheelExtraNormal = (ulong)wheel << 20;

            using var duel = OpenArmor();
            var target = duel.ActivePrompt;
            var own = duel.Players[0];
            int wheelIndex = target.candidates.FindIndex(card => card.code == wheel);
            var activated = (HashSet<(byte, ulong)>)typeof(DuelSession)
                .GetField("_activatedMonsterEffects", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(duel);
            activated.Add((0, wheelExtraNormal));
            Require(SynchroTurnPlan.ChooseCard(duel, target) == null,
                "Junk Armor projected another Wheel Normal Summon after its once-per-turn use.");
            activated.Remove((0, wheelExtraNormal));

            byte[] choice = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded())
                .ComputeResponse(duel, target);
            Require(choice.SequenceEqual(TacticalAI.EncodePlannedSelection(target, wheelIndex)),
                "Junk Armor did not pick the legal Wheel line with a held Junk Synchron and Speeder available.");
            duel.SubmitResponse(choice);
            var wheelIdle = Drive(duel, IsIdle);
            Require(wheelIdle.summonable.All(card => card.code != synchron) &&
                wheelIdle.activatable.Any(card => card.code == wheel && card.description == wheelExtraNormal),
                "The first Normal Summon should be spent while Wheel's additional Normal Summon remains legal.");

            SubmitIdle(duel, 5, wheel);
            var wheelTarget = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD &&
                prompt.candidates.Any(card => card.code == synchron && card.location == YgoConstants.LOCATION_HAND));
            duel.SubmitResponse(TacticalAI.EncodePlannedSelection(wheelTarget,
                wheelTarget.candidates.FindIndex(card => card.code == synchron)));
            Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_EFFECTYN && prompt.promptCardCode == synchron);
            Require(duel.HasActivatedMonsterEffect(0, wheelExtraNormal), "The native Wheel use was not recorded.");
            duel.SubmitResponseInt(1);
            var revive = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD &&
                prompt.candidates.Any(card => card.code == armor && card.location == YgoConstants.LOCATION_GRAVE));
            duel.SubmitResponse(TacticalAI.EncodePlannedSelection(revive, revive.candidates.FindIndex(card => card.code == armor)));
            var summon = Drive(duel, IsIdle);
            Require(summon.spSummonable.Any(card => card.code == speeder), "The revived Junk Armor did not enable Speeder.");
            SubmitIdle(duel, 1, speeder);
            Drive(duel, _ => own.mzone.Any(card => card?.code == speeder));
            Require(duel.RetryCount == 0, "The native Speeder continuation was rejected.");

            using var noHeldJunk = OpenArmor(withHeldJunk: false);
            Require(SynchroTurnPlan.ChooseCard(noHeldJunk, noHeldJunk.ActivePrompt) == null,
                "Junk Armor projected the Wheel line without Junk Synchron in hand.");
            using var noSpeeder = OpenArmor(withSpeeder: false);
            Require(SynchroTurnPlan.ChooseCard(noSpeeder, noSpeeder.ActivePrompt) == null,
                "Junk Armor projected the Wheel line without Speeder in the Extra Deck.");
            using var noRevival = OpenArmor(banishTribute: true);
            Require(noRevival.Players[0].banished.Any(card => card.code == armor) &&
                SynchroTurnPlan.ChooseCard(noRevival, noRevival.ActivePrompt) == null,
                "Junk Armor projected reviving Armor after its native tribute was banished.");

            DuelSession OpenArmor(bool withHeldJunk = true, bool withSpeeder = true, bool banishTribute = false)
            {
                var main = withHeldJunk ? Deck(armor, synchron, wheel, GeminiElf) :
                    Deck(armor, wheel, GeminiElf).Append(synchron).ToArray();
                for (ulong attempt = 0; attempt < 16; attempt++)
                {
                    var native = new DuelSession();
                    try
                    {
                        Require(native.StartNewDuel(main, withSpeeder ? new[] { speeder } : Empty,
                            Deck(GeminiElf), Empty, seed: new[] { 17UL + attempt, 29UL, 71UL, 97UL },
                            opponentOpening: banishTribute ? new DuelOpening(8000, 5, macroCosmos) : null),
                            "Could not start the Junk Armor native duel.");
                        var first = Drive(native, IsIdle);
                        if (first.summonable.Any(card => card.code == armor) &&
                            native.Players[0].hand.Any(card => card.code == synchron) == withHeldJunk)
                        {
                            SubmitIdle(native, 0, armor);
                            Drive(native, IsIdle);
                            SubmitIdle(native, 5, armor);
                            var select = Drive(native, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD &&
                                prompt.SelectionHint == 509);
                            if (select.candidates.Any(card => card.code == wheel) && select.candidates.Any(card => card.code == synchron))
                                return native;
                        }
                    }
                    catch
                    {
                        native.Dispose();
                        throw;
                    }
                    native.Dispose();
                }
                throw new InvalidOperationException("No seeded Junk Armor opening offered both target monsters.");
            }
        }

        private static void VerifyJunkBerserkerBattleCost()
        {
            const uint synchron = 63977008, meister = 73218792, converter = 11069680;
            const uint quickdraw = 20932152, berserker = 59771339, rosePrincess = 58062306, charity = 79571449;
            const uint howitzer = 87182127;
            foreach (var test in new[]
            {
                (defender: rosePrincess, attack: true, afterBattle: false, expected: synchron),
                (defender: meister, attack: true, afterBattle: false, expected: meister),
                (defender: howitzer, attack: true, afterBattle: false, expected: meister),
                (defender: rosePrincess, attack: false, afterBattle: false, expected: meister),
                (defender: rosePrincess, attack: true, afterBattle: true, expected: meister),
            })
            {
                bool checkedCost = false;
                for (ulong attempt = 0; attempt < 24 && !checkedCost; attempt++)
                {
                    using var duel = new DuelSession();
                    Require(duel.StartNewDuel(Deck(charity, synchron, meister, converter, quickdraw), new[] { berserker },
                        Deck(GeminiElf), Empty, p0GoesFirst: false, seed: new[] { 17UL + attempt, 29UL, 71UL, 97UL },
                        opponentOpening: new DuelOpening(2500, 5, test.defender)), "Could not start the Berserker native duel.");
                    Drive(duel, IsIdle);
                    duel.SubmitResponseInt(7);
                    var setup = Drive(duel, IsIdle);
                    if (setup.activatable.All(card => card.code != charity)) continue;
                    SubmitIdle(duel, 5, charity);
                    var discard = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD &&
                        prompt.SelectionHint == DuelTactics.Discard && prompt.min == 2);
                    int[] costs = Enumerable.Range(0, discard.candidates.Count)
                        .Where(index => discard.candidates[index].code == synchron).Take(2).ToArray();
                    if (costs.Length != 2 || new[] { quickdraw, meister, converter }.Any(code =>
                        duel.Players[1].hand.All(card => card.code != code))) continue;
                    duel.SubmitResponse(DuelSession.PackCardSelection(costs));
                    Drive(duel, IsIdle);
                    SubmitIdle(duel, 1, quickdraw);
                    Drive(duel, IsIdle, meister);
                    SubmitIdle(duel, 0, converter);
                    Drive(duel, IsIdle);
                    SubmitIdle(duel, 1, berserker);
                    var position = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_POSITION &&
                        prompt.promptCardCode == berserker);
                    uint selected = test.attack ? YgoConstants.POS_FACEUP_ATTACK : YgoConstants.POS_FACEUP_DEFENSE;
                    Require((position.allowedPositions & selected) != 0, "The Berserker test could not choose the required position.");
                    duel.SubmitResponseInt((int)selected);
                    Drive(duel, IsIdle);
                    if (test.afterBattle)
                    {
                        duel.SubmitResponseInt(6);
                        var battle = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_BATTLECMD);
                        Require(battle.canM2, "The Berserker test did not reach Main Phase 2.");
                        duel.SubmitResponseInt(2);
                        Drive(duel, IsIdle);
                    }

                    SubmitIdle(duel, 5, berserker);
                    var cost = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD &&
                        prompt.SelectionHint == DuelTactics.Banish);
                    Require(cost.candidates.Count(card => card.code == synchron) == 2 &&
                        cost.candidates.Any(card => card.code == meister), "The native Berserker cost is missing a control option.");
                    var master = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
                    int index = cost.candidates.FindIndex(card => card.code == test.expected);
                    var response = master.ComputeResponse(duel, cost);
                    Require(response.SequenceEqual(TacticalAI.EncodePlannedSelection(cost, index)),
                        $"Berserker chose the wrong cost (defender {test.defender}, attack {test.attack}, Main2 {test.afterBattle}).");
                    if (test.expected == synchron)
                    {
                        duel.SubmitResponse(response);
                        Drive(duel, IsIdle, rosePrincess);
                        Require(duel.Players[0].mzone.Any(card => card is { code: rosePrincess, attack: 0 }) &&
                            duel.Players[1].grave.Count(card => card.code == synchron) == 1,
                            "Berserker did not resolve the attack reduction and retain a Junk Synchron for recovery.");
                        duel.SubmitResponseInt(6);
                        var battle = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_BATTLECMD);
                        Require(battle.attackable.Count == 1 && battle.attackable[0].code == berserker,
                            "The tested battle did not offer Berserker's lethal attack.");
                        duel.SubmitResponseInt(1);
                        for (int step = 0; step < 8 && !duel.IsFinished && duel.RetryCount == 0; step++)
                        {
                            if (duel.ActivePrompt == null) duel.StepUntilPrompt();
                            else duel.SubmitResponse(master.ComputeResponse(duel, duel.ActivePrompt));
                        }
                        Require(duel.IsFinished && duel.Winner == 1 && duel.RetryCount == 0,
                            "Berserker's stronger cost failed to deliver actual lethal damage.");
                    }
                    else if (test.defender == howitzer)
                    {
                        duel.SubmitResponse(response);
                        Drive(duel, IsIdle, howitzer);
                        Require(duel.Players[0].mzone.Any(card => card is { code: howitzer, attack: 1000 }) &&
                            duel.Players[1].grave.Count(card => card.code == synchron) == 2,
                            "Berserker spent a Junk Synchron on an unaffected target.");
                    }
                    checkedCost = true;
                }
                Require(checkedCost, "No seeded Berserker opening produced the required hand and grave costs.");
            }
        }

        private static void VerifySkyIrisKeepsOpeningRitualScale()
        {
            const uint iris = 27813661, pendulumgraph = 66425726, ritual = 16494704;
            foreach (bool ritualAvailable in new[] { true, false })
            {
                using var duel = new DuelSession();
                Require(duel.StartNewDuel(Deck(iris, pendulumgraph, ritualAvailable ? ritual : GeminiElf), Empty,
                    Deck(GeminiElf), Empty, seed: new[] { 17UL, 29UL, 71UL, 97UL }),
                    "Could not start the opening Pendulumgraph duel.");
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, iris);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, pendulumgraph);
                var prompt = Drive(duel, IsIdle);
                var search = prompt.activatable.FirstOrDefault(item => item.code == iris &&
                    YgoConstants.IsFieldZone(item.location, item.sequence));
                var own = duel.Players[duel.HumanPlayerIndex];
                var scale = own.szone.FirstOrDefault(card => card?.code == pendulumgraph);
                bool allowsSearch = search != null && DuelTactics.CanActivate(duel, prompt, search);
                Require(search != null && allowsSearch != ritualAvailable,
                    $"Unexpected Sky Iris choice. Ritual in fixture {ritualAvailable}, offer {search?.description}, " +
                    $"chosen {allowsSearch}, native scale {scale?.location}/{scale?.sequence}/{scale?.type}, turn {duel.TurnNumber}.");
                if (!ritualAvailable) continue;

                int handBefore = own.hand.Count;
                duel.SubmitResponseInt(7);
                var recovery = Drive(duel, offered => offered.messageType == YgoConstants.MSG_SELECT_EFFECTYN &&
                    offered.promptCardCode == pendulumgraph || IncludesChainEffect(offered, pendulumgraph));
                duel.SubmitResponseInt(recovery.messageType == YgoConstants.MSG_SELECT_EFFECTYN ? 1 :
                    recovery.candidates.FindIndex(item => item.code == pendulumgraph));
                Drive(duel, IsIdle, selected: ritual);
                Require(duel.RetryCount == 0 && own.hand.Count == handBefore + 2 &&
                    own.hand.Any(card => card.code == ritual) && own.hand.Any(card => card.code == pendulumgraph),
                    "The preserved Pendulumgraph did not recover its Ritual Spell and return to hand.");
            }
        }

        private static void VerifyPublicRitualAttackNegation()
        {
            const uint nasateiya = DuelAiPolicy.Nasateiya;
            using var duel = new DuelSession();
            Require(duel.StartNewDuel(Deck(GeminiElf), Empty, Deck(Ash), Empty,
                seed: new[] { 17UL, 29UL, 71UL, 97UL }, opponentOpening: new DuelOpening(8000, 5, nasateiya)),
                "Could not start the public Ritual defense fixture.");
            Drive(duel, IsIdle);
            SubmitIdle(duel, 0, GeminiElf);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 0, GeminiElf);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(6);

            for (int attack = 0; attack < 2; attack++)
            {
                var battle = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_BATTLECMD);
                Require(battle.playerId == 0 && battle.attackable.Count > 0, "The Ritual defense fixture lost its legal attacks.");
                duel.SubmitResponseInt(1);
                var stop = Drive(duel, prompt => prompt.playerId == 1 &&
                    (prompt.messageType == YgoConstants.MSG_SELECT_EFFECTYN && prompt.promptCardCode == nasateiya ||
                        IncludesChainEffect(prompt, nasateiya)));
                int? response = DuelCombat.ChoosePublicAttackNegation(duel, stop, 0);
                Require(response.HasValue,
                    "Planning ignored a native offer to negate an attack at no cost.");
                duel.BeginSpeculation(0, stopAfterTurn: true);
                foreach (bool _ in duel.SubmitVisiblePlanningReaction(response.Value, () => false)) { }
                Require(!duel.SpeculationUncertain && duel.ActivePrompt != stop,
                    "The projected public attack response failed to resolve without private information.");
            }

            Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_BATTLECMD);
            Require(duel.RetryCount == 0 && duel.Players[1].lp == 8000 &&
                duel.Players[1].mzone.Any(card => card?.code == nasateiya),
                "The actual engine did not preserve the defender after both public attack negations.");
        }

        private static void VerifyTemporaryBattleTricks()
        {
            const uint neos = 14124483, limiter = 23171610, rush = 70046172, score = 41767843;
            const uint honest = 37742478, chalice = 25789292, forbiddenLance = 27243130, exodia = 83257450;
            using var duel = new DuelSession();
            var prompt = new DuelPrompt { playerId = 0, messageType = YgoConstants.MSG_SELECT_IDLECMD, canEp = true };
            var master = new TacticalAI(null) { Difficulty = AIDifficulty.Master };
            SetState(1, YgoConstants.PHASE_MAIN1);
            duel.Players[0].mzone[0] = new LiveCardState { code = Stratos, controller = 0, attack = 1800,
                position = YgoConstants.POS_FACEUP_ATTACK };
            foreach (uint code in new[] { neos, limiter, rush, score })
            {
                var card = Effect(code);
                Require(DuelTactics.TryGetTemporaryBattleTrick(code, card.description, out _) &&
                    !DuelTactics.CanSpendBattleTrick(duel, prompt, card), $"Temporary combat effect {code} escaped the first-turn gate.");
            }
            prompt.activatable.Add(Effect(rush));
            Require(AiBattleProbe.TryFindDecisionBlunder(duel, prompt, BitConverter.GetBytes(5), out string kind, out uint flagged) &&
                kind == "temporary_combat_waste" && flagged == rush,
                "The benchmark did not identify a known wasted boost with its card code.");
            const uint hollyAngel = 32448765;
            var boostTrigger = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CHAIN, forced = true };
            boostTrigger.candidates.Add(new SelectableCardItem
            {
                code = hollyAngel, location = YgoConstants.LOCATION_MZONE, description = ((ulong)hollyAngel << 20) | 1
            });
            Require(!AiBattleProbe.TryFindDecisionBlunder(duel, boostTrigger, BitConverter.GetBytes(0), out _, out _),
                "The engine's mandatory Trickstar attack increase was recorded as an AI choice.");
            Require(BitConverter.ToInt32(master.ComputeResponse(duel, prompt), 0) == 7,
                "Master spent a combat-only card on its opening Main Phase.");
            Require(!DuelTactics.TryGetTemporaryBattleTrick(42502956, 0, out _),
                "Ayers Rock Sunrise must be playable for revival before combat.");
            Require(!DuelTactics.TryGetTemporaryBattleTrick(honest, (ulong)honest << 20, out _) &&
                DuelTactics.TryGetTemporaryBattleTrick(honest, ((ulong)honest << 20) | 1, out _) &&
                !DuelTactics.TryGetTemporaryBattleTrick(chalice, (ulong)chalice << 20, out _) &&
                !DuelTactics.TryGetTemporaryBattleTrick(forbiddenLance, (ulong)forbiddenLance << 20, out _) &&
                !DuelTactics.TryGetTemporaryBattleTrick(exodia, (ulong)exodia << 20, out _),
                "Mixed effects or Exodia's lasting attack gain were classified as temporary boosts.");
            SetState(2, YgoConstants.PHASE_MAIN2);
            Require(!DuelTactics.CanSpendBattleTrick(duel, prompt, Effect(rush)),
                "A temporary battle boost remained available after combat.");

            prompt.messageType = YgoConstants.MSG_SELECT_CHAIN;
            SetState(2, YgoConstants.PHASE_DAMAGE);
            typeof(DuelSession).GetProperty(nameof(DuelSession.HasActiveAttack)).SetValue(duel, true);
            duel.AttackerLoc = duel.TargetLoc = YgoConstants.LOCATION_MZONE;
            duel.TargetCon = 1;
            var target = new LiveCardState { code = GeminiElf, controller = 1, attack = 2200, position = YgoConstants.POS_FACEUP_ATTACK };
            duel.Players[1].mzone[0] = target;
            Require(DuelTactics.CanSpendBattleTrick(duel, prompt, Effect(rush)), "A +700 trick was held while it could win combat.");
            var choose = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, min = 1, max = 1,
                SelectionHint = DuelTactics.ApplyTo };
            duel.CurrentChain.Add(new ChainLinkInfo { code = rush, description = (ulong)rush << 20 });
            duel.Players[0].mzone[1] = FieldMonster(Baronne, 1);
            choose.candidates.Add(new SelectableCardItem { code = Baronne, location = YgoConstants.LOCATION_MZONE, sequence = 1 });
            choose.candidates.Add(new SelectableCardItem { code = Stratos, location = YgoConstants.LOCATION_MZONE });
            Require(master.ComputeResponse(duel, choose).SequenceEqual(DuelSession.PackCardSelection(1)),
                "Master applied a temporary boost to an uninvolved higher-ATK monster.");
            duel.CurrentChain.Clear();
            Require(!DuelTactics.CanSpendBattleTrick(duel, prompt, Effect(limiter)), "Limiter was valued on a Warrior.");
            duel.Players[0].mzone[0].race = YgoConstants.RACE_MACHINE;
            Require(!DuelTactics.CanSpendBattleTrick(duel, prompt, Effect(limiter)),
                "Master traded its machine for a nonlethal boost with End Phase destruction.");
            duel.Players[1].lp = 1200;
            Require(DuelTactics.CanSpendBattleTrick(duel, prompt, Effect(limiter)),
                "Master declined a lethal machine boost with no End Phase to pay.");
            target.attack = 1500;
            Require(!DuelTactics.CanSpendBattleTrick(duel, prompt, Effect(rush)), "A resolved win spent a redundant combat boost.");
            target.code = 78371393;
            Require(!DuelTactics.CanSpendBattleTrick(duel, prompt, Effect(neos)), "A burn reflector caused a friendly attack boost.");
            duel.TargetLoc = 0;
            duel.Players[1].lp = 4200;
            Require(DuelTactics.CanSpendBattleTrick(duel, prompt, Effect(neos)), "The boost missed a 4300-point direct lethal.");
            duel.Players[1].lp = 1500;
            Require(!DuelTactics.CanSpendBattleTrick(duel, prompt, Effect(neos)), "The boost was wasted on existing direct lethal.");

            Debug.Log("[VERIFY MASTER COMBAT TRICKS] Opening, Main 2, effect distinction, combat swing, reflection and direct lethal passed.");

            static SelectableCardItem Effect(uint code) => new() { code = code, controller = 0,
                location = YgoConstants.LOCATION_HAND, description = (ulong)code << 20 };
            void SetState(int turn, int phase)
            {
                typeof(DuelSession).GetProperty(nameof(DuelSession.TurnNumber)).SetValue(duel, turn);
                typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(duel, phase);
            }
        }

        private static void VerifyNativeMulcharmyReadiness()
        {
            foreach (uint mulcharmy in new[] { 42141493u, 84192580u, 87126721u })
            foreach (bool setSpell in new[] { false, true })
            {
                uint play = setSpell ? Reinforcement : GeminiElf;
                using var duel = YgoProjectBuilder.StartSeedMatching("Mulcharmy on an empty field",
                    Deck(mulcharmy, play), Empty, Deck(GeminiElf), Empty, true,
                    session => session.Players[0].hand.Any(card => card.code == mulcharmy) &&
                        session.Players[0].hand.Any(card => card.code == play));
                Drive(duel, IsIdle);
                var own = duel.Players[0];
                Require(DuelAiPolicy.ReadyHandInterruptions(own) == 1,
                    $"Mulcharmy {mulcharmy} should count once with an empty field.");
                SubmitIdle(duel, setSpell ? 4 : 0, play);
                Drive(duel, IsIdle);
                Require(duel.RetryCount == 0 && own.hand.Any(card => card.code == mulcharmy) &&
                    (setSpell ? own.szone.Any(card => card is { IsFaceUp: false, code: Reinforcement }) :
                        own.mzone.Any(card => card is { IsFaceUp: true, code: GeminiElf })),
                    $"Could not establish the field for Mulcharmy {mulcharmy}, setSpell={setSpell}.");
                Require(DuelAiPolicy.ReadyHandInterruptions(own) == 0,
                    $"Mulcharmy {mulcharmy} still counted after occupying the field, setSpell={setSpell}.");
            }
        }

        private static void VerifyFollowupChoices()
        {
            const uint rainbow = SignatureTurnPlan.RainbowDark;
            using var duel = new DuelSession();
            duel.SetAiAces(rainbow, 0);
            var own = duel.Players[0];
            own.lp = duel.Players[1].lp = 8000;
            own.szone[YgoConstants.FIELD_ZONE_SEQUENCE] = FieldMonster(12644061);
            var cost = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, min = 1, max = 1,
                SelectionHint = DuelTactics.SendToGrave };
            foreach (uint id in new uint[] { 45236142, 83575471, 46358784 })
                cost.candidates.Add(new SelectableCardItem { code = id, location = YgoConstants.LOCATION_DECK });
            own.hand.Add(FieldMonster(46358784));
            Require(SignatureTurnPlan.ChooseCrystalMill(duel, cost, 12644061) == 2,
                "The spare copy in hand should break a tie over a scarce material.");
            own.hand.Clear();
            own.grave.Add(FieldMonster(45236142));
            Require(SignatureTurnPlan.ChooseCrystalMill(duel, cost, 12644061) == 2 &&
                SignatureTurnPlan.ChooseCrystalMill(duel, cost, 0) == null,
                "Advanced Dark sent a duplicate or consumed the only Ruby when an unused name was available.");
            own.grave.Add(FieldMonster(46358784));
            Require(SignatureTurnPlan.ChooseCrystalMill(duel, cost, 12644061) == 1,
                "The seventh name must outrank a duplicate.");
            var idle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, canBp = true, canEp = true };
            own.mzone[0] = FieldMonster(rainbow);
            own.mzone[1] = FieldMonster(71620241, 1);
            var boost = Effect(rainbow, 0, YgoConstants.LOCATION_MZONE);
            Require(!SignatureTurnPlan.CanBoostRainbowDark(duel, idle, boost),
                "A nonlethal boost banished a stronger ally.");
            duel.Players[1].mzone[0] = FieldMonster(89631139);
            duel.Players[1].lp = 2000;
            own.mzone[1].position = YgoConstants.POS_FACEUP_DEFENSE;
            Require(!SignatureTurnPlan.CanBoostRainbowDark(duel, idle, boost) &&
                DuelTactics.CanProjectCostedBreakerLethal(duel, idle, boost),
                "The planner did not test 5500 ATK over a 3000 ATK target for 2000 LP.");
            duel.Players[1].lp = 2501;
            Require(!DuelTactics.CanProjectCostedBreakerLethal(duel, idle, boost), "A nonlethal ATK bonus was treated as lethal.");
            duel.Players[1].lp = 8000;
            own.mzone[1] = null;
            Require(SignatureTurnPlan.CanBoostRainbowDark(duel, idle, boost), "A grave-only boost was blocked.");
            duel.SetAiAces(SignatureTurnPlan.RedDragonAbyss, 0);
            idle.canBp = false;
            var rival = duel.Players[1].mzone[0] = FieldMonster(GeminiElf);
            rival.attack = 3600;
            own.mzone[0] = FieldMonster(39765958);
            own.mzone[1] = FieldMonster(77360173, 1);
            idle.spSummonable.Add(Effect(36857073, 0, YgoConstants.LOCATION_EXTRA));
            idle.spSummonable.Add(Effect(SignatureTurnPlan.RedDragonAbyss, 0, YgoConstants.LOCATION_EXTRA));
            int? Choose() => SignatureTurnPlan.ChooseAbyssBeforeEnd(duel, idle, _ => true);
            Require(Choose() == 1 && SignatureTurnPlan.ChooseAbyssBeforeEnd(duel, idle, _ => false) == null,
                "Abyss missed a safe end-of-turn upgrade or bypassed a guard.");
            own.mzone[2] = FieldMonster(77360173, 2);
            Require(Choose() == null, "Ambiguous Synchro materials bypassed the planner.");
            own.mzone[2] = null;
            rival.position = YgoConstants.POS_FACEDOWN_DEFENSE;
            Require(Choose() == null, "A hidden attacker caused an unnecessary Synchro upgrade.");
            own.mzone[0] = FieldMonster(66141736);
            own.mzone[1] = FieldMonster(62991792, 1);
            own.mzone[0].position = own.mzone[1].position = YgoConstants.POS_FACEUP_DEFENSE;
            rival.position = YgoConstants.POS_FACEUP_ATTACK;
            rival.attack = 4500;
            duel.Players[1].mzone[1] = FieldMonster(89631139, 1);
            own.lp = 4500;
            Require(Choose() == null, "Abyss exposed a lethal second attack by consuming both defenders.");
            own.lp = 4501;
            Require(Choose() == 1, "A survivable follow-up stopped the upgrade.");
            Debug.Log("[MATCHUP] Crystal variety, attack cost, and constrained Abyss upgrade passed.");
        }

        private static void VerifyNativeRainbowDark()
        {
            // A synthetic material test. Grass prepares seven different Crystal Beast names.
            // No production deck or shuffle is changed to force this setup.
            const uint dark = 12644061, dragon = 79407975, grass = 11110587;
            uint[] beasts = { 45236142, 71620241, 83575471, 18847598, 72843899, 19963185, 46358784 };
            var setup = beasts.SelectMany(code => Enumerable.Repeat(code, 6))
                .Concat(Enumerable.Repeat(grass, 6)).Concat(Enumerable.Repeat(dragon, 6)).Concat(Enumerable.Repeat(dark, 6)).ToArray();
            using var duel = new DuelSession(recordPlanningReplay: true);
            const ulong seed = 7;
            Require(duel.StartNewDuel(setup, Empty, Enumerable.Repeat(GeminiElf, 12).ToArray(), Empty,
                p0GoesFirst: true, seed: new[] { seed, 97UL, 227UL, 53UL },
                playerOpening: new DuelOpening(8000, 7, 0, destinyUses: 0)), "Crystal grave setup failed.");
            Drive(duel, IsIdle);
            duel.SetAiAces(dragon, 0, 120);
            SubmitIdle(duel, 5, dark);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 5, grass);
            var idle = Drive(duel, IsIdle);
            var own = duel.Players[0];
            int offered = idle.spSummonable.FindIndex(c => c.code == dragon);
            Require(offered >= 0, $"Native Dark Dragon was not offered (seed {seed}, grave {own.grave.Count}, field {own.szone[5]?.code}).");
            var master = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
            int answer = Read(master.ComputeWithoutSpeculation(duel, idle));
            Debug.Log($"[MATCHUP] Rainbow seed={seed}, action={answer}, expected={offered << 16 | 1}.");
            Require(answer == (offered << 16 | 1), "Did not select the available 4000 ATK Dark Dragon.");
            duel.SubmitResponseInt(answer);
            int steps = 0;
            while (!own.mzone.Any(c => c?.code == dragon) && steps++ < 18 && !duel.IsFinished)
            {
                if (duel.ActivePrompt == null) duel.StepUntilPrompt();
                var prompt = duel.ActivePrompt;
                if (prompt == null || IsIdle(prompt)) break;
                duel.SubmitResponse(master.ComputeWithoutSpeculation(duel, prompt));
            }
            Require(duel.RetryCount == 0 && own.mzone.Any(c => c?.code == dragon) && own.banished.Count == 7 &&
                own.banished.Select(c => c.code).Distinct().Count() == 7,
                $"Dark Dragon failed to banish seven different monsters (steps {steps}, banished {own.banished.Count}).");
            Debug.Log("[MATCHUP] Dark Dragon cost paid with seven distinct graveyard names.");
        }

        private static void VerifyNativeAceRoutes()
        {
            const uint neos = 89943723, poly = 24094653, miracle = 45906428, sunrise = 22908820;
            const uint shoot = SignatureTurnPlan.FlameShoot, wingman = SignatureTurnPlan.ShiningNeos;
            const uint soul = 62991792, bone = 25784595, rising = 66141736, abyss = SignatureTurnPlan.RedDragonAbyss;
            var policy = DuelAiPolicy.LoadIncluded();
            var links = LinkComboPolicy.LoadIncluded();

            void Resolve(DuelSession duel, uint target)
            {
                var pilot = TacticalAI.CreateMasterOpponent(policy, links);
                for (int step = 0; step < 56 && duel.TurnNumber == 1 && duel.RetryCount == 0; step++)
                {
                    if (duel.Players[0].mzone.Any(c => c?.code == target)) return;
                    if (duel.ActivePrompt == null) { duel.StepUntilPrompt(); continue; }
                    duel.SubmitResponse(pilot.ComputeResponse(duel, duel.ActivePrompt));
                }
                throw new InvalidOperationException($"Did not reach {target}, retries {duel.RetryCount}. " +
                    string.Join(" | ", duel.Logs.TakeLast(14)));
            }

            using (var duel = new DuelSession(recordPlanningReplay: true))
            {
                OpenGxAiFixture(duel, Deck(neos, Stratos, poly, miracle, 75047173), new[] { sunrise, shoot, wingman },
                    8000, 0, f => new[] { neos, Stratos, poly }.All(code => f.hand.Any(c => c.code == code)));
                duel.SetAiAces(0, wingman);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, poly);
                Resolve(duel, wingman);
                var field = duel.Players[0];
                Require(field.mzone.Any(c => c?.code == sunrise) && field.banished.Any(c => c.code == neos) &&
                    field.banished.Any(c => c.code == shoot), "Miracle Fusion spent the field instead of the graveyard.");
            }
            using (var duel = new DuelSession(recordPlanningReplay: true))
            {
                const uint liquid = 59392529;
                OpenGxAiFixture(duel, Deck(neos, Stratos, poly, miracle, liquid, 75047173), new[] { sunrise, shoot, wingman },
                    8000, 0, f => new[] { neos, Stratos, poly, liquid }.All(code => f.hand.Any(c => c.code == code)));
                duel.SetAiAces(0, wingman);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 0, Stratos);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, poly);
                Resolve(duel, shoot);
                var field = duel.Players[0];
                Require(field.mzone.Any(c => c?.code == Stratos) && field.grave.Any(c => c.code == neos) &&
                    field.grave.Any(c => c.code == liquid), "Flame Shoot lost Stratos instead of using the live hand pair.");
            }
            using (var duel = new DuelSession(recordPlanningReplay: true))
            {
                OpenGxAiFixture(duel, Deck(soul, bone, 98396890, GeminiElf, 98173209),
                    new[] { 39765958u, rising, abyss }, 8000, 0,
                    f => f.hand.Any(c => c.code == soul) && f.hand.Any(c => c.code == bone));
                duel.SetAiAces(0, abyss);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 0, soul);
                Resolve(duel, abyss);
                Require(duel.Players[0].grave.Any(c => c.code == rising), "Abyss did not use Red Rising Dragon.");
            }
            Debug.Log("[VERIFY ACE ROUTES] Three native openings and their material checks passed.");
        }

        private static void VerifyMaterialRewardHistory()
        {
            const uint dotscaper = 18789533;
            using var duel = new DuelSession(recordPlanningReplay: true);
            OpenGxAiFixture(duel, Deck(Foolish, dotscaper, GeminiElf), Empty, 8000, 0,
                f => f.hand.Any(c => c.code == Foolish));
            Drive(duel, IsIdle);
            SubmitIdle(duel, 5, Foolish);
            var revive = Drive(duel, p => p.messageType == YgoConstants.MSG_SELECT_EFFECTYN ||
                IncludesChainEffect(p, dotscaper), dotscaper);
            duel.SubmitResponseInt(revive.messageType == YgoConstants.MSG_SELECT_EFFECTYN
                ? 1 : revive.candidates.FindIndex(c => c.code == dotscaper));
            Drive(duel, IsIdle);
            Require(duel.Players[0].mzone.Any(c => c?.code == dotscaper) &&
                duel.LastActivationTurn(0, dotscaper, YgoConstants.LOCATION_GRAVE) == 1 &&
                duel.LastActivationTurn(1, dotscaper, YgoConstants.LOCATION_GRAVE) == -1 &&
                duel.LastActivationTurn(0, dotscaper, YgoConstants.LOCATION_REMOVED) == -1,
                "Dotscaper's once-per-duel revival was attributed to the wrong seat or zone.");
            duel.SubmitResponseInt(7);
            Drive(duel, IsIdle);
            using var restored = duel.ReplayForPlanning(() => false);
            Require(restored != null && restored.TurnNumber == 2 &&
                restored.LastActivationTurn(0, dotscaper, YgoConstants.LOCATION_GRAVE) == 1,
                "Replay forgot the once-per-duel material reward on a new turn.");
            restored.CurrentChain.Add(new ChainLinkInfo { code = LinkComboPolicy.CodeGenerator });
            var send = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, min = 1, max = 1,
                SelectionHint = DuelTactics.SendToGrave, candidates = {
                    new SelectableCardItem { code = dotscaper, location = YgoConstants.LOCATION_DECK } } };
            Require(LinkComboPolicy.ChooseSupport(restored, send) == null,
                "Code Generator forced another Dotscaper after spending the revival.");
            Debug.Log("[VERIFY MATERIAL HISTORY] Native grave activation survived a replay and a turn change.");
        }

        private static void VerifyAceRouteGuards()
        {
            using var duel = new DuelSession();
            var own = duel.Players[0];
            var rival = duel.Players[1];
            var master = TacticalAI.CreateMasterOpponent(null, null);
            var exit = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, canEp = true };
            Require(master.CanAnswerWithoutReplay(duel, exit), "Empty Main Phase replayed the entire duel.");
            exit.activatable.Add(Effect(Upstart, 0));
            Require(!master.CanAnswerWithoutReplay(duel, exit), "A fresh activation bypassed the native planner.");
            var battle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_BATTLECMD, canM2 = true };
            Require(master.CanAnswerWithoutReplay(duel, battle), "Empty Battle Phase replayed the entire duel.");
            battle.attackable.Add(Effect(GeminiElf, 0, YgoConstants.LOCATION_MZONE));
            Require(!master.CanAnswerWithoutReplay(duel, battle), "A legal attack bypassed the native planner.");

            const uint bone = 25784595, soul = 62991792, rising = 66141736, abyss = SignatureTurnPlan.RedDragonAbyss;
            var link = new ChainLinkInfo { triggerPlayer = 0, code = bone };
            duel.CurrentChain.Add(link);
            var level = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_OPTION,
                options = { ((ulong)bone << 20) | 3, ((ulong)bone << 20) | 4 } };
            own.mzone[0] = FieldMonster(bone);
            own.mzone[1] = FieldMonster(soul, 1);
            own.extra.Add(FieldMonster(abyss));
            duel.SetAiAces(abyss, 0);
            Require(SignatureTurnPlan.ChooseResonatorRoute(duel, level) == null, "Missing Red Rising was ignored.");
            own.extra.Add(FieldMonster(rising));
            Require(Read(master.ComputeResponse(duel, level)) == 1, "Bone did not choose the legal level decrease.");
            level.options.Reverse();
            Require(SignatureTurnPlan.ChooseResonatorRoute(duel, level) == 0, "Bone assumed the option order.");
            rival.szone[0] = new LiveCardState { code = 47355498, position = YgoConstants.POS_FACEUP_ATTACK };
            Require(SignatureTurnPlan.ChooseResonatorRoute(duel, level) == null, "Bone ignored a public graveyard lock.");
            rival.szone[0].position = YgoConstants.POS_FACEDOWN_DEFENSE;
            Require(SignatureTurnPlan.ChooseResonatorRoute(duel, level) == 0, "Bone inspected a hidden spell.");
            link.negated = true;
            Require(SignatureTurnPlan.ChooseResonatorRoute(duel, level) == null, "A negated effect forced the route.");
            duel.SetAiAces(0, 0);
            link.negated = false;
            Require(SignatureTurnPlan.ChooseResonatorRoute(duel, level) == null, "A different deck inherited the Abyss route.");

            const uint talker = 45462149, conflict = LinkComboPolicy.CynetConflict, micro = LinkComboPolicy.MicroCoder;
            rival.hand.Add(FieldMonster(micro));
            rival.extra.Add(FieldMonster(talker));
            rival.mzone[0] = FieldMonster(LinkComboPolicy.LadyDebug);
            rival.mzone[0].position = YgoConstants.POS_FACEDOWN_DEFENSE;
            Require(!new DuelDeckStrategy.OpponentPlan(duel, 0).LinkEngine, "Private Link information influenced counterplay.");
            rival.mzone[0].position = YgoConstants.POS_FACEUP_ATTACK;
            rival.grave.Add(FieldMonster(micro));
            Require(new DuelDeckStrategy.OpponentPlan(duel, 0).KeyPlay(LinkTurnPlan.TranscodeTalker),
                "Public Link recursion was not identified.");
            own.mzone[0] = FieldMonster(talker);
            own.extra.Add(FieldMonster(LinkComboPolicy.DecodeIntegration));
            link.code = micro;
            SelectableCardItem Item(uint code, uint location) => new() { code = code, location = location };
            var add = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, min = 1, max = 1,
                SelectionHint = DuelTactics.AddToHand, candidates = { Item(36368606, YgoConstants.LOCATION_DECK),
                    Item(conflict, YgoConstants.LOCATION_DECK), Item(LinkTurnPlan.CynetCodec, YgoConstants.LOCATION_DECK) } };
            Require(LinkComboPolicy.ChooseSupport(duel, add) == 1, "Micro Coder missed a live negate.");
            own.szone[0] = new LiveCardState { code = conflict };
            Require(LinkComboPolicy.ChooseSupport(duel, add) == 2, "Micro Coder duplicated a set Conflict.");
            var material = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_UNSELECT_CARD,
                SelectionHint = LinkComboPolicy.LinkMaterial, candidates = { Item(talker, YgoConstants.LOCATION_MZONE),
                    Item(micro, YgoConstants.LOCATION_HAND) } };
            Require(LinkComboPolicy.ChooseMaterial(duel, material, LinkComboPolicy.DecodeIntegration, true) == 1,
                "An unused hand material lost to a field body.");
            Require(LinkComboPolicy.ChooseMonsterZone(own, 0x24, LinkComboPolicy.DecodeIntegration) == 5,
                "Integration missed its available Extra Monster Zone.");
            const uint favorite = 75047173, neos = 89943723;
            duel.SetAiAces(0, SignatureTurnPlan.ShiningNeos);
            link.code = favorite;
            link.triggerPlayer = 1;
            rival.mzone[0] = FieldMonster(SignatureTurnPlan.ShiningNeos);
            rival.extra.Add(FieldMonster(SignatureTurnPlan.ShiningNeos));
            rival.banished.Add(FieldMonster(SignatureTurnPlan.FlameShoot));
            rival.banished.Add(FieldMonster(neos));
            var fusion = new DuelPrompt { playerId = 1, messageType = YgoConstants.MSG_SELECT_CARD,
                min = 1, max = 1, SelectionHint = 509, candidates = {
                    new SelectableCardItem { code = 22908820, controller = 1, location = YgoConstants.LOCATION_EXTRA },
                    new SelectableCardItem { code = SignatureTurnPlan.ShiningNeos, controller = 1, location = YgoConstants.LOCATION_EXTRA } } };
            Require(ReadIndex(master.ComputeResponse(duel, fusion)) == 1 &&
                ReadIndex(master.ForkForComboSearch().ComputeResponse(duel, fusion)) == 1,
                "Projected and live Favorite Contact disagreed on the banished Wingman pair.");
            var materials = new DuelPrompt { playerId = 1, messageType = YgoConstants.MSG_SELECT_UNSELECT_CARD,
                SelectionHint = 511, candidates = {
                    new SelectableCardItem { code = neos, controller = 1, location = YgoConstants.LOCATION_MZONE },
                    new SelectableCardItem { code = neos, controller = 1, location = YgoConstants.LOCATION_REMOVED } } };
            Require(BitConverter.ToInt32(master.ComputeResponse(duel, materials), 4) == 1,
                "Favorite Contact spent a field monster instead of the face-up banished copy.");
            Require(SignatureTurnPlan.ChooseWingmanMaterial(duel, materials, new ChainLinkInfo { code = favorite }) == null,
                "The material choice leaked into a different chain link.");
            static int ReadIndex(byte[] response) => BitConverter.ToInt32(response, 8);
            Debug.Log("[VERIFY ACE GUARDS] Checked replay exits, legal options, public information and Link selection.");
        }

        private static void VerifyPublicMatchupDecisions()
        {
            const uint junk = 63977008, soul = 62991792, archfiend = 99177923, launcher = 66957584;
            const uint darkLaw = 58481572, twin = 74157028, rampage = 84058253, cyberEnd = 1546123;
            using var duel = new DuelSession();
            var own = duel.Players[0];
            var rival = duel.Players[1];
            own.mzone[0] = FieldMonster(darkLaw);
            rival.hand.Add(FieldMonster(junk));
            rival.extra.Add(FieldMonster(77075360));
            rival.mzone[0] = FieldMonster(soul);
            rival.mzone[0].position = YgoConstants.POS_FACEDOWN_DEFENSE;
            rival.szone[0] = new LiveCardState { code = launcher, position = YgoConstants.POS_FACEDOWN_DEFENSE };
            var hidden = new DuelDeckStrategy.OpponentPlan(rival);
            Require(!hidden.Synchro && !hidden.GraveEngine && !hidden.Fusion,
                "Private hand, Extra Deck or face-down cards influenced opponent inference.");
            rival.mzone[0] = null;
            rival.szone[0] = null;
            rival.hand.Clear();
            rival.extra.Clear();
            rival.grave.Add(FieldMonster(junk));
            rival.grave.Add(FieldMonster(soul));
            var revealed = new DuelDeckStrategy.OpponentPlan(rival);
            Require(revealed.Synchro && revealed.KeyPlay(66141736), "Public Synchron/Resonator setup was missed.");
            rival.grave.Clear();
            rival.grave.Add(FieldMonster(GeminiElf));
            rival.grave.Add(FieldMonster(GeminiElf));
            double Board() => ComboSearch.BoardValue(duel, 0, canBattle: false, master: true);
            double ordinary = Board();
            rival.grave.Clear();
            rival.grave.Add(FieldMonster(archfiend));
            rival.grave.Add(new LiveCardState { code = launcher });
            Require(Board() > ordinary && new DuelDeckStrategy.OpponentPlan(rival).KeyPlay(archfiend),
                "Dark Law should be worth more against public Infernity cards than inert cards.");
            duel.CurrentChain.Add(new ChainLinkInfo { code = archfiend, triggerPlayer = 1,
                triggerLoc = YgoConstants.LOCATION_MZONE });
            var ash = new SelectableCardItem { code = Ash, controller = 0, location = YgoConstants.LOCATION_HAND };
            Require(DuelTactics.ChokepointPriority(duel, new DuelPrompt { playerId = 0 }, ash) >= 4,
                "The Infernity search did not receive priority for a live Ash response.");
            duel.CurrentChain.Clear();
            double before = Board();
            duel.SetAiAces(darkLaw, 0);
            Require(Board() > before && Board() - before < .5, "The ace preference must be a small tie-break.");
            own.mzone[0] = FieldMonster(GeminiElf);
            double lowBody = Board();
            duel.SetAiAces(GeminiElf, 0);
            Require(Board() == lowBody, "A low-stat signature card displaced a stronger starter.");
            own.mzone[0] = null;
            var fusion = new DuelPrompt { playerId = 0, min = 1, max = 1 };
            foreach (uint code in new[] { rampage, twin, cyberEnd })
                fusion.candidates.Add(new SelectableCardItem { code = code, controller = 0, location = YgoConstants.LOCATION_EXTRA });
            rival.lp = 8000;
            Require(DuelAiPolicy.ChooseSummonTarget(duel, fusion, DuelAiPolicy.PowerBond) == 1,
                "Cyber Twin's two direct attacks were undervalued.");
            rival.mzone[0] = FieldMonster(GeminiElf);
            rival.mzone[0].position = YgoConstants.POS_FACEUP_DEFENSE;
            rival.lp = 6000;
            Require(DuelAiPolicy.ChooseSummonTarget(duel, fusion, DuelAiPolicy.PowerBond) == 2,
                "Cyber End should pierce for lethal instead of attacking a defender twice.");
            own.mzone[0] = FieldMonster(cyberEnd);
            own.mzone[0].attack = 8000;
            rival.mzone[1] = FieldMonster(23995346, 1);
            var battle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_BATTLECMD, playerId = 0 };
            battle.attackable.Add(new SelectableCardItem { code = cyberEnd, sequence = 0 });
            Require(DuelCombat.FindLethal(duel, battle)?.Target == 0, "Piercing lethal missed the lower DEF target.");
            own.mzone[0].effectsDisabled = true;
            Require(DuelCombat.FindLethal(duel, battle) == null, "Negated Cyber End still dealt piercing damage.");
            own.mzone[0] = rival.mzone[1] = null;
            rival.szone[0] = new LiveCardState { position = YgoConstants.POS_FACEDOWN_DEFENSE };
            rival.szone[1] = new LiveCardState { position = YgoConstants.POS_FACEDOWN_DEFENSE };
            rival.lp = 8000;
            Require(DuelAiPolicy.ChooseSummonTarget(duel, fusion, DuelAiPolicy.PowerBond) == 0,
                "Rampage should clear two back-row cards without inspecting their identities.");
        }

        private static void VerifyPublicCounterCosts()
        {
            using var duel = new DuelSession();
            var own = duel.Players[0];
            var rival = duel.Players[1];
            bool Ready(uint code, bool inspect = true)
            {
                var monster = own.mzone[0];
                return DuelAiPolicy.HasReadyMonsterInteraction(duel, 0, monster, CardDatabase.Get(code), inspect);
            }
            const uint mechaba = DuelAiPolicy.Mechaba;
            own.mzone[0] = FieldMonster(mechaba);
            rival.grave.Add(FieldMonster(DuelAiPolicy.PowerBond));
            rival.grave.Add(FieldMonster(24094653));
            var plan = new DuelDeckStrategy.OpponentPlan(duel, 0);
            Require(plan.Fusion && !Ready(mechaba) && plan.CounterValue(duel, 0, mechaba) == 0,
                "An empty hand should not fund Mechaba.");
            double empty = ComboSearch.BoardValue(duel, 0, canBattle: false, master: true);
            own.hand.Add(FieldMonster(GeminiElf));
            Require(Ready(mechaba) && plan.CounterValue(duel, 0, mechaba) == 0,
                "A monster cannot be sent to negate a Fusion Spell.");
            own.hand[0] = FieldMonster(Reinforcement);
            Require(plan.CounterValue(duel, 0, mechaba) > 0 &&
                ComboSearch.BoardValue(duel, 0, canBattle: false, master: true) > empty + 2,
                "Mechaba did not gain value with a usable Spell cost.");
            rival.szone[0] = FieldMonster(30241314);
            Require(!Ready(mechaba), "A public Macro Cosmos did not block a send-to-GY cost.");
            rival.szone[0] = null;
            own.hand[0] = new LiveCardState();
            Require(Ready(mechaba, false), "Public evaluation relied on an opponent's private hand identity.");
            own.mzone[0] = FieldMonster(DuelAiPolicy.DawnDragster);
            own.mzone[0].level = 2;
            Require(!Ready(DuelAiPolicy.DawnDragster), "Dragster needed two levels to spare.");
            own.mzone[0].level = 3;
            Require(Ready(DuelAiPolicy.DawnDragster) && plan.CounterValue(duel, 0, DuelAiPolicy.DawnDragster) > 0,
                "An available Dragster did not answer opposing Spells.");
            own.mzone[0] = FieldMonster(DuelAiPolicy.Barkion);
            own.grave.Add(FieldMonster(GeminiElf));
            Require(!Ready(DuelAiPolicy.Barkion), "Barkion was credited with only one card in the GY.");
            own.grave.Add(FieldMonster(GeminiElf));
            Require(Ready(DuelAiPolicy.Barkion), "Barkion lost its two-card cost.");
            own.mzone[0] = FieldMonster(DuelAiPolicy.Chevalier);
            Require(!Ready(DuelAiPolicy.Chevalier), "Chevalier cannot protect the field on the opponent's turn.");
        }

        private static void VerifyMasterChoosesOneNegation()
        {
            const uint meltdown = 47679935, aleister = 86120751, invocation = 74063034, veiler = 97268402;
            using var duel = YgoProjectBuilder.StartSeedMatching("Aleister response window",
                Deck(meltdown, aleister, invocation), Empty, Deck(Ash, Imperm, veiler), Empty, true,
                current => new[] { meltdown, aleister }.All(code => current.Players[0].hand.Any(c => c.code == code)) &&
                    new[] { Ash, Imperm, veiler }.All(code => current.Players[1].hand.Any(c => c.code == code)));
            SubmitIdle(duel, 5, meltdown);
            Drive(duel, IsIdle, aleister);
            SubmitIdle(duel, 0, aleister);
            var trigger = Drive(duel, p => p.messageType == YgoConstants.MSG_SELECT_EFFECTYN || IncludesChainEffect(p, aleister));
            duel.SubmitResponseInt(trigger.messageType == YgoConstants.MSG_SELECT_EFFECTYN ? 1 :
                trigger.candidates.FindIndex(c => c.code == aleister));
            var choice = Drive(duel, p => IncludesChainEffect(p, veiler) && IncludesChainEffect(p, Imperm)
                && IncludesChainEffect(p, Ash));
            int Decide() => Read(TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded())
                .ComputeResponse(duel, choice));
            int selected = Decide();
            Require(selected >= 0 && choice.candidates[selected].code == veiler,
                "Master failed to preserve Ash and Impermanence while Veiler could suppress the live searcher.");
            choice.candidates.Reverse();
            int reversed = Decide();
            Require(reversed >= 0 && choice.candidates[reversed].code == veiler,
                "Master depended on the engine's ordering of equivalent responses.");
            choice.candidates.Reverse();
            int before = duel.Players[0].hand.Count(c => c.code == invocation);
            duel.SubmitResponseInt(selected);
            Drive(duel, IsIdle, aleister);
            Require(duel.RetryCount == 0 && duel.Players[0].hand.Count(c => c.code == invocation) == before &&
                duel.Players[0].mzone.Any(c => c?.code == aleister && c.effectsDisabled),
                "The selected response did not stop Aleister's native search.");
        }

        private static void VerifyReadyBoardValue()
        {
            const uint dpe = 60461804, herald = 48546368, fairy = 39618799;
            using var duel = new DuelSession();
            var own = duel.Players[0];
            const uint conflict = 7403341, transcode = 46947713, firewall = 5043010;
            var trap = CardDatabase.Get(conflict);
            own.szone[0] = new LiveCardState { code = conflict, position = YgoConstants.POS_FACEDOWN_DEFENSE };
            own.mzone[0] = FieldMonster(firewall);
            Require(DuelAiPolicy.BackrowFieldCondition(own, trap) == false,
                "A Firewall Dragon alone must not make Cynet Conflict usable.");
            own.mzone[0] = FieldMonster(transcode);
            Require(DuelAiPolicy.BackrowFieldCondition(own, trap) == true &&
                DuelAiPolicy.ReadyInteractionCount(duel, 0, inspectPrivateCards: true) == 1,
                "A face-up Code Talker must make the set Counter Trap usable.");
            own.szone[0] = null;
            own.mzone[0] = new LiveCardState { code = dpe, controller = 0, attack = 2500, baseAttack = 2500,
                position = YgoConstants.POS_FACEUP_ATTACK };
            own.mzone[1] = new LiveCardState { code = herald, controller = 0, attack = 2000, baseAttack = 2000,
                position = YgoConstants.POS_FACEUP_DEFENSE };
            Require(DuelAiPolicy.ReadyInteractionCount(duel, 0, inspectPrivateCards: true) == 1,
                "Endboard values did not distinguish available removal from a negate with no payment.");
            own.hand.Add(new LiveCardState { code = fairy, race = YgoConstants.RACE_FAIRY });
            Require(DuelAiPolicy.ReadyInteractionCount(duel, 0, inspectPrivateCards: true) == 2,
                "An affordable Fairy negate did not count on its endboard.");
            own.mzone[0].effectsDisabled = true;
            Require(DuelAiPolicy.ReadyInteractionCount(duel, 0, inspectPrivateCards: true) == 1,
                "A disabled effect was counted as live interaction.");
            own.mzone[0].attack = 5000;
            Require(DuelAiPolicy.StableAttack(own.mzone[0], CardDatabase.Get(dpe), canBattle: false) == 2500,
                "The endboard kept an attack increase that is irrelevant after combat.");
            Require(ComboSearch.BoardValue(duel, 0, canBattle: false, master: true, turnEndVerified: true) >
                ComboSearch.BoardValue(duel, 0, canBattle: false, master: true),
                "An increase that survived the confirmed turn transition was discarded.");
            var lower = new SelectableCardItem { code = 12014404, location = YgoConstants.LOCATION_EXTRA };
            Require(DuelAiPolicy.NeedsAceMaterialProjection(own, lower), "Master risks both established aces on an unproven Xyz.");
            own.mzone[2] = FieldMonster(Stratos);
            Require(DuelAiPolicy.NeedsAceMaterialProjection(own, lower), "An unrelated disposable body must not bypass the native material check.");
            Require(ComboSearch.IsPaidAceUpgrade(4, 4.02, true, false) &&
                ComboSearch.IsPaidAceUpgrade(4, 2, true, true) &&
                !ComboSearch.IsPaidAceUpgrade(4, 2, true, false) &&
                !ComboSearch.IsPaidAceUpgrade(4, 5, false, false),
                "Projected ace trades did not distinguish verified upgrades and lethal from a downgrade.");

            own.hand.Clear();
            own.deckCount = 30;
            own.hand.Add(new LiveCardState { code = Ash });
            own.hand.Add(new LiveCardState { code = Ash });
            double duplicate = ComboSearch.BoardValue(duel, 0, canBattle: false, master: true);
            own.hand[1].code = DuelTactics.MaxxC;
            double distinct = ComboSearch.BoardValue(duel, 0, canBattle: false, master: true);
            Require(DuelAiPolicy.ReadyHandInterruptions(own) == 2 && distinct > duplicate,
                "Master valued two copies of the same once-per-turn handtrap as two distinct interruptions.");
            own.deckCount = 2;
            own.hand.Add(new LiveCardState { code = DuelTactics.CalledBy });
            own.hand.Add(new LiveCardState { code = DuelTactics.InfiniteImpermanence });
            Require(DuelAiPolicy.ReadyHandInterruptions(own) == 1,
                "Master valued an unsafe draw handtrap or interruption that still needed to be Set.");
        }

        private static void VerifyUnconfirmedLethalScore()
        {
            using var duel = new DuelSession();
            typeof(DuelSession).GetProperty(nameof(DuelSession.TurnNumber)).SetValue(duel, 2);
            duel.Players[0].mzone[0] = FieldMonster(Stratos);
            duel.Players[1].lp = 1801;
            double aboveAttack = ComboSearch.BoardValue(duel, 0, canBattle: true, master: true);
            duel.Players[1].lp = 1800;
            double atAttack = ComboSearch.BoardValue(duel, 0, canBattle: true, master: true);
            Require(atAttack > aboveAttack && atAttack - aboveAttack < .1,
                "An unverified attack total jumped ahead of other lines before the native battle simulation.");
        }

        private static void VerifyNativeFieldDrawPlanning()
        {
            const uint fallenParadise = 13301895, hamon = 32491822;
            using var duel = new DuelSession(recordPlanningReplay: true);
            var main = Deck(GeminiElf);
            Require(duel.StartNewDuel(main, Empty, main.Append(hamon).ToArray(), Empty,
                p0GoesFirst: false, seed: new[] { 37UL, 29UL, 71UL, 97UL },
                opponentOpening: new DuelOpening(8000, 0, fallenParadise, destinyUses: 0, deckMonster: hamon)),
                "Could not start the native field draw fixture.");
            var prompt = Drive(duel, IsIdle);
            var own = duel.Players[prompt.playerId];
            int drawIndex = prompt.activatable.FindIndex(card => card.code == fallenParadise);
            Require(drawIndex >= 0 && ComboSearch.IsPublicFieldDraw(own, prompt.activatable[drawIndex]),
                "Fallen Paradise did not offer its draw with Hamon already on the field.");
            var master = new TacticalAI(null, searchCombos: true) { Difficulty = AIDifficulty.Master };
            Require(new ComboSearch().Choose(duel, prompt, master) == ((drawIndex << 16) | 5),
                "Master discarded the proven draw when the newly drawn cards became unknown.");
            int previous = own.hand.Count;
            DuelSession reopened = null;
            int replayPauses = 0;
            foreach (var state in duel.ReplayForPlanning(() => false, () => true))
            {
                if (state != null) reopened = state;
                else replayPauses++;
            }
            using (var sliced = reopened)
            {
                Require(replayPauses >= main.Length * 2 && sliced?.ActivePrompt?.messageType == prompt.messageType,
                    "The replay did not yield while loading both decks and restore the same native prompt.");
                int resolutionPauses = 0;
                foreach (bool paused in sliced.SubmitPlanningResponse(BitConverter.GetBytes((drawIndex << 16) | 5),
                    () => true, preserveDeckSelection: false))
                    if (paused) resolutionPauses++;
                Drive(sliced, IsIdle);
                Require(resolutionPauses > 0 && sliced.Players[prompt.playerId].hand.Count == previous + 2 &&
                    own.hand.Count == previous && sliced.RetryCount == 0,
                    "Resuming a paused native draw changed the response or the live session.");
            }
            duel.SubmitResponseInt((drawIndex << 16) | 5);
            Drive(duel, IsIdle);
            Require(own.hand.Count == previous + 2 && own.mzone.Any(card => card?.code == hamon) && duel.RetryCount == 0,
                "The native draw did not preserve Hamon or gain both cards.");
            Require(!ComboSearch.HasSafeDrawGain(2, 0, 10, 8000, 8000) &&
                !ComboSearch.HasSafeDrawGain(2, 2, 0, 8000, 8000) &&
                !ComboSearch.HasSafeDrawGain(2, 2, 10, 1000, 500),
                "A draw with no net gain, an empty deck, or a life loss received the safe draw benefit.");
            Debug.Log("[VERIFY MASTER FIELD DRAW] Native Fallen Paradise draw, no field loss, no hidden card selection.");
        }

        private static void VerifyIronWolfDirectLethal()
        {
            const uint ironWolf = 49121795, machine = 42940404, defender = 65240384;
            foreach (bool negated in new[] { false, true })
            {
                using var duel = new DuelSession(recordPlanningReplay: true);
                ulong seed = 16;
                do
                {
                    Require(duel.StartNewDuel(negated ? Deck(defender, DuelTactics.EffectVeiler) : Deck(defender),
                        Empty, Deck(machine), new[] { ironWolf }, p0GoesFirst: false,
                        seed: new[] { ++seed, 29UL, 71UL, 97UL },
                        playerOpening: new DuelOpening(2000, negated ? 5 : 0, 0, destinyUses: 0),
                        opponentOpening: new DuelOpening(8000, 5, machine, destinyUses: 0, deckMonster: machine)),
                        "Could not start the Iron Wolf fixture.");
                    Require(seed <= 40, "The Iron Wolf fixture could not draw its negation and defender.");
                } while (negated && !new[] { defender, DuelTactics.EffectVeiler }.All(code =>
                    duel.Players[1].hand.Any(card => card.code == code)));
                Drive(duel, IsIdle);
                SubmitIdle(duel, 1, ironWolf);
                Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_POSITION && prompt.promptCardCode == ironWolf);
                duel.SubmitResponseInt(negated ? (int)YgoConstants.POS_FACEUP_ATTACK : (int)YgoConstants.POS_FACEUP_DEFENSE);
                Drive(duel, IsIdle);
                duel.SubmitResponseInt(7);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 3, defender);
                Drive(duel, IsIdle);
                duel.SubmitResponseInt(7);

                var main = Drive(duel, IsIdle);
                Require(!duel.HasGrantedDirectAttackLethal(0) && !DuelCombat.CanCloseBattleFromMain(duel, 0),
                    "Iron Wolf's presence must not imply direct-attack permission.");
                SubmitIdle(duel, 5, ironWolf);
                var grant = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD && prompt.SelectionHint == 514);
                Require(!duel.HasGrantedDirectAttackLethal(0), "An unresolved choice should not grant direct-attack permission.");
                duel.SubmitResponse(DuelSession.PackCardSelection(grant.candidates.FindIndex(card => card.code == ironWolf)));
                if (negated)
                {
                    var veil = Drive(duel, prompt => IncludesChainEffect(prompt, DuelTactics.EffectVeiler));
                    duel.SubmitResponseInt(veil.candidates.FindIndex(card => card.code == DuelTactics.EffectVeiler));
                    Drive(duel, IsIdle, ironWolf);
                    Require(!duel.HasGrantedDirectAttackLethal(0) && duel.RetryCount == 0,
                        "A negated Iron Wolf must not leave a direct-attack permission.");
                    continue;
                }

                Drive(duel, IsIdle);
                Require(!duel.HasGrantedDirectAttackLethal(0), "A granted attacker in Defense Position cannot win yet.");
                SubmitIdle(duel, 2, ironWolf);
                main = Drive(duel, IsIdle);
                var master = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
                while (!master.AdvanceComboPlanning(duel, main)) { }
                byte[] enterBattle = master.ComputeWithoutSpeculation(duel, main);
                Require(duel.HasGrantedDirectAttackLethal(0) && Read(enterBattle) == 6,
                    "The Master AI passed a native direct lethal after repositioning the granted attacker.");
                duel.SubmitResponse(enterBattle);
                var battle = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_BATTLECMD);
                duel.SubmitResponse(master.ComputeResponse(duel, battle));
                var direct = Drive(duel, prompt => prompt.IsDirectAttackChoice);
                duel.SubmitResponse(master.ComputeResponse(duel, direct));
                Require(duel.IsFinished && duel.Winner == 0 && duel.RetryCount == 0,
                    "Iron Wolf did not finish the duel using its verified legal direct attack.");
            }
        }

        private static void VerifyNativeBattlePlanningSlices()
        {
            using var duel = new DuelSession(recordPlanningReplay: true);
            Require(duel.StartNewDuel(Deck(GeminiElf), Empty, Deck(GeminiElf), Empty,
                seed: new[] { 11UL, 29UL, 71UL, 97UL },
                playerOpening: new DuelOpening(3000, 5, 0, destinyUses: 0),
                opponentOpening: new DuelOpening(8000, 5, GeminiElf, destinyUses: 0)),
                "Could not start the native battle fixture.");
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 0, GeminiElf);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(6);
            var battle = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_BATTLECMD);
            var master = new TacticalAI(null, searchCombos: true) { Difficulty = AIDifficulty.Master };
            var lethal = DuelCombat.FindLethal(duel, battle);
            Require(battle.attackable.Count == 2 && lethal.HasValue && lethal.Value.Target == null,
                "Expected two direct attacks to be necessary for lethal.");
            var slices = DuelCombat.VerifyDirectAttackOrderInSlices(duel, battle, lethal.Value.Attacker, master, () => true).ToArray();
            Require(slices.Any(slice => !slice.HasValue) && slices.LastOrDefault() is int candidate &&
                battle.attackable[candidate].directAttackable && ReferenceEquals(duel.ActivePrompt, battle) && duel.Players[0].lp == 3000,
                "Sliced battle proof did not return a legal decision or modified the live duel.");
            for (int frame = 0; !master.AdvanceComboPlanning(duel, battle); frame++)
                Require(frame < 256, "Battle decision did not complete.");
            int selected = Read(master.ComputeResponse(duel, battle));
            Require((selected & 0xffff) == 1 && battle.attackable[selected >> 16].directAttackable && duel.RetryCount == 0,
                "The prepared battle decision did not choose a legal direct attack.");
            var detachedMaster = new TacticalAI(null, searchCombos: true) { Difficulty = AIDifficulty.Master };
            var pending = new DetachedAiPlanning(detachedMaster, duel, battle);
            TacticalAI detached;
            string error;
            while (!pending.TryTake(battle, out detached, out error)) System.Threading.Thread.Sleep(1);
            Require(detached != null && error == null && Read(detached.ComputeWithoutSpeculation(duel, battle)) == selected &&
                ReferenceEquals(duel.ActivePrompt, battle), "The detached Master chose a different attack or touched the live prompt.");
            var abandoned = new DetachedAiPlanning(detachedMaster, duel, battle);
            Require(abandoned.TryTake(new DuelPrompt(), out var stale, out _) && stale == null,
                "A detached decision was applied to a different prompt.");
            Debug.Log("[VERIFY MASTER BATTLE PLANNING] Native battle proof can yield and preserve the live duel.");
        }

        private static void VerifyNativeAccesscodeBattleWin()
        {
            const uint goblin = 78658564, beelze = 34408491;
            foreach (var (blocker, setTrap, expected) in new[]
            {
                (goblin, false, true), (beelze, false, false), (goblin, true, false),
            })
            {
                using var duel = StartAccesscodeBattle(blocker, setTrap);
                var main = duel.ActivePrompt;
                int accesscode = main.spSummonable.FindIndex(card => card.code == DuelTactics.Accesscode);
                Require(accesscode >= 0, "The native Accesscode fixture did not offer a legal Link Summon.");
                var links = LinkComboPolicy.LoadIncluded();
                var master = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), links);
                int summon = (accesscode << 16) | 1;
                Require(DuelCombat.VerifyEffectWin(duel, main, summon, master, allowBattle: true) == expected,
                    $"Accesscode lethal verification did not respect blocker {blocker}, hidden Trap {setTrap}.");
                if (!expected) continue;

                bool ready = false;
                for (int slice = 0; slice < 512 && !ready; slice++) ready = master.AdvanceComboPlanning(duel, main);
                Require(ready && Read(master.ComputeWithoutSpeculation(duel, main)) == summon,
                    "The sliced Master planner did not select the engine-verified winning summon.");
                duel.SubmitResponseInt(summon);
                for (int move = 0; move < 30 && !duel.IsFinished; move++)
                {
                    if (duel.ActivePrompt == null) duel.StepUntilPrompt();
                    if (duel.IsFinished) break;
                    var prompt = duel.ActivePrompt;
                    Require(prompt != null && prompt.playerId == 1, "Unexpected interruption in uncontested Accesscode fixture.");
                    duel.SubmitResponse(master.ComputeResponse(duel, prompt));
                }
                Require(duel.IsFinished && duel.Winner == 1 && duel.RetryCount == 0,
                    "The live Master policy did not finish the verified Accesscode battle line.");
            }
        }

        private static DuelSession StartAccesscodeBattle(uint blocker, bool setTrap)
        {
            const uint cyberDragon = 70095154, tin = 18063928, stratos = 40044918, maximus = 81524756;
            const uint almiraj = 60303245, mirrorForce = 44095762, goblin = 78658564;
            var starters = new[] { cyberDragon, tin, stratos, maximus };
            var duel = new DuelSession(recordPlanningReplay: true);
            try
            {
                bool ready = false;
                for (ulong seed = 1; seed <= 40 && !ready; seed++)
                {
                    Require(duel.StartNewDuel(Deck(starters), new[] { almiraj, DuelTactics.Accesscode },
                        Deck(setTrap ? mirrorForce : goblin), Array.Empty<uint>(), p0GoesFirst: false,
                        seed: new[] { seed, 29UL, 71UL, 97UL }, opponentOpening: new DuelOpening(1900, 5, blocker, destinyUses: 0)),
                        "Failed to start native Accesscode fixture.");
                    ready = starters.All(code => duel.Players[1].hand.Any(card => card.code == code));
                }
                Require(ready, "The native Accesscode fixture did not draw its four starters.");
                Drive(duel, IsIdle);
                if (setTrap)
                {
                    SubmitIdle(duel, 4, mirrorForce);
                    Drive(duel, IsIdle);
                }
                duel.SubmitResponseInt(7);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 1, cyberDragon);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 0, tin);
                var trigger = Drive(duel, prompt => prompt.playerId == 1 &&
                    (prompt.messageType == YgoConstants.MSG_SELECT_EFFECTYN && prompt.promptCardCode == tin ||
                     prompt.messageType == YgoConstants.MSG_SELECT_CHAIN && prompt.candidates.Any(card => card.code == tin)));
                duel.SubmitResponseInt(trigger.messageType == YgoConstants.MSG_SELECT_EFFECTYN ? 1 :
                    trigger.candidates.FindIndex(card => card.code == tin));
                Drive(duel, IsIdle, stratos);
                SubmitIdle(duel, 1, almiraj);
                var zone = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_PLACE);
                Require(((~zone.placeFlag) & (1u << 6)) != 0, "The Accesscode fixture could not leave a legal linked zone.");
                duel.SubmitResponse(new byte[] { zone.playerId, (byte)YgoConstants.LOCATION_MZONE, 6 });
                Drive(duel, IsIdle);
                SubmitIdle(duel, 1, maximus);
                Drive(duel, IsIdle);
                return duel;
            }
            catch
            {
                duel.Dispose();
                throw;
            }
        }

        private static void VerifyNativeFlambergeBattleWin()
        {
            const uint flamberge = DuelCombat.FlambergeDragon, diabellstar = 72270339, cyberDragon = 70095154;
            const uint silvia = DuelTactics.BetrayalSilvia;
            var ownDeck = Deck(diabellstar, silvia, GeminiElf);
            foreach (bool opposingNegate in new[] { false, true })
            {
                using var duel = new DuelSession(recordPlanningReplay: true);
                bool ready = false;
                for (ulong n = 1; n <= 100 && !ready; n++)
                {
                    Require(duel.StartNewDuel(Deck(cyberDragon, GeminiElf, opposingNegate ? Imperm : GeminiElf), Empty,
                        ownDeck, Empty, p0GoesFirst: false, seed: new[] { n * 29 + 101, n * 47 + 7, n * 71 + 13, n * 97 + 3 },
                        playerOpening: new DuelOpening(2500, 5, 0, destinyUses: 0),
                        opponentOpening: new DuelOpening(8000, 5, flamberge, destinyUses: 0, deckMonster: diabellstar)),
                        "Could not start the native Flamberge battle fixture.");
                    var rivalHand = duel.Players[1].hand;
                    ready = duel.Players[0].hand.Any(card => card.code == silvia) && rivalHand.Any(card => card.code == cyberDragon) &&
                        rivalHand.Any(card => card.code == GeminiElf) && (!opposingNegate || rivalHand.Any(card => card.code == Imperm));
                }
                Require(ready, "Missing the native Flamberge fixture opening cards.");
                Drive(duel, IsIdle);
                SubmitIdle(duel, 4, silvia);
                Drive(duel, IsIdle);
                duel.SubmitResponseInt(7);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 1, cyberDragon);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 0, GeminiElf);
                if (opposingNegate)
                {
                    Drive(duel, IsIdle);
                    SubmitIdle(duel, 4, Imperm);
                }
                Drive(duel, IsIdle);
                duel.SubmitResponseInt(7);
                var main = Drive(duel, IsIdle);
                var master = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
                Require(DuelCombat.ChooseFlambergeBattleWin(duel, main) is int && !DuelCombat.CanCloseBattleFromMain(duel, 0),
                    "The field must need Flamberge to clear a visible blocker before battle can win.");
                int effect = main.activatable.FindIndex(DuelCombat.IsFlambergePlacement) << 16 | 5;
                Require(DuelCombat.VerifyEffectWin(duel, main, effect, master, allowBattle: true) != opposingNegate,
                    "The engine must prove Flamberge lethal only when the blocker removal can resolve unopposed.");
                if (opposingNegate) continue;

                using (var battleOnly = duel.ReplayForPlanning(() => false))
                {
                    Require(battleOnly != null, "Could not replay Flamberge's battle-only control.");
                    battleOnly.SubmitResponseInt(6);
                    var battle = Drive(battleOnly, prompt => prompt.messageType == YgoConstants.MSG_SELECT_BATTLECMD);
                    var available = battle.activatable.Single(item => item.code == silvia);
                    Require(!DuelTactics.CanActivate(battleOnly, battle, available) &&
                        (Read(TacticalAI.CreateMasterOpponent(null, null).ComputeResponse(battleOnly, battle)) & 0xffff) == 1,
                        "Silvia should preserve Diabellstar when neither blocker gains a battle effect worth negating.");
                }

                while (!master.AdvanceComboPlanning(duel, main)) { }
                byte[] response = master.ComputeWithoutSpeculation(duel, main);
                Require(Read(response) == effect, "Master did not choose the proven Flamberge activation before battle.");
                for (int step = 0; step < 22 && !duel.IsFinished; step++)
                {
                    duel.SubmitResponse(response);
                    if (duel.ActivePrompt == null && !duel.IsFinished) duel.StepUntilPrompt();
                    if (duel.ActivePrompt is not { } next) break;
                    response = next.playerId == 0 ? master.ComputeResponse(duel, next) : BitConverter.GetBytes(-1);
                }
                Require(duel.IsFinished && duel.Winner == 0 && duel.TurnNumber == 3 && duel.RetryCount == 0 &&
                    duel.Players[0].mzone.Any(card => card?.code == diabellstar),
                    $"The native battle did not finish on turn 3 with Diabellstar. Turn {duel.TurnNumber}, " +
                    $"winner {duel.Winner}, retry {duel.RetryCount}, LP {duel.Players[0].lp}/{duel.Players[1].lp}. " +
                    string.Join(" | ", duel.Logs.TakeLast(25)));
            }
            Debug.Log("[VERIFY FLAMBERGE BATTLE WIN] Proved legal removal, kept Silvia and its cost, and rejected an offered reply.");
        }

        private static void VerifyLethalOnFinalPlanningResponse()
        {
            const uint damageSpell = 19523799;
            using var duel = new DuelSession(recordPlanningReplay: true);
            Require(duel.StartNewDuel(Deck(damageSpell), Empty, Deck(GeminiElf), Empty,
                seed: new[] { 17UL, 31UL, 41UL, 59UL },
                opponentOpening: new DuelOpening(800, 0, 0, destinyUses: 0)),
                "Could not start the native lethal fixture.");
            var prompt = Drive(duel, IsIdle);
            var master = new TacticalAI(null, searchCombos: true) { Difficulty = AIDifficulty.Master };
            int spell = prompt.activatable.FindIndex(card => card.code == damageSpell);
            Require(spell >= 0, "Expected an immediately available damage spell.");
            using var trial = duel.ReplayForPlanning(() => false);
            Require(trial != null, "The native lethal fixture did not replay.");
            int stepsToWin = ResolveBurn(trial, (spell << 16) | 5);
            int? decision = new ComboSearch(responseLimit: stepsToWin).Choose(duel, prompt, master);
            Require(decision.HasValue && (decision.Value & 0xffff) == 5 &&
                prompt.activatable[decision.Value >> 16].code == damageSpell && !duel.IsFinished,
                "The final native planning response did not retain its confirmed lethal.");
            Require(ResolveBurn(duel, decision.Value) == stepsToWin, "The live win differed from the projected response count.");
            Debug.Log("[VERIFY MASTER FINAL RESPONSE] A win on the last search response is retained.");

            int ResolveBurn(DuelSession session, int activation)
            {
                var pilot = master.ForkForComboSearch();
                session.SubmitResponseInt(activation);
                int steps = 1;
                for (; !session.IsFinished && steps < 8; steps++)
                {
                    var next = session.ActivePrompt;
                    Require(next != null && !IsIdle(next), "The damage spell did not resolve in a single main action.");
                    session.SubmitResponse(pilot.ComputeResponse(session, next));
                }
                Require(session.IsFinished && session.Winner == prompt.playerId && session.RetryCount == 0,
                    "The chosen damage spell did not end the native duel.");
                return steps;
            }
        }

        private static void VerifyMasterInterruptionTiming()
        {
            const uint duster = 18144506, dpe = 60461804, mirrorjade = DuelAiPolicy.Mirrorjade, mask = 21143940,
                favorite = 75047173, targetedRemoval = 79759861;
            using var duel = new DuelSession();
            var own = duel.Players[0];
            var rival = duel.Players[1];
            var prompt = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, playerId = 0, canBp = true };
            Set(nameof(DuelSession.TurnNumber), 2);
            Set(nameof(DuelSession.TurnPlayer), (byte)0);
            Set(nameof(DuelSession.CurrentPhase), YgoConstants.PHASE_MAIN1);
            rival.szone[0] = new LiveCardState { controller = 1, sequence = 0, position = YgoConstants.POS_FACEDOWN_DEFENSE };
            rival.szone[1] = new LiveCardState { controller = 1, sequence = 1, position = YgoConstants.POS_FACEDOWN_DEFENSE };
            prompt.activatable.Add(new SelectableCardItem { code = Upstart, location = YgoConstants.LOCATION_HAND });
            prompt.activatable.Add(new SelectableCardItem { code = duster, location = YgoConstants.LOCATION_HAND });
            Require(DuelTactics.ChooseBoardBreaker(duel, prompt, (_, _) => true) == ((1 << 16) | 5),
                "Master did not clear two opposing back-row cards before developing.");
            Require(DuelTactics.ChooseBoardBreaker(duel, prompt, (_, effect) => effect.code != duster) == null,
                "Master put an unavailable breaker before development.");
            prompt.summonable.Add(new SelectableCardItem { code = Ash, location = YgoConstants.LOCATION_HAND });
            prompt.summonable.Add(new SelectableCardItem { code = Stratos, location = YgoConstants.LOCATION_HAND });
            Require(DuelTactics.ChooseRecoverySummon(duel, prompt, (_, _) => true) == (1 << 16),
                "Master used a handtrap for recovery instead of an independent starter.");
            rival.mzone[0] = new LiveCardState { code = Baronne, controller = 1, sequence = 0,
                position = YgoConstants.POS_FACEUP_ATTACK, attack = 3000 };
            Require(DuelTactics.ChooseRecoverySummon(duel, prompt, (_, _) => true) == null,
                "Master exposed a recovery starter to an already established attacker.");

            Set(nameof(DuelSession.TurnPlayer), (byte)1);
            own.mzone[0] = FieldMonster(Stratos);
            rival.szone[0] = rival.szone[1] = null;
            rival.mzone[0] = new LiveCardState { code = GeminiElf, controller = 1, sequence = 0,
                position = YgoConstants.POS_FACEUP_ATTACK, attack = 1900 };
            prompt.messageType = YgoConstants.MSG_SELECT_CHAIN;
            foreach (uint code in new[] { dpe, mirrorjade, mask, favorite })
                Require(!DuelTactics.CanSpendMasterInterruption(duel, prompt, FastEffect(code)),
                    $"Master spent {code} in an empty response window.");

            duel.CurrentChain.Add(new ChainLinkInfo { code = BrandedFusion, triggerPlayer = 1 });
            foreach (uint code in new[] { dpe, mirrorjade, favorite })
                Require(DuelTactics.CanSpendMasterInterruption(duel, prompt, FastEffect(code)),
                    $"Master kept {code} during an opposing development effect.");
            duel.CurrentChain.Clear();
            rival.mzone[0].attack = 2000;
            foreach (uint code in new[] { dpe, mirrorjade, favorite })
                Require(DuelTactics.CanSpendMasterInterruption(duel, prompt, FastEffect(code)),
                    $"Master waited to use {code} against an exposed threat.");
            rival.mzone[0].attack = 1900;
            prompt.hintTimingOther = YgoConstants.TIMING_SPSUMMON;
            foreach (uint code in new[] { dpe, mirrorjade, favorite })
                Require(DuelTactics.CanSpendMasterInterruption(duel, prompt, FastEffect(code)),
                    $"Master did not consider {code} in response to a special summon.");
            duel.CurrentChain.Add(new ChainLinkInfo { code = mirrorjade, triggerPlayer = 0,
                PublicTargets = new[] { ((byte)1, YgoConstants.LOCATION_MZONE, 0u) } });
            Require(!DuelTactics.CanSpendMasterInterruption(duel, prompt, FastEffect(dpe)),
                "Master used another removal when its chain already addressed the same monster.");

            duel.CurrentChain[0] = new ChainLinkInfo { code = targetedRemoval, triggerPlayer = 1,
                PublicTargets = new[] { ((byte)0, YgoConstants.LOCATION_MZONE, 0u) } };
            prompt.hintTimingOther = 0;
            Require(DuelTactics.CanSpendMasterInterruption(duel, prompt, FastEffect(mask)),
                "Master did not consider saving a targeted HERO with Mask Change.");

            prompt.playerId = 1;
            duel.CurrentChain[0] = new ChainLinkInfo { code = BrandedFusion, triggerPlayer = 0 };
            rival.mzone[0].code = Baronne;
            prompt.candidates.Add(new SelectableCardItem { code = Ash, controller = 1, location = YgoConstants.LOCATION_HAND });
            prompt.candidates.Add(new SelectableCardItem { code = Baronne, controller = 1,
                location = YgoConstants.LOCATION_MZONE, description = ((ulong)Baronne << 20) | 1 });
            Require(DuelTactics.FindPublicPlanningNegate(duel, prompt, 0) == 1,
                "Master did not model the visible Baronne before the first development line.");
            rival.mzone[0].position = YgoConstants.POS_FACEDOWN_DEFENSE;
            Require(DuelTactics.FindPublicPlanningNegate(duel, prompt, 0) == -1,
                "Master projected a reaction from the rival's hidden cards.");
            Debug.Log("[VERIFY MASTER INTERRUPTION] Board breakers, empty-window conservation, summon interruption and targeted rescue passed.");

            void Set(string name, object value) => typeof(DuelSession).GetProperty(name).SetValue(duel, value);
            SelectableCardItem FastEffect(uint code) => new() { code = code, description = (ulong)code << 20,
                location = YgoConstants.LOCATION_MZONE };
        }

        private static void VerifyCuratedDevelopmentAudit() => AiMatchBenchmark.VerifyCuratedDevelopmentAudit();

        private static void VerifyNativeArmedDragonRecruit()
        {
            const uint thunder3 = 57030525, thunder5 = 21546416, thunder7 = 94141712, thunder10 = 58153103;
            uint[] armed =
            {
                34611551, 34611551, 34611551, thunder3, thunder3, thunder3, thunder5, thunder5, thunder5, thunder7,
                thunder7, thunder10, thunder10, 19153590, 19153590, 97091969, 97091969, 61606250, 61606250, 98007437,
                98007437, 57605303, 980973, 980973, 46384672, 73879377, 59464593, 48800175, 15381421, 15381421,
                6853254, 75220074, 46221535, 49181828, 55144522, 79571449, 18144506, 12580477, 4031928, Ash,
            };
            ulong seed = 179426549UL + 6101UL * 104729 + 42209UL * 8089;
            for (int scenario = 0; scenario < 3; scenario++)
            {
                using var duel = new DuelSession(recordPlanningReplay: true);
                uint[] own = scenario switch
                {
                    0 => armed,
                    1 => armed.Select(code => code is thunder7 or 73879377 ? GeminiElf : code).ToArray(),
                    _ => armed.Select(code => code switch
                    {
                        thunder7 or thunder10 => 83764718u,
                        75220074 => thunder7,
                        _ => code,
                    }).ToArray(),
                };
                Require(duel.StartNewDuel(own, new uint[] { 44405066, 95685352 },
                    Enumerable.Repeat(GeminiElf, 42).ToArray(), Empty,
                    seed: new[] { seed * 29 + 101, seed * 47 + 7, seed * 71 + 13, seed * 97 + 3 }),
                    "Could not start the reviewed Armed Dragon opening.");
                Drive(duel, IsIdle);
                SubmitIdle(duel, 0, thunder3);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, thunder3);
                var cost = Drive(duel, prompt => prompt.SelectionHint == DuelTactics.SendToGrave &&
                    prompt.messageType == YgoConstants.MSG_SELECT_CARD);
                int seyfert = cost.candidates.FindIndex(card => card.code == 15381421);
                Require(seyfert >= 0, "The reviewed opening lost its initial evolution cost.");
                duel.SubmitResponse(DuelSession.PackCardSelection(seyfert));
                var recruit = Drive(duel, prompt => prompt.SelectionHint == 509 && prompt.messageType == YgoConstants.MSG_SELECT_CARD);
                int? planned = SignatureTurnPlan.ChooseCard(duel, recruit);
                Require(scenario == 0 ? planned.HasValue && recruit.candidates[planned.Value].code == thunder5 : planned == null,
                    "The Thunder recruit did not check the actual follow-up above level 5.");
                if (scenario == 2)
                    Require(duel.Players[0].hand.Where(card => (card.type & YgoConstants.TYPE_MONSTER) != 0)
                        .Select(card => card.code).SequenceEqual(new[] { thunder7 }),
                        "The only-copy negative fixture did not leave Thunder LV7 as the only possible payment.");
                if (scenario != 0) continue;

                var pilot = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
                for (int step = 0; step < 50 && duel.TurnNumber == 1 && duel.RetryCount == 0; step++)
                {
                    var prompt = duel.ActivePrompt;
                    if (prompt == null) { duel.StepUntilPrompt(); continue; }
                    duel.SubmitResponse(pilot.ComputeResponse(duel, prompt));
                }
                Require(duel.TurnNumber == 2 && duel.RetryCount == 0 &&
                    duel.Players[0].mzone.Any(card => card is { code: thunder10, IsFaceUp: true }),
                    "The reviewed opening did not turn the available evolution into Thunder LV10.");
            }
        }

        private static void VerifyMatchupSignals()
        {
            using var duel = new DuelSession();
            var rival = duel.Players[1];
            DuelDeckStrategy.OpponentPlan Plan() => new(duel, 0);
            foreach (uint tuning in new uint[] { 96363153, 96363154 })
            {
                rival.grave.Clear();
                rival.grave.Add(new LiveCardState { code = tuning });
                rival.mzone[0] = FieldMonster(63977008);
                Require(Plan().Synchro && Plan().KeyPlay(63977008),
                    "A revealed copy of Tuning and Junk Synchron did not identify Synchro play.");
            }
            rival.grave.Clear();
            rival.mzone[0] = null;
            rival.grave.Add(new LiveCardState { code = 24094654 });
            rival.banished.Add(new LiveCardState { code = 21143941, position = YgoConstants.POS_FACEDOWN_DEFENSE });
            Require(!Plan().Fusion, "A facedown banished card identified a Fusion deck.");
            rival.banished[0].position = YgoConstants.POS_FACEUP_ATTACK;
            Require(Plan().Fusion && Plan().KeyPlay(93347961), "Alternate prints did not identify a public Fusion line.");
            rival.banished.Clear();
            rival.grave.Add(new LiveCardState { code = 74335036 });
            Require(!Plan().Fusion, "A different named Fusion Substitute was merged by rules alias.");
            rival.grave.Clear();
            rival.szone[YgoConstants.FIELD_ZONE_SEQUENCE] = new LiveCardState
                { code = 12644061, position = YgoConstants.POS_FACEUP_ATTACK };
            var field = new SelectableCardItem { code = 12644061, location = YgoConstants.LOCATION_SZONE,
                sequence = YgoConstants.FIELD_ZONE_SEQUENCE, controller = 1 };
            var pegasus = rival.mzone[0] = FieldMonster(71620241);
            var body = new SelectableCardItem { code = 71620241, controller = 1, location = YgoConstants.LOCATION_MZONE };
            duel.Players[0].lp = 8000;
            int Score(SelectableCardItem target) => DuelTactics.SelectionPriority(duel, 0, target, DuelTactics.Destroy);
            Require(Plan().Crystal && Plan().KeyPlay(83575471) && Score(field) > Score(body),
                "Removal missed the public field keeping an Advanced Crystal Beast alive.");
            pegasus.position = YgoConstants.POS_FACEDOWN_DEFENSE;
            Require(!Plan().Crystal && Score(field) <= Score(body), "A hidden beast influenced field removal.");

            rival.mzone[0] = FieldMonster(80453041);
            var response = new DuelPrompt { playerId = 1, messageType = YgoConstants.MSG_SELECT_CHAIN };
            var phantom = Effect(80453041, 0, YgoConstants.LOCATION_MZONE);
            phantom.controller = 1;
            response.candidates.Add(phantom);
            duel.CurrentChain.Add(new ChainLinkInfo { code = Stratos, triggerPlayer = 0, triggerLoc = YgoConstants.LOCATION_MZONE });
            rival.hand.Add(FieldMonster(78371393));
            Require(DuelTactics.FindPublicPlanningNegate(duel, response, 0) < 0,
                "Phantom inferred a hidden Yubel through the engine prompt.");
            rival.hand.Clear();
            rival.mzone[1] = FieldMonster(78371393, 1);
            Require(DuelTactics.FindPublicPlanningNegate(duel, response, 0) == 0,
                "A public Yubel supporting Phantom was ignored.");
            Debug.Log("[MATCHUP] Public prints, concealed evidence, engine protection and Phantom passed.");
        }

        private static void VerifyInfinityChainBudget()
        {
            const uint infinity = 10443957, nova = 58069384;
            using var duel = new DuelSession(recordPlanningReplay: true);
            Require(duel.StartNewDuel(Deck(Upstart), Empty, Deck(GeminiElf), new[] { infinity, nova },
                p0GoesFirst: false, seed: new[] { 317UL, 43UL, 13UL, 61UL },
                opponentOpening: new DuelOpening(8000, 0, infinity, destinyUses: 0, deckMonster: nova)),
                "Could not start the native Infinity budget fixture.");
            LiveCardState Boss() => duel.Players[0].mzone.First(card => card?.code == infinity);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 5, infinity);
            Drive(duel, IsIdle, nova);
            Require(Boss().overlayCodes.Contains(nova) && !duel.HasSpentInfinityNegate(Boss()),
                "The absorption activation spent Infinity's separate negate.");
            duel.SubmitResponseInt(7);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 5, Upstart);
            var reaction = Drive(duel, p => IncludesChainEffect(p, infinity));
            int index = DuelTactics.FindPublicPlanningNegate(duel, reaction, 1);
            Require(index >= 0 && reaction.candidates[index].description == 0,
                "Failed to recognize Infinity's native chain response.");
            duel.SubmitResponseInt(index);
            Drive(duel, IsIdle);
            var copy = FieldMonster(infinity, (Boss().sequence + 1) % 5);
            Require(duel.HasSpentInfinityNegate(Boss()) && !duel.HasSpentInfinityNegate(copy),
                "Infinity's once-per-turn limit crossed copies.");
            duel.SubmitResponseInt(7);
            Drive(duel, IsIdle);
            Require(!duel.HasSpentInfinityNegate(Boss()) && duel.RetryCount == 0,
                "The next turn did not restore Infinity.");
            Debug.Log("[MATCHUP] Native Infinity absorption, response, other copy and turn reset passed.");
        }

        private static void VerifyPublicPlanningNegation()
        {
            const uint savage = 27548199, quasar = 35952884, dragoon = 37818794;
            using var duel = new DuelSession();
            duel.CurrentChain.Add(new ChainLinkInfo { code = BrandedFusion, triggerPlayer = 0 });
            var prompt = new DuelPrompt { playerId = 1, messageType = YgoConstants.MSG_SELECT_CHAIN };
            var opponent = duel.Players[1];
            foreach (var (code, index) in new (uint, uint)[]
            {
                (dragoon, 1), (savage, 1), (quasar, 0),
                (DuelAiPolicy.HeraldOfPerfection, 0), (DuelAiPolicy.HeraldOfUltimateness, 0),
            })
            {
                uint sequence = (uint)prompt.candidates.Count;
                opponent.mzone[sequence] = FieldMonster(code, sequence);
                var option = Effect(code, index, YgoConstants.LOCATION_MZONE);
                option.sequence = sequence;
                option.controller = 1;
                prompt.candidates.Add(option);
            }
            Require(DuelTactics.FindPublicPlanningNegate(duel, prompt, 0) == 1,
                "Public planning overlooked Savage's native negate or assumed the contents of Dragoon's hand.");
            var used = new HashSet<(uint, uint, ulong)> { (savage, 1, ((ulong)savage << 20) | 1) };
            Require(DuelTactics.FindPublicPlanningNegate(duel, prompt, 0, used) == 2,
                "Public planning did not distinguish an already simulated negate from the next public threat.");
            opponent.mzone[2].position = YgoConstants.POS_FACEDOWN_DEFENSE;
            Require(DuelTactics.FindPublicPlanningNegate(duel, prompt, 0, used) == -1,
                "Public planning used a hidden monster or a private discard.");
            prompt.candidates[1].description = (ulong)savage << 20;
            Require(DuelTactics.FindPublicPlanningNegate(duel, prompt, 0) == -1,
                "Public planning mistook Savage's equip effect or a Herald's hidden hand cost for a public negate.");

            using var native = new DuelSession(recordPlanningReplay: true);
            Require(native.StartNewDuel(Deck(Upstart), Empty, Deck(GeminiElf).Append(quasar).ToArray(), Empty,
                seed: new[] { 211UL, 41UL, 29UL, 7UL }, opponentOpening: new DuelOpening(8000, 5, Baronne, deckMonster: quasar)),
                "Could not start the native public negation fixture.");
            var idle = Drive(native, IsIdle);
            using var trial = native.ReplayForPlanning(() => false);
            Require(trial != null, "Could not restore the two live negates in the planning copy.");
            trial.BeginSpeculation(0, stopAfterTurn: true);
            used.Clear();
            for (int i = 0; i < 2; i++)
            {
                SubmitIdle(trial, 5, Upstart);
                var reply = Drive(trial, choice => choice.messageType == YgoConstants.MSG_SELECT_CHAIN && choice.playerId == 1);
                int selected = DuelTactics.FindPublicPlanningNegate(trial, reply, 0, used);
                Require(selected >= 0, "A public native negate was available for the second development check.");
                var answer = reply.candidates[selected];
                Require(used.Add((answer.code, answer.sequence, answer.description)),
                    "A simulated negate was reused instead of counting the other available resource.");
                foreach (bool paused in trial.SubmitVisiblePlanningReaction(selected, () => false)) { }
                Drive(trial, IsIdle);
                Require(!trial.SpeculationUncertain,
                    "The verified public response prevented the planner from examining the rest of the line.");
            }
            Require(used.Select(answer => answer.Item1).ToHashSet().SetEquals(new[] { Baronne, quasar }) &&
                trial.Players[1].lp == 8000 && trial.RetryCount == 0 && ReferenceEquals(native.ActivePrompt, idle),
                "The two public negates did not resolve separately in the planning copy.");
            using var unplanned = native.ReplayForPlanning(() => false);
            Require(unplanned != null, "Could not restore the unexpected-response fixture.");
            unplanned.BeginSpeculation(0, stopAfterTurn: true);
            SubmitIdle(unplanned, 5, Upstart);
            var chain = Drive(unplanned, choice => choice.messageType == YgoConstants.MSG_SELECT_CHAIN && choice.playerId == 1);
            unplanned.SubmitResponseInt(DuelTactics.FindPublicPlanningNegate(unplanned, chain, 0));
            Require(unplanned.SpeculationUncertain, "An unplanned opposing activation did not stop speculation.");
            Debug.Log("[VERIFY PUBLIC PLANNING NEGATION] Two native public responses were verified without mutating the live duel.");
        }

        private static void VerifyDetachedPlanningReplay()
        {
            using var live = new DuelSession(recordPlanningReplay: true);
            Require(live.StartNewDuel(Deck(Upstart), Empty, Deck(GeminiElf), Empty,
                seed: new[] { 212UL, 41UL, 29UL, 7UL }), "Could not start the detached planning fixture.");
            Drive(live, IsIdle);
            SubmitIdle(live, 5, Upstart);
            var originalPrompt = Drive(live, IsIdle);
            ulong originalState = ComboSearch.Fingerprint(live, originalPrompt);
            var restore = live.CapturePlanningReplay();
            Require(restore != null && restore(() => true) == null, "An expired replay was allowed to start.");
            var worker = Task.Run(() => YgoNativeBridge.RunIsolatedPlanning(() =>
            {
                using var replica = restore(() => false);
                Require(replica != null && ComboSearch.Fingerprint(replica, replica.ActivePrompt) == originalState &&
                    replica.Players[1].lp == 9000, "The worker reconstructed a different prompt or board.");
                using var branch = replica.ReplayForPlanning(() => false);
                Require(branch != null && branch.NativePtr != replica.NativePtr, "The detached replay could not explore a native branch.");
                SubmitIdle(branch, 5, Upstart);
                Drive(branch, IsIdle);
                Require(branch.Players[1].lp == 10000 && replica.Players[1].lp == 9000,
                    "The detached branch mutated its starting position.");
                return replica.ActivePrompt;
            }, null));

            // The worker has a snapshot of the first activation even if the live duel is advanced and disposed.
            SubmitIdle(live, 5, Upstart);
            Drive(live, IsIdle);
            Require(live.Players[1].lp == 10000, "The live duel could not advance during detached planning.");
            live.Dispose();
            Require(worker.GetAwaiter().GetResult() is { } replicaPrompt && !ReferenceEquals(replicaPrompt, originalPrompt),
                "The worker used the live prompt instance instead of its own prompt.");
            Debug.Log("[VERIFY DETACHED PLANNING] Live and background duels advanced separately, including a nested native branch.");
        }

        private static void VerifySlowNativeReplayGuard()
        {
            using var live = new DuelSession(recordPlanningReplay: true);
            using var independent = new DuelSession(recordPlanningReplay: true);
            var seed = new[] { 212UL, 41UL, 29UL, 7UL };
            Require(Start(live) && Start(independent), "Could not start the slow native replay fixtures.");
            var prompt = Drive(live, IsIdle);
            long second = System.Diagnostics.Stopwatch.Frequency;
            live.RecordPlanningNativeProcess(second / 2);
            var captured = live.CapturePlanningReplay();
            Require(captured != null, "An ordinary native step disabled planning.");
            using (var ordinary = live.ReplayForPlanning(() => false))
                Require(ordinary != null, "The ordinary history could not be replayed.");

            live.RecordPlanningNativeProcess(second);
            Require(live.ReplayForPlanning(() => false) == null && live.CapturePlanningReplay() == null &&
                captured(() => false) == null, "A slow native history still started a synchronous or captured replay.");
            var advisor = TacticalAI.CreateMasterOpponent(null, null);
            var detached = new DetachedAiPlanning(advisor, live, prompt);
            Require(detached.TryTake(prompt, out var prepared, out var error) && prepared == null && error == null,
                "The detached worker did not immediately release a prompt with an expensive replay.");
            live.SubmitResponse(advisor.ComputeResponse(live, prompt));
            Drive(live, IsIdle);
            Require(live.RetryCount == 0, "The planning guard disturbed a legal live response.");
            Require(independent.CapturePlanningReplay() != null && Start(live) && live.CapturePlanningReplay() != null,
                "The planning guard affected an independent or newly started duel.");

            bool Start(DuelSession duel) => duel.StartNewDuel(Deck(Upstart), Empty, Deck(GeminiElf), Empty, seed: seed);
            Debug.Log("[VERIFY SLOW NATIVE REPLAY] Only the affected duel history stops being replayed.");
        }

        private static void VerifyCostedBreakerPriority()
        {
            using var duel = new DuelSession();
            typeof(DuelSession).GetProperty(nameof(DuelSession.TurnNumber)).SetValue(duel, 2);
            typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(duel, YgoConstants.PHASE_MAIN1);
            var prompt = new DuelPrompt { playerId = 0, canBp = true, messageType = YgoConstants.MSG_SELECT_IDLECMD };
            var hand = duel.Players[0].hand;
            var rival = duel.Players[1];
            var blocker = new LiveCardState { code = DuelAiPolicy.Mirrorjade, controller = 1,
                type = YgoConstants.TYPE_MONSTER | YgoConstants.TYPE_EFFECT, position = YgoConstants.POS_FACEUP_ATTACK };
            rival.mzone[0] = blocker;
            rival.mzone[1] = new LiveCardState { code = GeminiElf, controller = 1, position = YgoConstants.POS_FACEUP_ATTACK };
            prompt.summonable.Add(new SelectableCardItem { code = Stratos, location = YgoConstants.LOCATION_HAND, sequence = 1 });
            foreach (uint code in new[] { DuelTactics.ForbiddenDroplet, DuelAiPolicy.SuperPoly })
            {
                hand.Clear();
                hand.Add(new LiveCardState { code = code });
                hand.Add(new LiveCardState { code = Stratos });
                prompt.activatable.Clear();
                prompt.activatable.Add(new SelectableCardItem { code = code, location = YgoConstants.LOCATION_HAND });
                Require(DuelTactics.ChooseBoardBreaker(duel, prompt, (_, _) => true) == null,
                    $"{code} automatically discarded the only starter.");
                hand.Add(new LiveCardState { code = GeminiElf });
                Require(DuelTactics.ChooseBoardBreaker(duel, prompt, (_, _) => true) == 5,
                    $"{code} skipped the breaker despite an available payment and follow-up.");
                hand.RemoveAt(2);
                blocker.code = Baronne;
                Require(DuelTactics.ChooseBoardBreaker(duel, prompt, (_, _) => true) == null,
                    $"{code} spent the only starter to answer a permission boss without projection.");
                prompt.summonable.Clear();
                hand[1].code = GeminiElf;
                Require(DuelTactics.ChooseBoardBreaker(duel, prompt, (_, _) => true) == 5,
                    $"{code} did not prioritize the permission boss with a disposable cost.");
                blocker.code = DuelAiPolicy.Mirrorjade;
                prompt.summonable.Add(new SelectableCardItem { code = Stratos, location = YgoConstants.LOCATION_HAND, sequence = 1 });
            }
            var droplet = new SelectableCardItem { code = DuelTactics.ForbiddenDroplet, location = YgoConstants.LOCATION_HAND };
            Require(!DuelTactics.CanProjectCostedBreakerLethal(duel, prompt, droplet),
                "A breaker alone should not be considered a battle finish.");
            duel.Players[0].mzone[0] = FieldMonster(Stratos);
            rival.lp = 1500;
            Require(DuelTactics.CanProjectCostedBreakerLethal(duel, prompt, droplet),
                "A possible finish after enemy suppression was not left to native projection.");

            const uint starvingVenom = 41209827;
            var fusion = new SelectableCardItem { code = DuelAiPolicy.SuperPoly, location = YgoConstants.LOCATION_HAND };
            duel.Players[0].extra.Add(FieldMonster(starvingVenom));
            rival.mzone[0] = FieldMonster(10802915);
            rival.mzone[1] = FieldMonster(46986414, 1);
            rival.lp = 4300;
            Require(DuelTactics.CanProjectCostedBreakerLethal(duel, prompt, fusion),
                "Super Polymerization did not reserve a possible win from the opponent's materials and the remaining attacker.");
            rival.lp = 8000;
            Require(!DuelTactics.CanProjectCostedBreakerLethal(duel, prompt, fusion),
                "Super Polymerization queued a finish beyond the available attack ceiling.");
            hand.Clear();
            hand.Add(new LiveCardState { code = DuelAiPolicy.SuperPoly });
            hand.Add(new LiveCardState { code = Stratos });
            prompt.summonable.Clear();
            prompt.activatable.Clear();
            prompt.activatable.Add(fusion);
            prompt.canEp = true;
            var unplanned = new TacticalAI(DuelAiPolicy.LoadIncluded()) { Difficulty = AIDifficulty.Master };
            Require((Read(unplanned.ComputeResponse(duel, prompt)) & 0xffff) != 5,
                "The fallback main phase used Super Polymerization without a live follow-up or a permission boss.");
        }

        private static void VerifyGxResponses()
        {
            const uint maxxC = 23434538, calledBy = 24224830, droplet = 24299458, predaprimitive = 89176044;
            using var duel = new DuelSession();
            duel.Players[0].deckCount = 30;
            var chain = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CHAIN, playerId = 0 };
            var maxx = new SelectableCardItem { code = maxxC, controller = 0, location = YgoConstants.LOCATION_HAND };
            var called = new SelectableCardItem { code = calledBy, controller = 0, location = YgoConstants.LOCATION_SZONE };
            var upstart = new ChainLinkInfo { code = Upstart, triggerPlayer = 1 };
            duel.CurrentChain.Add(upstart);
            Require(!DuelTactics.CanActivate(duel, chain, maxx), "Maxx C was wasted on a draw effect.");
            duel.CurrentChain[0] = new ChainLinkInfo { code = BrandedFusion, triggerPlayer = 1 };
            Require(DuelTactics.CanActivate(duel, chain, maxx), "Maxx C missed an opponent's Branded Fusion.");
            duel.CurrentChain[0] = new ChainLinkInfo { code = BrandedFusion, triggerPlayer = 0 };
            Require(!DuelTactics.CanActivate(duel, chain, maxx), "Maxx C was chained to a friendly Branded Fusion.");

            duel.CurrentChain[0] = new ChainLinkInfo { code = Ash, triggerPlayer = 1, triggerLoc = YgoConstants.LOCATION_HAND };
            duel.Players[1].grave.Add(new LiveCardState { code = Ash });
            Require(DuelTactics.CanActivate(duel, chain, called), "Called by the Grave missed an opposing Ash in the GY.");
            duel.CurrentChain[0] = new ChainLinkInfo { code = Ash, triggerPlayer = 0, triggerLoc = YgoConstants.LOCATION_HAND };
            Require(!DuelTactics.CanActivate(duel, chain, called), "Called by the Grave responded to a friendly effect.");
            duel.CurrentChain[0] = new ChainLinkInfo { code = Ash, triggerPlayer = 1, triggerLoc = YgoConstants.LOCATION_HAND };
            duel.CurrentChain.Add(new ChainLinkInfo { code = calledBy, triggerPlayer = 0 });
            var target = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, playerId = 0,
                min = 1, max = 1, SelectionHint = DuelTactics.Banish };
            target.candidates.Add(new SelectableCardItem { code = Baronne, controller = 1, location = YgoConstants.LOCATION_GRAVE });
            target.candidates.Add(new SelectableCardItem { code = Ash, controller = 1, location = YgoConstants.LOCATION_GRAVE });
            Require(Smart().ComputeResponse(duel, target).SequenceEqual(DuelSession.PackCardSelection(1)),
                "Called by the Grave ignored the immediate chain source.");

            var cost = new SelectableCardItem { code = Stratos, controller = 0, location = YgoConstants.LOCATION_HAND };
            var boss = new SelectableCardItem { code = Baronne, controller = 0, location = YgoConstants.LOCATION_MZONE };
            target.SelectionHint = DuelTactics.SendToGrave;
            target.max = 2;
            target.candidates.Clear();
            target.candidates.AddRange(new[] { boss, cost });
            duel.CurrentChain.Clear();
            duel.CurrentChain.Add(new ChainLinkInfo { code = droplet });
            Require(Smart().ComputeResponse(duel, target).SequenceEqual(DuelSession.PackCardSelection(1)),
                "Droplet should send only the cheaper card when one cost suffices.");
            var primitive = new SelectableCardItem { code = predaprimitive, location = YgoConstants.LOCATION_GRAVE };
            Require(!DuelTactics.CanActivate(duel, chain, primitive), "Predaprimitive's optional trigger destroyed an own Fusion.");
            primitive.location = YgoConstants.LOCATION_HAND;
            Require(DuelTactics.CanActivate(duel, chain, primitive), "Predaprimitive lost its Fusion Spell search from hand.");
            Debug.Log("[VERIFY GX AI RESPONSE] Maxx C, Called by the Grave, and Droplet cost targeting passed.");
        }

        private static void VerifyGxSummonChoices()
        {
            using var duel = new DuelSession();
            var summon = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, playerId = 0, min = 1, max = 1 };
            summon.candidates.Add(new SelectableCardItem { code = 87746184, location = YgoConstants.LOCATION_EXTRA });
            summon.candidates.Add(new SelectableCardItem { code = 44146295, location = YgoConstants.LOCATION_EXTRA });
            duel.CurrentChain.Add(new ChainLinkInfo { code = BrandedFusion });
            Require(ChoosesSecond(), "Branded Fusion failed to choose a legal Mirrorjade.");
            summon.candidates[1].code = 60461804;
            duel.CurrentChain[0].code = 52947044;
            Require(ChoosesSecond(), "Fusion Destiny failed to choose a legal DPE.");
            summon.candidates[1].code = 58481572;
            duel.CurrentChain[0].code = 21143940;
            Require(ChoosesSecond(), "Mask Change failed to choose a legal Dark Law.");

            const uint garura = 11765832;
            var poly = new SelectableCardItem { code = 48130397 };
            var darkDragon = new LiveCardState { code = 74677422, position = YgoConstants.POS_FACEUP_ATTACK,
                attribute = YgoConstants.ATTRIBUTE_DARK, race = YgoConstants.RACE_DRAGON };
            var darkDragonTwo = new LiveCardState { code = 88264978, position = YgoConstants.POS_FACEUP_ATTACK,
                attribute = YgoConstants.ATTRIBUTE_DARK, race = YgoConstants.RACE_DRAGON };
            duel.Players[0].extra.Add(new LiveCardState { code = garura });
            duel.Players[0].mzone[0] = darkDragon;
            duel.Players[0].mzone[1] = darkDragonTwo;
            Require(!DuelTactics.CanActivate(duel, summon, poly), "Super Polymerization spent only friendly material.");
            duel.Players[0].mzone[1] = null;
            duel.Players[1].mzone[0] = darkDragonTwo;
            Require(DuelTactics.CanActivate(duel, summon, poly), "Super Polymerization missed usable opposing material.");

            var benten = new SelectableCardItem { code = 77235086, location = YgoConstants.LOCATION_HAND };
            var ace = new SelectableCardItem { code = 39618799, location = YgoConstants.LOCATION_MZONE };
            summon.candidates.Clear();
            summon.candidates.AddRange(new[] { ace, benten });
            summon.SelectionHint = DuelTactics.Release;
            duel.CurrentChain[0].code = 39996157;
            Require(ChoosesSecond(), "The Ritual tribute should use Benten's search before spending the established ace.");
            var powerBond = new SelectableCardItem { code = 37630732 };
            duel.Players[0].lp = 1000;
            duel.Players[0].extra.Clear();
            duel.Players[0].extra.Add(new LiveCardState { code = 74157028 });
            Require(!DuelTactics.CanActivate(duel, summon, powerBond), "Power Bond paid lethal burn when Battle Phase was unavailable.");
            Debug.Log("[VERIFY GX AI SUMMON] Branded, HERO, Super Polymerization and Benten choices passed.");

            bool ChoosesSecond() => Smart().ComputeResponse(duel, summon).SequenceEqual(DuelSession.PackCardSelection(1));
        }

        private static void VerifyGxBattlePriority()
        {
            using var duel = new DuelSession();
            var attacker = new LiveCardState { code = 89631139, position = YgoConstants.POS_FACEUP_ATTACK, attack = 3000 };
            var yubel = new LiveCardState { code = 78371393, position = YgoConstants.POS_FACEUP_ATTACK };
            var pain = new LiveCardState { code = 65261141, position = YgoConstants.POS_FACEUP_ATTACK };
            var own = duel.Players[0];
            var rival = duel.Players[1];
            own.mzone[0] = attacker;
            rival.lp = 2000;
            var idle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, playerId = 0, canBp = true, canEp = true };
            idle.repositionable.Add(new SelectableCardItem { code = attacker.code, location = YgoConstants.LOCATION_MZONE });
            Require(Read(Smart().ComputeResponse(duel, idle)) == 6, "A visible direct lethal should enter Battle Phase immediately.");
            rival.mzone[0] = yubel;
            var battle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_BATTLECMD, playerId = 0, canM2 = true };
            var attack = new SelectableCardItem { code = attacker.code, location = YgoConstants.LOCATION_MZONE };
            battle.attackable.Add(attack);
            Require(Read(Smart().ComputeResponse(duel, battle)) == 2, "The AI attacked into Yubel's lethal reflection.");
            typeof(DuelSession).GetProperty(nameof(DuelSession.TurnNumber)).SetValue(duel, 2);
            rival.szone[0] = pain;
            rival.mzone[1] = FieldMonster(GeminiElf, 1);
            var master = new TacticalAI(null) { Difficulty = AIDifficulty.Master };
            Require(Read(master.ComputeResponse(duel, idle)) == 7 && Read(master.ComputeResponse(duel, battle)) == 2,
                "The AI entered Battle Phase to attack a weaker monster it was not allowed to target.");
            var replay = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_YESNO, promptDesc = YgoConstants.DESC_ATTACK_REPLAY };
            Require(Read(master.ComputeResponse(duel, replay)) == 0, "The AI confirmed a replay against a forced reflector.");
            pain.effectsDisabled = true;
            Require(Read(master.ComputeResponse(duel, idle)) == 6, "A disabled attack restriction still blocked a safe attack.");
            pain.effectsDisabled = false;
            rival.szone[0] = rival.mzone[1] = null;
            own.mzone[0] = yubel;
            own.szone[0] = pain;
            rival.mzone[0] = attacker;
            attack.code = yubel.code;
            Require(Read(Smart().ComputeResponse(duel, battle)) == 1, "Yubel did not exploit Nightmare Pain's reflection.");
            own.szone[0] = null;
            own.mzone[0] = FieldMonster(Baronne);
            own.mzone[1] = FieldMonster(86066372, 1);
            own.mzone[1].attack = 4300;
            rival.mzone[0] = FieldMonster(60303688);
            rival.lp = 6200;
            Require(!DuelCombat.CanCloseBattleFromMain(duel, 0),
                "Extra Deck attackers were allowed to destroy the conditionally protected defender.");
            own.mzone[2] = new LiveCardState { code = 3285552, type = YgoConstants.TYPE_TOKEN,
                sequence = 2, attack = 2000, position = YgoConstants.POS_FACEUP_ATTACK };
            Require(DuelCombat.CanCloseBattleFromMain(duel, 0),
                "The lethal solver missed using a token to remove a defender protected only against Extra Deck monsters.");
            Debug.Log("[VERIFY GX AI BATTLE] Open lethal, Yubel defense and Nightmare Pain retaliation passed.");
        }

        private static void VerifyOptionalFieldFusionWithNativeAce()
        {
            const uint mirrorjade = 44146295, albion = 87746184, dragostapelia = 69946549, aluber = 62962630;
            const uint phoenix = 60461804, diskCommander = 56570271, dystopia = 90579153;
            var temporary = DuelCombat.FlashFusion;
            var branded = DuelCombat.BrandedInRed;

            using (var duel = Open(branded, mirrorjade, 0, new[] { albion, dragostapelia }, Upstart, 8000))
            {
                var advisor = TacticalAI.CreateMasterOpponent(null, null);
                var chain = OpponentAction(duel, 5, Upstart, branded);
                int activate = Read(advisor.ComputeResponse(duel, chain));
                Require(activate >= 0 && chain.candidates[activate].code == branded,
                    "The optional fusion guard blocked a useful Branded in Red retrieval.");
                duel.SubmitResponseInt(activate);
                var retrieve = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD &&
                    prompt.candidates.Any(card => card.code == aluber));
                duel.SubmitResponse(DuelSession.PackCardSelection(retrieve.candidates.FindIndex(card => card.code == aluber)));
                var fusion = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_YESNO &&
                    prompt.promptDesc == (((ulong)branded << 20) | 1));
                Require(duel.Players[fusion.playerId].hand.Any(card => card.code == aluber) &&
                    advisor.UsesDetachedPlanning(fusion) && Read(advisor.ComputeResponse(duel, fusion)) == 0,
                    "Branded in Red failed to retrieve then decline trading Mirrorjade for Dragostapelia.");
                duel.SubmitResponseInt(0);
                Drive(duel, IsIdle);
                Require(duel.RetryCount == 0 && duel.Players[fusion.playerId].mzone.Any(card => card?.code == mirrorjade),
                    "Declining the optional fusion disturbed the live chain or moved Mirrorjade.");
            }

            using (var duel = Open(temporary, mirrorjade, 0, new[] { albion, dragostapelia }, Upstart, 8000))
            {
                var advisor = TacticalAI.CreateMasterOpponent(null, null);
                var chain = OpponentAction(duel, 5, Upstart, temporary);
                int activate = Read(advisor.ComputeResponse(duel, chain));
                Require(activate < 0 || chain.candidates[activate].code != temporary,
                    "Flash Fusion spent Mirrorjade on a Fusion that would destroy itself and had no battle payoff.");
            }

            using (var duel = Open(temporary, phoenix, diskCommander, new[] { dystopia }, GeminiElf, 200))
            {
                var advisor = TacticalAI.CreateMasterOpponent(null, null);
                var chain = OpponentAction(duel, 0, GeminiElf, temporary);
                Require(advisor.UsesDetachedPlanning(chain), "The optional Flash Fusion proof could block regular gameplay input.");
                bool prepared = false;
                for (int slice = 0; slice < 64 && !prepared; slice++) prepared = advisor.AdvanceComboPlanning(duel, chain);
                Require(prepared, "The optional Flash Fusion proof did not finish in the planning slices.");
                int activate = Read(advisor.ComputeWithoutSpeculation(duel, chain));
                Require(activate >= 0 && chain.candidates[activate].code == temporary,
                    "The guard rejected Flash Fusion when Dystopia can win this chain.");
                bool appliedBurn = false;
                duel.OnLifePointChange += (seat, delta, _, kind) => appliedBurn |= seat != chain.playerId && delta == -300 &&
                    kind == LifePointChangeKind.EffectDamage;
                duel.SubmitResponseInt(activate);
                var basic = new TacticalAI();
                for (int i = 0; i < 24 && !duel.IsFinished && duel.RetryCount == 0; i++)
                {
                    var next = duel.ActivePrompt;
                    if (next == null) { duel.StepUntilPrompt(); continue; }
                    if (IsIdle(next)) break;
                    var pilot = next.playerId == chain.playerId ? advisor : basic;
                    duel.SubmitResponse(pilot.ComputeResponse(duel, next));
                }
                Require(duel.IsFinished && duel.Winner == chain.playerId && appliedBurn && duel.RetryCount == 0 &&
                    duel.Players[chain.playerId].mzone.All(card => card?.code != phoenix),
                    "The accepted Flash Fusion did not resolve Dystopia's 300 damage for a win.");
            }

            static DuelPrompt OpponentAction(DuelSession duel, int command, uint code, uint fusion)
            {
                SubmitIdle(duel, command, code);
                return Drive(duel, prompt => IncludesChainEffect(prompt, fusion));
            }

            static DuelSession Open(uint spell, uint ace, uint spare, uint[] extra, uint opponentCard, int opponentLife)
            {
                const uint foolish = 81439173;
                var duel = new DuelSession(recordPlanningReplay: true);
                try
                {
                    bool branded = spell == DuelCombat.BrandedInRed;
                    uint[] deck = spare == 0 ? Deck(spell, foolish, aluber) : Deck(spell).Append(spare).ToArray();
                    bool ready = false;
                    for (ulong seed = 1; seed <= 24 && !ready; seed++)
                    {
                        Require(duel.StartNewDuel(Deck(opponentCard), Empty, deck, extra, p0GoesFirst: false,
                            seed: new[] { seed, 29UL, 71UL, 97UL }, opponentOpening: new DuelOpening(8000, 5, ace, deckMonster: spare),
                            playerOpening: new DuelOpening(opponentLife, 5, 0)), "Could not start the optional native Fusion fixture.");
                        var hand = duel.Players[duel.AiPlayerIndex].hand;
                        ready = hand.Any(card => card.code == spell) && (spare != 0 || hand.Any(card => card.code == (branded ? foolish : aluber)));
                    }
                    Require(ready, "The optional native Fusion fixture did not draw its setup.");
                    Drive(duel, IsIdle);
                    SubmitIdle(duel, 4, spell);
                    Drive(duel, IsIdle);
                    if (branded)
                    {
                        SubmitIdle(duel, 5, foolish);
                        var send = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD &&
                            prompt.candidates.Any(card => card.code == aluber));
                        duel.SubmitResponse(DuelSession.PackCardSelection(send.candidates.FindIndex(card => card.code == aluber)));
                    }
                    else if (spare == 0) SubmitIdle(duel, 0, aluber);
                    Drive(duel, IsIdle);
                    duel.SubmitResponseInt(7);
                    Drive(duel, prompt => IsIdle(prompt) && prompt.playerId != duel.AiPlayerIndex);
                    return duel;
                }
                catch
                {
                    duel.Dispose();
                    throw;
                }
            }
        }

        private static void VerifyBrandedRedChimeraResolvesCompetingFusion()
        {
            const uint albaz = 68468459, aluber = 62962630, cartesia = 95515789, mudragon = 54757758;
            const uint chimera = 11321089, birth = 69540484, granguignol = 24915933;
            const BindingFlags privateFields = BindingFlags.Instance | BindingFlags.NonPublic;
            using var duel = new DuelSession();
            var own = duel.Players[0];
            own.lp = 2700;
            own.hand.Add(FieldMonster(albaz));
            own.mzone[2] = FieldMonster(aluber, 2);
            own.mzone[5] = FieldMonster(DuelAiPolicy.Albion, 5);
            own.grave.Add(FieldMonster(cartesia));
            own.grave.Add(FieldMonster(cartesia));
            own.extra.Add(FieldMonster(mudragon));
            own.extra.Add(FieldMonster(granguignol));
            var rival = duel.Players[1];
            rival.mzone[1] = FieldMonster(GeminiElf, 1);
            rival.mzone[2] = FieldMonster(GeminiElf, 2);
            var albion = new ChainLinkInfo { chainNumber = 1, code = DuelAiPolicy.Albion, triggerPlayer = 0,
                triggerLoc = YgoConstants.LOCATION_MZONE, triggerSeq = 5, description = (ulong)DuelAiPolicy.Albion << 20 };
            var opposing = new ChainLinkInfo { chainNumber = 2, code = birth, triggerPlayer = 1,
                triggerLoc = YgoConstants.LOCATION_SZONE, description = ((ulong)birth << 20) | 2 };
            var red = new ChainLinkInfo { chainNumber = 3, code = DuelCombat.BrandedInRed, triggerPlayer = 0 };
            duel.CurrentChain.AddRange(new[] { albion, opposing, red });
            typeof(DuelSession).GetField("_resolvingChainLink", privateFields).SetValue(duel, red);
            var target = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, playerId = 0, min = 1, max = 1, SelectionHint = 509 };
            target.candidates.Add(new SelectableCardItem { code = DuelAiPolicy.Mirrorjade, location = YgoConstants.LOCATION_EXTRA });
            target.candidates.Add(new SelectableCardItem { code = chimera, location = YgoConstants.LOCATION_EXTRA });
            typeof(DuelSession).GetProperty(nameof(DuelSession.ActivePrompt)).SetValue(duel, target);

            var master = TacticalAI.CreateMasterOpponent(null, null);
            var plan = (ComboSearch)typeof(TacticalAI).GetField("_comboSearch", privateFields).GetValue(master);
            typeof(ComboSearch).GetField("_turn", privateFields).SetValue(plan, duel.TurnNumber);
            var plannedTargets = (System.Collections.IList)typeof(ComboSearch).GetField("_selectedTargets", privateFields).GetValue(plan);
            var continuedActions = (Queue<(ulong, int)>)typeof(ComboSearch).GetField("_next", privateFields).GetValue(plan);
            ulong fingerprint = ComboSearch.Fingerprint(duel, target);
            var cachedMirrorjade = Activator.CreateInstance(typeof(ComboSearch).GetNestedType("SelectionOverride", BindingFlags.NonPublic),
                privateFields, null, new object[] { fingerprint, 0, 0 }, null);
            plannedTargets.Add(cachedMirrorjade);
            continuedActions.Enqueue((fingerprint, 5));
            Require(master.ComputeResponse(duel, target).SequenceEqual(DuelSession.PackCardSelection(1)) &&
                plannedTargets.Count == 0 && continuedActions.Count == 0,
                "Branded in Red kept the competing Mirrorjade line or left its conflicting plan queued.");

            opposing.code = Upstart;
            Require(DuelAiPolicy.ChooseBrandedRedChimera(duel, target) == null,
                "The Chimera preference displaced usable Cartesia materials without a live GY threat.");
            own.grave.Clear();
            Require(DuelAiPolicy.ChooseBrandedRedChimera(duel, target) == 1,
                "The two-removal Fusion was missed with no safe GY material even without Kashtira Birth.");
            rival.mzone[2] = null;
            Require(DuelAiPolicy.ChooseBrandedRedChimera(duel, target) == null,
                "The Chimera preference displaced Mirrorjade without two opposing attackers to remove.");
            rival.mzone[2] = FieldMonster(GeminiElf, 2);
            duel.CurrentChain.Remove(albion);
            Require(DuelAiPolicy.ChooseBrandedRedChimera(duel, target) == null,
                "A standalone Branded in Red lost its ordinary Mirrorjade choice.");
        }

        private static void VerifyLacrimosaKeepsRextremendeProtection()
        {
            const uint lacrimosa = 46640168, sequence = 49867899, rextremende = 11464648;
            const uint paradisum = 99989863, engraver = 60764609, requiem = 2463794;
            const BindingFlags privateFields = BindingFlags.Instance | BindingFlags.NonPublic;
            using var duel = new DuelSession();
            var own = duel.Players[0];
            own.mzone[0] = FieldMonster(rextremende);
            own.grave.AddRange(new[] { FieldMonster(lacrimosa), FieldMonster(sequence, 1), FieldMonster(engraver, 2) });
            own.szone[1] = new LiveCardState { code = paradisum, location = YgoConstants.LOCATION_SZONE, sequence = 1 };
            var rival = duel.Players[1];
            var nataseiya = FieldMonster(DuelAiPolicy.Nasateiya);
            rival.mzone[0] = nataseiya;
            rival.grave.Add(FieldMonster(DuelAiPolicy.Dakini));
            var burn = new ChainLinkInfo { code = lacrimosa, triggerPlayer = 0, triggerLoc = YgoConstants.LOCATION_GRAVE,
                description = ((ulong)lacrimosa << 20) | 1, chainNumber = 1 };
            duel.CurrentChain.Add(burn);
            typeof(DuelSession).GetField("_resolvingChainLink", privateFields).SetValue(duel, burn);
            var target = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, playerId = 0, min = 1, max = 1,
                SelectionHint = DuelTactics.ReturnToDeck };
            target.candidates.AddRange(own.grave.Select(card => new SelectableCardItem
                { code = card.code, location = YgoConstants.LOCATION_GRAVE, sequence = card.sequence }));
            typeof(DuelSession).GetProperty(nameof(DuelSession.ActivePrompt)).SetValue(duel, target);

            var master = TacticalAI.CreateMasterOpponent(null, null);
            var plan = (ComboSearch)typeof(TacticalAI).GetField("_comboSearch", privateFields).GetValue(master);
            typeof(ComboSearch).GetField("_turn", privateFields).SetValue(plan, duel.TurnNumber);
            var plannedTargets = (System.Collections.IList)typeof(ComboSearch).GetField("_selectedTargets", privateFields).GetValue(plan);
            var continuedActions = (Queue<(ulong, int)>)typeof(ComboSearch).GetField("_next", privateFields).GetValue(plan);
            ulong fingerprint = ComboSearch.Fingerprint(duel, target);
            plannedTargets.Add(Activator.CreateInstance(typeof(ComboSearch).GetNestedType("SelectionOverride", BindingFlags.NonPublic),
                privateFields, null, new object[] { fingerprint, 1, 0 }, null));
            continuedActions.Enqueue((fingerprint, 5));
            Require(master.ComputeResponse(duel, target).SequenceEqual(DuelSession.PackCardSelection(0)) &&
                plannedTargets.Count == 0 && continuedActions.Count == 0,
                "Lacrimosa returned the only live Sequence or kept a conflicting queued move.");

            own.szone[1] = null;
            Require(DuelAiPolicy.ChooseLacrimosaRecycle(duel, target) == null,
                "Lacrimosa overrode recycling with Nasateiya still on the field and no own wipe to free it.");
            rival.mzone[0] = null;
            rival.grave.Add(nataseiya);
            Require(DuelAiPolicy.ChooseLacrimosaRecycle(duel, target) == 0,
                "Lacrimosa missed the public Graveyard steal threat.");
            var stealCost = rival.grave[0];
            rival.grave.RemoveAt(0);
            Require(DuelAiPolicy.ChooseLacrimosaRecycle(duel, target) == null,
                "Lacrimosa assumed Nasateiya could banish herself to pay her own cost.");
            rival.grave.Add(stealCost);

            own.szone[2] = new LiveCardState { code = requiem, position = YgoConstants.POS_FACEUP_ATTACK, EquipTarget = (0, 0) };
            Require(DuelAiPolicy.ChooseLacrimosaRecycle(duel, target) == null,
                "Lacrimosa preserved Sequence despite existing Fiendsmith protection.");
            own.szone[2] = null;
            var disabled = typeof(DuelSession).GetProperty(nameof(DuelSession.FieldDisabledMask));
            disabled.SetValue(duel, 31u << 8);
            Require(DuelAiPolicy.ChooseLacrimosaRecycle(duel, target) == null,
                "Lacrimosa preserved Sequence when every equip slot was disabled.");
            disabled.SetValue(duel, 0u);
            own.grave.Add(FieldMonster(sequence, 3));
            Require(DuelAiPolicy.ChooseLacrimosaRecycle(duel, target) == null,
                "Lacrimosa overrode ordinary recycling despite keeping a second Sequence.");
            own.grave.RemoveAt(own.grave.Count - 1);
            target.candidates.RemoveAt(0);
            Require(DuelAiPolicy.ChooseLacrimosaRecycle(duel, target) == 1,
                "Lacrimosa missed the legal Engraver alternative.");
            target.candidates.RemoveAt(1);
            Require(DuelAiPolicy.ChooseLacrimosaRecycle(duel, target) == null,
                "Lacrimosa tried to choose a card outside the legal alternatives.");
        }

        private static void VerifyChickenGameKeepsLastLifePoint()
        {
            const uint chicken = DuelTactics.ChickenGame;
            int PaidEffect(DuelPrompt prompt) => prompt.activatable.FindIndex(card => card.code == chicken &&
                card.location == YgoConstants.LOCATION_SZONE && card.description == DuelTactics.ChickenGamePaidEffect);

            foreach (int life in new[] { 1000, 1001 })
            {
                using var duel = new DuelSession(recordPlanningReplay: true);
                var advisor = TacticalAI.CreateMasterOpponent(null, null);
                Require(duel.StartNewDuel(Deck(GeminiElf), Empty, Deck(GeminiElf), Empty, p0GoesFirst: false,
                    seed: new[] { 17UL, 29UL, 71UL, 97UL }, opponentOpening: new DuelOpening(life, 0, chicken)),
                    "Could not start the native Chicken Game payment fixture.");
                var prompt = Drive(duel, IsIdle);
                int index = PaidEffect(prompt);
                Require(index >= 0 && prompt.canEp && DuelTactics.CanActivate(duel, prompt, prompt.activatable[index]) == (life > 1000),
                    "Chicken Game did not distinguish spending the last 1000 LP from an affordable payment.");
                int command = (index << 16) | 5;
                if (life == 1000)
                    Require(Read(advisor.ComputeResponse(duel, prompt)) == 7,
                        "Master paid its final 1000 LP when it could end its turn.");

                int deckCount = duel.Players[prompt.playerId].deckCount;
                bool paid = false;
                duel.OnLifePointChange += (player, delta, _, kind) =>
                    paid |= player == prompt.playerId && delta == -1000 && kind == LifePointChangeKind.Payment;
                duel.SubmitResponseInt(command);
                var options = Drive(duel, next => next.messageType == YgoConstants.MSG_SELECT_OPTION);
                ulong draw = DuelTactics.ChickenGamePaidEffect | 1;
                int drawIndex = Read(advisor.ComputeResponse(duel, options));
                Require(paid && duel.Players[prompt.playerId].lp == life - 1000 &&
                    drawIndex >= 0 && drawIndex < options.options.Count && options.options[drawIndex] == draw,
                    "Chicken Game did not charge LP before offering its ordinary draw choice.");
                duel.SubmitResponseInt(drawIndex);
                if (life == 1000)
                    Require(duel.IsFinished && duel.Winner == 1 - prompt.playerId && duel.RetryCount == 0,
                        "Paying the last 1000 LP did not produce the native loss.");
                else
                {
                    Drive(duel, IsIdle);
                    Require(!duel.IsFinished && duel.Players[prompt.playerId].deckCount == deckCount - 1 && duel.RetryCount == 0,
                        "The affordable Chicken Game draw no longer resolved at 1 remaining LP.");
                }
            }

            foreach (bool setFirst in new[] { false, true })
            {
                using var freeActivation = new DuelSession();
                Require(freeActivation.StartNewDuel(Deck(chicken), Empty, Deck(GeminiElf), Empty, startingLp: 1000,
                    seed: new[] { 17UL, 29UL, 71UL, 97UL }), "Could not start the native Chicken Game activation fixture.");
                var prompt = Drive(freeActivation, IsIdle);
                if (setFirst)
                {
                    SubmitIdle(freeActivation, 4, chicken);
                    prompt = Drive(freeActivation, IsIdle);
                }
                uint location = setFirst ? YgoConstants.LOCATION_SZONE : YgoConstants.LOCATION_HAND;
                int activation = prompt.activatable.FindIndex(card => card.code == chicken && card.location == location);
                Require(activation >= 0 && DuelTactics.CanActivate(freeActivation, prompt, prompt.activatable[activation]),
                    "The payment guard blocked the free activation of Chicken Game.");
                freeActivation.SubmitResponseInt((activation << 16) | 5);
                prompt = Drive(freeActivation, IsIdle);
                Require(freeActivation.Players[prompt.playerId].lp == 1000 && PaidEffect(prompt) >= 0,
                    "Placing Chicken Game was mistaken for spending LP on its face-up effect.");
            }

            using (var sharedField = new DuelSession())
            {
                Require(sharedField.StartNewDuel(Deck(GeminiElf), Empty, Deck(GeminiElf), Empty, p0GoesFirst: false,
                    seed: new[] { 17UL, 29UL, 71UL, 97UL }, opponentOpening: new DuelOpening(8000, 0, chicken),
                    playerOpening: new DuelOpening(1000, 0, 0)),
                    "Could not start the native opposing Chicken Game fixture.");
                Drive(sharedField, IsIdle);
                sharedField.SubmitResponseInt(7);
                var prompt = Drive(sharedField, IsIdle);
                int index = PaidEffect(prompt);
                Require(index >= 0 && prompt.activatable[index].controller != prompt.playerId &&
                    !DuelTactics.CanActivate(sharedField, prompt, prompt.activatable[index]),
                    "Master could pay its final 1000 LP on the opponent's Chicken Game.");
            }
        }

        private static void VerifyIpMasquerenaProtectsEstablishedLink()
        {
            const uint goddess = 98127546, apollousa = 4280258, unicorn = 38342335;
            uint ip = DuelCombat.IpMasquerena;

            using (var duel = Open(goddess, hand: 0))
            {
                var advisor = TacticalAI.CreateMasterOpponent(null, null);
                var prompt = Drive(duel, choice => IncludesChainEffect(choice, ip));
                Require(duel.Players[prompt.playerId].hand.Count == 0 &&
                    duel.Players[prompt.playerId].mzone.Any(card => card?.code == goddess), "Missing protected Link or empty hand in the I:P fixture.");
                Require(Read(advisor.ComputeResponse(duel, prompt)) == -1,
                    "I:P spent a healthy Goddess for Unicorn without its discard cost or any other payoff.");
                duel.SubmitResponseInt(-1);
                Drive(duel, IsIdle);
                Require(duel.RetryCount == 0 && duel.Players[prompt.playerId].mzone.Any(card => card?.code == goddess),
                    "Passing an unprofitable I:P window did not preserve the established Link.");
            }

            using (var duel = Open(apollousa, hand: 1))
            {
                var advisor = TacticalAI.CreateMasterOpponent(null, null);
                var prompt = Drive(duel, choice => IncludesChainEffect(choice, ip));
                var owner = duel.Players[prompt.playerId];
                Require(owner.lp == 500 && owner.hand.Count == 1 && owner.mzone.Any(card => card?.code == apollousa &&
                    card.attack < 800 && DuelTactics.IsEstablishedFieldAce(card)),
                    "The profitable I:P fixture needs an exhausted Apollousa, a spare discard and lethal battle pressure.");
                Require(advisor.UsesDetachedPlanning(prompt), "I:P verification could run in the live response path.");
                bool ready = false;
                for (int slice = 0; slice < 64 && !ready; slice++) ready = advisor.AdvanceComboPlanning(duel, prompt);
                int use = ready ? Read(advisor.ComputeWithoutSpeculation(duel, prompt)) : -1;
                Require(use >= 0 && prompt.candidates[use].code == ip,
                    "I:P missed exchanging a spent Apollousa for a stronger field and affordable removal.");
                duel.SubmitResponseInt(use);
                var basic = new TacticalAI();
                for (int step = 0; step < 24 && !duel.IsFinished && duel.RetryCount == 0; step++)
                {
                    var next = duel.ActivePrompt;
                    if (next == null) { duel.StepUntilPrompt(); continue; }
                    if (IsIdle(next)) break;
                    var pilot = next.playerId == prompt.playerId ? advisor : basic;
                    duel.SubmitResponse(pilot.ComputeResponse(duel, next));
                }
                Require(duel.RetryCount == 0 && owner.hand.Count == 0 && owner.mzone.Any(card => card?.code == unicorn) &&
                    duel.Players[1 - prompt.playerId].mzone.All(card => card?.code != GeminiElf),
                    "The accepted I:P trade did not resolve Unicorn's affordable removal.");
            }

            DuelSession Open(uint ace, int hand)
            {
                var duel = new DuelSession(recordPlanningReplay: true);
                try
                {
                    Require(duel.StartNewDuel(Deck(GeminiElf), Empty, Deck(Foolish), new[] { ip, unicorn }, p0GoesFirst: false,
                        seed: new[] { 17UL, 29UL, 71UL, 97UL }, opponentOpening: new DuelOpening(hand == 0 ? 8000 : 500, hand, ace, deckMonster: ip)),
                        "Could not start the native I:P fixture.");
                    Drive(duel, IsIdle);
                    duel.SubmitResponseInt(7);
                    Drive(duel, choice => IsIdle(choice) && choice.playerId != duel.AiPlayerIndex);
                    SubmitIdle(duel, 0, GeminiElf);
                    return duel;
                }
                catch
                {
                    duel.Dispose();
                    throw;
                }
            }
        }

        private static void VerifyIpMasquerenaDoesNotReplaceOnlySafeAce()
        {
            const uint machinex = 46593546, lamia = 19580308, attacker = 78658564;
            const uint unicorn = 38342335, accesscode = 86066372, zeusRagnarok = 30998403;
            uint ip = DuelCombat.IpMasquerena;
            using (var duel = Open(new[] { ip, accesscode, zeusRagnarok }))
            {
                var prompt = duel.ActivePrompt;
                var ai = TacticalAI.CreateMasterOpponent(null, null);
                Require(prompt.spSummonable.Any(card => card.code == ip) && Read(ai.ComputeResponse(duel, prompt)) == 7,
                    "Master replaced safe Machinex with I:P despite the lack of a reachable defensive Link.");
                duel.SubmitResponseInt(7);
                Drive(duel, IsIdle);
                Require(duel.RetryCount == 0 && duel.Players[0].mzone.Any(card => card?.code == machinex),
                    "Ending Main Phase 2 did not preserve the safe attacker.");
            }

            using (var duel = Open(new[] { ip, unicorn, accesscode }))
            {
                SubmitIdle(duel, 1, ip);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, lamia);
                var payment = Drive(duel, choice => choice.SelectionHint == DuelTactics.SendToGrave);
                duel.SubmitResponse(DuelSession.PackCardSelection(payment.candidates.FindIndex(card => card.code == DddTurnPlan.Entities)));
                var position = Drive(duel, choice => choice.messageType == YgoConstants.MSG_SELECT_POSITION || IsIdle(choice));
                if (position.messageType == YgoConstants.MSG_SELECT_POSITION)
                {
                    duel.SubmitResponseInt((int)YgoConstants.POS_FACEUP_DEFENSE);
                    Drive(duel, IsIdle);
                }
                duel.SubmitResponseInt(7);
                Drive(duel, IsIdle);
                duel.SubmitResponseInt(6);
                var response = Drive(duel, choice => IncludesChainEffect(choice, ip));
                Require(duel.RetryCount == 0 && response.playerId == 0 && duel.Players[0].mzone.Any(card => card?.code == lamia),
                    "I:P plus a real remaining body with Unicorn available did not offer the native defense.");
            }

            DuelSession Open(uint[] extra)
            {
                var duel = new DuelSession(recordPlanningReplay: true);
                try
                {
                    var deck = Deck(DddTurnPlan.Entities).Append(lamia).ToArray();
                    Require(duel.StartNewDuel(Deck(attacker), Empty, deck, extra, p0GoesFirst: false,
                        seed: new[] { 17UL, 29UL, 71UL, 97UL },
                        opponentOpening: new DuelOpening(1000, 5, machinex, destinyUses: 0, deckMonster: lamia)),
                        "Could not start the native late I:P fixture.");
                    Drive(duel, IsIdle);
                    SubmitIdle(duel, 2, lamia);
                    Drive(duel, IsIdle);
                    duel.SubmitResponseInt(7);
                    Drive(duel, IsIdle);
                    SubmitIdle(duel, 0, attacker);
                    Drive(duel, IsIdle);
                    duel.SubmitResponseInt(7);
                    Drive(duel, IsIdle);
                    duel.SubmitResponseInt(6);
                    Drive(duel, choice => choice.messageType == YgoConstants.MSG_SELECT_BATTLECMD);
                    duel.SubmitResponseInt(2);
                    Drive(duel, IsIdle);
                    return duel;
                }
                catch
                {
                    duel.Dispose();
                    throw;
                }
            }
        }

        private static void VerifyNightmarePainDefenseLethal()
        {
            const uint spirit = 90829280, nightmarePain = 65261141, blueEyes = 89631139;
            using var duel = new DuelSession();
            typeof(DuelSession).GetProperty(nameof(DuelSession.TurnNumber)).SetValue(duel, 2);
            typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(duel, YgoConstants.PHASE_MAIN1);
            var own = duel.Players[0];
            var rival = duel.Players[1];
            rival.lp = 2400;
            rival.mzone[0] = FieldMonster(blueEyes);
            rival.mzone[0].position = YgoConstants.POS_FACEUP_DEFENSE;
            var position = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_POSITION, promptCardCode = spirit,
                allowedPositions = (byte)(YgoConstants.POS_FACEUP_ATTACK | YgoConstants.POS_FACEUP_DEFENSE) };
            var idle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, canBp = true, canEp = true };
            var battle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_BATTLECMD, canM2 = true };
            battle.attackable.Add(new SelectableCardItem { code = spirit, location = YgoConstants.LOCATION_MZONE });
            var master = new TacticalAI(null) { Difficulty = AIDifficulty.Master };
            own.szone[0] = new LiveCardState { code = nightmarePain, position = YgoConstants.POS_FACEUP_ATTACK };

            Require(Read(master.ComputeResponse(duel, position)) == YgoConstants.POS_FACEUP_ATTACK,
                "Nightmare Pain failed to summon Spirit in Attack Position for a lethal against a Defense Position monster.");
            own.mzone[0] = FieldMonster(spirit);
            own.mzone[0].effectsDisabled = true;
            Require(Read(master.ComputeResponse(duel, idle)) == 6,
                "The AI passed visible lethal from Nightmare Pain with Spirit's effects disabled.");
            Require(DuelCombat.FindLethal(duel, battle) is { Attacker: 0, Target: 0 },
                "The lethal solver omitted the zero-ATK attacker or the defending target.");

            rival.lp = 2600;
            Require(DuelCombat.ChooseAttacker(duel, battle, mustAttack: false) == 0,
                "The battle scorer omitted safe non-lethal reflected damage against a Defense Position monster.");

            rival.lp = 2400;
            own.szone[0].effectsDisabled = true;
            Require(Read(master.ComputeResponse(duel, position)) == YgoConstants.POS_FACEUP_DEFENSE &&
                DuelCombat.FindLethal(duel, battle) == null &&
                DuelCombat.ChooseAttacker(duel, battle, mustAttack: false) == -1,
                "Disabled Nightmare Pain was treated as an active reflection effect.");
            own.szone[0].effectsDisabled = false;
            rival.mzone[0].position = YgoConstants.POS_FACEDOWN_DEFENSE;
            Require(DuelCombat.FindLethal(duel, battle) == null &&
                DuelCombat.ChooseAttacker(duel, battle, mustAttack: false) == -1,
                "The AI used a set monster's hidden DEF to justify a reflected attack.");
            Debug.Log("[VERIFY GX NIGHTMARE PAIN] Defense target, disabled attacker, disabled Spell and hidden DEF passed.");
        }

        private static void VerifyNativeBentenSearch()
        {
            const uint ritual = 39996157, dakini = 39618799, benten = 77235086, petitAngel = 76103404;
            uint[] required = { ritual, dakini, benten, petitAngel };
            using var duel = YgoProjectBuilder.StartSeedMatching("Dakini and Benten", Deck(required), Empty, Deck(GeminiElf), Empty, true,
                current => required.All(code => current.Players[0].hand.Any(card => card.code == code)));
            bool searched = false;
            duel.OnCardMoved += move => searched |= move.fromLoc == YgoConstants.LOCATION_DECK &&
                move.toCon == 0 && move.toLoc == YgoConstants.LOCATION_HAND && duel.ResolvingChainLink?.code == benten;
            SubmitIdle(duel, 5, ritual);
            var ai = Smart();
            for (int step = 0; step < 25 && !duel.IsFinished && duel.RetryCount == 0; step++)
            {
                var prompt = duel.ActivePrompt;
                if (prompt == null) { duel.StepUntilPrompt(); continue; }
                if (IsIdle(prompt)) break;
                duel.SubmitResponse(ai.ComputeResponse(duel, prompt));
            }
            Require(duel.Players[0].mzone.Any(card => card?.code == dakini) &&
                duel.Players[0].grave.Any(card => card.code == benten) && searched &&
                duel.RetryCount == 0, "Native Dakini must use Benten and resolve the resulting LIGHT Fairy search.");
            Debug.Log("[VERIFY GX AI RITUAL] Native Dakini summoned and Benten's search resolved. Retry=0");
        }

        private static void VerifyNativeVishnuLethal()
        {
            const uint stein = 69015963, ultimate = 23995346, hecatrice = 74968065, zeradias = 12171659, soprano = 62895219;
            const uint vishnu = DuelAiPolicy.Vishnu, dakini = DuelAiPolicy.Dakini;
            foreach (bool dakiniFirst in new[] { true, false })
            {
                // These are seat 1's first six draws for this seed and two 40-card decks. Only swap the two Ritual Monsters.
                var deck = Deck(GeminiElf);
                uint[] opening = { dakiniFirst ? dakini : vishnu, dakiniFirst ? vishnu : dakini,
                    DuelAiPolicy.MachineAngelRitual, hecatrice, zeradias, soprano };
                int[] slots = { 11, 33, 20, 4, 34, 0 };
                for (int i = 0; i < slots.Length; i++) deck[slots[i]] = opening[i];
                using var duel = new DuelSession(recordPlanningReplay: true);
                Require(duel.StartNewDuel(Deck(stein), new[] { ultimate }, deck, Empty,
                    seed: new[] { 17UL, 29UL, 71UL, 97UL }), "Could not start the native Cyber Angel duel.");
                Drive(duel, IsIdle);
                SubmitIdle(duel, 0, stein);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, stein);
                Drive(duel, IsIdle, ultimate);
                duel.SubmitResponseInt(7);
                var main = Drive(duel, IsIdle);
                var rival = duel.Players[0];
                Require(duel.TurnNumber == 2 && main.playerId == 1 && rival.lp == 3000 &&
                    rival.mzone.Any(card => card is { code: ultimate, IsAttack: true }) &&
                    rival.mzone.Any(card => card is { code: stein, IsAttack: true }) &&
                    duel.Players[1].hand.Select(card => card.code).SequenceEqual(opening),
                    $"Native Cyber-Stein opening changed. LP {rival.lp}, hand {string.Join(",", duel.Players[1].hand.Select(card => card.code))}.");

                var master = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
                duel.SetAiProfiles(new PresetDeckInfo { sigCard = ultimate, charId = 137 },
                    new PresetDeckInfo { sigCard = vishnu, charId = 107 });
                using (var copy = duel.ReplayForPlanning(() => false))
                {
                    Require(copy != null && copy.OwnAce(0) == ultimate && copy.OwnAce(1) == vishnu &&
                        copy.OwnCharacter(0) == 137 && copy.OwnCharacter(1) == 107 &&
                        copy.Players[0].mzone.Count(copy.WasSummonedFromExtra) == 1,
                        "Planning lost seat-specific ace or the public Extra Deck origin.");
                }
                var damage = new List<(LifePointChangeKind Kind, int Delta)>();
                duel.OnLifePointChange += (player, delta, _, kind) => { if (player == 0) damage.Add((kind, delta)); };
                bool choseVishnu = false, choseAttack = false;
                for (int step = 0; step < 64 && !duel.IsFinished && duel.TurnNumber == 2 && duel.RetryCount == 0; step++)
                {
                    var prompt = duel.ActivePrompt;
                    if (prompt == null) { duel.StepUntilPrompt(); continue; }
                    Require(prompt.playerId == 1, $"The Cyber-Stein control unexpectedly received prompt {prompt.messageType}.");
                    byte[] answer = master.ComputeResponse(duel, prompt);
                    if (prompt.messageType == YgoConstants.MSG_SELECT_CARD && prompt.SelectionHint == 509)
                    {
                        int index = prompt.candidates.FindIndex(card => card.code == vishnu);
                        Require(index >= 0 && prompt.candidates.Any(card => card.code == dakini) &&
                            answer.SequenceEqual(TacticalAI.EncodePlannedSelection(prompt, index)),
                            $"Master missed Vishnu against a Fusion and Cyber-Stein, dakiniFirst={dakiniFirst}.");
                        choseVishnu = true;
                    }
                    if (prompt.messageType == YgoConstants.MSG_SELECT_POSITION && prompt.promptCardCode == vishnu)
                    {
                        Require(Read(answer) == YgoConstants.POS_FACEUP_ATTACK,
                            "Vishnu stayed in Defense because Ultimate Dragon was still present before the summon trigger.");
                        choseAttack = true;

                        // Change only the position at the same native decision. The burn alone cannot win this turn.
                        using var defense = duel.ReplayForPlanning(() => false);
                        Require(defense?.ActivePrompt is { messageType: YgoConstants.MSG_SELECT_POSITION, promptCardCode: vishnu } &&
                            (defense.ActivePrompt.allowedPositions & YgoConstants.POS_FACEUP_DEFENSE) != 0,
                            "Could not restore Vishnu's alternative position.");
                        defense.SubmitResponseInt((int)YgoConstants.POS_FACEUP_DEFENSE);
                        var control = master.ForkForDetachedPlanning();
                        for (int i = 0; i < 48 && !defense.IsFinished && defense.TurnNumber == 2 && defense.RetryCount == 0; i++)
                        {
                            if (defense.ActivePrompt is { } next) defense.SubmitResponse(control.ComputeResponse(defense, next));
                            else defense.StepUntilPrompt();
                        }
                        Require(defense.RetryCount == 0 && defense.TurnNumber == 3 && !defense.IsFinished &&
                            defense.Players[0].lp is > 0 and <= 2000 && defense.Players[0].grave.Any(card => card.code == ultimate),
                            $"Vishnu's Defense Position control missed its expected outcome. Turn {defense.TurnNumber}, " +
                            $"retry {defense.RetryCount}, opponent LP {defense.Players[0].lp}. " + string.Join(" | ", defense.Logs.TakeLast(8)));
                    }
                    duel.SubmitResponse(answer);
                }
                Require(choseVishnu && choseAttack && duel.IsFinished && duel.Winner == 1 && duel.TurnNumber == 2 &&
                    duel.RetryCount == 0 && damage.SequenceEqual(new[]
                    {
                        (LifePointChangeKind.EffectDamage, -1000), (LifePointChangeKind.BattleDamage, -2300)
                    }), $"Missed the turn-two Cyber Angel win, dakiniFirst={dakiniFirst}, damage={string.Join(",", damage)}. " +
                    string.Join(" | ", duel.Logs.TakeLast(12)));
            }
        }

        private static void VerifyNativeRitualAcePreservation()
        {
            const uint ritual = 39996157, vishnu = 78316184, idaten = 3629090, tribute = 98777036;
            var deck = Deck(ritual, ritual, vishnu, idaten, tribute);
            using var duel = YgoProjectBuilder.StartSeedMatching("Vishnu into Idaten", deck, Empty, Deck(GeminiElf), Empty, true,
                current => current.Players[0].hand.Count(card => card.code == ritual) == 2 &&
                    new[] { vishnu, idaten, tribute }.All(code => current.Players[0].hand.Any(card => card.code == code)));
            SubmitIdle(duel, 5, ritual);
            Drive(duel, IsIdle, vishnu);
            var own = duel.Players[0];
            var idle = duel.ActivePrompt;
            Require(own.mzone.Any(card => card is { code: vishnu, IsFaceUp: true }) &&
                idle.activatable.Any(card => card.code == ritual && card.location == YgoConstants.LOCATION_HAND),
                "The native engine must offer a second Ritual while Vishnu is the only usable material.");
            var ai = new TacticalAI(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded(), searchCombos: true)
            {
                Difficulty = AIDifficulty.Master,
            };
            int choice = Read(ai.ComputeResponse(duel, idle));
            Require(choice == 7, $"With only Vishnu as material, the AI must end its turn instead of summoning Idaten. Choice={choice}");
            duel.SubmitResponseInt(choice);
            Drive(duel, IsIdle);
            Require(duel.TurnNumber == 2 && own.mzone.Any(card => card is { code: vishnu, IsFaceUp: true }) &&
                own.hand.Any(card => card.code == idaten) && duel.RetryCount == 0, "Vishnu did not survive the turn.");
            Debug.Log("[VERIFY GX AI RITUAL] Kept Vishnu when the only available follow-up would tribute it for Idaten. Retry=0");
        }

        private static void VerifyNativeRitualWithSpareMaterials()
        {
            const uint ritual = 39996157, absolute = 11398951, vishnu = 78316184, idaten = 3629090,
                tribute = 98777036, petitAngel = 76103404;
            foreach (uint secondSpell in new[] { ritual, absolute })
            {
                uint[] openingHand = { ritual, secondSpell, vishnu, idaten, tribute, GeminiElf, petitAngel };
                using var duel = new DuelSession(recordPlanningReplay: true);
                var deck = Deck(openingHand);
                var opponent = Deck(GeminiElf);
                bool found = false;
                for (ulong n = 1; n <= 600 && !found; n++)
                {
                    Require(duel.StartNewDuel(deck, Empty, opponent, Empty, seed: new[] { n * 29 + 101, n * 47 + 7, n * 71 + 13, n * 97 + 3 },
                        playerOpening: new DuelOpening(8000, openingHand.Length, 0)), "Could not start the prepared Ritual duel.");
                    found = duel.Players[0].hand.Select(card => card.code).OrderBy(code => code)
                        .SequenceEqual(openingHand.OrderBy(code => code));
                }
                Require(found, "Could not draw the prepared Ritual opening.");
                SubmitIdle(duel, 5, ritual);
                var material = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_SUM, vishnu);
                int tributeIndex = material.candidates.FindIndex(card => card.code == tribute);
                Require(tributeIndex >= 0, "Vishnu's initial tribute was absent.");
                duel.SubmitResponse(DuelSession.PackCardSelection(tributeIndex));
                var idle = Drive(duel, IsIdle);
                var second = idle.activatable.Find(card => card.code == secondSpell && card.location == YgoConstants.LOCATION_HAND);
                Require(second != null, "The engine did not offer the second Ritual.");
                SubmitIdle(duel, 5, secondSpell);
                var ai = Smart();
                for (int step = 0; step < 25 && !duel.IsFinished && duel.RetryCount == 0; step++)
                {
                    var prompt = duel.ActivePrompt;
                    if (prompt == null) { duel.StepUntilPrompt(); continue; }
                    if (IsIdle(prompt)) break;
                    duel.SubmitResponse(ai.ComputeResponse(duel, prompt));
                }
                Require(duel.Players[0].mzone.Any(card => card is { code: vishnu, IsFaceUp: true }) &&
                    duel.Players[0].mzone.Any(card => card is { code: idaten, IsFaceUp: true }) && duel.RetryCount == 0,
                    $"The native Ritual {secondSpell} did not summon Idaten while keeping Vishnu. " + string.Join(" | ", duel.Logs.TakeLast(8)));
                Debug.Log($"[VERIFY GX AI RITUAL] {secondSpell} summoned Idaten with spare materials while Vishnu stayed on the field. Retry=0");
            }
        }

        private static void VerifyNativeHeroFlameShootOpening()
        {
            const uint heroLives = 8949584, avian = 21844576, liquid = 59392529, blazeman = 63060238,
                stratos = 40044918, polymerization = 24094653, flameShoot = 93347961, sunrise = 22908820,
                absoluteZero = 40854197, favorite = 11881272, miracle = 45906428;
            var starters = new[] { heroLives, avian, liquid, stratos, blazeman, polymerization };
            foreach (var (withFavorite, withSunrise) in new[] { (true, true), (false, true), (true, false) })
            {
                bool hasPayoff = withFavorite && withSunrise;
                uint alternative = withSunrise ? sunrise : absoluteZero;
                var deck = starters.Concat(starters).Concat(starters).Append(miracle)
                    .Append(withFavorite ? favorite : GeminiElf).Concat(Enumerable.Repeat(GeminiElf, 20)).ToArray();
                using var duel = new DuelSession();
                var own = duel.Players[0];
                ulong seed = 0;
                do
                {
                    Require(duel.StartNewDuel(deck, new[] { flameShoot, alternative }, Deck(GeminiElf), Empty,
                        seed: new[] { ++seed, 11UL, 29UL, 59UL }), "Could not start the native HERO fixture.");
                    Require(seed <= 300, "The HERO fixture could not draw the supported opening.");
                } while (!new[] { heroLives, avian, liquid }.All(code => own.hand.Any(card => card.code == code)) ||
                         own.hand.Any(card => card.code is polymerization or miracle));

                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, heroLives);
                var recruit = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD &&
                    prompt.SelectionHint == 509 && prompt.candidates.Any(card => card.code == blazeman));
                int recruitIndex = recruit.candidates.FindIndex(card => card.code == blazeman);
                Require(recruit.candidates.Any(card => card.code == stratos) &&
                    SignatureTurnPlan.ChooseCard(duel, recruit) == (hasPayoff ? recruitIndex : null),
                    "A Hero Lives did not distinguish the supported Blazeman line from incomplete Fusion support.");
                var master = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
                var recruitAnswer = TacticalAI.EncodePlannedSelection(recruit, recruitIndex);
                if (hasPayoff) Require(master.ComputeResponse(duel, recruit).SequenceEqual(recruitAnswer),
                    "Master chose another recruit despite the proven HERO package.");
                duel.SubmitResponse(recruitAnswer);

                Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_EFFECTYN && prompt.promptCardCode == blazeman);
                duel.SubmitResponseInt(1);
                Drive(duel, IsIdle, polymerization);
                SubmitIdle(duel, 5, polymerization);
                var fusion = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD &&
                    prompt.SelectionHint == 509 && prompt.candidates.Any(card => card.code == flameShoot));
                int fusionIndex = fusion.candidates.FindIndex(card => card.code == flameShoot);
                Require(fusion.candidates.Any(card => card.code == alternative) &&
                    SignatureTurnPlan.ChooseCard(duel, fusion) == (hasPayoff ? fusionIndex : null),
                    "Polymerization prioritized Flame Shoot without checking its available follow-up.");
                if (!hasPayoff) continue;

                byte[] fusionAnswer = master.ComputeResponse(duel, fusion);
                Require(fusionAnswer.SequenceEqual(TacticalAI.EncodePlannedSelection(fusion, fusionIndex)),
                    "Master skipped the supported Flame Shoot on the native target prompt.");
                duel.SubmitResponse(fusionAnswer);
                Drive(duel, IsIdle);
                Require(duel.TurnNumber == 1 && duel.RetryCount == 0 &&
                    own.mzone.Any(card => card is { code: flameShoot, IsFaceUp: true }),
                    "The native opening did not leave Flame Shoot face-up during the first turn.");
            }
            Debug.Log("[VERIFY GX HERO OPENING] Native Blazeman and Flame Shoot endpoints and both missing-payoff controls passed.");
        }

        private static void VerifyNativeInfinityAbsorptionTargets()
        {
            const uint infinity = 10443957, nova = 58069384, chainsaw = 77252217;
            foreach (int scenario in new[] { 0, 1, 2 })
            {
                uint rival = scenario == 2 ? GeminiElf : chainsaw;
                using var duel = new DuelSession(recordPlanningReplay: true);
                Require(duel.StartNewDuel(Deck(rival), Empty, Deck(GeminiElf), new[] { infinity, nova },
                    p0GoesFirst: false, seed: new[] { 317UL, 43UL, 13UL, 61UL },
                    opponentOpening: new DuelOpening(8000, 0, infinity, destinyUses: 0, deckMonster: nova)),
                    "Could not start the native Infinity absorption fixture.");
                Drive(duel, IsIdle);
                duel.SubmitResponseInt(7);
                Drive(duel, IsIdle);
                SubmitIdle(duel, scenario == 1 ? 3 : 0, rival);
                Drive(duel, IsIdle);
                duel.SubmitResponseInt(7);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, infinity);
                var target = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD &&
                    prompt.SelectionHint == 551);
                Require(duel.SelectionChainLink is { code: infinity, description: 0,
                    triggerLoc: YgoConstants.LOCATION_MZONE } && target.candidates.Any(card => card.controller == 0 && card.code == nova),
                    "Infinity did not expose its actual field-absorption source and own Nova target.");
                Require(target.candidates.Any(card => card.controller == 1) == (scenario != 1),
                    "The native target list did not distinguish an opposing attack-position monster from a Set card.");
                byte[] response = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded())
                    .ComputeResponse(duel, target);
                uint expected = scenario == 0 ? rival : nova;
                int expectedIndex = target.candidates.FindIndex(card => card.code == expected &&
                    card.controller == (scenario == 0 ? 1 : 0));
                Require(response.SequenceEqual(DuelSession.PackCardSelection(expectedIndex)),
                    "Infinity spent its own Nova despite a stronger public threat, or lost its existing own-material choice.");
                duel.SubmitResponse(response);
                Drive(duel, IsIdle);
                Require(duel.Players[0].mzone.Any(card => card?.code == infinity && card.overlayCodes.Contains(expected)) &&
                    duel.Players[0].mzone.Any(card => card?.code == nova) == (scenario == 0) &&
                    duel.Players[1].mzone.Any(card => card?.code == rival) == (scenario != 0) && duel.RetryCount == 0,
                    "The native absorption did not move the selected target under Infinity while preserving the other board.");
            }
            Debug.Log("[VERIFY INFINITY ABSORPTION] Public opposing threat absorbed; Set and weaker opponents preserve the own Nova material-loading choice.");
        }

        private static void VerifyNativeCyberDragonDuplication()
        {
            const uint duplication = 63995093, herz = 56364287, cyberDragon = 70095154;
            const uint nova = 58069384, infinity = 10443957, spirit = 59822133;
            var main = Enumerable.Repeat(duplication, 31).Concat(Enumerable.Repeat(herz, 6))
                .Concat(Enumerable.Repeat(cyberDragon, 3)).ToArray();
            foreach (bool limited in new[] { false, true })
            {
                using var duel = new DuelSession(recordPlanningReplay: true);
                ulong seed = 316;
                do
                {
                    Require(duel.StartNewDuel(main, new[] { nova, infinity },
                        Deck(limited ? GeminiElf : DuelTactics.MaxxC), limited ? new[] { spirit } : Empty,
                        seed: new[] { ++seed, 43UL, 13UL, 61UL },
                        opponentOpening: limited ? new DuelOpening(8000, 0, spirit, destinyUses: 0) : null),
                        "Could not start the Cyber Dragon duplication fixture.");
                    Require(seed <= 340, "The duplication fixture could not draw its starter and Spell.");
                } while (!duel.Players[0].hand.Any(card => card.code == herz) ||
                    !duel.Players[0].hand.Any(card => card.code == duplication) ||
                    duel.Players[0].hand.Count(card => card.code == cyberDragon) > 1);

                Drive(duel, IsIdle);
                SubmitIdle(duel, 0, herz);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, duplication);
                var target = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD);
                Require(target.min == 1 && target.max == 1 && target.candidates.Any(card => card.code == herz),
                    "Machine Duplication did not offer its actual field target.");
                duel.SubmitResponse(DuelSession.PackCardSelection(target.candidates.FindIndex(card => card.code == herz)));
                if (!limited)
                {
                    var response = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CHAIN &&
                        prompt.playerId == 1 && prompt.candidates.Any(card => card.code == DuelTactics.MaxxC));
                    duel.SubmitResponseInt(response.candidates.FindIndex(card => card.code == DuelTactics.MaxxC));
                }
                var copies = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD &&
                    prompt.SelectionHint == 509 && prompt.candidates.All(card => card.location == YgoConstants.LOCATION_DECK));
                Require(copies.min == 1 && copies.max == (limited ? 1 : 2),
                    "The native engine did not expose the public simultaneous-summon limit.");
                int rivalHand = duel.Players[1].hand.Count;
                var master = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
                duel.SubmitResponse(master.ComputeResponse(duel, copies));
                var idle = Drive(duel, IsIdle);
                Require(duel.Players[0].mzone.Count(card => card?.code == cyberDragon) == (limited ? 1 : 2) &&
                    duel.RetryCount == 0 && (limited || duel.Players[1].hand.Count == rivalHand + 1),
                    "Machine Duplication summoned the wrong count or granted more than one Maxx C draw for the group.");
                if (limited)
                {
                    Require(!idle.spSummonable.Any(card => card.code == nova),
                        "A single Level 5 body was mistaken for the completed Nova pair.");
                    continue;
                }
                Require(idle.spSummonable.Any(card => card.code == nova),
                    "The two legal copies did not make the native Nova summon available.");
                for (int step = 0; step < 32 && !duel.Players[0].mzone.Any(card => card?.code == infinity); step++)
                {
                    var prompt = duel.ActivePrompt;
                    if (prompt == null) { duel.StepUntilPrompt(); continue; }
                    Require(duel.TurnNumber == 1 && !duel.IsFinished, "The native Infinity continuation ended before completing.");
                    while (!master.AdvanceComboPlanning(duel, prompt)) { }
                    duel.SubmitResponse(master.ComputeResponse(duel, prompt));
                }
                Require(duel.Players[0].mzone.Any(card => card?.code == infinity && card.overlayCodes.Count > 0) &&
                    duel.RetryCount == 0, "The real AI did not complete Nova into an interactive Infinity.");
            }
            Debug.Log("[VERIFY CYBER DRAGON DUPLICATION] Native two-copy Nova/Infinity completion, one simultaneous Maxx C draw, and one-copy Spirit limit passed.");
        }

        private static void VerifyNativeExtraDeckAceTrades()
        {
            const uint stardust = 44508094, mist = 9348522, plaguespreader = 33420078, underclock = 77058170;
            const uint blueEyes = 89631139, alternative = 38517737, giantKiller = 88120966, darkfluid = 68934651;
            const uint domitianus = 33652635, bestiari = 41470137, gyzarus = 48156348;
            foreach (var (ace, material, summon, upgrade) in new (uint, uint, uint, bool)[]
            {
                (stardust, DuelTactics.EffectVeiler, mist, false),
                (blueEyes, alternative, giantKiller, false),
                (darkfluid, DuelTactics.EffectVeiler, underclock, false),
                (domitianus, bestiari, gyzarus, false),
                (stardust, plaguespreader, Baronne, true),
            })
            {
                using var duel = new DuelSession(recordPlanningReplay: true);
                var deck = Deck(GeminiElf).Append(material).ToArray();
                Require(duel.StartNewDuel(Deck(GeminiElf), Empty, deck, new[] { summon }, p0GoesFirst: false,
                    seed: new[] { 317UL, 43UL, 13UL, 61UL }, opponentOpening: new DuelOpening(8000, 5, ace, deckMonster: material)),
                    $"Could not start Extra Deck ace fixture {summon}.");
                Drive(duel, IsIdle);
                SubmitIdle(duel, 0, GeminiElf);
                var prompt = Drive(duel, IsIdle);
                int index = prompt.spSummonable.FindIndex(card => card.code == summon);
                Require(index >= 0, $"The engine must offer Extra Deck summon {summon} using ace {ace}.");
                using (var projection = duel.ReplayForPlanning(() => false))
                {
                    Require(projection != null, $"Could not replay material fixture {ace} -> {summon}.");
                    var trace = new List<string>();
                    bool paid = false;
                    projection.OnCardMoved += move =>
                    {
                        if (move.code != ace || move.fromLoc != YgoConstants.LOCATION_MZONE) return;
                        trace.Add($"{move.fromLoc}/{move.fromSeq}/{move.fromPos}->{move.toLoc}, reason={move.reason:x}, source={move.SourceReadout?.code}");
                        paid |= DuelAiPolicy.SpentEstablishedFieldAce(move, projection.SelectionChainLink);
                    };
                    projection.BeginSpeculation(0, stopAfterTurn: true);
                    double before = ComboSearch.BoardValue(projection, 0, canBattle: false, master: true);
                    projection.SubmitResponseInt((index << 16) | 1);
                    Drive(projection, IsIdle);
                    double after = ComboSearch.BoardValue(projection, 0, canBattle: false, master: true);
                    Require(paid && (upgrade ? after > before : after < before),
                        $"Fixture {ace} -> {summon} did not observe a scored material trade ({before:F2}->{after:F2}; {string.Join(" | ", trace)}).");
                }
                var master = new TacticalAI(DuelAiPolicy.LoadIncluded(), searchCombos: true) { Difficulty = AIDifficulty.Master };
                int response = Read(master.ComputeResponse(duel, prompt));
                if (!upgrade && (response & 0xffff) == 2)
                {
                    var reposition = prompt.repositionable[response >> 16];
                    Require(reposition.code == material, "The AI repositioned the ace instead of protecting its weaker material.");
                    duel.SubmitResponseInt(response);
                    prompt = Drive(duel, IsIdle);
                    Require(duel.Players[0].mzone[reposition.sequence] is { IsDefense: true } protectedMaterial &&
                        protectedMaterial.code == material && prompt.spSummonable.Any(card => card.code == summon),
                        "The defensive move did not preserve the same legal Extra Deck decision.");
                    response = Read(master.ComputeResponse(duel, prompt));
                }
                Require(master.SimulatedComboBranches > 0 && (upgrade ? response == ((index << 16) | 1) : response == 7),
                    $"Unexpected Extra Deck material decision for {ace} -> {summon}, response {response}, branches {master.SimulatedComboBranches}.");
                duel.SubmitResponseInt(response);
                Drive(duel, IsIdle);
                var field = duel.Players[0].mzone;
                Require(duel.RetryCount == 0 && field.Any(card => card?.code == (upgrade ? summon : ace)) &&
                    !field.Any(card => card?.code == (upgrade ? ace : summon)),
                    $"Extra Deck ace fixture {ace} -> {summon} resolved to a different board.");
                Debug.Log($"[VERIFY MASTER EXTRA ACE] {ace} -> {summon}, verified upgrade={upgrade}, retry=0.");
            }

            const uint polymerization = 24094653, firstOfTheDragons = 10817524;
            using var fusion = new DuelSession(recordPlanningReplay: true);
            Require(fusion.StartNewDuel(Deck(GeminiElf), Empty, Deck(polymerization).Append(blueEyes).ToArray(),
                new[] { firstOfTheDragons }, p0GoesFirst: false, seed: new[] { 317UL, 43UL, 13UL, 61UL },
                opponentOpening: new DuelOpening(8000, 5, blueEyes, deckMonster: blueEyes)),
                "Could not start the activated Fusion fixture.");
            var fusionPrompt = Drive(fusion, IsIdle);
            Require(fusionPrompt.activatable.Any(card => card.code == polymerization &&
                DuelAiPolicy.NeedsAceFusionProjection(fusion.Players[0], card)), "An actual Fusion activation was not checked for ace costs.");
            using (var projection = fusion.ReplayForPlanning(() => false))
            {
                Require(projection != null, "Could not replay the activated Fusion fixture.");
                projection.BeginSpeculation(0, stopAfterTurn: true);
                double before = ComboSearch.BoardValue(projection, 0, canBattle: false, master: true);
                SubmitIdle(projection, 5, polymerization);
                Drive(projection, IsIdle, firstOfTheDragons);
                Require(projection.Players[0].mzone.Any(card => card?.code == firstOfTheDragons) &&
                    ComboSearch.BoardValue(projection, 0, canBattle: false, master: true) < before,
                    "The projected Fusion ranked above two established attackers without adding usable interaction.");
            }
            var fusionMaster = new TacticalAI(DuelAiPolicy.LoadIncluded(), searchCombos: true) { Difficulty = AIDifficulty.Master };
            int fusionResponse = Read(fusionMaster.ComputeResponse(fusion, fusionPrompt));
            Require(fusionResponse == 7 && fusionMaster.SimulatedComboBranches > 0,
                $"Master activated an unprofitable Fusion using two Blue-Eyes, response {fusionResponse}.");
            fusion.SubmitResponseInt(fusionResponse);
            Drive(fusion, IsIdle);
            Require(fusion.Players[0].mzone.Count(card => card?.code == blueEyes) == 2 && fusion.RetryCount == 0,
                "The activated Fusion fixture did not preserve both established monsters.");
            Debug.Log("[VERIFY MASTER EXTRA ACE] A Fusion Spell using two established monsters was declined, retry=0.");
        }

        private static void VerifyAdditionalRitualAces()
        {
            const uint ritual = DuelAiPolicy.MachineAngelRitual, idaten = 3629090, summonedSkull = 70781052;
            var ritualDeck = new[] { idaten }.Concat(Enumerable.Repeat(ritual, 39)).ToArray();
            foreach (uint ace in new[] { DuelAiPolicy.HeraldOfUltimateness, DuelAiPolicy.HeraldOfPerfection, DuelAiPolicy.Izana })
            {
                using var duel = new DuelSession(recordPlanningReplay: true);
                OpenGxAiFixture(duel, ritualDeck, Empty, 8000, ace,
                    own => own.hand.Any(card => card.code == ritual) && own.hand.Any(card => card.code == idaten));
                var idle = Drive(duel, IsIdle);
                Require(idle.activatable.Any(card => card.code == ritual), $"The engine did not offer to tribute {ace} for Idaten.");
                var pilot = new TacticalAI(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded(), searchCombos: true)
                    { Difficulty = AIDifficulty.Master };
                int action = Read(pilot.ComputeResponse(duel, idle));
                Require(action == 7, $"The AI chose {action} instead of preserving ritual ace {ace}.");
                duel.SubmitResponseInt(action);
                Drive(duel, IsIdle);
                Require(duel.Players[0].mzone.Any(card => card?.code == ace) && duel.RetryCount == 0,
                    $"Ritual ace {ace} did not survive a legal follow-up.");

                using var mock = new DuelSession();
                mock.Players[0].mzone[0] = FieldMonster(ace);
                var tribute = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, canEp = true };
                tribute.summonable.Add(Effect(summonedSkull, 0, YgoConstants.LOCATION_HAND));
                Require(Read(Smart().ComputeResponse(mock, tribute)) == 7, $"{ace} was offered for a normal tribute summon.");
                mock.Players[0].mzone[1] = FieldMonster(GeminiElf, 1);
                var cost = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_TRIBUTE, min = 1, max = 1 };
                cost.candidates.Add(new SelectableCardItem { code = ace, location = YgoConstants.LOCATION_MZONE });
                cost.candidates.Add(new SelectableCardItem { code = GeminiElf, location = YgoConstants.LOCATION_MZONE, sequence = 1 });
                Require(Smart().ComputeResponse(mock, cost).SequenceEqual(DuelSession.PackCardSelection(1)),
                    $"Tribute selection spent {ace} instead of the spare monster.");
                Debug.Log($"[VERIFY GX RITUAL ACE] {ace}: preserved through native ritual and spare-material tribute selection.");
            }
            using var merciful = new DuelSession(recordPlanningReplay: true);
            const uint draw = DuelAiPolicy.MercifulMachineAngel;
            OpenGxAiFixture(merciful, Deck(draw), Empty, 8000, DuelAiPolicy.Dakini, own => own.hand.Count == 5);
            var active = Drive(merciful, IsIdle);
            Require(active.activatable.Any(card => card.code == draw) && Read(Smart().ComputeResponse(merciful, active)) == 7,
                "Merciful Machine Angel sacrificed the lone Dakini for a draw.");
            var board = merciful.Players[0];
            var magnificent = Effect(DuelAiPolicy.MagnificentMachineAngel, 0);
            Require(!DuelTactics.CanActivate(merciful, active, magnificent), "Magnificent Machine Angel offered the lone Dakini.");
            board.hand.Add(FieldMonster(DuelAiPolicy.Benten));
            Require(DuelTactics.CanActivate(merciful, active, magnificent), "Magnificent Machine Angel rejected a spare Benten.");
            Debug.Log("[VERIFY GX RITUAL ACE] Merciful and Magnificent Machine Angel preserved a lone Dakini.");
        }

        private static void VerifySearchedReplacementProof()
        {
            const uint searched = 24215921;
            var move = new CardMoveEvent { code = searched, fromCon = 1, fromLoc = YgoConstants.LOCATION_HAND,
                toCon = 1, toLoc = YgoConstants.LOCATION_MZONE, toPos = YgoConstants.POS_FACEUP_DEFENSE,
                reason = YgoConstants.REASON_SPSUMMON };
            var effect = new ChainLinkInfo { code = searched, triggerPlayer = 1, triggerLoc = YgoConstants.LOCATION_HAND };
            Require(AiBattleProbe.ConfirmsSearchedReplacement(move, effect, 1, searched),
                "The searched card's own resolved hand effect did not count as a special-summon replacement.");
            Require(!AiBattleProbe.ConfirmsSearchedReplacement(move, effect, 0, searched) &&
                !AiBattleProbe.ConfirmsSearchedReplacement(move, effect, 1, searched + 1) &&
                !AiBattleProbe.ConfirmsSearchedReplacement(move, null, 1, searched),
                "A different card, player, or unobserved effect was credited for the replacement.");
            effect.negated = true;
            Require(!AiBattleProbe.ConfirmsSearchedReplacement(move, effect, 1, searched),
                "A negated hand effect was credited for the replacement.");
        }

        private static void VerifyGxSelfDamageAndDestruction()
        {
            const uint bond = DuelAiPolicy.PowerBond, cyberDragon = 70095154, cyberTwin = 74157028,
                fortress = 79229522, overdragon = 64599569, squirmer = 24215921, spirit = 90829280, yubel = 78371393;
            using (var duel = new DuelSession(recordPlanningReplay: true))
            {
                OpenGxAiFixture(duel, Deck(bond, cyberDragon, cyberDragon), new[] { cyberTwin, fortress }, 2800, 0,
                    own => own.hand.Any(card => card.code == bond) && own.hand.Count(card => card.code == cyberDragon) >= 2);
                var idle = Drive(duel, IsIdle);
                Require(idle.activatable.Any(card => card.code == bond), "The native Power Bond fixture lacks a legal Fusion.");
                Require(!DuelTactics.CanActivate(duel, idle, Effect(bond, 0, YgoConstants.LOCATION_HAND)),
                    "An unavailable Fortress made lethal Power Bond damage appear safe.");
                int action = Read(Smart().ComputeResponse(duel, idle));
                Require((action & 0xffff) != 5, "The AI activated lethal Power Bond.");
            }
            using (var duel = new DuelSession(recordPlanningReplay: true))
            {
                OpenGxAiFixture(duel, Deck(bond, cyberDragon, cyberDragon), new[] { cyberTwin }, 2800, 0,
                    own => own.hand.Any(card => card.code == bond) && own.hand.Count(card => card.code == cyberDragon) >= 2,
                    second: true, rivalLife: 4000);
                Drive(duel, IsIdle);
                duel.SubmitResponseInt(7);
                var lethal = Drive(duel, IsIdle);
                Require(lethal.playerId == 1 && lethal.canBp && (Read(Smart().ComputeResponse(duel, lethal)) & 0xffff) == 5,
                    "The AI missed a native Power Bond lethal that ends before the burn.");
            }
            using (var duel = new DuelSession())
            {
                var own = duel.Players[0];
                own.lp = 2800;
                own.extra.Add(FieldMonster(overdragon));
                for (int i = 0; i < 4; i++) own.hand.Add(FieldMonster(cyberDragon));
                var idle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD };
                Require(!DuelAiPolicy.CanRiskPowerBond(duel, idle), "Variable original ATK made Overdragon look free of damage.");
                own.lp = 3201;
                Require(DuelAiPolicy.CanRiskPowerBond(duel, idle), "Power Bond rejected a nonlethal damage ceiling.");
            }
            foreach (bool replacement in new[] { false, true })
            {
                using var duel = new DuelSession();
                OpenGxAiFixture(duel, replacement ? Deck(squirmer, squirmer, yubel) : Deck(squirmer), Empty, 8000,
                    spirit, own => own.hand.Any(card => card.code == squirmer));
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, squirmer);
                var optional = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_YESNO);
                int choice = Read(Smart().ComputeResponse(duel, optional));
                Require(choice == (replacement ? 1 : 0), "Squirmer did not distinguish free development from pointless self-destruction.");
                if (!replacement)
                {
                    duel.SubmitResponseInt(choice);
                    Drive(duel, IsIdle);
                    Require(duel.Players[0].mzone.Any(card => card?.code == spirit) && duel.RetryCount == 0,
                        "Squirmer did not preserve Spirit of Yubel without a replacement.");
                }
            }
            using (var duel = new DuelSession())
            {
                const uint exodia = 83257450, frame = 64043465, strike = 40605147;
                var own = duel.Players[0];
                var rival = duel.Players[1];
                own.lp = 5000;
                rival.lp = 6000;
                own.mzone[0] = FieldMonster(exodia);
                own.szone[0] = FieldMonster(strike);
                own.szone[1] = FieldMonster(frame, 1);
                own.szone[2] = FieldMonster(frame, 2);
                var idle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, canEp = true };
                var blaze = new SelectableCardItem { code = exodia, location = YgoConstants.LOCATION_MZONE,
                    description = DuelTactics.ExoddBlazeEquipEffect };
                Require(!DuelTactics.CanActivate(duel, idle, blaze), "Exodd Blaze halved life and swept only its own back row in Main Phase 2.");
                idle.canBp = true;
                Require(DuelTactics.CanActivate(duel, idle, blaze), "Exodd Blaze missed an open lethal attack.");
                rival.mzone[0] = FieldMonster(yubel);
                Require(!DuelTactics.CanActivate(duel, idle, blaze), "Exodd Blaze opened an attack into lethal Yubel reflection.");
            }
            using (var duel = new DuelSession())
            {
                var chain = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CHAIN, playerId = 0 };
                var guide = FieldMonster(10802915);
                duel.Players[1].mzone[0] = guide;
                duel.CurrentChain.Add(new ChainLinkInfo { code = guide.code, triggerPlayer = 1,
                    triggerLoc = YgoConstants.LOCATION_MZONE });
                duel.Players[0].szone[0] = FieldMonster(5851097);
                var droplet = Effect(DuelTactics.ForbiddenDroplet, 0);
                Require(!DuelTactics.CanActivate(duel, chain, droplet),
                    "Droplet broke Vanity's Emptiness to negate a summon already forbidden by it.");
            }
            using (var duel = new DuelSession())
            {
                const uint droplet = DuelTactics.ForbiddenDroplet, herald = DuelAiPolicy.HeraldOfUltimateness;
                var own = duel.Players[0];
                own.mzone[0] = FieldMonster(herald);
                duel.Players[1].mzone[0] = FieldMonster(Stratos);
                var chain = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CHAIN };
                var spell = new SelectableCardItem { code = droplet, location = YgoConstants.LOCATION_SZONE, sequence = 2 };
                own.szone[2] = FieldMonster(droplet, 2);
                Require(!DuelTactics.CanActivate(duel, chain, spell),
                    "Droplet activated with only the established Herald available as its cost.");
                own.hand.Add(FieldMonster(GeminiElf));
                Require(DuelTactics.CanActivate(duel, chain, spell), "Droplet ignored a spare hand cost.");
                duel.CurrentChain.Add(new ChainLinkInfo { code = droplet });
                var cost = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, SelectionHint = DuelTactics.SendToGrave,
                    min = 1, max = 1 };
                cost.candidates.Add(new SelectableCardItem { code = herald, location = YgoConstants.LOCATION_MZONE });
                cost.candidates.Add(new SelectableCardItem { code = GeminiElf, location = YgoConstants.LOCATION_HAND });
                Require(Smart().ComputeResponse(duel, cost).SequenceEqual(DuelSession.PackCardSelection(1)),
                    "Droplet sent Herald instead of the expendable card.");
            }
            Debug.Log("[VERIFY GX SELF DAMAGE] Power Bond, native Squirmer, and Exodd Blaze timing passed.");
        }

        private static void VerifyVolcanicEmperorSiege()
        {
            const uint emperor = DuelTactics.VolcanicEmperor, excluder = DuelTactics.MiracleExcluder, dolphin = 17955766;
            using var duel = new DuelSession();
            Require(duel.StartNewDuel(Deck(excluder, dolphin), Empty, Deck(GeminiElf), Empty,
                seed: new[] { 11UL, 29UL, 71UL, 97UL }, playerOpening: new DuelOpening(500, 5, 0, destinyUses: 0),
                opponentOpening: new DuelOpening(8000, 5, emperor)), "Could not start the Volcanic Emperor fixture.");
            var prompt = duel.ActivePrompt;
            Require(prompt?.messageType == YgoConstants.MSG_SELECT_IDLECMD, "The Volcanic fixture did not open in Main Phase.");
            int summon = prompt.activatable.FindIndex(card => card.code == excluder);
            Require(summon >= 0 && DuelTactics.HasLethalSpecialSummonBurn(duel, 0) &&
                !DuelTactics.CanActivate(duel, prompt, prompt.activatable[summon]),
                "The native Excluder summon was not rejected at 500 LP against Volcanic Emperor.");
            Require(BitConverter.ToInt32(Smart().ComputeResponse(duel, prompt), 0) != ((summon << 16) | 5),
                "The main-phase AI activated the fatal special summon.");

            var chain = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CHAIN };
            var increase = Effect(DuelTactics.VisionIncrease, 1, YgoConstants.LOCATION_SZONE);
            Require(!DuelTactics.CanActivate(duel, chain, increase), "Increase still chains into fatal summon damage.");
            Require(DuelTactics.CanActivate(duel, chain, Effect(excluder, 2, YgoConstants.LOCATION_GRAVE)),
                "The AI blocked Excluder's non-summoning banish effect.");
            duel.Players[0].lp = 501;
            Require(DuelTactics.CanActivate(duel, prompt, prompt.activatable[summon]),
                "A single 500 damage trigger should not disable a recoverable summon line at 501 LP.");
            duel.Players[0].lp = 500;
            duel.Players[1].mzone[2].effectsDisabled = true;
            Require(DuelTactics.CanActivate(duel, prompt, prompt.activatable[summon]),
                "The AI treated a negated Emperor as an active burn threat.");
            Require(duel.RetryCount == 0, "The Volcanic Emperor fixture retried a response.");
            Debug.Log("[VERIFY GX VOLCANIC BURN] Fatal optional summons rejected, non-summoning effects and safe windows kept.");
        }

        private static void VerifyDddContractRescueSearch()
        {
            const uint gate = 46372010, lamia = 19580308, kepler = 11609969;
            using var duel = new DuelSession();
            var deck = Deck(kepler).Append(lamia).ToArray();
            var extra = new uint[] { 9024198, 46593546 };
            Require(duel.StartNewDuel(Deck(GeminiElf), Empty, deck, extra, p0GoesFirst: false,
                seed: new[] { 17UL, 29UL, 71UL, 97UL }, opponentOpening: new DuelOpening(1500, 5, gate)),
                "Could not start the D/D/D contract fixture.");
            Drive(duel, IsIdle);
            Require(duel.Players[0].lp == 500 && !duel.Players[0].hand.Any(card => card.code == lamia),
                "The contract fixture did not start with the next standby payment lethal and Lamia in the deck.");
            SubmitIdle(duel, 5, gate);
            var search = Drive(duel, prompt => prompt.SelectionHint == DuelTactics.AddToHand);
            int lamiaIndex = search.candidates.FindIndex(card => card.code == lamia);
            Require(lamiaIndex >= 0 && DddTurnPlan.ChooseContractRescueCard(duel, search, gate) == lamiaIndex,
                "The lethal contract searched for an extender instead of Lamia.");
            var ai = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
            const BindingFlags planFields = BindingFlags.Instance | BindingFlags.NonPublic;
            var plan = (ComboSearch)typeof(TacticalAI).GetField("_comboSearch", planFields).GetValue(ai);
            typeof(ComboSearch).GetField("_turn", planFields).SetValue(plan, duel.TurnNumber);
            var plannedTargets = (System.Collections.IList)typeof(ComboSearch).GetField("_selectedTargets", planFields).GetValue(plan);
            var continuedActions = (Queue<(ulong, int)>)typeof(ComboSearch).GetField("_next", planFields).GetValue(plan);
            ulong state = ComboSearch.Fingerprint(duel, search);
            int plannedKepler = search.candidates.FindIndex(card => card.code == kepler);
            Require(plannedKepler >= 0, "Gate must offer a legal development target alongside the rescue.");
            var cachedKepler = Activator.CreateInstance(typeof(ComboSearch).GetNestedType("SelectionOverride", BindingFlags.NonPublic),
                planFields, null, new object[] { state, plannedKepler, 0 }, null);
            plannedTargets.Add(cachedKepler);
            plannedTargets.Add(cachedKepler);
            continuedActions.Enqueue((state, 5));
            byte[] chosen = ai.ComputeResponse(duel, search);
            Require(chosen.SequenceEqual(DuelSession.PackCardSelection(lamiaIndex)) &&
                plannedTargets.Count == 0 && continuedActions.Count == 0,
                "A cached Gate search overrode the live upkeep rescue or left its conflicting continuation queued.");
            duel.SubmitResponse(chosen);
            var main = Drive(duel, IsIdle);
            int rescue = main.activatable.FindIndex(card => card.code == lamia);
            Require(rescue >= 0 && BitConverter.ToInt32(ai.ComputeResponse(duel, main), 0) == ((rescue << 16) | 5),
                "The AI did not use Lamia to remove the lethal contract during Main Phase 1.");
            duel.SubmitResponseInt((rescue << 16) | 5);
            var cost = Drive(duel, prompt => prompt.SelectionHint == DuelTactics.SendToGrave);
            int gateIndex = cost.candidates.FindIndex(card => card.code == gate && card.location == YgoConstants.LOCATION_SZONE);
            Require(gateIndex >= 0 && ai.ComputeResponse(duel, cost).SequenceEqual(DuelSession.PackCardSelection(gateIndex)),
                "Lamia paid a harmless card rather than the lethal contract.");
            duel.SubmitResponse(DuelSession.PackCardSelection(gateIndex));
            Drive(duel, IsIdle);
            Require(duel.Players[0].lp == 500 && duel.Players[0].szone.All(card => card?.code != gate) && duel.RetryCount == 0,
                "The native engine did not resolve the contract rescue.");
            Debug.Log("[VERIFY DDD CONTRACT RESCUE] Gate found Lamia and Lamia removed the lethal upkeep in Main Phase 1.");
        }

        private static void VerifyDddContractRescueAlternatives()
        {
            const uint gate = 46372010, lamia = 19580308, orthros = 72181263, kepler = 11609969;
            using var duel = new DuelSession();
            CheckLamia(2700, true);
            CheckLamia(8000, false);
            Start(1500, orthros);
            var ai = Smart();
            int place = duel.ActivePrompt.activatable.FindIndex(card => card.code == orthros &&
                card.location == YgoConstants.LOCATION_HAND && card.description == 1160);
            byte[] scale = ai.ComputeResponse(duel, duel.ActivePrompt);
            Require(place >= 0 && Read(scale) == ((place << 16) | 5), "AI did not place Orthros to remove lethal upkeep.");
            duel.SubmitResponse(scale);
            var idle = Drive(duel, IsIdle);
            int rescue = idle.activatable.FindIndex(card => card.code == orthros &&
                card.description == (ulong)orthros << 20);
            Require(rescue >= 0 && Read(ai.ComputeResponse(duel, idle)) == ((rescue << 16) | 5),
                "Orthros did not address lethal upkeep without Lamia.");
            duel.SubmitResponseInt((rescue << 16) | 5);
            var first = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_UNSELECT_CARD);
            int ruinedContract = first.candidates.FindIndex(card => card.code == gate && card.location == YgoConstants.LOCATION_SZONE);
            byte[] pick = ai.ComputeResponse(duel, first);
            Require(ruinedContract >= 0 && pick.Length == 8 && BitConverter.ToInt32(pick, 4) == ruinedContract,
                "Orthros selected an innocuous card ahead of the lethal contract.");
            duel.SubmitResponse(pick);
            Drive(duel, IsIdle);
            var own = duel.Players[duel.AiPlayerIndex];
            Require(duel.RetryCount == 0 && own.lp == 500 && own.szone.All(card => card?.code != gate),
                "Orthros did not resolve the native contract rescue.");
            CheckLanceSoldier();
            Debug.Log("[VERIFY DDD CONTRACT ALTERNATIVES] Lamia, Orthros and Lance Soldier resolve native contract rescues.");

            void Start(int life, uint effect)
            {
                Require(duel.StartNewDuel(Deck(GeminiElf), Empty, Deck(effect, kepler), Empty,
                    p0GoesFirst: false, seed: new[] { 17UL, 29UL, 71UL, 97UL },
                    opponentOpening: new DuelOpening(life, 5, gate, destinyUses: 0)),
                    "Could not start the contract-alternatives fixture.");
                Drive(duel, IsIdle);
            }

            void CheckLamia(int life, bool spendContract)
            {
                Start(life, lamia);
                SubmitIdle(duel, 5, lamia);
                var cost = Drive(duel, prompt => prompt.SelectionHint == DuelTactics.SendToGrave);
                int contract = cost.candidates.FindIndex(card => card.code == gate && card.location == YgoConstants.LOCATION_SZONE);
                Require(contract >= 0 && cost.candidates.Any(card => card.code == kepler) &&
                    DddTurnPlan.ChooseContractRescueCard(duel, cost, lamia) == (spendContract ? contract : (int?)null),
                    "Lamia misjudged whether it should retain its contract between standbys.");
            }

            void CheckLanceSoldier()
            {
                const uint copernicus = 46796664, lance = 67322708;
                Require(duel.StartNewDuel(Deck(GeminiElf), Empty, Deck(copernicus, lance, kepler), Empty,
                    p0GoesFirst: false, seed: new[] { 17UL, 29UL, 71UL, 97UL },
                    opponentOpening: new DuelOpening(1500, 5, gate, destinyUses: 0)),
                    "Could not start the Lance Soldier fixture.");
                Drive(duel, IsIdle);
                SubmitIdle(duel, 0, copernicus);
                var trigger = Drive(duel, prompt => IncludesChainEffect(prompt, copernicus) ||
                    prompt.messageType == YgoConstants.MSG_SELECT_EFFECTYN && prompt.promptCardCode == copernicus);
                duel.SubmitResponseInt(trigger.messageType == YgoConstants.MSG_SELECT_EFFECTYN
                    ? 1 : trigger.candidates.FindIndex(card => card.code == copernicus));
                var mill = Drive(duel, prompt => prompt.SelectionHint == DuelTactics.SendToGrave);
                var pilot = Smart();
                var millChoice = pilot.ComputeResponse(duel, mill);
                int lanceFromDeck = mill.candidates.FindIndex(card => card.code == lance);
                Require(lanceFromDeck >= 0 && millChoice.SequenceEqual(DuelSession.PackCardSelection(lanceFromDeck)),
                    "Copernicus did not prepare Lance Soldier when the active contract would be lethal.");
                duel.SubmitResponse(millChoice);
                var freshIdle = Drive(duel, IsIdle);
                int launch = freshIdle.activatable.FindIndex(card => card.code == lance && card.location == YgoConstants.LOCATION_GRAVE);
                byte[] response = pilot.ComputeResponse(duel, freshIdle);
                Require(launch >= 0 && Read(response) == ((launch << 16) | 5), "AI failed to use the available Lance Soldier rescue.");
                duel.SubmitResponse(response);
                var destroy = Drive(duel, prompt => prompt.SelectionHint == DuelTactics.Destroy);
                int contract = destroy.candidates.FindIndex(card => card.code == gate);
                byte[] target = pilot.ComputeResponse(duel, destroy);
                Require(contract >= 0 && target.SequenceEqual(DuelSession.PackCardSelection(contract)),
                    "Lance Soldier targeted a friendly monster while the lethal contract was available.");
                duel.SubmitResponse(target);
                Drive(duel, IsIdle);
                var rescued = duel.Players[duel.AiPlayerIndex];
                Require(duel.RetryCount == 0 && rescued.lp == 500 && rescued.szone.All(card => card?.code != gate) &&
                    rescued.mzone.Any(card => card?.code == lance), "Lance Soldier did not complete the rescue.");
            }
        }

        private static void VerifyLamiaPaysInactiveContract()
        {
            const uint gate = 46372010, lamia = 19580308, differentDimension = 54936778, littleKnight = 29301450;
            using var duel = new DuelSession();
            typeof(DuelSession).GetProperty(nameof(DuelSession.TurnPlayer)).SetValue(duel, (byte)1);
            typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(duel, YgoConstants.PHASE_MAIN1);
            var own = duel.Players[1];
            own.lp = 4400;
            own.szone[1] = FieldMonster(differentDimension, 1);
            own.szone[2] = FieldMonster(gate, 2);
            duel.Players[0].mzone[5] = FieldMonster(littleKnight, 5);
            var cost = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, playerId = 1,
                min = 1, max = 1, SelectionHint = DuelTactics.SendToGrave };
            cost.candidates.Add(new SelectableCardItem { code = DddTurnPlan.Entities, controller = 1,
                location = YgoConstants.LOCATION_HAND, sequence = 1 });
            cost.candidates.Add(new SelectableCardItem { code = differentDimension, controller = 1,
                location = YgoConstants.LOCATION_SZONE, sequence = 1 });
            cost.candidates.Add(new SelectableCardItem { code = gate, controller = 1,
                location = YgoConstants.LOCATION_SZONE, sequence = 2 });

            int? Pay() => DddTurnPlan.ChooseContractRescueCard(duel, cost, lamia);
            Require(Pay() == 1, "Lamia left two maintenance payments while an unusable Contract could pay the cost.");
            own.grave.Add(FieldMonster(DddTurnPlan.Entities));
            Require(Pay() == null, "Lamia spent a Contract whose banish effect the hand payment could enable.");
            own.grave.Add(FieldMonster(gate));
            Require(Pay() == null, "Lamia spent a Contract with both banish costs already available.");
            own.grave.Clear();
            cost.candidates.RemoveAt(1);
            Require(Pay() == null, "Lamia spent the live Gate when only the unusable Contract warranted early payment.");
            cost.candidates.Insert(1, new SelectableCardItem { code = differentDimension, controller = 1,
                location = YgoConstants.LOCATION_SZONE, sequence = 1 });
            duel.Players[0].mzone[5] = null;
            Require(Pay() == null, "Lamia anticipated damage from an attacker that was not on the public field.");
        }

        private static void VerifyDuplicateGateKeepsOneUpkeep()
        {
            const uint gate = 46372010;
            using var duel = new DuelSession();
            typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(duel, YgoConstants.PHASE_MAIN1);
            var own = duel.Players[0];
            own.lp = 5200;
            own.szone[2] = FieldMonster(gate, 2);
            var prompt = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, canEp = true };
            var newCopy = new SelectableCardItem { code = gate, location = YgoConstants.LOCATION_HAND };
            var existingSearch = new SelectableCardItem
            {
                code = gate, location = YgoConstants.LOCATION_SZONE, sequence = 2, description = (ulong)gate << 20
            };
            prompt.activatable.Add(newCopy);
            prompt.activatable.Add(existingSearch);

            Require(!DuelTactics.CanActivate(duel, prompt, newCopy) && DuelTactics.CanActivate(duel, prompt, existingSearch),
                "A second Gate charged upkeep despite the first copy offering the same once-per-turn search.");
            var master = TacticalAI.CreateMasterOpponent(null, null);
            Require(Read(master.ComputeWithoutSpeculation(duel, prompt)) == (1 << 16 | 5),
                "Master did not search with the existing Gate instead of placing the hand copy.");
            prompt.activatable.Remove(existingSearch);
            Require(!DuelTactics.CanActivate(duel, prompt, newCopy),
                "The extra copy was placed even after its shared search had already been used.");

            own.szone[2].effectsDisabled = true;
            Require(DuelTactics.CanActivate(duel, prompt, newCopy),
                "A negated Gate blocked a live replacement.");
        }

        private static void VerifyAttacksBeforeThirdContract()
        {
            const uint gate = 46372010, spiritKing = 32665564, differentDimension = 54936778;
            const uint littleKnight = 29301450, wyverburster = 99234526, lamia = 19580308;
            using var duel = new DuelSession();
            typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(duel, YgoConstants.PHASE_MAIN1);
            typeof(DuelSession).GetProperty(nameof(DuelSession.TurnNumber)).SetValue(duel, 6);
            var own = duel.Players[0];
            own.lp = 3300;
            own.mzone[1] = FieldMonster(littleKnight, 1);
            own.szone[2] = FieldMonster(spiritKing, 2);
            own.szone[3] = FieldMonster(differentDimension, 3);
            var rival = duel.Players[1];
            rival.lp = 3400;
            rival.banished.Add(FieldMonster(wyverburster));
            var returning = new HashSet<(byte, byte, uint, uint?)> { (1, 1, wyverburster, null) };
            typeof(DuelSession).GetField("_temporaryAttackers", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(duel, returning);

            var prompt = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, canBp = true, canEp = true };
            var newGate = new SelectableCardItem { code = gate, location = YgoConstants.LOCATION_HAND };
            prompt.activatable.Add(newGate);
            var master = TacticalAI.CreateMasterOpponent(null, null);
            Require(!DuelTactics.CanActivate(duel, prompt, newGate) && Read(master.ComputeWithoutSpeculation(duel, prompt)) == 6,
                "Master added a third upkeep before taking an open attack against public returning pressure.");
            typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(duel, YgoConstants.PHASE_MAIN2);
            prompt.canBp = false;
            Require(!DuelTactics.CanActivate(duel, prompt, newGate), "The same risky Contract was delayed only until Main Phase 2.");

            prompt.activatable.Add(Effect(lamia, 0, YgoConstants.LOCATION_HAND));
            Require(DuelTactics.CanActivate(duel, prompt, newGate), "A legal Contract payment did not preserve the Gate option.");
            prompt.activatable.RemoveAt(1);
            own.lp = 4300;
            Require(DuelTactics.CanActivate(duel, prompt, newGate), "The third Contract was blocked with sufficient life.");
            own.lp = 3300;
            returning.Clear();
            Require(DuelTactics.CanActivate(duel, prompt, newGate), "An unproven attacker was treated as returning pressure.");
        }

        private static void VerifyDddContractPlacement()
        {
            const uint entities = 60168186, patentLicense = 33814281, machinex = 46593546, gilgamesh = 9024198;
            const uint swirlSlime = 45206713, genghis = 74583607;
            using var duel = new DuelSession();
            typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(duel, YgoConstants.PHASE_MAIN1);
            var own = duel.Players[0];
            own.lp = 7500;
            own.mzone[5] = FieldMonster(machinex, 5);
            var prompt = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, canEp = true };
            var contract = new SelectableCardItem { code = entities, location = YgoConstants.LOCATION_HAND };
            prompt.activatable.Add(contract);
            Require(!DuelTactics.CanActivate(duel, prompt, contract),
                "The 2000 LP Contract was played after its last eligible summon already resolved.");

            prompt.spSummonable.Add(new SelectableCardItem { code = gilgamesh, location = YgoConstants.LOCATION_EXTRA });
            Require(!DuelTactics.CanActivate(duel, prompt, contract),
                "A Link Summon was treated as a Dark Contract with the Entities trigger.");
            prompt.spSummonable[0].code = machinex;
            Require(DuelTactics.CanActivate(duel, prompt, contract),
                "The AI skipped Dark Contract with the Entities before an eligible D/D/D Xyz Summon.");
            var master = TacticalAI.CreateMasterOpponent(null, null);
            Require((Read(master.ComputeWithoutSpeculation(duel, prompt)) & 0xffff) != 5,
                "An offered Xyz Summon was treated as proof of a payoff even without a completed plan.");
            prompt.spSummonable.Add(new SelectableCardItem { code = Baronne, location = YgoConstants.LOCATION_EXTRA });
            Require(!DuelTactics.CanActivate(duel, prompt, contract),
                "The Contract assumed that an offered D/D/D alternative would be chosen instead of Baronne.");
            prompt.spSummonable.RemoveAt(1);

            own.lp = 2000;
            Require(!DuelTactics.CanActivate(duel, prompt, contract),
                "The AI ignored that the Xyz bonus still leaves a lethal Standby Phase payment.");
            own.lp = 1000;
            Require(DuelTactics.CanActivate(duel, prompt,
                new SelectableCardItem { code = patentLicense, location = YgoConstants.LOCATION_HAND }),
                "Patent License was wrongly treated as damage to its controller in their Standby Phase.");

            own.lp = 8000;
            own.extra.Add(new LiveCardState { code = genghis });
            prompt.spSummonable.Clear();
            prompt.activatable.Add(new SelectableCardItem { code = swirlSlime, location = YgoConstants.LOCATION_HAND });
            Require(DuelTactics.CanActivate(duel, prompt, contract),
                "Swirl Slime's offered D/D/D Fusion effect did not count as an eligible follow-up.");

            const uint gate = 46372010, swampKing = 73360025, lamia = 19580308, blueEyes = 89631139;
            own.lp = 4500;
            own.mzone[5] = null;
            own.szone[2] = FieldMonster(gate, 2);
            duel.Players[1].mzone[1] = FieldMonster(blueEyes, 1);
            var extraUpkeep = new SelectableCardItem { code = swampKing, location = YgoConstants.LOCATION_HAND };
            Require(!DuelTactics.CanActivate(duel, prompt, extraUpkeep),
                "A new contract ignored the visible attack that could leave the combined upkeep lethal.");
            own.lp = 3500;
            prompt.activatable.Clear();
            prompt.activatable.Add(Effect(lamia, 0, YgoConstants.LOCATION_GRAVE));
            Require(DddTurnPlan.ChooseUpkeepRescue(duel, prompt, (_, _) => true) == 5,
                "Lamia was not used before a visible attack could make the outstanding upkeep lethal.");
            own.mzone[0] = FieldMonster(GeminiElf);
            own.mzone[0].position = YgoConstants.POS_FACEUP_DEFENSE;
            Require(DuelTactics.CanActivate(duel, prompt, extraUpkeep) &&
                DddTurnPlan.ChooseUpkeepRescue(duel, prompt, (_, _) => true) == null,
                "The contract budget treated a defended field as an open attack lane.");

            var triggers = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CHAIN };
            triggers.candidates.Add(Effect(entities, 3));
            triggers.candidates.Add(Effect(entities, 2));
            Require(DddTurnPlan.PreferEntitiesPayoffOverDraw(duel, triggers, 0) == 1,
                "The projection did not keep the public Xyz payoff when the same summon offered an unknown draw.");
            triggers.candidates.RemoveAt(1);
            Require(DddTurnPlan.PreferEntitiesPayoffOverDraw(duel, triggers, 0) == null,
                "The projection skipped a standalone draw with no earlier public payoff.");
            duel.CurrentChain.Add(new ChainLinkInfo { code = entities, triggerLoc = YgoConstants.LOCATION_SZONE,
                description = ((ulong)entities << 20) | 2 });
            Require(DddTurnPlan.PreferEntitiesPayoffOverDraw(duel, triggers, 0) == -1,
                "The projection chained an unknown draw over the public Xyz payoff.");
            Debug.Log("[VERIFY DDD CONTRACT PLACEMENT] No payoff, Link, Xyz, Fusion, lethal upkeep and Patent License passed.");
        }

        private static void VerifyNativeMillenniumShieldOrdering()
        {
            const uint shield = 1164211, golem = 74169516, ankh = 37613663, droll = 94145021;
            foreach (var (life, withAnkh, openingAnkh, withDroll) in new[]
            {
                (8000, true, false, false), (2000, true, false, false), (8000, true, true, false),
                (8000, false, false, false), (8000, true, false, true),
            })
            {
                using var duel = new DuelSession();
                bool ready = false;
                var main = Deck(shield, golem, withAnkh ? ankh : GeminiElf, Reinforcement, Stratos);
                for (ulong n = 1; n <= 100 && !ready; n++)
                {
                    Require(duel.StartNewDuel(main, Empty, Deck(droll, GeminiElf), Empty, startingLp: life,
                        seed: new[] { n * 29 + 101, n * 47 + 7, n * 71 + 13, n * 97 + 3 }),
                        "The native Millennium Shield fixture could not start.");
                    var hand = duel.Players[0].hand;
                    ready = hand.Any(card => card.code == shield) && hand.Any(card => card.code == golem) &&
                        openingAnkh == hand.Any(card => card.code == ankh) &&
                        (!withDroll || hand.Any(card => card.code == Reinforcement) && duel.Players[1].hand.Any(card => card.code == droll));
                }
                Require(ready, "Missing Millennium Shield fixture opening cards.");
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, shield);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, golem);
                if (withDroll)
                {
                    Drive(duel, IsIdle);
                    SubmitIdle(duel, 5, Reinforcement);
                    var search = Drive(duel, prompt => prompt.SelectionHint == DuelTactics.AddToHand);
                    duel.SubmitResponse(DuelSession.PackCardSelection(search.candidates.FindIndex(card => card.code == Stratos)));
                    var lockPrompt = Drive(duel, prompt => IncludesChainEffect(prompt, droll));
                    duel.SubmitResponseInt(lockPrompt.candidates.FindIndex(card => card.code == droll));
                }

                var idle = Drive(duel, IsIdle);
                Require(duel.HasResolvedDrollThisTurn == withDroll, "Only a resolved Droll should record the current search lock.");
                int effectIndex = idle.activatable.FindIndex(card => card.code == golem && card.location == YgoConstants.LOCATION_SZONE);
                bool expectShield = life > 2000 && withAnkh && !openingAnkh && !withDroll;
                if (effectIndex < 0)
                {
                    Require(life == 2000 && !expectShield, "A payable Golem must be present in the Millennium fixture.");
                    continue;
                }
                int? order = DuelDeckStrategy.ChooseShieldBeforeMillenniumPayment(duel, idle, idle.activatable[effectIndex]);
                Require(order.HasValue == expectShield, $"Unexpected Shield priority at {life} LP, Ankh in deck {withAnkh}, " +
                    $"Ankh in opening hand {openingAnkh}, Droll {withDroll}.");
                var ai = TacticalAI.CreateMasterOpponent(null, null);
                byte[] chosen = ai.ComputeComboResponse(duel, idle, effectIndex << 16 | 5);
                Require(Read(chosen) == ((order ?? effectIndex) << 16 | 5), "The live AI did not follow the Millennium payment order.");
                if (!expectShield)
                {
                    if (withDroll)
                    {
                        duel.SubmitResponseInt(7);
                        Drive(duel, IsIdle);
                        Require(!duel.HasResolvedDrollThisTurn, "Droll's search lock did not expire with the turn.");
                    }
                    continue;
                }

                duel.SubmitResponse(chosen);
                var optionalSearch = Drive(duel, prompt => prompt.messageType is YgoConstants.MSG_SELECT_YESNO or YgoConstants.MSG_SELECT_EFFECTYN);
                duel.SubmitResponse(ai.ComputeResponse(duel, optionalSearch));
                idle = Drive(duel, IsIdle, selected: ankh);
                Require(duel.Players[0].hand.Any(card => card.code == ankh), "Shield did not find Ankh in the native duel.");
                SubmitIdle(duel, 5, golem);
                var cost = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_OPTION);
                byte[] reveal = ai.ComputeResponse(duel, cost);
                Require(cost.options[Read(reveal)] == ((ulong)golem << 20 | 3), "Golem did not choose the real Ankh reveal option.");
                duel.SubmitResponse(reveal);
                Drive(duel, IsIdle, selected: ankh);
                Require(duel.RetryCount == 0 && duel.Players[0].lp == life - 2000 &&
                    duel.Players[0].mzone.Any(card => card?.code == golem), "Shield-first failed to save the second 2000 LP cost.");
            }
            Debug.Log("[VERIFY MILLENNIUM SHIELD] Search before paying twice; preserves existing Ankh, missing Ankh, low LP and Droll.");
        }

        private static void VerifyNativeZeroKingContractPlacement()
        {
            const uint zeroKing = 32665564, gate = 46372010, lilith = 12822541;
            const uint littleKnight = 29301450, laundering = 46259438;
            var main = Deck(zeroKing, lilith, laundering, GeminiElf);
            foreach (bool withLaundering in new[] { false, true })
            {
                using var duel = new DuelSession();
                bool ready = false;
                for (ulong n = 1; n <= 100 && !ready; n++)
                {
                    Require(duel.StartNewDuel(Deck(GeminiElf), Empty, main, new[] { littleKnight }, p0GoesFirst: false,
                        seed: new[] { n * 29 + 101, n * 47 + 7, n * 71 + 13, n * 97 + 3 },
                        opponentOpening: new DuelOpening(9000, 5, gate, destinyUses: 0, deckMonster: littleKnight)),
                        "The native Zero King placement fixture could not start.");
                    var hand = duel.Players[0].hand;
                    ready = hand.Any(card => card.code == zeroKing) &&
                        hand.Any(card => card.code == (withLaundering ? laundering : lilith));
                }
                Require(ready, "The native Zero King fixture did not draw the placement and its required follow-up.");
                var idle = Drive(duel, IsIdle);
                var placement = idle.activatable.First(card => card.code == zeroKing);
                Require(!DuelTactics.CanActivate(duel, idle, placement),
                    "Zero King was played while the only monster was a generic Link with no D/D conversion available.");

                if (withLaundering)
                {
                    SubmitIdle(duel, 4, laundering);
                    Drive(duel, IsIdle);
                    duel.SubmitResponseInt(7);
                    Drive(duel, IsIdle);
                    duel.SubmitResponseInt(7);
                }
                else SubmitIdle(duel, 0, lilith);

                idle = Drive(duel, IsIdle);
                placement = idle.activatable.First(card => card.code == zeroKing && card.location == YgoConstants.LOCATION_HAND);
                Require(DuelTactics.CanActivate(duel, idle, placement),
                    "Zero King placement was blocked despite its live D/D target or the available Laundering payoff.");
                SubmitIdle(duel, 5, zeroKing);
                idle = Drive(duel, IsIdle);
                if (withLaundering)
                {
                    int life = duel.Players[0].lp;
                    SubmitIdle(duel, 5, laundering);
                    Drive(duel, IsIdle);
                    Require(duel.Players[0].lp == life + 2000 && duel.Players[0].szone.All(card => card?.code != zeroKing),
                        "Laundering did not clear both Contracts and recover their LP in the native duel.");
                }
                else
                {
                    var ignition = idle.activatable.Single(card => card.code == zeroKing && card.location == YgoConstants.LOCATION_SZONE);
                    Require(DuelTactics.CanActivate(duel, idle, ignition), "The face-up Zero King ignition was blocked.");
                    duel.SubmitResponseInt(idle.activatable.IndexOf(ignition) << 16 | 5);
                    var target = Drive(duel, prompt => prompt.SelectionHint == DuelTactics.Destroy);
                    int material = target.candidates.FindIndex(card => card.code == lilith);
                    Require(material >= 0, "Zero King could not select its native D/D target.");
                    duel.SubmitResponse(DuelSession.PackCardSelection(material));
                    Drive(duel, IsIdle, selected: lilith);
                    Require(duel.Players[0].mzone.Any(card => card?.code == lilith) &&
                        duel.Players[0].grave.Any(card => card.code == lilith), "The native D/D conversion did not resolve.");
                    duel.SubmitResponseInt(7);
                    Drive(duel, IsIdle);
                    duel.SubmitResponseInt(7);
                    var upkeep = Drive(duel, prompt => IncludesChainEffect(prompt, zeroKing));
                    var mandatory = upkeep.candidates.Single(card => card.code == zeroKing);
                    Require(upkeep.forced && !DddTurnPlan.ShouldAvoidContractPlacement(duel, upkeep, mandatory),
                        "The mandatory Zero King upkeep was mistaken for a new placement.");
                }
                Require(duel.RetryCount == 0, "The Zero King placement test sent an illegal response.");
            }
            Debug.Log("[VERIFY NATIVE ZERO KING] Held unused placement, resolved an offered D/D conversion and Laundering, kept mandatory upkeep.");
        }

        private static void VerifyNativeZeroMachinexContractPlacement()
        {
            const uint zeroMachinex = 20715411, gate = 46372010, differentDimension = 54936778, hamon = 32491822;
            const uint caesar = 3758046, machinex = 46593546;
            var deck = Enumerable.Repeat(hamon, 35).Concat(Enumerable.Repeat(zeroMachinex, 3))
                .Concat(new[] { gate, DddTurnPlan.Entities }).ToArray();
            foreach (var (life, withXyzFollowup, expected) in new[]
            {
                (2400, false, gate), (3400, false, gate), (8000, false, DddTurnPlan.Entities),
                (3400, true, DddTurnPlan.Entities),
            })
            {
                using var duel = new DuelSession();
                bool ready = false;
                for (ulong n = 1; n <= 100 && !ready; n++)
                {
                    Require(duel.StartNewDuel(Deck(GeminiElf), Empty, deck, withXyzFollowup ? new[] { caesar, machinex } : Empty,
                        p0GoesFirst: false,
                        seed: new[] { n * 29 + 101, n * 47 + 7, n * 71 + 13, n * 97 + 3 },
                        opponentOpening: new DuelOpening(life + (withXyzFollowup ? 2000 : 1000), 5, differentDimension,
                            destinyUses: 0, deckMonster: withXyzFollowup ? caesar : 0)),
                        "The native Zero Machinex fixture could not start.");
                    var hand = duel.Players[0].hand;
                    ready = hand.Any(card => card.code == zeroMachinex) &&
                        hand.All(card => card.code != DddTurnPlan.Entities && card.code != gate);
                }
                Require(ready, "The fixture must draw Zero Machinex with one active Contract and leave both choices in Deck.");
                Drive(duel, IsIdle);
                if (withXyzFollowup)
                {
                    duel.SubmitResponseInt(7);
                    Drive(duel, IsIdle);
                    SubmitIdle(duel, 0, GeminiElf);
                    Drive(duel, IsIdle);
                    duel.SubmitResponseInt(7);
                    Drive(duel, IsIdle);
                }
                Require(duel.Players[0].lp == life && duel.Players[0].szone.Any(card => card?.code == differentDimension && card.IsFaceUp),
                    "The starting Contract must register its 1000 LP upkeep.");
                SubmitIdle(duel, 5, zeroMachinex);
                var idle = Drive(duel, IsIdle);
                var ai = TacticalAI.CreateMasterOpponent(null, null);
                int activation = idle.activatable.FindIndex(card => card.code == zeroMachinex);
                Require(activation >= 0, "Zero Machinex must be able to place a Contract from the Deck.");
                int action = activation << 16 | 5;
                byte[] activate = ai.ComputeComboResponse(duel, idle, action);
                Require(Read(activate) == action, "The live AI did not accept the offered Zero Machinex activation.");
                duel.SubmitResponse(activate);
                var choice = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD);
                Require(choice.SelectionHint == 527 && choice.candidates.Any(card => card.code == DddTurnPlan.Entities) &&
                    choice.candidates.Any(card => card.code == gate),
                    "Zero Machinex must expose the real Deck-to-Spell/Trap placement with both Contracts selectable.");
                int target = choice.candidates.FindIndex(card => card.code == expected);
                var answer = ai.ComputeResponse(duel, choice);
                Require(answer.SequenceEqual(TacticalAI.EncodePlannedSelection(choice, target)),
                    $"Zero Machinex should select Contract {expected} at {life} LP with Xyz follow-up {withXyzFollowup}.");
                duel.SubmitResponse(answer);
                Drive(duel, IsIdle);
                Require(duel.RetryCount == 0 && duel.Players[0].szone.Any(card => card?.code == expected && card.IsFaceUp),
                    $"The engine did not accept and immediately place Contract {expected} face-up.");
                if (withXyzFollowup)
                {
                    SubmitIdle(duel, 1, machinex);
                    var payoff = Drive(duel, prompt => IncludesChainEffect(prompt, DddTurnPlan.Entities));
                    duel.SubmitResponseInt(payoff.candidates.FindIndex(card => card.code == DddTurnPlan.Entities));
                    var banish = Drive(duel, prompt => prompt.SelectionHint == DuelTactics.Banish);
                    int gemini = banish.candidates.FindIndex(card => card.code == GeminiElf);
                    Require(gemini >= 0, "The direct Entities placement must offer the rival monster as an Xyz payoff.");
                    duel.SubmitResponse(TacticalAI.EncodePlannedSelection(banish, gemini));
                    Drive(duel, IsIdle);
                    Require(duel.RetryCount == 0 && duel.Players[1].banished.Any(card => card.code == GeminiElf),
                        "The direct Entities placement did not resolve its Xyz payoff.");
                }
            }
            Debug.Log("[VERIFY NATIVE ZERO MACHINEX] Gate under upkeep risk; Entities at 8000 LP and with a live Xyz payoff.");
        }

        private static void VerifyNativeEntitiesPayoff()
        {
            const uint caesar = 3758046, machinex = 46593546, reaper = 23205979, hamon = 32491822;
            using var duel = new DuelSession(recordPlanningReplay: true);
            var ddd = Enumerable.Repeat(hamon, 37).Concat(Enumerable.Repeat(DddTurnPlan.Entities, 3)).ToArray();
            var rival = Enumerable.Repeat(reaper, 40).ToArray();
            bool ready = false;
            for (ulong n = 1; n <= 100 && !ready; n++)
            {
                Require(duel.StartNewDuel(rival, Empty, ddd, new[] { machinex }, p0GoesFirst: false,
                    seed: new[] { n * 29 + 101, n * 47 + 7, n * 71 + 13, n * 97 + 3 },
                    opponentOpening: new DuelOpening(8000, 5, caesar)), "Could not start the native Entities fixture.");
                ready = duel.Players[0].hand.Count(card => card.code == DddTurnPlan.Entities) == 1;
            }
            Require(ready, "Could not draw one contract for the native Entities fixture.");
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 0, reaper);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            var prompt = Drive(duel, IsIdle);

            var master = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
            int index = prompt.activatable.FindIndex(effect => effect.code == DddTurnPlan.Entities);
            Require(index >= 0 && Read(master.ComputeResponse(duel, prompt)) == ((index << 16) | 5),
                "The Master did not plan the contract into a public Xyz removal payoff.");
            bool paid = false;
            duel.OnCardMoved += move =>
            {
                if (move.code == reaper && move.fromCon == 1 && move.toLoc == YgoConstants.LOCATION_REMOVED &&
                    duel.SelectionChainLink?.code == DddTurnPlan.Entities) paid = true;
            };
            duel.SubmitResponseInt((index << 16) | 5);
            var other = Smart();
            for (int step = 0; step < 40 && !paid && duel.TurnNumber == 3 && !duel.IsFinished; step++)
            {
                if (duel.ActivePrompt == null) duel.StepUntilPrompt();
                if (duel.ActivePrompt is not { } current) break;
                duel.SubmitResponse((current.playerId == 0 ? master : other).ComputeResponse(duel, current));
            }
            Require(paid && duel.RetryCount == 0, "The native contract did not realize its planned Xyz removal.");
            Debug.Log("[VERIFY NATIVE ENTITIES] Machinex unlocked public removal without following an unknown draw in the projection.");
        }

        private static void VerifyMachinexBeforeEnd()
        {
            const uint gate = 46372010, caesar = 3758046, machinex = 46593546;
            const uint arcPendulum = 14105623, blueEyes = 89631139;
            using var duel = new DuelSession();
            typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(duel, YgoConstants.PHASE_MAIN2);
            var own = duel.Players[0];
            var rival = duel.Players[1];
            own.lp = 1900;
            own.mzone[1] = FieldMonster(caesar, 1);
            var contract = FieldMonster(gate, 2);
            contract.location = YgoConstants.LOCATION_SZONE;
            own.szone[2] = contract;
            rival.mzone[0] = FieldMonster(blueEyes);
            var source = FieldMonster(arcPendulum);
            source.location = YgoConstants.LOCATION_SZONE;
            source.type = YgoConstants.TYPE_SPELL | YgoConstants.TYPE_PENDULUM;
            rival.szone[0] = source;
            var prompt = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, canEp = true };
            var option = new SelectableCardItem { code = machinex, location = YgoConstants.LOCATION_EXTRA };
            prompt.spSummonable.Add(option);
            int? Choose() => DddTurnPlan.ChooseMachinexBeforeEnd(duel, prompt, _ => true);

            Require(Choose() == 0, "Main Phase 2 passed on a one-material Machinex with public targets and dangerous upkeep.");
            Require(DddTurnPlan.ChooseMachinexBeforeEnd(duel, prompt, _ => false) == null,
                "The defense ignored a known restriction on the summon.");
            rival.szone[0] = null;
            Require(Choose() == null, "Machinex expected an activation from an unknown opposing card.");
            rival.szone[0] = source;
            own.szone[2] = null;
            Require(Choose() == null, "A one-material Machinex was preferred despite lacking a Contract for payment.");
            own.szone[2] = contract;
            own.lp = 8000;
            Require(Choose() == null, "The emergency overlay replaced the normal decision at safe LP.");
            own.lp = 1900;
            prompt.spSummonable.Clear();
            Require(Choose() == null, "The defense attempted a summon the engine did not offer.");
            prompt.spSummonable.Add(option);
            own.mzone[2] = FieldMonster(caesar, 2);
            Require(Choose() == null, "The emergency defense assumed which of two D/D/D materials would be used.");
        }

        private static void VerifyNativeMachinexUpkeepPayment()
        {
            const uint caesar = 3758046, machinex = 46593546, cerberus = 39153655, gate = 46372010;
            uint entities = DddTurnPlan.Entities;
            var ddd = Enumerable.Repeat(cerberus, 34).Concat(Enumerable.Repeat(gate, 3))
                .Concat(Enumerable.Repeat(entities, 3)).ToArray();
            var rival = Enumerable.Repeat(Stratos, 40).ToArray();
            foreach (int life in new[] { 3300, 8000 })
            {
                using var duel = new DuelSession();
                bool ready = false;
                for (ulong n = 1; n <= 100 && !ready; n++)
                {
                    Require(duel.StartNewDuel(rival, Empty, ddd, new[] { caesar, machinex }, p0GoesFirst: false,
                        seed: new[] { n * 29 + 101, n * 47 + 7, n * 71 + 13, n * 97 + 3 },
                        opponentOpening: new DuelOpening(life, 5, cerberus)), "Could not start the Machinex cost fixture.");
                    var hand = duel.Players[0].hand;
                    ready = hand.Any(card => card.code == cerberus) && hand.Any(card => card.code == gate) &&
                        hand.Any(card => card.code == entities);
                }
                Require(ready, "Machinex could not draw both contract costs and its second Xyz material.");
                Drive(duel, IsIdle);
                SubmitIdle(duel, 0, cerberus);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 1, caesar);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 1, machinex);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, gate);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, entities);
                Drive(duel, IsIdle);
                duel.SubmitResponseInt(7);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 0, Stratos);
                var start = Drive(duel, p => p.playerId == 1 &&
                    (p.messageType == YgoConstants.MSG_SELECT_EFFECTYN && p.promptCardCode == Stratos ||
                     p.messageType == YgoConstants.MSG_SELECT_CHAIN && p.candidates.Any(card => card.code == Stratos)));
                duel.SubmitResponseInt(start.messageType == YgoConstants.MSG_SELECT_EFFECTYN ? 1 :
                    start.candidates.FindIndex(card => card.code == Stratos));
                var chain = Drive(duel, p => p.playerId == 0 && p.messageType == YgoConstants.MSG_SELECT_CHAIN &&
                    p.candidates.Any(card => card.code == machinex));
                duel.SubmitResponseInt(chain.candidates.FindIndex(card => card.code == machinex));
                var option = Drive(duel, p => p.messageType == YgoConstants.MSG_SELECT_OPTION);
                ulong expected = ((ulong)machinex << 20) | (life == 3300 ? 5u : 4u);
                var ai = Smart();
                int choice = Read(ai.ComputeResponse(duel, option));
                Require(option.options.Count == 2 && option.options[choice] == expected,
                    $"Machinex selected the wrong payment at {life} LP.");
                duel.SubmitResponseInt(choice);
                var payment = Drive(duel, p => p.messageType == YgoConstants.MSG_SELECT_CARD);
                var answer = ai.ComputeResponse(duel, payment);
                if (life == 3300)
                {
                    int expensive = payment.candidates.FindIndex(card => card.code == entities);
                    Require(expensive >= 0 && payment.SelectionHint == DuelTactics.Destroy &&
                        answer.SequenceEqual(DuelSession.PackCardSelection(expensive)),
                        "Machinex did not remove the higher-upkeep contract.");
                }
                duel.SubmitResponse(answer);
                Drive(duel, IsIdle);
                var own = duel.Players[0];
                Require(duel.RetryCount == 0 && own.szone.Any(card => card?.code == gate) &&
                    own.szone.Any(card => card?.code == entities) == (life == 8000) &&
                    own.mzone.Any(card => card?.code == machinex && card.overlayCodes.Contains(Stratos)),
                    "Machinex failed to attach the opposing monster or left the wrong contracts.");
            }
            Debug.Log("[VERIFY NATIVE MACHINEX] Heavy upkeep paid with a contract; comfortable LP kept both contracts.");
        }

        private static void VerifySolemnStrikeKeepsContractLife()
        {
            const uint gate = 46372010, machinex = 46593546, joker = 40318957, dragoRemora = 9000988;
            const uint guitartle = 64207696;
            const uint strike = DuelTactics.SolemnStrike;
            foreach (int life in new[] { 2400, 2501 })
            {
                using var duel = new DuelSession();
                OpenStrikeFixture(duel, life, Deck(joker, dragoRemora));
                SubmitIdle(duel, 0, joker);
                var search = Drive(duel, p => p.playerId == 1 &&
                    (p.messageType == YgoConstants.MSG_SELECT_EFFECTYN && p.promptCardCode == joker || IncludesChainEffect(p, joker)));
                duel.SubmitResponseInt(search.messageType == YgoConstants.MSG_SELECT_EFFECTYN ? 1 :
                    search.candidates.FindIndex(card => card.code == joker));
                var chain = Drive(duel, p => p.playerId == 0 && IncludesChainEffect(p, strike));
                int strikeIndex = chain.candidates.FindIndex(card => card.code == strike);
                int machinexIndex = chain.candidates.FindIndex(card => card.code == machinex);
                Require(machinexIndex >= 0 && duel.Players[0].lp == life &&
                    DuelTactics.CanActivate(duel, chain, chain.candidates[strikeIndex]) == (life == 2501),
                    $"Solemn Strike did not account for the next Gate upkeep at {life} LP.");
                if (life == 2501) continue;

                var attachment = chain.candidates[machinexIndex];
                chain.candidates.RemoveAt(machinexIndex);
                Require(DuelTactics.CanActivate(duel, chain, chain.candidates.First(card => card.code == strike)),
                    "The upkeep guard blocked the only available answer to the current effect.");
                chain.candidates.Insert(machinexIndex, attachment);

                var ai = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
                Require(Read(ai.ComputeWithoutSpeculation(duel, chain)) == machinexIndex,
                    "The Master did not use the legal Machinex attachment instead of paying life.");
                duel.SubmitResponseInt(machinexIndex);
                Drive(duel, IsIdle, dragoRemora);
                Require(duel.RetryCount == 0 && duel.Players[0].lp == life &&
                    duel.Players[0].szone.All(card => card?.code != gate) &&
                    duel.Players[0].mzone.Any(card => card?.code == machinex && card.overlayCodes.Contains(joker)),
                    "Machinex did not attach the search monster and use Gate without spending life.");
                duel.SubmitResponseInt(7);
                Drive(duel, IsIdle);
                Require(duel.TurnNumber == 3 && duel.Players[0].lp == life,
                    "The player did not survive the next Standby Phase with the saved life.");
            }

            using (var duel = new DuelSession())
            {
                OpenStrikeFixture(duel, 2400, Deck(joker, guitartle, dragoRemora));
                SubmitIdle(duel, 5, joker);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, guitartle);
                var idle = Drive(duel, IsIdle);
                Require(idle.spSummonable.Count == 1, "The opponent did not offer the Pendulum Summon procedure.");
                duel.SubmitResponseInt(1);
                var bodies = Drive(duel, p => p.messageType == YgoConstants.MSG_SELECT_UNSELECT_CARD);
                int defender = bodies.candidates.FindIndex(card => card.code == dragoRemora);
                Require(defender >= 0, "Pendulum Summon did not offer Drago Remora from the hand.");
                duel.SubmitResponse(TacticalAI.EncodePlannedSelection(bodies, defender));
                var next = Drive(duel, p => p.messageType is YgoConstants.MSG_SELECT_UNSELECT_CARD or YgoConstants.MSG_SELECT_POSITION);
                if (next.messageType == YgoConstants.MSG_SELECT_UNSELECT_CARD)
                {
                    Require(next.finishable, "The opponent could not finish a one-monster Pendulum Summon.");
                    duel.SubmitResponseInt(-1);
                    Drive(duel, p => p.messageType == YgoConstants.MSG_SELECT_POSITION);
                }
                duel.SubmitResponseInt((int)YgoConstants.POS_FACEUP_DEFENSE);
                var chain = Drive(duel, p => p.playerId == 0 && IncludesChainEffect(p, strike));
                var summoned = duel.GetSingleVisiblePendingSummon(1);
                Require(summoned is { code: dragoRemora, IsDefense: true } && duel.CurrentChain.Count == 0,
                    "The expected no-chain summon-negation window was missing.");
                var effect = chain.candidates.First(card => card.code == strike);
                Require(!DuelTactics.CanActivate(duel, chain, effect), "Strike spent life on a lone harmless defender.");
                uint position = summoned.position;
                summoned.position = YgoConstants.POS_FACEUP_ATTACK;
                Require(DuelTactics.CanActivate(duel, chain, effect), "Strike denied the response to an attacking summon.");
                summoned.position = position;
                byte[] response = Smart().ComputeResponse(duel, chain);
                Require(Read(response) == -1, "The AI did not pass the harmless summon.");
                duel.SubmitResponse(response);
                Drive(duel, IsIdle);
                duel.SubmitResponseInt(7);
                Drive(duel, IsIdle);
                Require(duel.TurnNumber == 3 && duel.Players[0].lp == 1400 && duel.RetryCount == 0,
                    "The player did not survive the known Contract upkeep after allowing the summon.");
            }
            Debug.Log("[VERIFY STRIKE CONTRACT UPKEEP] Used Machinex and passed a lone defender at 2400 LP; allowed Strike at 2501 LP.");

            void OpenStrikeFixture(DuelSession duel, int life, uint[] rivalDeck)
            {
                Require(duel.StartNewDuel(rivalDeck, Empty, Deck(gate, strike), Empty, p0GoesFirst: false,
                    seed: new[] { 17UL, 29UL, 71UL, 97UL }, opponentOpening: new DuelOpening(life, 5, machinex, destinyUses: 0)),
                    "Could not start the Solemn Strike and contract fixture.");
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, gate);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 4, strike);
                Drive(duel, IsIdle);
                duel.SubmitResponseInt(7);
                Drive(duel, IsIdle);
            }
        }

        private static void VerifyDifferentDimensionContractEmergency()
        {
            const uint trap = 54936778, gate = 46372010, handDestruction = 74519184, attacker = 78658564;
            const uint machinex = 46593546, masquerena = 65741786;
            foreach (uint defender in new[] { machinex, masquerena })
            {
                using var duel = new DuelSession();
                bool ready = false;
                for (ulong seed = 1; seed <= 40 && !ready; seed++)
                {
                    Require(duel.StartNewDuel(Deck(attacker), Empty, Deck(gate, trap, handDestruction), Empty, p0GoesFirst: false,
                        seed: new[] { seed, 29UL, 71UL, 97UL }, opponentOpening: new DuelOpening(1000, 5, defender, destinyUses: 0)),
                        "Could not start the Different-Dimension Contract fixture.");
                    var hand = duel.Players[0].hand;
                    ready = hand.Count(card => card.code == gate) >= 2 && hand.Any(card => card.code == trap) &&
                        hand.Any(card => card.code == handDestruction);
                }
                Require(ready, "The fixture did not draw two Contracts, the trap, and Hand Destruction.");
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, handDestruction);
                var send = Drive(duel, p => p.messageType == YgoConstants.MSG_SELECT_CARD && p.playerId == 0);
                duel.SubmitResponse(DuelSession.PackCardSelection(send.candidates.Select((card, index) => (card, index))
                    .Where(option => option.card.code == gate).Take(2).Select(option => option.index).ToArray()));
                Drive(duel, p => p.messageType == YgoConstants.MSG_SELECT_CARD && p.playerId == 1);
                duel.SubmitResponse(DuelSession.PackCardSelection(0, 1));
                Drive(duel, IsIdle);
                SubmitIdle(duel, 4, trap);
                Drive(duel, IsIdle);
                duel.SubmitResponseInt(7);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 0, attacker);
                var chain = Drive(duel, p => p.playerId == 0 && IncludesChainEffect(p, trap));
                int index = chain.candidates.FindIndex(card => card.code == trap);
                var own = duel.Players[0];
                bool emergency = defender == masquerena;
                int gateCount = own.grave.Count(card => card.code == gate);
                bool allow = DuelTactics.CanActivate(duel, chain, chain.candidates[index]);
                Require(own.lp == 1000 && gateCount == 2 && allow == emergency,
                    $"Unexpected Contract response behind {defender} at {own.lp} LP with {gateCount} graveyard Gates: {allow}. " +
                    $"The opposing field had {DuelTactics.StrongestAttacker(duel.Players[1])} attack.");
                own.lp = 1001;
                Require(DuelTactics.CanActivate(duel, chain, chain.candidates[index]), "An affordable Contract response was suppressed.");
                own.lp = 1000;

                var response = Smart().ComputeResponse(duel, chain);
                Require(Read(response) == (emergency ? index : -1), "The AI chose the wrong Contract response.");
                duel.SubmitResponse(response);
                if (emergency)
                {
                    var payment = Drive(duel, p => p.playerId == 0 && (p.SelectionHint == DuelTactics.ReturnToDeck ||
                        p.messageType is YgoConstants.MSG_SELECT_EFFECTYN or YgoConstants.MSG_SELECT_YESNO));
                    if (payment.SelectionHint != DuelTactics.ReturnToDeck)
                    {
                        duel.SubmitResponseInt(1);
                        Drive(duel, p => p.playerId == 0 && p.SelectionHint == DuelTactics.ReturnToDeck);
                    }
                    duel.SubmitResponse(DuelSession.PackCardSelection(0, 1));
                    var target = Drive(duel, p => p.SelectionHint == DuelTactics.Banish);
                    duel.SubmitResponse(DuelSession.PackCardSelection(target.candidates.FindIndex(card => card.code == attacker &&
                        card.location == YgoConstants.LOCATION_MZONE)));
                    Drive(duel, IsIdle);
                    Require(own.lp == 1000 && duel.Players[1].banished.Any(card => card.code == attacker),
                        "The native Contract could not remove the immediate lethal attacker.");
                }
                else
                {
                    Drive(duel, IsIdle);
                    duel.SubmitResponseInt(7);
                    var ownDraw = Drive(duel, p => p.playerId == 0 && duel.TurnNumber == 3 && IncludesChainEffect(p, trap));
                    int slot = Array.FindIndex(own.mzone, card => card?.code == machinex);
                    var shield = own.mzone[slot];
                    own.mzone[slot] = null;
                    Require(!DuelTactics.CanActivate(duel, ownDraw, ownDraw.candidates.First(card => card.code == trap)),
                        "The next opponent Battle Phase should not justify lethal upkeep before our Main Phase.");
                    own.mzone[slot] = shield;
                    duel.SubmitResponseInt(-1);
                    Drive(duel, IsIdle);
                    Require(duel.TurnNumber == 3 && own.lp == 1000 && own.szone.Any(card => card is { code: trap, IsFaceUp: false }),
                        "Preserving the set Contract did not prevent its fatal upkeep.");
                }
                Require(duel.RetryCount == 0, "The Contract fixture retried a native response.");
            }
            Debug.Log("[VERIFY CONTRACT EMERGENCY] Held a fatal upkeep behind Machinex and allowed immediate defense for I:P.");
        }

        private static void OpenGxAiFixture(DuelSession duel, uint[] deck, uint[] extra, int life, uint ace,
            Func<PlayerFieldSnapshot, bool> ready, bool second = false, int rivalLife = 8000)
        {
            for (ulong seed = 1; seed <= 32; seed++)
            {
                Require(duel.StartNewDuel(Deck(GeminiElf), Empty, deck, extra, p0GoesFirst: second,
                    seed: new[] { seed, 29UL, 71UL, 97UL }, opponentOpening: new DuelOpening(life, 5, ace),
                    playerOpening: new DuelOpening(rivalLife, 5, 0)),
                    "Could not start the GX native fixture.");
                if (ready(duel.Players[duel.AiPlayerIndex])) return;
            }
            throw new InvalidOperationException("Could not draw the GX native fixture opening.");
        }

        private static void VerifyFieldAceEffects()
        {
            const uint mirrorjade = 44146295, advance = 4064925, pain = 65261141, inferno = 44352516,
                cartesia = 95515789, increase = 22865492, chaosGiant = 51788412, unicorn = 38342335,
                spirit = 90829280, horn = 41230939, sunrise = 22908820, avian = 21844576;
            using var duel = new DuelSession();
            var own = duel.Players[0];
            var rival = duel.Players[1];
            var idle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, canEp = true };
            var spare = FieldMonster(GeminiElf, 1);
            rival.szone[0] = new LiveCardState { code = Foolish };
            var mirrorEffect = Effect(mirrorjade, 0, YgoConstants.LOCATION_MZONE);
            Require(!DuelTactics.CanActivate(duel, idle, mirrorEffect), "Mirrorjade spent its banish on its empty opposing monster field.");
            Require(!DuelTactics.CanActivate(duel, idle, Effect(64043465, 0)), "Exodd Frame returned a friendly monster on an empty opposing field.");
            rival.szone[0] = null;
            Require(!DuelTactics.CanActivate(duel, idle, Effect(unicorn, 0, YgoConstants.LOCATION_MZONE)),
                "Knightmare Unicorn returned itself with an empty opposing field.");
            rival.mzone[0] = FieldMonster(Stratos);
            Require(DuelTactics.CanActivate(duel, idle, mirrorEffect) && DuelTactics.CanActivate(duel, idle, Effect(64043465, 0)),
                "Mirrorjade or Exodd Frame missed a valid opposing monster.");

            own.mzone[0] = FieldMonster(chaosGiant);
            var draw = Effect(advance, 1);
            Require(!DuelTactics.CanActivate(duel, idle, draw), "Ancient Gear Advance traded Chaos Giant for a draw.");
            own.mzone[1] = spare;
            Require(DuelTactics.CanActivate(duel, idle, draw), "Ancient Gear Advance rejected a spare tribute.");
            Require(ChooseCost(advance, DuelTactics.Release, chaosGiant, spare.code), "Ancient Gear Advance chose Chaos Giant over spare material.");

            own.mzone[0] = FieldMonster(unicorn);
            own.mzone[1] = null;
            var search = Effect(pain, 0);
            Require(!DuelTactics.CanActivate(duel, idle, search), "Nightmare Pain destroyed its only Unicorn.");
            own.mzone[1] = FieldMonster(spirit, 1);
            Require(DuelTactics.CanActivate(duel, idle, search), "Nightmare Pain rejected the Spirit of Yubel destruction trigger.");
            Require(ChooseCost(pain, DuelTactics.Destroy, unicorn, spirit), "Nightmare Pain destroyed Unicorn instead of Spirit of Yubel.");
            duel.CurrentChain.Clear();
            own.mzone[0] = FieldMonster(40044918);
            own.mzone[1] = FieldMonster(10802915, 1);
            rival.mzone[0] = null;
            rival.lp = 1000;
            idle.canBp = true;
            Require(!DuelTactics.CanSpendMasterInterruption(duel, idle, search),
                "Master traded a body for an optional search with a battle finish available.");
            rival.lp = 8000;
            idle.canBp = false;
            own.mzone[0] = null;
            Require(!DuelTactics.CanSpendMasterInterruption(duel, idle, search) &&
                DuelTactics.CanSpendMasterInterruption(duel, idle, search, projected: true),
                "An unproven search spent the only defender, or was not offered for native projection.");

            own.mzone[0] = FieldMonster(horn);
            own.mzone[1] = null;
            own.grave.Add(FieldMonster(82562802));
            own.szone[0] = new LiveCardState { code = 45078193, EquipTarget = (0, 0) };
            var recycle = Effect(inferno, 0);
            Require(!DuelTactics.CanActivate(duel, idle, recycle), "Cyberdark Inferno discarded live equipment.");
            own.szone[0] = null;
            Require(DuelTactics.CanActivate(duel, idle, recycle), "Cyberdark Inferno could not equip a previously unequipped monster.");

            own.mzone[0] = FieldMonster(mirrorjade);
            own.mzone[0].position = YgoConstants.POS_FACEDOWN_DEFENSE;
            own.mzone[1] = FieldMonster(cartesia, 1);
            own.mzone[5] = FieldMonster(38811586, 5);
            own.extra.Add(FieldMonster(11321089));
            var fuse = Effect(cartesia, 1, YgoConstants.LOCATION_MZONE);
            Require(!DuelTactics.CanActivate(duel, idle, fuse), "Cartesia gave up Mirrorjade for Chimera without the Spell payoff.");
            own.extra.Add(FieldMonster(24915933));
            Require(!DuelTactics.CanActivate(duel, idle, fuse), "Cartesia counted Albion the Sanctifire Dragon as legal material.");
            own.hand.Add(FieldMonster(DuelTactics.EffectVeiler));
            Require(DuelTactics.CanActivate(duel, idle, fuse), "Cartesia skipped a Fusion that could preserve Mirrorjade.");
            own.mzone[5] = null;

            own.mzone[0] = FieldMonster(46986414);
            own.mzone[1] = null;
            var rod = Effect(7084129, 1, YgoConstants.LOCATION_GRAVE);
            Require(!DuelTactics.CanActivate(duel, idle, rod), "Magician's Rod tributed Dark Magician just to recover itself.");
            own.mzone[1] = FieldMonster(DuelTactics.EffectVeiler, 1);
            Require(DuelTactics.CanActivate(duel, idle, rod), "Magician's Rod could not use a spare Spellcaster.");

            own.mzone[0] = FieldMonster(sunrise);
            own.mzone[1] = null;
            var extend = Effect(increase, 1);
            Require(!DuelTactics.CanActivate(duel, idle, extend), "Increase tributed its only Sunrise.");
            own.mzone[1] = FieldMonster(avian, 1);
            Require(DuelTactics.CanActivate(duel, idle, extend) && ChooseCost(increase, DuelTactics.Release, sunrise, avian),
                "Increase did not extend using a spare HERO.");
            Require(LinkComboPolicy.NeedsMaterialProjection(own, new SelectableCardItem
                { code = 1948619, location = YgoConstants.LOCATION_EXTRA }), "Wonder Driver could trade away Sunrise without projection.");
            Debug.Log("[VERIFY GX AI FIELD COST] Mirrorjade, Advance, Nightmare Pain, Inferno, Cartesia and Increase passed.");

            bool ChooseCost(uint source, ulong hint, uint primary, uint secondary)
            {
                duel.CurrentChain.Clear();
                duel.CurrentChain.Add(new ChainLinkInfo { code = source });
                var prompt = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, min = 1, max = 1, SelectionHint = hint };
                prompt.candidates.Add(new SelectableCardItem { code = primary, location = YgoConstants.LOCATION_MZONE });
                prompt.candidates.Add(new SelectableCardItem { code = secondary, location = YgoConstants.LOCATION_MZONE, sequence = 1 });
                return Smart().ComputeResponse(duel, prompt).SequenceEqual(DuelSession.PackCardSelection(1));
            }
        }

        private static void VerifyDrytronAceCosts()
        {
            const uint dad = 56863746, qua = 95209656, meteonis = 22398665, meteoroa = 24166324,
                alpha = 97148796, beta = 33543890, gamma = 60037599, phoenix = 2857636;
            using var duel = new DuelSession();
            var own = duel.Players[0];
            own.mzone[0] = FieldMonster(dad);
            own.grave.Add(FieldMonster(qua));
            var idle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, canEp = true };
            var ritual = Effect(meteonis, 0, YgoConstants.LOCATION_HAND);
            idle.activatable.Add(ritual);
            Require(Read(Smart().ComputeResponse(duel, idle)) == 7, "Meteonis replaced the established DAD with QUA.");
            own.mzone[0].position = YgoConstants.POS_FACEDOWN_DEFENSE;
            Require(Read(Smart().ComputeResponse(duel, idle)) == 7, "Meteonis treated the face-down DAD as expendable.");
            own.mzone[0].position = YgoConstants.POS_FACEUP_ATTACK;
            own.mzone[1] = FieldMonster(beta, 1);
            own.mzone[2] = FieldMonster(gamma, 2);
            Require(Read(Smart().ComputeResponse(duel, idle)) == 5, "Meteonis rejected two spare Machines.");
            own.mzone[1] = own.mzone[2] = null;
            idle.activatable[0] = Effect(meteoroa, 1);
            Require(Read(Smart().ComputeResponse(duel, idle)) == 7, "Meteoroa replaced the established DAD with QUA.");
            idle.activatable[0] = Effect(meteoroa, 0);
            Require(Read(Smart().ComputeResponse(duel, idle)) == 7, "Meteoroa tributed DAD for banished resources.");
            idle.activatable[0] = Effect(alpha, 0, YgoConstants.LOCATION_GRAVE);
            own.hand.Add(FieldMonster(meteonis));
            Require(Read(Smart().ComputeResponse(duel, idle)) == 7, "Alpha tributed an established DAD.");
            own.mzone[1] = FieldMonster(beta, 1);
            Require(Read(Smart().ComputeResponse(duel, idle)) == 5, "Alpha rejected a spare Drytron monster.");
            Require(LinkComboPolicy.NeedsMaterialProjection(own, new SelectableCardItem
                { code = phoenix, location = YgoConstants.LOCATION_EXTRA }), "A small Link could trade away DAD without projection.");
            Require(LinkComboPolicy.NeedsMaterialProjection(own, new SelectableCardItem
                { code = 98127546, location = YgoConstants.LOCATION_EXTRA }), "A high-Link summon could trade away DAD without projection.");
            Debug.Log("[VERIFY GX AI FIELD COST] Drytron rituals, starter tributes and Link commitments passed.");
        }

        private static void VerifyAccesscodeCosts()
        {
            const uint accesscode = 86066372, unicorn = 38342335;
            using var duel = new DuelSession();
            var own = duel.Players[0];
            own.mzone[0] = FieldMonster(accesscode);
            own.mzone[0].attack = 5300;
            duel.Players[1].mzone[0] = FieldMonster(GeminiElf);
            var idle = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_IDLECMD, canEp = true };
            idle.activatable.Add(Effect(accesscode, 1, YgoConstants.LOCATION_MZONE));
            var ai = Smart();
            Require(Read(ai.ComputeResponse(duel, idle)) == 7, "Accesscode banished itself for an optional removal.");
            own.grave.Add(FieldMonster(unicorn));
            Require(Read(ai.ComputeResponse(duel, idle)) == 5, "Accesscode missed a Link in the GY.");
            var cost = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, min = 1, max = 1, SelectionHint = DuelTactics.Banish };
            cost.candidates.Add(new SelectableCardItem { code = accesscode, location = YgoConstants.LOCATION_MZONE });
            cost.candidates.Add(new SelectableCardItem { code = unicorn, location = YgoConstants.LOCATION_GRAVE });
            Require(ai.ComputeResponse(duel, cost).SequenceEqual(DuelSession.PackCardSelection(1)), "Accesscode did not reserve its own body.");
            Require(Read(ai.ComputeResponse(duel, idle)) == 7, "An already-spent Link Attribute was treated as another valid cost.");
            Debug.Log("[VERIFY GX AI FIELD COST] Accesscode protected its body and used the available GY Link.");
        }

        private static SelectableCardItem Effect(uint code, uint index, uint location = YgoConstants.LOCATION_SZONE) =>
            new() { code = code, location = location, description = ((ulong)code << 20) | index };

        private static LiveCardState FieldMonster(uint code, uint slot = 0)
        {
            var info = CardDatabase.Get(code);
            return new LiveCardState { code = code, sequence = slot, position = YgoConstants.POS_FACEUP_ATTACK,
                location = YgoConstants.LOCATION_MZONE, attack = info.atk, defense = info.def, level = info.level,
                type = info.type, race = info.race, attribute = info.attr };
        }

        private static void VerifyNegationTargets()
        {
            using var duel = new DuelSession();
            var chain = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CHAIN, playerId = 1 };
            var impermanence = new SelectableCardItem { code = Imperm, controller = 1, location = YgoConstants.LOCATION_HAND };
            var veiler = new SelectableCardItem { code = 97268402, controller = 1, location = YgoConstants.LOCATION_HAND };
            duel.Players[0].mzone[0] = new LiveCardState { code = 83011277, position = YgoConstants.POS_FACEUP_ATTACK, type = YgoConstants.TYPE_EFFECT };
            duel.Players[0].mzone[1] = new LiveCardState { code = 60806437, position = YgoConstants.POS_FACEUP_ATTACK, type = YgoConstants.TYPE_EFFECT };
            Require(!DuelTactics.CanActivate(duel, chain, impermanence) && !DuelTactics.CanActivate(duel, chain, veiler),
                "Field negation should be held against Mystic Tomato and UFO Turtle.");
            duel.Players[0].mzone[2] = new LiveCardState { code = Stratos, position = YgoConstants.POS_FACEUP_ATTACK, type = YgoConstants.TYPE_EFFECT };
            foreach (var phase in new[] { YgoConstants.PHASE_MAIN1, YgoConstants.PHASE_MAIN2, YgoConstants.PHASE_END })
            {
                typeof(DuelSession).GetProperty(nameof(DuelSession.CurrentPhase)).SetValue(duel, phase);
                Require(!DuelTactics.CanActivate(duel, chain, impermanence) && !DuelTactics.CanActivate(duel, chain, veiler),
                    $"Idle phase window {phase} spent field negation on a monster with no pending effect.");
            }
            duel.CurrentChain.Add(new ChainLinkInfo { code = Stratos, triggerLoc = YgoConstants.LOCATION_MZONE, triggerSeq = 2 });
            Require(DuelTactics.CanActivate(duel, chain, impermanence) && DuelTactics.CanActivate(duel, chain, veiler),
                "Field negation should answer the current Stratos effect, even in the End Phase.");
            duel.CurrentChain.Add(new ChainLinkInfo { code = Imperm, triggerPlayer = 1 });
            var targets = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CARD, playerId = 1 };
            targets.candidates.Add(new SelectableCardItem { code = 83011277, location = YgoConstants.LOCATION_MZONE });
            targets.candidates.Add(new SelectableCardItem { code = Stratos, location = YgoConstants.LOCATION_MZONE, sequence = 2 });
            Require(DuelTactics.ChooseHandtrapTarget(duel, targets) == 1,
                "Field negation chose an unrelated face-up monster instead of the pending effect source.");
        }

        private static void VerifyNativeFieldNegation(uint negate)
        {
            const uint avian = 21844576;
            using var duel = YgoProjectBuilder.StartSeedMatching("Native field negation", Deck(Stratos, avian),
                Empty, Deck(negate), Empty, true, current => current.Players[0].hand.Any(card => card.code == Stratos));
            var ai = Smart();
            SubmitIdle(duel, 0, Stratos);
            var trigger = Drive(duel, prompt =>
                prompt.messageType == YgoConstants.MSG_SELECT_EFFECTYN && prompt.promptCardCode == Stratos ||
                IncludesChainEffect(prompt, Stratos));
            int activation = trigger.messageType == YgoConstants.MSG_SELECT_EFFECTYN ? 1 :
                trigger.candidates.FindIndex(card => card.code == Stratos);
            duel.SubmitResponseInt(activation);

            var responseWindow = Drive(duel, prompt => IncludesChainEffect(prompt, negate));
            var source = duel.CurrentChain.Single();
            int response = Read(ai.ComputeResponse(duel, responseWindow));
            Require(source.code == Stratos && response >= 0 && responseWindow.candidates[response].code == negate,
                $"{negate} did not answer Stratos as Chain Link 2.");
            duel.SubmitResponseInt(response);
            var target = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD && prompt.playerId == 1);
            int index = target.candidates.FindIndex(card => card.code == Stratos && card.sequence == source.triggerSeq);
            Require(index >= 0 && ai.ComputeResponse(duel, target).SequenceEqual(DuelSession.PackCardSelection(index)),
                $"{negate} selected a different card from the live chain source.");
            duel.SubmitResponse(ai.ComputeResponse(duel, target));
            Drive(duel, IsIdle);
            Require(duel.SolvedChainLinks.Any(link => link.code == negate && link.chainNumber == 2) &&
                source.negated && duel.RetryCount == 0, $"{negate} did not resolve ahead of Stratos.");
            Debug.Log($"[VERIFY AI FIELD NEGATION] {negate} resolved as CL2 and negated Stratos. Retry=0");
        }

        private static void VerifyTriggerOrder()
        {
            using var duel = new DuelSession();
            var order = new DuelPrompt { messageType = YgoConstants.MSG_SORT_CHAIN, isChainSort = true };
            order.candidates.Add(Trigger(Sulliek, 1));
            order.candidates.Add(Trigger(Merrli, 0));
            order.candidates.Add(Trigger(Merrli, 1));
            var ai = new TacticalAI(null);
            Require(ai.ComputeResponse(duel, order).SequenceEqual(new byte[] { 1, 2, 0 }),
                "Chain permutation must protect the Graveyard Fusion before the search and mill.");
            var nativeChoice = new DuelPrompt { messageType = YgoConstants.MSG_SELECT_CHAIN, speCount = 0x7f };
            nativeChoice.candidates.AddRange(order.candidates);
            Require(Read(ai.ComputeResponse(duel, nativeChoice)) == 2, "SEGOC should lead with the Fusion effect.");

            SelectableCardItem Trigger(uint code, int effect) => new()
            {
                code = code, location = YgoConstants.LOCATION_GRAVE,
                description = ((ulong)code << 20) | (uint)effect, isTriggeredEffect = true,
            };
        }

        private static void VerifyAshCommitment()
        {
            uint[] lead = Deck(Upstart, OriginalSpoils, SnakeEyeAsh, GeminiElf);
            using var duel = YgoProjectBuilder.StartSeedMatching("Ash conservation", lead, Empty, Deck(Ash), Empty, true,
                current => new[] { Upstart, OriginalSpoils, GeminiElf }.All(code => current.Players[0].hand.Any(card => card.code == code)));
            var ai = Smart();
            SubmitIdle(duel, 5, Upstart);
            var upstartWindow = Drive(duel, prompt => IncludesChainEffect(prompt, Ash));
            Require(Read(ai.ComputeResponse(duel, upstartWindow)) == -1, "Ash should pass on Upstart Goblin.");
            duel.SubmitResponseInt(-1);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 0, GeminiElf);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 5, OriginalSpoils);
            var snakeEyeWindow = Drive(duel, prompt => IncludesChainEffect(prompt, Ash));
            int response = Read(ai.ComputeResponse(duel, snakeEyeWindow));
            Require(response >= 0 && snakeEyeWindow.candidates[response].code == Ash,
                "Ash should be saved to answer Original Sinful Spoils.");
            duel.SubmitResponseInt(response);
            Drive(duel, IsIdle);
            Require(duel.SolvedChainLinks.Any(link => link.code == Ash) &&
                duel.Players[0].mzone.All(card => card?.code != SnakeEyeAsh), "The native engine did not resolve the Ash response.");
        }

        private static void VerifyNativeGracefulAshTiming()
        {
            const uint graceful = 79571449, callResonator = 23008320, soulResonator = 62991792;
            const uint senju = 23401839, benten = 77235086, malicious = 9411399,
                vishnu = DuelAiPolicy.Vishnu, ritual = 39996157;
            foreach (int coverage in new[] { 0, 1, 2 })
            {
                bool established = coverage != 0, covered = coverage == 2;
                uint payment = coverage == 1 ? malicious : benten;
                var opening = new[] { ritual, vishnu, payment, senju, Ash };
                using var duel = YgoProjectBuilder.StartSeedMatching("Vishnu and Graceful Charity", Deck(opening), Empty,
                    Deck(graceful, callResonator, soulResonator, GeminiElf), Empty, true,
                    session => opening.All(code => session.Players[0].hand.Any(card => card.code == code)) &&
                        new[] { graceful, callResonator }.All(code => session.Players[1].hand.Any(card => card.code == code)));
                Drive(duel, IsIdle);
                if (established)
                {
                    SubmitIdle(duel, 5, ritual);
                    Drive(duel, IsIdle, vishnu);
                    Require(duel.Players[0].mzone.Any(card => card?.code == vishnu) &&
                        duel.Players[0].grave.Any(card => card.code == ritual) &&
                        duel.Players[0].grave.Any(card => card.code == payment) &&
                        duel.Players[0].grave.Any(card => (card.type & (YgoConstants.TYPE_RITUAL | YgoConstants.TYPE_MONSTER)) ==
                            (YgoConstants.TYPE_RITUAL | YgoConstants.TYPE_MONSTER)) == covered,
                        "The native ritual did not distinguish a Ritual Spell from the Ritual Monster protection cost.");
                    Require(DuelAiPolicy.ReadyInteractionCount(duel, 0, inspectPrivateCards: true) == (covered ? 1 : 0) &&
                        DuelAiPolicy.ReadyInteractionCount(duel, 0, inspectPrivateCards: false) == (covered ? 1 : 0),
                        $"The board score misread Vishnu's public Ritual Monster cost, covered={covered}.");
                }
                duel.SubmitResponseInt(7);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, graceful);
                var draw = Drive(duel, prompt => IncludesChainEffect(prompt, Ash));
                var master = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
                int choice = Read(master.ComputeResponse(duel, draw));
                Require(covered ? choice == -1 : choice >= 0 && draw.candidates[choice].code == Ash,
                    "Ash treated a Ritual Spell as Vishnu's protection cost, or failed to retain the covered-board timing.");
                if (!covered)
                {
                    duel.SubmitResponseInt(choice);
                    Drive(duel, IsIdle);
                    Require(duel.RetryCount == 0 && duel.SolvedChainLinks.Any(link => link.code == Ash),
                        "The Ash response without a usable Ritual Monster did not resolve in the native engine.");
                    continue;
                }

                duel.SubmitResponseInt(choice);
                var discard = Drive(duel, prompt => prompt.SelectionHint == DuelTactics.Discard &&
                    prompt.messageType == YgoConstants.MSG_SELECT_CARD);
                int[] spare = Enumerable.Range(0, discard.candidates.Count)
                    .Where(index => discard.candidates[index].code != callResonator).Take(2).ToArray();
                Require(spare.Length == 2, "Graceful Charity could not preserve the known search spell.");
                duel.SubmitResponse(DuelSession.PackCardSelection(spare));
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, callResonator);
                var starter = Drive(duel, prompt => IncludesChainEffect(prompt, Ash));
                choice = Read(master.ComputeResponse(duel, starter));
                Require(choice >= 0 && starter.candidates[choice].code == Ash, "Ash missed the engine starter.");
                duel.SubmitResponseInt(choice);
                Drive(duel, IsIdle);
                Require(duel.RetryCount == 0 && duel.SolvedChainLinks.Any(link => link.code == Ash),
                    "The saved Ash response did not resolve in the native engine.");
            }
        }

        private static void VerifyNativeTriggerProtection()
        {
            const uint painfulChoice = 74191942, aquaSpirit = 40916023, kitkallos = 92731385;
            uint[] offered = { Merrli, Sulliek, aquaSpirit, Passcode, GeminiElf };
            using var duel = YgoProjectBuilder.StartSeedMatching("Native chain blocking",
                Deck(offered.Append(painfulChoice).ToArray()), new[] { kitkallos }, Deck(Ash), Empty, true,
                current => current.Players[0].hand.Any(card => card.code == painfulChoice));
            SubmitIdle(duel, 5, painfulChoice);
            var selectFive = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD && prompt.min == 5);
            int[] indices = offered.Select(code => selectFive.candidates.FindIndex(card => card.code == code)).ToArray();
            Require(indices.All(index => index >= 0), "The five chain-blocking fixture cards must be available in the Deck.");
            duel.SubmitResponse(DuelSession.PackCardSelection(indices));
            var opponentPick = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD && prompt.playerId == 1);
            int elf = opponentPick.candidates.FindIndex(card => card.code == GeminiElf);
            Require(elf >= 0, "The opponent must be able to return Gemini Elf to hand.");
            duel.SubmitResponse(DuelSession.PackCardSelection(elf));

            var ai = Smart();
            var simultaneous = Drive(duel, prompt => prompt.IsTriggerChain && prompt.candidates.Count == 2);
            int fusion = Read(ai.ComputeResponse(duel, simultaneous));
            Require(fusion >= 0 && simultaneous.candidates[fusion].code == Merrli,
                "The actual simultaneous window should put the Graveyard Fusion on Chain Link 1.");
            duel.SubmitResponseInt(fusion);
            var followUp = Drive(duel, prompt => prompt.IsTriggerChain);
            int search = Read(ai.ComputeResponse(duel, followUp));
            Require(search >= 0 && followUp.candidates[search].code == Sulliek,
                "The legal Sulliek search should occupy Chain Link 2.");
            duel.SubmitResponseInt(search);
            var ashWindow = Drive(duel, prompt => IncludesChainEffect(prompt, Ash));
            Require(duel.CurrentChain.Count == 2 && duel.CurrentChain[0].code == Merrli && duel.CurrentChain[1].code == Sulliek,
                "The engine must preserve the AI's chosen order before offering Ash to the other player.");
            var protectedFusion = duel.CurrentChain[0];
            var coverSearch = duel.CurrentChain[1];
            duel.SubmitResponseInt(ashWindow.candidates.FindIndex(card => card.code == Ash));
            Drive(duel, IsIdle);
            Require(protectedFusion.Resolved && !protectedFusion.negated && coverSearch.Resolved && coverSearch.negated &&
                duel.Players[0].mzone.Any(card => card?.code == kitkallos) && duel.RetryCount == 0,
                "The Graveyard Fusion should resolve after Ash negates the search on top of it.");
        }

        private static void VerifyBaitAgainstBaronne()
        {
            const uint instant = 1845204, ready = 63854005, theseus = 96334243, flameSwordsman = 45231177;
            using var duel = YgoProjectBuilder.StartSeedMatching("Going second bait", Deck(instant, ready),
                new[] { theseus, flameSwordsman, Baronne }, Deck(Reinforcement, Stratos), Empty, true,
                current => current.Players[0].hand.Any(card => card.code == instant) &&
                           current.Players[0].hand.Any(card => card.code == ready) &&
                           current.Players[1].hand.Any(card => card.code == Stratos) &&
                           current.Players[1].hand.Count(card => card.code == Reinforcement) >= 2);
            SubmitIdle(duel, 5, ready);
            Drive(duel, IsIdle, flameSwordsman);
            SubmitIdle(duel, 5, instant);
            Drive(duel, IsIdle, theseus);
            SubmitIdle(duel, 1, Baronne);
            Drive(duel, IsIdle);
            Require(duel.SummonedMonstersThisTurn(0) == 3, "Three successful Extra Deck summons were not tracked.");
            duel.SubmitResponseInt(7);
            var opening = Drive(duel, prompt => IsIdle(prompt) && prompt.playerId == 1);
            Require(duel.TurnNumber == 2 && duel.SummonedMonstersThisTurn(0) == 0,
                "The summon count should reset on a new turn.");
            var ai = Smart();
            int bait = Read(ai.ComputeResponse(duel, opening));
            Require((bait & 0xffff) == 5 && opening.activatable[bait >> 16].code == Reinforcement,
                "The AI should lead with Reinforcement while holding a legal Stratos follow-up.");
            duel.SubmitResponseInt(bait);
            var availableNegate = Drive(duel, prompt => IncludesChainEffect(prompt, Baronne));
            duel.SubmitResponseInt(availableNegate.candidates.FindIndex(card => card.code == Baronne));
            var followUp = Drive(duel, IsIdle);
            var boss = duel.Players[0].mzone.Single(card => card?.code == Baronne);
            Require(duel.HasSpentBaronneNegate(boss) && followUp.summonable.Any(card => card.code == Stratos) &&
                DuelTactics.ChooseGoingSecondBait(duel, followUp, (_, _) => true) == null,
                "Once Baronne spends its negate the AI should stop looking for bait and retain the starter.");
        }

        private static void VerifySummonBudget()
        {
            uint[] starters = Deck(Foolish, Passcode, Imperm, GeminiElf, Dandylion);
            using var duel = YgoProjectBuilder.StartSeedMatching("Nibiru threshold", starters, new[] { LinkSpider },
                Deck(Nibiru), Empty, true, current =>
                    new[] { Foolish, Passcode, Imperm, GeminiElf }.All(code => current.Players[0].hand.Any(card => card.code == code)));
            SubmitIdle(duel, 4, Imperm);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 0, GeminiElf);
            Drive(duel, IsIdle);
            Require(duel.SummonedMonstersThisTurn(0) == 1, "A set must not increase the successful summon count.");
            SubmitIdle(duel, 5, Foolish);
            Drive(duel, IsIdle, Dandylion);
            Require(duel.SummonedMonstersThisTurn(0) == 3, "A two-token group should add two successful summons.");
            SubmitIdle(duel, 5, Passcode);
            var idle = Drive(duel, IsIdle);
            Require(duel.SummonedMonstersThisTurn(0) == 4 && idle.spSummonable.Any(card => card.code == LinkSpider),
                "Expected four successful summons and a legal fifth summon.");
            var risk = DuelTactics.GetExtensionRisk(duel, idle);
            Require(risk == DuelTactics.ExtensionRisk.Nibiru && !DuelTactics.CanExtend(risk, duel.Players[0], 1,
                idle.spSummonable.First(card => card.code == LinkSpider)), "The cheap fifth summon should be vetoed.");
            Require((Read(Smart().ComputeResponse(duel, idle)) & 0xffff) != 1,
                "The actual Smart pilot bypassed its extension check.");
            Require(DuelTactics.CanExtend(risk, duel.Players[0], 1,
                new SelectableCardItem { code = Baronne, location = YgoConstants.LOCATION_EXTRA }),
                "The fifth summon should be available if it establishes a live monster negate.");

            // Force that otherwise avoidable summon and check the real Nibiru script becomes legal.
            SubmitIdle(duel, 1, LinkSpider);
            var nibiruWindow = Drive(duel, prompt => IncludesChainEffect(prompt, Nibiru));
            Require(duel.SummonedMonstersThisTurn(0) == 5 && nibiruWindow.playerId == 1,
                "The public count and the engine's Nibiru window disagree.");
        }

        private static void VerifyRedEyesBurnSimultaneousDamage()
        {
            const uint dragon = 74677422, wyvern = 67300516, darkHole = 53129443;
            foreach (var (ownLife, rivalLife, fieldCard, earlierCard, expectedDamage, winner) in new[]
                     {
                         (800, 7500, dragon, 0u, 0, -1), (3000, 1000, dragon, 0u, 2400, 0),
                         (2400, 2400, dragon, 0u, 2400, 2), (3000, 5000, dragon, 0u, 2400, -1),
                         (2000, 7500, dragon, wyvern, 0, -1), (2000, 7500, wyvern, dragon, 1800, -1),
                     })
            {
                using var duel = new DuelSession(recordPlanningReplay: true);
                var deck = earlierCard == 0 ? Deck(DuelTactics.RedEyesBurn) :
                    Deck(DuelTactics.RedEyesBurn, Foolish, earlierCard);
                ulong seed = 16;
                do
                {
                    Require(duel.StartNewDuel(Deck(darkHole), Empty, deck, Empty,
                        p0GoesFirst: false, seed: new[] { ++seed, 29UL, 71UL, 97UL },
                        playerOpening: new DuelOpening(rivalLife, 5, 0, destinyUses: 0),
                        opponentOpening: new DuelOpening(ownLife, 5, fieldCard, destinyUses: 0)),
                        "Could not start the Red-Eyes Burn fixture.");
                    Require(seed <= 40, "Could not draw the Red-Eyes Burn fixture's opening.");
                } while (earlierCard != 0 && !new[] { DuelTactics.RedEyesBurn, Foolish }.All(code =>
                    duel.Players[0].hand.Any(card => card.code == code)));
                if (earlierCard != 0)
                {
                    SubmitIdle(duel, 5, Foolish);
                    Drive(duel, IsIdle, earlierCard);
                    Require(duel.Players[0].grave.Any(card => card.code == earlierCard),
                        "Foolish Burial must put a separate ineligible Red-Eyes in the Graveyard.");
                }
                SubmitIdle(duel, 4, DuelTactics.RedEyesBurn);
                Drive(duel, IsIdle);
                duel.SubmitResponseInt(7);
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, darkHole);
                var chain = Drive(duel, prompt => IncludesChainEffect(prompt, DuelTactics.RedEyesBurn));
                var ai = Smart();
                byte[] activation = ai.ComputeResponse(duel, chain);
                bool selfDefeat = expectedDamage == 0;
                Require((Read(activation) < 0) == selfDefeat,
                    $"Red-Eyes Burn made the wrong activation choice at {ownLife}/{rivalLife} LP.");
                duel.SubmitResponse(activation);
                if (!selfDefeat)
                {
                    var target = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD &&
                        prompt.candidates.Any(card => card.code == fieldCard));
                    duel.SubmitResponse(ai.ComputeResponse(duel, target));
                }
                if (winner == -1) Drive(duel, IsIdle);
                else for (int step = 0; step < 8 && !duel.IsFinished && duel.ActivePrompt == null; step++)
                    duel.StepUntilPrompt();
                Require(duel.Winner == winner && duel.RetryCount == 0 &&
                    duel.Players[0].lp == ownLife - expectedDamage &&
                    duel.Players[1].lp == rivalLife - expectedDamage,
                    $"Red-Eyes Burn gave the wrong simultaneous damage result at {ownLife}/{rivalLife} LP.");
            }
        }

        private static void VerifyAruruTargetsLethalNarkissus()
        {
            const uint magician = 14824019, corobane = 98169343;
            uint aruru = DuelTactics.WitchcrafterAruru, narkissus = DuelTactics.TrickstarNarkissus;
            using var duel = new DuelSession();
            ulong seed = 16;
            do
            {
                Require(duel.StartNewDuel(Deck(magician, aruru), Empty, Deck(narkissus), Empty,
                    seed: new[] { ++seed, 29UL, 71UL, 97UL },
                    playerOpening: new DuelOpening(100, 5, 0, destinyUses: 0),
                    opponentOpening: new DuelOpening(8000, 5, corobane, destinyUses: 0)),
                    "Could not start the Aruru bounce fixture.");
                Require(seed <= 40, "Could not draw Aruru and a Spellcaster to defend.");
            } while (!new[] { magician, aruru }.All(code => duel.Players[0].hand.Any(card => card.code == code)));
            Drive(duel, IsIdle);
            SubmitIdle(duel, 0, magician);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(7);
            Drive(duel, IsIdle);
            SubmitIdle(duel, 0, narkissus);
            Drive(duel, IsIdle);
            duel.SubmitResponseInt(6);
            var battle = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_BATTLECMD);
            int attack = battle.attackable.FindIndex(card => card.code == narkissus);
            Require(attack >= 0, "Narkissus must be the public attacker.");
            duel.SubmitResponseInt((attack << 16) | 1);
            var activation = Drive(duel, prompt => IncludesChainEffect(prompt, aruru));
            var ai = TacticalAI.CreateMasterOpponent(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());
            byte[] accept = ai.ComputeResponse(duel, activation);
            int effectIndex = Read(accept);
            Require(effectIndex >= 0 && activation.candidates[effectIndex].code == aruru,
                "The AI declined an Aruru activation that can remove lethal burn and stop the attack.");
            duel.SubmitResponse(accept);
            var target = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD &&
                prompt.SelectionHint == DuelTactics.ReturnToHand);
            int safe = target.candidates.FindIndex(card => card.code == narkissus);
            int strong = target.candidates.FindIndex(card => card.code == corobane);
            Require(safe >= 0 && strong >= 0, "Aruru must be able to choose both opposing monsters.");
            duel.Players[0].lp = 201;
            Require(DuelTactics.ChooseAruruBurnRescueTarget(duel, target) == null &&
                ai.ComputeResponse(duel, target).SequenceEqual(DuelSession.PackCardSelection(strong)),
                "The safe LP case should keep Aruru's usual stronger target.");
            duel.Players[0].lp = 100;
            byte[] response = ai.ComputeResponse(duel, target);
            Require(response.SequenceEqual(DuelSession.PackCardSelection(safe)),
                "Aruru should return the attacking Narkissus before its pending burn on resolution.");
            duel.SubmitResponse(response);
            Drive(duel, prompt => duel.Players[0].mzone.Any(card => card?.code == aruru));
            Require(duel.Players[0].lp == 100 && !duel.IsFinished && duel.RetryCount == 0 &&
                duel.Players[1].mzone.All(card => card?.code != narkissus),
                "Aruru failed to remove the attacker and survive the native chain.");
        }

        private static void VerifyFavoriteActivationAgainstCandina()
        {
            uint favorite = DuelTactics.EternalFavorite, candina = DuelTactics.TrickstarCandina,
                stage = DuelTactics.TrickstarLightStage;
            const uint yubel = 78371393;
            foreach (var (life, lightStage, decline) in new[]
                     {
                         (200, false, true), (400, true, true), (201, false, false), (401, true, false),
                     })
            {
                using var duel = new DuelSession();
                Require(duel.StartNewDuel(Deck(favorite), Empty, Deck(stage, GeminiElf), Empty,
                    seed: new[] { 17UL, 29UL, 71UL, 97UL },
                    playerOpening: new DuelOpening(life, 5, 0, destinyUses: 0),
                    opponentOpening: new DuelOpening(8000, 5, candina, deckMonster: lightStage ? stage : 0)),
                    "Could not start the Candina activation fixture.");
                Drive(duel, IsIdle);
                SubmitIdle(duel, 4, favorite);
                Drive(duel, IsIdle);
                duel.SubmitResponseInt(7);
                var offer = Drive(duel, prompt => IncludesChainEffect(prompt, favorite));
                var effect = offer.candidates.Single(card => card.code == favorite);
                Require(effect.description == 0 && DuelTactics.CanActivate(duel, offer, effect) != decline,
                    $"Blank Eternal Favorite flip was classified incorrectly at {life} LP.");
                var ai = Smart();
                byte[] action = ai.ComputeResponse(duel, offer);
                Require((Read(action) < 0) == decline,
                    $"Candina's projected damage did not govern Eternal Favorite's flip at {life} LP.");
                duel.SubmitResponse(action);
                Drive(duel, IsIdle);
                int damage = decline ? 0 : lightStage ? 400 : 200;
                Require(duel.Players[0].lp == life - damage && duel.RetryCount == 0,
                    "The native Candina activation fixture dealt an unexpected amount of damage.");
            }

            using var faceUp = new DuelSession();
            ulong seed = 16;
            do
            {
                Require(faceUp.StartNewDuel(Deck(favorite, Foolish, yubel), Empty, Deck(GeminiElf), Empty,
                    seed: new[] { ++seed, 29UL, 71UL, 97UL },
                    playerOpening: new DuelOpening(600, 5, 0, destinyUses: 0),
                    opponentOpening: new DuelOpening(8000, 5, candina)),
                    "Could not start the face-up Eternal Favorite fixture.");
                Require(seed <= 40, "Could not draw Eternal Favorite and Foolish Burial.");
            } while (!new[] { favorite, Foolish }.All(code => faceUp.Players[0].hand.Any(card => card.code == code)));
            Drive(faceUp, IsIdle);
            SubmitIdle(faceUp, 5, Foolish);
            Drive(faceUp, IsIdle, yubel);
            SubmitIdle(faceUp, 4, favorite);
            Drive(faceUp, IsIdle);
            faceUp.SubmitResponseInt(7);
            var flip = Drive(faceUp, prompt => IncludesChainEffect(prompt, favorite));
            faceUp.SubmitResponseInt(flip.candidates.FindIndex(card => card.code == favorite));
            var revival = Drive(faceUp, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CHAIN &&
                prompt.candidates.Any(card => card.code == favorite && card.description != 0));
            Require(faceUp.Players[0].lp == 200 &&
                DuelTactics.CanActivate(faceUp, revival, revival.candidates.Single(card => card.code == favorite)),
                "Candina must allow Eternal Favorite's separate face-up effect at 200 LP.");
            var pilot = Smart();
            faceUp.SubmitResponse(pilot.ComputeResponse(faceUp, revival));
            Drive(faceUp, prompt => IsIdle(prompt) || faceUp.Players[0].mzone.Any(card => card?.code == yubel), yubel);
            Require(faceUp.Players[0].lp == 200 && faceUp.Players[0].mzone.Any(card => card?.code == yubel) && faceUp.RetryCount == 0,
                "Eternal Favorite's face-up effect should revive Yubel without triggering Candina.");

            using var protection = new DuelSession();
            const uint raigeki = 12580477;
            Require(protection.StartNewDuel(Deck(raigeki), Empty, Deck(GeminiElf), Empty,
                seed: new[] { 17UL, 29UL, 71UL, 97UL },
                playerOpening: new DuelOpening(200, 5, 0, destinyUses: 0),
                opponentOpening: new DuelOpening(8000, 5, candina)), "Could not start the Candina removal fixture.");
            var removal = Drive(protection, IsIdle);
            Require(DuelTactics.CanActivate(protection, removal, removal.activatable.First(card => card.code == raigeki)),
                "Candina must not prevent a Spell that removes it while resolving.");
            SubmitIdle(protection, 5, raigeki);
            Drive(protection, IsIdle);
            Require(protection.Players[0].lp == 200 && protection.Players[1].grave.Any(card => card.code == candina) &&
                protection.RetryCount == 0, "Raigeki should remove Candina before it can deal damage.");
        }

        private static void VerifySamsaraLotusRevivalBudget()
        {
            uint lotus = DuelTactics.SamsaraLotus;
            var deck = Enumerable.Repeat(Foolish, 36).Concat(new[] { lotus, lotus, lotus, GeminiElf }).ToArray();
            foreach (var (life, bodies, revivals) in new[] { (1000, 2, 0), (3800, 2, 1), (4500, 2, 2), (3800, 0, 2) })
            {
                using var duel = new DuelSession();
                ulong seed = 16;
                do
                {
                    uint opener = bodies > 0 ? GeminiElf : 0;
                    Require(duel.StartNewDuel(Deck(GeminiElf), Empty, deck, Empty, p0GoesFirst: false,
                        seed: new[] { ++seed, 29UL, 71UL, 97UL },
                        opponentOpening: new DuelOpening(life, 5, opener, destinyUses: 0, deckMonster: opener)),
                        "Could not start the Samsara Lotus revival fixture.");
                    Require(seed <= 40, "The Lotus fixture could not draw two Foolish Burials.");
                } while (duel.Players[0].hand.Count(card => card.code == Foolish) < 2 ||
                    duel.Players[0].hand.Count(card => card.code == lotus) > 1);
                for (int copy = 0; copy < 2; copy++)
                {
                    SubmitIdle(duel, 5, Foolish);
                    Drive(duel, IsIdle, lotus);
                }
                Require(duel.Players[0].grave.Count(card => card.code == lotus) == 2,
                    "The Lotus fixture must offer two actual revivals.");
                duel.SubmitResponseInt(7);

                var ai = Smart();
                bool OffersRevival(DuelPrompt prompt) => prompt.playerId == 0 &&
                    (IncludesChainEffect(prompt, lotus) ||
                        prompt.messageType == YgoConstants.MSG_SELECT_EFFECTYN && prompt.promptCardCode == lotus);
                for (int copy = 0; copy < 2; copy++)
                {
                    var offer = Drive(duel, OffersRevival);
                    byte[] action = ai.ComputeResponse(duel, offer);
                    bool accepts = offer.messageType == YgoConstants.MSG_SELECT_CHAIN ? Read(action) >= 0 : Read(action) == 1;
                    Require(accepts == (copy < revivals),
                        $"Samsara Lotus revival {copy + 1} was handled incorrectly with {bodies} other monsters and {life} LP.");
                    duel.SubmitResponse(action);
                    if (!accepts && offer.messageType == YgoConstants.MSG_SELECT_CHAIN) break;
                }
                var rival = Drive(duel, IsIdle);
                Require(rival.playerId == 1 && duel.Players[0].mzone.Count(card => card?.code == lotus) == revivals,
                    "The native engine did not settle the expected number of Lotus revivals.");
                duel.SubmitResponseInt(7);
                for (int copy = 0; copy < revivals; copy++)
                {
                    var upkeep = Drive(duel, OffersRevival);
                    Require(upkeep.forced, "Samsara Lotus upkeep must remain a mandatory engine trigger.");
                    byte[] action = ai.ComputeResponse(duel, upkeep);
                    Require(Read(action) == 0, "The AI tried to skip mandatory Lotus upkeep.");
                    duel.SubmitResponse(action);
                }
                Drive(duel, IsIdle);
                Require(duel.Players[0].lp == life - 1000 * revivals && duel.RetryCount == 0,
                    "The Lotus revival fixture did not pay the expected mandatory upkeep.");
            }
        }

        private static void VerifyAquaDolphinSelfDamage()
        {
            const uint draggedDown = 16435215, skullServant = 32274490;
            using var duel = new DuelSession();
            ulong seed = 0;
            do
            {
                Require(duel.StartNewDuel(Deck(DuelTactics.AquaDolphin, draggedDown, Upstart), Empty,
                    Deck(skullServant, GeminiElf, Upstart), Empty, seed: new[] { ++seed, 29UL, 71UL, 97UL },
                    playerOpening: new DuelOpening(500, 5, 0, destinyUses: 0)), "Could not start the Aqua Dolphin fixture.");
                Require(seed <= 40, "Could not draw the Aqua Dolphin fixture's known opening.");
            } while (!new[] { DuelTactics.AquaDolphin, draggedDown }.All(code =>
                        duel.Players[0].hand.Any(card => card.code == code)) ||
                    !new[] { skullServant, GeminiElf, Upstart }.All(code =>
                        duel.Players[1].hand.Any(card => card.code == code)));

            SubmitIdle(duel, 0, DuelTactics.AquaDolphin);
            var idle = Drive(duel, IsIdle);
            var effect = idle.activatable.Single(card => card.code == DuelTactics.AquaDolphin);
            Require(!DuelTactics.CanActivate(duel, idle, effect),
                "At 500 LP, Aqua Dolphin must not guess that a hidden hand contains a weak monster.");
            duel.Players[0].lp = 501;
            Require(DuelTactics.CanActivate(duel, idle, effect), "Aqua Dolphin changed its policy above its 500 damage threshold.");
            duel.Players[0].lp = 500;

            SubmitIdle(duel, 5, draggedDown);
            var discard = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD);
            int opponentSpell = discard.candidates.FindIndex(card => card.controller == 1 && card.code == Upstart);
            Require(opponentSpell >= 0, "Dragged Down must be able to reveal and keep both opposing monsters.");
            duel.SubmitResponse(TacticalAI.EncodePlannedSelection(discard, opponentSpell));
            idle = Drive(duel, IsIdle);
            effect = idle.activatable.Single(card => card.code == DuelTactics.AquaDolphin);
            Require(duel.IsKnownInOpposingHand(0, skullServant) && DuelTactics.CanActivate(duel, idle, effect),
                "A known 300 ATK monster should make the 600 ATK Dolphin a safe activation at 500 LP.");

            SubmitIdle(duel, 5, DuelTactics.AquaDolphin);
            var target = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD && prompt.SelectionHint == 530);
            Require(target.candidates.Any(card => card.code == GeminiElf), "A stronger monster must remain as an unsafe choice.");
            var ai = Smart();
            duel.SubmitResponse(ai.ComputeResponse(duel, target));
            Drive(duel, IsIdle);
            Require(duel.Players[0].lp == 500 && duel.Players[1].lp == 7500 && duel.RetryCount == 0,
                "Aqua Dolphin did not choose the safe revealed monster and deal damage to the opponent.");
        }

        private static void VerifyMeklordAssemblyDestruction()
        {
            const uint assembly = DuelTactics.MeklordAssembly, core = 77710579, wisel = 68140974, skiel = 31930787;
            const ulong destroyOwn = ((ulong)assembly << 20) | 1;
            using var duel = new DuelSession(recordPlanningReplay: true);
            Check(wisel, false);
            Check(core, true);
            Debug.Log("[VERIFY MEKLORD ASSEMBLY] Keep Wisel without a payoff and use Infinity Core to summon Skiel.");

            void Check(uint opening, bool canUpgrade)
            {
                ulong seed = 0;
                do
                {
                    Require(duel.StartNewDuel(Deck(GeminiElf), Empty, Deck(assembly, GeminiElf, skiel), Empty,
                        p0GoesFirst: false, seed: new[] { ++seed, 29UL, 71UL, 97UL },
                        opponentOpening: new DuelOpening(8000, 5, opening, destinyUses: 0)),
                        "Could not start the Meklord Assembly fixture.");
                    Require(seed <= 32, "Could not draw Meklord Assembly and Gemini Elf.");
                } while (!new[] { assembly, GeminiElf }.All(code => duel.Players[duel.AiPlayerIndex].hand.Any(card => card.code == code)));
                Drive(duel, IsIdle);
                SubmitIdle(duel, 5, assembly);
                Drive(duel, IsIdle, skiel);
                var idle = duel.ActivePrompt;
                int index = idle.activatable.FindIndex(card => card.description == destroyOwn);
                Require(index >= 0, $"Meklord Assembly destruction was not offered with opening monster {opening}.");
                Require(DuelTactics.CanActivate(duel, idle, idle.activatable[index]) == canUpgrade,
                    $"Meklord Assembly misjudged the sacrifice of opening monster {opening}.");
                if (!canUpgrade) return;

                SubmitIdle(duel, 0, GeminiElf);
                idle = Drive(duel, IsIdle);
                index = idle.activatable.FindIndex(card => card.description == destroyOwn);
                Require(index >= 0, "Meklord Assembly lost its native destruction prompt.");
                var ai = Smart();
                var activation = ai.ComputeResponse(duel, idle);
                Require(Read(activation) == ((index << 16) | 5), "AI bypassed a productive Meklord Assembly effect.");
                duel.SubmitResponse(activation);
                var discard = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD &&
                    prompt.SelectionHint == DuelTactics.Discard);
                duel.SubmitResponse(ai.ComputeResponse(duel, discard));
                var target = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD &&
                    prompt.SelectionHint == DuelTactics.Destroy);
                duel.SubmitResponse(ai.ComputeResponse(duel, target));
                var trigger = Drive(duel, prompt => IncludesChainEffect(prompt, core) ||
                    prompt.messageType == YgoConstants.MSG_SELECT_EFFECTYN && prompt.promptCardCode == core);
                duel.SubmitResponseInt(trigger.messageType == YgoConstants.MSG_SELECT_EFFECTYN
                    ? 1 : trigger.candidates.FindIndex(card => card.code == core));
                Drive(duel, IsIdle, skiel);
                var own = duel.Players[duel.AiPlayerIndex];
                Require(duel.RetryCount == 0 && own.mzone.Any(card => card?.code == GeminiElf) &&
                    own.mzone.Any(card => card?.code == skiel) && own.grave.Any(card => card.code == core),
                    "Meklord Assembly must keep Gemini Elf and resolve the productive Infinity Core replacement.");
            }
        }

        private static void VerifyRevealedSweeper()
        {
            const uint draggedDown = 16435215, raigeki = 12580477, ready = 63854005, swordsman = 45231177;
            using var duel = YgoProjectBuilder.StartSeedMatching("Revealed field wipe",
                Deck(draggedDown, ready, GeminiElf, Passcode), new[] { swordsman }, Deck(raigeki, GeminiElf), Empty, true,
                current => new[] { draggedDown, ready, GeminiElf, Passcode }.All(code => current.Players[0].hand.Any(card => card.code == code)) &&
                           current.Players[1].hand.Any(card => card.code == raigeki) &&
                           current.Players[1].hand.Any(card => card.code == GeminiElf));
            SubmitIdle(duel, 5, ready);
            Drive(duel, IsIdle, swordsman);
            SubmitIdle(duel, 0, GeminiElf);
            var beforeReveal = Drive(duel, IsIdle);
            Require(!new DuelDeckStrategy.OpponentPlan(duel, 0).SpellHeavy &&
                DuelTactics.GetExtensionRisk(duel, beforeReveal) == DuelTactics.ExtensionRisk.None,
                "An unrevealed Raigeki should not be treated as known.");

            SubmitIdle(duel, 5, draggedDown);
            var selection = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD);
            int keepRaigeki = selection.candidates.FindIndex(card => card.controller == 1 && card.code == GeminiElf);
            Require(keepRaigeki >= 0, "Dragged Down should be able to discard the monster while revealing Raigeki.");
            duel.SubmitResponse(TacticalAI.EncodePlannedSelection(selection, keepRaigeki));
            var discardOwn = Drive(duel, prompt => prompt.messageType == YgoConstants.MSG_SELECT_CARD);
            int spare = discardOwn.candidates.FindIndex(card => card.code != Passcode);
            duel.SubmitResponse(TacticalAI.EncodePlannedSelection(discardOwn, Mathf.Max(0, spare)));
            var afterReveal = Drive(duel, IsIdle);
            var risk = DuelTactics.GetExtensionRisk(duel, afterReveal);
            var extender = afterReveal.activatable.FirstOrDefault(card => card.code == Passcode);
            Require(duel.IsKnownInOpposingHand(0, raigeki) && new DuelDeckStrategy.OpponentPlan(duel, 0).SpellHeavy &&
                risk == DuelTactics.ExtensionRisk.Sweeper &&
                extender != null && !DuelTactics.CanExtend(risk, duel.Players[0], 5, extender),
                "A revealed Raigeki should preserve the available token extender.");
        }

        private static TacticalAI Smart() => new(DuelAiPolicy.LoadIncluded(), LinkComboPolicy.LoadIncluded());

        internal static uint[] Deck(params uint[] cycle) => Enumerable.Range(0, 40).Select(i => cycle[i % cycle.Length]).ToArray();

        internal static bool IsIdle(DuelPrompt prompt) => prompt.messageType == YgoConstants.MSG_SELECT_IDLECMD;

        private static bool IncludesChainEffect(DuelPrompt prompt, uint code) =>
            prompt.messageType == YgoConstants.MSG_SELECT_CHAIN && prompt.candidates.Any(card => card.code == code);

        private static int Read(byte[] response) => BitConverter.ToInt32(response, 0);

        internal static void SubmitIdle(DuelSession duel, int command, uint code)
        {
            var prompt = duel.ActivePrompt;
            Require(prompt != null && IsIdle(prompt), "Expected an idle command prompt.");
            var choices = command switch
            {
                0 => prompt.summonable,
                1 => prompt.spSummonable,
                2 => prompt.repositionable,
                3 => prompt.mSetable,
                4 => prompt.sSetable,
                5 => prompt.activatable,
                _ => throw new ArgumentOutOfRangeException(nameof(command)),
            };
            int index = choices.FindIndex(item => item.code == code);
            Require(index >= 0, $"Missing legal idle command {command} for {code}.");
            duel.SubmitResponseInt((index << 16) | command);
        }

        internal static DuelPrompt Drive(DuelSession duel, Func<DuelPrompt, bool> stop, uint selected = 0)
        {
            var basic = new TacticalAI();
            for (int step = 0; step < 28 && !duel.IsFinished && duel.RetryCount == 0; step++)
            {
                var prompt = duel.ActivePrompt;
                if (prompt == null) { duel.StepUntilPrompt(); continue; }
                if (stop(prompt)) return prompt;
                if (prompt.messageType == YgoConstants.MSG_SELECT_CHAIN)
                    duel.SubmitResponseInt(prompt.forced ? 0 : -1);
                else if (prompt.messageType is YgoConstants.MSG_SELECT_EFFECTYN or YgoConstants.MSG_SELECT_YESNO)
                    duel.SubmitResponseInt(0);
                else if (prompt.messageType == YgoConstants.MSG_SELECT_CARD && selected != 0 &&
                    prompt.candidates.FindIndex(card => card.code == selected) is int index && index >= 0)
                    duel.SubmitResponse(TacticalAI.EncodePlannedSelection(prompt, index));
                else if (IsIdle(prompt))
                    throw new InvalidOperationException($"Unexpected idle before the expected native prompt on turn {duel.TurnNumber}.");
                else duel.SubmitResponse(basic.ComputeResponse(duel, prompt));
            }

            throw new InvalidOperationException($"Expected native prompt never arrived (turn {duel.TurnNumber}, retry {duel.RetryCount}). " +
                string.Join(" | ", duel.Logs.TakeLast(10)));
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
