using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using YGOPortable.Core;

namespace YGOPortable.AI
{
    public enum AIDifficulty
    {
        Easy = 0,
        Normal = 1,
        Smart = 2,
        Master = 3,
    }

    public class TacticalAI
    {
        public AIDifficulty Difficulty { get; set; } = AIDifficulty.Smart;
        private bool UsesAdvancedDifficulty => Difficulty is AIDifficulty.Smart or AIDifficulty.Master;
        internal bool UsesTrainedPolicy => UsesAdvancedDifficulty && _policy != null;
        internal bool HasLinkPolicy => UsesAdvancedDifficulty && _linkPolicy != null;
        internal int SimulatedComboBranches => _comboSearch?.SimulatedBranches ?? 0;
        internal int ChangedComboLines => _comboSearch?.ChangedLines ?? 0;
        internal int ChosenComboAlternatives => _comboSearch?.ChosenAlternatives ?? 0;
        private bool UsesTacticalRules => UsesAdvancedDifficulty && _tacticalRules;
        private bool UsesPositioningRules => _tacticalRules && Difficulty != AIDifficulty.Easy;
        private bool UsesComboPlanning => _comboSearch != null || _comboProjection;

        private const int IdleRecoveryBudgetMilliseconds = 45;
        private const uint TrickstarLightStage = 35371948;
        private const uint PrimevalPlanetPerlereino = 77103950;
        private const uint TheHiddenCity = 5697558;
        private const uint UnionHangar = 66399653;
        private const uint AromaGarden = 5050644;
        private const uint PotOfGreed = 55144522;
        private const uint GracefulCharity = 79571449, AHeroLives = 8949584, Tuning = 96363153;
        private const uint Faris = 18094166, ShadowMist = 50720316, Malicious = 9411399, Scheiren = 572850;
        private const uint NeosConnector = 85840608, Kaibaman = 67768675, BlueEyes = 89631139;
        private const uint VisasStarfrost = 56099748;
        private const uint MelffyFootsteps = 25687946;
        private const uint Terraforming = 73628505, MaleficWorld = 27564031, MaleficTerritory = 75223115;
        private const ushort MelffySet = 0x147;
        private const ushort TrickstarSet = 0xfb;
        private const ushort TearlamentsSet = 0x182;
        private const ushort SubterrorSet = 0xed;
        private const ushort AromaSet = 0xc9;

        private int _lastTurn = -1;
        private int _actionsThisTurn;
        private int _battleActions;
        private int _unselectCount;
        private uint _attackerSequence = uint.MaxValue;
        private uint _plannedAttackTargetSequence = uint.MaxValue;
        private uint _linkSummon;
        private ChainLinkInfo _wingmanFusion;
        private uint? _crossoutDeclaration;
        private uint _lastAnnouncedEffect, _calledByTarget;
        private bool _zeroMachinexEntitiesFollowup;
        private uint _accesscodeSpentAttributes;
        private bool? _linkDeck;
        private Dictionary<string, int> _effectCounts = new Dictionary<string, int>();
        private HashSet<uint> _repositionedSeqs = new HashSet<uint>();
        private readonly DuelAiPolicy _policy;
        private readonly LinkComboPolicy _linkPolicy;
        private ComboSearch _comboSearch;
        private bool _comboProjection;
        private bool _checkedIdleRecovery;
        private DuelPrompt _preparingCombo;
        private IEnumerator<bool> _comboPreparation;
        private readonly bool _tacticalRules;
        private bool _checkedDirectAttackOrder;
        private DuelPrompt _preparedBattlePrompt;
        private (int Attacker, uint? Target)? _preparedBattleLethal;
        private int _verifiedBattleEffect = -1;
        private int? _verifiedDirectAttacker;
        private bool _verifiedBattleTarget;
        private DuelPrompt _effectWinPrompt;
        private bool _verifiedEffectWin;
        private int _flambergeBattleTurn = -1;
        private int _accesscodeBattleTurn = -1;
        private bool _accesscodeBattleRemovalUsed;
        private bool _usedBait;
        private DuelPrompt _baitPrompt;
        private int? _baitAction;
        private DuelPrompt _extensionPrompt;
        private DuelTactics.ExtensionRisk _extensionRisk;
        private bool _skipSpeculation;
        private bool _usedLearnedRecovery;
        private DuelPrompt _preparedFieldInvestmentPrompt;
        private List<int> _verifiedFieldInvestments;

        public TacticalAI() { }

        internal TacticalAI(DuelAiPolicy policy, LinkComboPolicy linkPolicy = null, bool searchCombos = false,
            float planningScale = 1f, int responseLimit = ComboSearch.DefaultResponseLimit)
        {
            _policy = policy;
            _linkPolicy = linkPolicy;
            if (searchCombos) _comboSearch = new ComboSearch(planningScale, responseLimit);
            _tacticalRules = true;
        }

        internal static TacticalAI CreateMasterOpponent(DuelAiPolicy policy, LinkComboPolicy links) =>
            new TacticalAI(policy, links, searchCombos: true, planningScale: ComboSearch.MaxPlanningScale)
            { Difficulty = AIDifficulty.Master };

        public void ResetTurnState(int turn)
        {
            if (_lastTurn != turn)
            {
                _usedLearnedRecovery = false;
                _lastTurn = turn;
                _actionsThisTurn = 0;
                _battleActions = 0;
                _checkedDirectAttackOrder = false;
                _checkedIdleRecovery = false;
                _usedBait = false;
                _baitPrompt = null;
                _extensionPrompt = null;
                _unselectCount = 0;
                _attackerSequence = uint.MaxValue;
                _plannedAttackTargetSequence = uint.MaxValue;
                _linkSummon = 0;
                _wingmanFusion = null;
                _lastAnnouncedEffect = _calledByTarget = 0;
                _zeroMachinexEntitiesFollowup = false;
                _flambergeBattleTurn = _accesscodeBattleTurn = -1;
                _accesscodeBattleRemovalUsed = false;
                _accesscodeSpentAttributes = 0;
                _effectCounts.Clear();
                _repositionedSeqs.Clear();
            }
        }

        public byte[] ComputeResponse(DuelSession session, DuelPrompt prompt) => ComputeComboResponse(session, prompt, null);

        internal byte[] ComputeWithoutSpeculation(DuelSession session, DuelPrompt prompt)
        {
            _skipSpeculation = true;
            try { return ComputeResponse(session, prompt); }
            finally { _skipSpeculation = false; }
        }

        internal byte[] ComputeComboResponse(DuelSession session, DuelPrompt prompt, int? plannedMainAction)
        {
            if (prompt == null) return Array.Empty<byte>();
            ResetTurnState(session.TurnNumber);
            if (prompt.messageType != YgoConstants.MSG_ANNOUNCE_CARD) _crossoutDeclaration = null;
            if (UsesTacticalRules && prompt.messageType == YgoConstants.MSG_SELECT_CARD && prompt.SelectionHint == 551 &&
                prompt.min == 1 && prompt.max == 1 && DuelTactics.ChooseWidowAnchorTarget(session, prompt) is int anchorTarget)
                return PackIndexList(new[] { anchorTarget });
            if (UsesTacticalRules && (DddTurnPlan.ChooseZeroMachinexContractPlacement(session, prompt, _zeroMachinexEntitiesFollowup) ??
                DddTurnPlan.ChooseContractRescueCard(session, prompt, _lastAnnouncedEffect)) is int contractChoice)
            {
                _comboSearch?.TakePlannedSelection(session, prompt, contractChoice);
                return PackIndexList(new[] { contractChoice });
            }
            if (UsesTacticalRules && DuelAiPolicy.ChooseBrandedRedChimera(session, prompt) is int chimera)
            {
                _comboSearch?.TakePlannedSelection(session, prompt, chimera);
                return PackIndexList(new[] { chimera });
            }
            if (UsesTacticalRules && DuelTactics.ChooseAruruBurnRescueTarget(session, prompt) is int aruruTarget)
            {
                _comboSearch?.TakePlannedSelection(session, prompt, aruruTarget);
                return PackIndexList(new[] { aruruTarget });
            }
            if (UsesTacticalRules && DuelAiPolicy.ChooseLacrimosaRecycle(session, prompt) is int recycle)
            {
                _comboSearch?.TakePlannedSelection(session, prompt, recycle);
                return PackIndexList(new[] { recycle });
            }
            if (UsesTacticalRules && Difficulty == AIDifficulty.Master && DuelCombat.ChooseFlambergeBattleTarget(session, prompt) is int blocker)
            {
                _comboSearch?.TakePlannedSelection(session, prompt, blocker);
                return PackIndexList(new[] { blocker });
            }
            if (UsesTacticalRules && _comboSearch?.HasVerifiedWin != true &&
                DuelCombat.ChooseCompulsoryReflectionRemoval(session, prompt) is int pain)
            {
                _comboSearch?.TakePlannedSelection(session, prompt, pain);
                return PackIndexList(new[] { pain });
            }
            if (UsesPositioningRules && DuelTactics.ChooseCompulsoryReflectionPosition(session, prompt) is int position)
            {
                // A safe projected turn may itself depend on the default defensive position.
                // Override it only when the planner tested a choice for this exact prompt.
                if (_comboSearch?.ClearsBattleLethal == true &&
                    _comboSearch.TakePlannedSelection(session, prompt) is int tested)
                    return EncodePlannedSelection(prompt, tested);
                _comboSearch?.TakePlannedSelection(session, prompt, position);
                return BitConverter.GetBytes(position);
            }
            if (UsesTacticalRules && Difficulty == AIDifficulty.Master && _comboSearch?.HasVerifiedWin != true &&
                SynchroTurnPlan.ChooseJunkBerserkerCost(session, prompt) is int berserkerCost)
            {
                _comboSearch?.TakePlannedSelection(session, prompt, berserkerCost);
                return PackIndexList(new[] { berserkerCost });
            }
            // Explicit alternatives are part of the verified line. Where no override
            // was recorded the native projection and the live duel must use the same default.
            if (_comboSearch?.TakePlannedSelection(session, prompt) is int selected)
            {
                if (prompt.messageType == YgoConstants.MSG_SELECT_UNSELECT_CARD) _unselectCount++;
                RememberFusionChoice(session, prompt, selected);
                return EncodePlannedSelection(prompt, selected);
            }
            if (UsesTacticalRules && Difficulty == AIDifficulty.Master && session.RetryCount == 0 &&
                (SignatureTurnPlan.ChooseResonatorRoute(session, prompt) ??
                 SignatureTurnPlan.ChooseWingmanRoute(session, prompt)) is int route)
            {
                RememberFusionChoice(session, prompt, route);
                return EncodePlannedSelection(prompt, route);
            }

            // Prevent retry deadlock: fallback safely if core rejected our last answer
            bool emergencyFallback = session.RetryCount > 3;

            switch (prompt.messageType)
            {
                case YgoConstants.MSG_SELECT_IDLECMD:
                    return BuildIdleCmd(session, prompt, emergencyFallback, plannedMainAction);

                case YgoConstants.MSG_SELECT_BATTLECMD:
                    return BuildBattleCmd(session, prompt, emergencyFallback);

                case YgoConstants.MSG_SELECT_CHAIN:
                {
                    int choice = PickChain(session, prompt, emergencyFallback);
                    if (UsesTacticalRules && choice >= 0)
                    {
                        _lastAnnouncedEffect = prompt.candidates[choice].code;
                        if (_lastAnnouncedEffect == DuelTactics.CrossoutDesignator)
                            _crossoutDeclaration = DuelTactics.FindCrossoutTarget(session, prompt.playerId);
                        if (_lastAnnouncedEffect == DuelTactics.CalledBy)
                            _calledByTarget = session.CurrentChain.LastOrDefault()?.code ?? 0;
                    }
                    return BitConverter.GetBytes(choice);
                }

                case YgoConstants.MSG_SELECT_EFFECTYN:
                    int accept = DecideEffectYesNo(session, prompt);
                    if (accept == 1 && UsesTacticalRules) _lastAnnouncedEffect = prompt.promptCardCode;
                    return BitConverter.GetBytes(accept);

                case YgoConstants.MSG_SELECT_YESNO:
                    // Awakening asks whether to reveal a hand card only when a public Ultimate
                    // Crystal already covers its cost. Decline to retain the combined option.
                    if (UsesTacticalRules && Difficulty == AIDifficulty.Master && session.RetryCount == 0 &&
                        prompt.promptDesc == (ulong)SignatureTurnPlan.Awakening << 20)
                        return BitConverter.GetBytes(0);
                    if (IsBrandedInRedFusion(prompt) && session.SelectionChainLink is { code: DuelCombat.BrandedInRed } branded &&
                        branded.triggerPlayer == prompt.playerId && !CanApproveFieldInvestment(session, prompt, 1, DuelCombat.BrandedInRed))
                        return BitConverter.GetBytes(0);
                    if (UsesTacticalRules && session.SelectionChainLink is { } source && source.triggerPlayer == prompt.playerId &&
                        ((source.code is 98338152 or 98338153 && prompt.promptDesc == (((ulong)source.code << 20) | 1)) ||
                        (source.code == 51227866 && prompt.promptDesc == ((ulong)source.code << 20))) &&
                        DuelDeckStrategy.ShouldKeepMainMonsterZoneOpen(session, prompt.playerId) &&
                        DuelCombat.VisibleAttackTotal(session.Players[1 - prompt.playerId]) < session.Players[prompt.playerId].lp)
                        return BitConverter.GetBytes(0);
                    if (UsesTacticalRules && DuelTactics.ChooseResolutionYesNo(session, prompt) is int answer)
                        return BitConverter.GetBytes(answer);
                    if (UsesTacticalRules && prompt.IsAttackReplayChoice &&
                        DuelCombat.ForcesReflectorTargets(session.Players[1 - prompt.playerId]) &&
                        !DuelCombat.ShouldContinueAttack(session, prompt.playerId, _attackerSequence))
                        return BitConverter.GetBytes(0);
                    return BitConverter.GetBytes(prompt.IsDirectAttackChoice && _plannedAttackTargetSequence != uint.MaxValue ? 0 : 1);

                case YgoConstants.MSG_SELECT_OPTION:
                    return BitConverter.GetBytes((UsesTacticalRules && Difficulty == AIDifficulty.Master && session.RetryCount == 0
                        ? SignatureTurnPlan.ChooseAwakeningMode(session, prompt) : null) ??
                        DddTurnPlan.ChooseOption(session, prompt) ??
                        (UsesTacticalRules ? DuelTactics.ChooseOption(session, prompt) : null) ?? 0);

                case YgoConstants.MSG_ANNOUNCE_NUMBER:
                    return BitConverter.GetBytes(0);

                case YgoConstants.MSG_SELECT_CARD:
                    return BuildSelectCard(session, prompt);

                case YgoConstants.MSG_SELECT_UNSELECT_CARD:
                    return BuildSelectUnselect(session, prompt);

                case YgoConstants.MSG_SELECT_TRIBUTE:
                    return BuildSelectTribute(session, prompt);

                case YgoConstants.MSG_SELECT_PLACE:
                case YgoConstants.MSG_SELECT_DISFIELD:
                    return BuildSelectPlace(session, prompt);

                case YgoConstants.MSG_SELECT_POSITION:
                    return BitConverter.GetBytes((UsesPositioningRules ? DuelTactics.ChoosePosition(session, prompt) : null) ?? PickPosition(session, prompt));

                case YgoConstants.MSG_SELECT_SUM:
                    return BuildSelectSum(session, prompt);

                case YgoConstants.MSG_SELECT_COUNTER:
                    return BuildSelectCounter(prompt);

                case YgoConstants.MSG_SORT_CHAIN:
                    if (UsesTacticalRules) return SortSimultaneousTriggers(prompt);
                    return new byte[] { unchecked((byte)-1) };
                case YgoConstants.MSG_SORT_CARD:
                    return new byte[] { unchecked((byte)-1) };

                case YgoConstants.MSG_ANNOUNCE_RACE:
                    return BitConverter.GetBytes(PickBits64(prompt.announceMask, (int)prompt.min));

                case YgoConstants.MSG_ANNOUNCE_ATTRIB:
                    return BitConverter.GetBytes((uint)PickBits64(prompt.announceMask, (int)prompt.min));

                case YgoConstants.MSG_ANNOUNCE_CARD:
                {
                    uint[] valid = YgoNativeBridge.FilterDeclarableCards(prompt.options.ToArray(), _crossoutDeclaration.HasValue ? 20000 : 256);
                    if (_crossoutDeclaration is uint target && Array.IndexOf(valid, target) >= 0)
                        return BitConverter.GetBytes((int)target);
                    uint pick = valid.Length > 0 ? valid[0] : 89631139u;
                    return BitConverter.GetBytes((int)pick);
                }

                case YgoConstants.MSG_ROCK_PAPER_SCISSORS:
                    return BitConverter.GetBytes(1 + Math.Abs(session.TurnNumber + session.Logs.Count) % 3);

                default:
                    return BitConverter.GetBytes(0);
            }
        }

        internal TacticalAI ForkForComboSearch()
        {
            var copy = new TacticalAI(_policy, _linkPolicy)
            {
                Difficulty = Difficulty,
                _lastTurn = _lastTurn,
                _actionsThisTurn = _actionsThisTurn,
                _linkDeck = _linkDeck,
                _accesscodeSpentAttributes = _accesscodeSpentAttributes,
                _comboProjection = true,
            };
            foreach (var pair in _effectCounts) copy._effectCounts.Add(pair.Key, pair.Value);
            copy._repositionedSeqs.UnionWith(_repositionedSeqs);
            return copy;
        }

        internal int[] ComboMainOptions(DuelSession session, DuelPrompt prompt)
        {
            bool planLinks = PlanLinks(session, prompt);
            bool preserveOpeningBoard = prompt.spSummonable.Count > 0 && FusionXyzTurnPlan.PreserveOpeningBoard(session, prompt.playerId);
            var choices = new List<(int action, int priority, bool preferred)>();
            bool useCharacter = Difficulty == AIDifficulty.Master && session.OwnCharacter(prompt.playerId) != 0;
            var distinct = new HashSet<(int command, uint code, uint location, ulong description)>();

            void Add(List<SelectableCardItem> items, int command)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    if (item.controller != prompt.playerId || !CanUseMainAction(session, prompt, planLinks, command, item, projected: true) ||
                        (command == 1 && preserveOpeningBoard && item.location == YgoConstants.LOCATION_EXTRA) ||
                        !distinct.Add((command, item.code, item.location, item.description))) continue;
                    var card = CardDatabase.Get(item.code);
                    uint tags = card?.DeckEffectCategories ?? 0;
                    bool develops = (tags & ((1u << 5) | (1u << 6) | (1u << 7))) != 0 ||
                        (card != null && (card.type & YgoConstants.TYPE_RITUAL) != 0);
                    int priority = command switch
                    {
                        1 => 550 + (card?.IsExtra == true ? 140 * (card.IsLink ? (int)card.level : 2) : 50),
                        5 => 400 + (item.location == YgoConstants.LOCATION_GRAVE ? 120 : 0),
                        _ => 500,
                    };
                    int developmentBonus = develops ? command == 5 ? 370 : 260 : 0;
                    if (Difficulty == AIDifficulty.Master && command == 5 &&
                        ComboSearch.IsPublicFieldDraw(session.Players[prompt.playerId], item))
                        developmentBonus = Math.Max(developmentBonus, 480);
                    choices.Add(((i << 16) | command, priority + developmentBonus,
                        useCharacter && DuelistPlan.Prefers(session, prompt.playerId, item.code)));
                }
            }

            Add(prompt.spSummonable, 1);
            Add(prompt.activatable, 5);
            Add(prompt.summonable, 0);
            foreach (var summon in prompt.summonable)
                if (DuelTactics.ChooseDefensiveSet(session, prompt, summon, followupUnproven: true, compareWithBattle: true) is int setIndex &&
                    CanUseMainAction(session, prompt, planLinks, 3, prompt.mSetable[setIndex], projected: true) &&
                    !choices.Any(choice => choice.action == ((setIndex << 16) | 3)))
                    choices.Add(((setIndex << 16) | 3, 510, false));
            if (prompt.canBp && HasWorthwhileAttack(session, prompt.playerId)) choices.Add((6, 850, false));
            if (prompt.canEp && CountOwnMonsters(session, prompt.playerId) > 0 && prompt.sSetable.Count == 0)
                choices.Add((7, 900, false));
            var ordered = choices.OrderByDescending(choice => choice.priority)
                .ThenByDescending(choice => choice.preferred).Select(choice => choice.action);
            if (!planLinks || !_linkPolicy.HasPlannerPreferencesFor(prompt.playerId)) return ordered.Take(10).ToArray();

            bool IsLinkAlternative(int action)
            {
                int command = action & 0xffff;
                return command is 0 or 1 || command == 5 &&
                    !DuelTactics.IsFieldMonsterSuppression(prompt.activatable[action >> 16]);
            }

            var anchored = ordered.ToArray();
            var ranked = _linkPolicy.RankPlannerAlternatives(session, prompt, anchored.Where(IsLinkAlternative).ToArray());
            int next = 0;
            // Reorder development choices while retaining the positions of defensive and phase actions.
            return anchored.Take(10).Select(action => IsLinkAlternative(action) ? ranked[next++] : action).ToArray();
        }

        private bool PlanLinks(DuelSession session, DuelPrompt prompt) =>
            HasLinkPolicy && (_linkDeck ??= LinkComboPolicy.FitsDeck(session.Players[prompt.playerId]));

        internal bool UsesLinkPlannerPreference(DuelSession session, DuelPrompt prompt) =>
            _linkPolicy?.HasPlannerPreferencesFor(prompt.playerId) == true && PlanLinks(session, prompt);

        private bool CanUseMainAction(DuelSession session, DuelPrompt prompt, bool planLinks, int command, SelectableCardItem item,
            bool projected = false) =>
            CanUseIdleAction(session, command, item) &&
            (Difficulty != AIDifficulty.Master || !UsesTacticalRules || !SignatureTurnPlan.HoldResonator(session, prompt, command, item)) &&
            (command != 4 || CanPlayFieldSpell(session, prompt, item)) &&
            (!UsesTacticalRules || DuelTactics.CanExtend(ExtensionRisk(session, prompt), session.Players[prompt.playerId], command, item)) &&
            (command is not (0 or 3) || projected || !UsesTacticalRules ||
                !DuelTactics.NeedsRitualTributeProjection(session.Players[prompt.playerId], item)) &&
            (command is not (0 or 3) || projected || !UsesTacticalRules ||
                Difficulty != AIDifficulty.Master && (command == 3 || _comboSearch == null) ||
                !DuelTactics.NeedsTributeProjection(session, prompt, item)) &&
            (command != 0 || projected || !UsesTacticalRules || (!ComboSearch.NeedsProvenNormalSummon(item.code) &&
                (_comboSearch == null || !DuelTactics.RisksEndPhaseDestruction(session, prompt)))) &&
            (command != 0 || !UsesTacticalRules || Difficulty != AIDifficulty.Master ||
                SignatureTurnPlan.CanNormalSummonCrystal(session, item.code)) &&
            (command != 0 || !UsesTacticalRules || item.code != Kaibaman || CanRevealThreeBlueEyes(session, prompt.playerId)) &&
            (command is not (0 or 3) || !UsesTacticalRules || !DuelDeckStrategy.IsExodiaPiece(item.code) ||
                DuelDeckStrategy.For(session, prompt.playerId) != DuelDeckStyle.Lock) &&
            (command is not (0 or 3) || !UsesTacticalRules ||
                DuelDeckStrategy.CanFillMainMonsterZone(session, prompt, item, setting: command == 3)) &&
            (command != 1 || projected || !UsesTacticalRules || item.location == YgoConstants.LOCATION_EXTRA ||
                DuelDeckStrategy.CanFillMainMonsterZone(session, prompt, item, setting: false)) &&
            (command != 4 || !UsesTacticalRules || DuelDeckStrategy.CanSetBackrow(session, prompt.playerId, item.code)) &&
            (command != 1 || (CanUseSpecialSummon(session.Players[prompt.playerId], item, planLinks, projected) &&
                (!UsesTacticalRules || (!DuelTactics.HasLethalSpecialSummonBurn(session, prompt.playerId) &&
                    DuelTactics.CanSummonRedDragonSafely(session, prompt, item.code))))) &&
            (command != 5 || (CanActivate(session, prompt, item, projected) && CanPlayFieldSpell(session, prompt, item) &&
                (projected || Difficulty != AIDifficulty.Master || !UsesTacticalRules ||
                    !DuelAiPolicy.NeedsAceFusionProjection(session.Players[prompt.playerId], item)) &&
                (projected || _comboProjection || Difficulty != AIDifficulty.Master || !UsesTacticalRules ||
                    !DddTurnPlan.IsEntitiesPlacement(session.Players[prompt.playerId], item)) &&
                (projected || Difficulty != AIDifficulty.Master || !UsesTacticalRules ||
                    item.code is not (DuelTactics.ForbiddenDroplet or DuelAiPolicy.SuperPoly) ||
                    DuelTactics.CanSpendUnplannedBreaker(session, prompt, item,
                        (action, alternative) => CanUseMainAction(session, prompt, planLinks, action, alternative, projected: true))) &&
                (CanEndMainPhaseWithEffect(session, prompt, item) || projected && Difficulty == AIDifficulty.Master &&
                    DuelTactics.CanProjectCostedBreakerLethal(session, prompt, item)) &&
                (!UsesTacticalRules || !DddTurnPlan.ReserveScalesForGilgamesh(session, prompt, item))));

        private static bool CanRevealThreeBlueEyes(DuelSession duel, byte player)
        {
            var own = duel.Players[player];
            int visible = own.hand.Count(card => card.code == BlueEyes) + own.grave.Count(card => card.code == BlueEyes) +
                own.mzone.Count(card => card is { IsFaceUp: true, code: BlueEyes });
            return visible >= 3 || visible + duel.CountOwnDeckCopies(player, BlueEyes) >= 3;
        }

        private DuelTactics.ExtensionRisk ExtensionRisk(DuelSession session, DuelPrompt prompt)
        {
            if (!ReferenceEquals(_extensionPrompt, prompt))
            {
                _extensionPrompt = prompt;
                _extensionRisk = DuelTactics.GetExtensionRisk(session, prompt);
            }
            return _extensionRisk;
        }

        private bool CanUseSpecialSummon(PlayerFieldSnapshot own, SelectableCardItem item, bool planLinks, bool projected)
        {
            if (!projected && UsesTacticalRules && Difficulty == AIDifficulty.Master &&
                DuelAiPolicy.NeedsAceMaterialProjection(own, item)) return false;
            if (UsesTacticalRules && LinkComboPolicy.NeedsMaterialProjection(own, item) &&
                (UsesComboPlanning || LinkComboPolicy.HasAceAtRisk(own, LinkComboPolicy.Rank(item.code)))) return projected;
            return !planLinks || LinkComboPolicy.CanUseSummon(own, item);
        }

        private bool CanEndMainPhaseWithEffect(DuelSession session, DuelPrompt prompt, SelectableCardItem effect)
        {
            if (UsesTacticalRules && DuelTactics.IsFieldMonsterSuppression(effect))
            {
                // Never activate one-shot monster negations (Impermanence, Droplet, Widow Anchor) as an idle action
                // right before ending the turn or in Main Phase 2.
                // Keep them set in backrow or in hand as interruptions for the opponent's upcoming turn!
                if (session.CurrentPhase == YgoConstants.PHASE_MAIN2) return false;
                if (Difficulty == AIDifficulty.Master && prompt.canBp &&
                    DuelTactics.HasPublicMonsterBlocker(session, prompt.playerId) && ComboSearch.CanDevelop(prompt))
                    return true;
                if (prompt.canEp && (!prompt.canBp || !HasWorthwhileAttack(session, prompt.playerId)))
                    return false;
            }

            if (!UsesTacticalRules || effect.code != MelffyFootsteps ||
                effect.location is not (YgoConstants.LOCATION_HAND or YgoConstants.LOCATION_SZONE)) return true;

            // Footsteps advances to the End Phase. Do the other usable plays before starting that effect.
            if (prompt.summonable.Count != 0 || (prompt.canBp && HasWorthwhileAttack(session, prompt.playerId))) return false;
            if (prompt.spSummonable.Any(item => CanUseIdleAction(session, 1, item) &&
                CardDatabase.Get(item.code) is CardInfo card && CardDatabase.ExtractSetcodes(card.setcode).Contains(MelffySet))) return false;
            return !prompt.sSetable.Any(item => CardDatabase.Get(item.code) is CardInfo card &&
                (card.IsTrap || (card.type & YgoConstants.TYPE_QUICKPLAY) != 0));
        }

        private static bool IsBrandedInRedFusion(DuelPrompt prompt) => prompt.messageType == YgoConstants.MSG_SELECT_YESNO &&
            prompt.promptDesc == (((ulong)DuelCombat.BrandedInRed << 20) | 1);

        private static bool IsIpMasquerena(uint code) => code == DuelCombat.IpMasquerena ||
            CardDatabase.Get(code)?.alias == DuelCombat.IpMasquerena;

        private static bool IsOptionalFieldInvestment(uint code) => code == DuelCombat.FlashFusion || IsIpMasquerena(code);

        private static bool IsFieldInvestmentPrompt(DuelPrompt prompt) => IsBrandedInRedFusion(prompt) ||
            prompt.messageType == YgoConstants.MSG_SELECT_CHAIN && !prompt.forced && !prompt.IsTriggerChain &&
                prompt.candidates.Any(card => IsOptionalFieldInvestment(card.code));

        private bool NeedsFieldInvestmentProof(DuelSession session, DuelPrompt prompt, uint code) =>
            UsesTacticalRules && Difficulty == AIDifficulty.Master && !_comboProjection &&
            session.Players[prompt.playerId].mzone.Any(card => card?.IsFaceUp == true && DuelTactics.IsEstablishedFieldAce(card) &&
                (!IsIpMasquerena(code) || LinkComboPolicy.Rank(card.code) >= 3));

        internal bool UsesDetachedPlanning(DuelPrompt prompt) => Difficulty == AIDifficulty.Master && _comboSearch != null &&
            (prompt.messageType is YgoConstants.MSG_SELECT_IDLECMD or YgoConstants.MSG_SELECT_BATTLECMD || IsFieldInvestmentPrompt(prompt));

        // A pure phase exit needs no native branch. The normal response encoder
        // still runs, including any mandatory battle and position checks.
        internal bool CanAnswerWithoutReplay(DuelSession session, DuelPrompt prompt)
        {
            if (session.RetryCount != 0 || session.TurnInterruptions != 0 || session.TurnPlayer != prompt.playerId)
                return false;
            if (prompt.messageType == YgoConstants.MSG_SELECT_BATTLECMD)
                return prompt.attackable.Count == 0 && prompt.activatable.Count == 0 && (prompt.canEp || prompt.canM2);
            if (prompt.messageType != YgoConstants.MSG_SELECT_IDLECMD) return false;
            if (prompt.summonable.Count == 0 && prompt.spSummonable.Count == 0 &&
                prompt.repositionable.Count == 0 && prompt.activatable.Count == 0)
            {
                if (prompt.canEp && !prompt.canBp && prompt.sSetable.Count == 0 && prompt.mSetable.Count == 0) return true;
                // For other decks these prompts cannot enter CanSearchCombo. Preserve
                // special deck comparisons, forced combat and direct-attack proofs.
                if (prompt.canEp && !session.MainPhaseRequiresBattle && !session.HasGrantedDirectAttackLethal(prompt.playerId) &&
                    !PlanLinks(session, prompt) && !DddTurnPlan.IsDddDeck(session.Players[prompt.playerId])) return true;
            }
            return _lastTurn == session.TurnNumber && _comboSearch != null &&
                _comboSearch.CanReusePreparedLine(session, prompt, ComboSearch.Fingerprint(session, prompt)) &&
                FindPotentialEffectWin(session, prompt, PlanLinks(session, prompt)) == null;
        }

        internal TacticalAI ForkForDetachedPlanning()
        {
            var copy = (TacticalAI)MemberwiseClone();
            copy._effectCounts = new Dictionary<string, int>(_effectCounts);
            copy._repositionedSeqs = new HashSet<uint>(_repositionedSeqs);
            copy._comboSearch = _comboSearch?.ForkForDetachedPlanning();
            copy._comboPreparation = null;
            return copy;
        }

        internal void RebindPreparedPrompt(DuelPrompt replica, DuelPrompt live)
        {
            if (ReferenceEquals(_preparingCombo, replica)) _preparingCombo = live;
            if (ReferenceEquals(_preparedBattlePrompt, replica)) _preparedBattlePrompt = live;
            if (ReferenceEquals(_preparedFieldInvestmentPrompt, replica)) _preparedFieldInvestmentPrompt = live;
            if (ReferenceEquals(_effectWinPrompt, replica)) _effectWinPrompt = live;
            if (ReferenceEquals(_baitPrompt, replica)) _baitPrompt = live;
            if (ReferenceEquals(_extensionPrompt, replica)) _extensionPrompt = live;
            _comboSearch?.RebindPreparedPrompt(replica, live);
        }

        internal bool AdvanceComboPlanning(DuelSession session, DuelPrompt prompt) =>
            AdvanceComboPlanning(session, prompt, ComboSearch.MasterSearchDeadlineMilliseconds);

        internal bool AdvanceComboPlanning(DuelSession session, DuelPrompt prompt, int masterBudget)
        {
            if (!ReferenceEquals(_preparingCombo, prompt))
            {
                CancelComboPlanning();
                _preparingCombo = prompt;
                ResetTurnState(session.TurnNumber);
                if (prompt.messageType == YgoConstants.MSG_SELECT_IDLECMD && _comboSearch != null)
                    _comboPreparation = PrepareMainDecision(session, prompt, masterBudget).GetEnumerator();
                else if (prompt.messageType == YgoConstants.MSG_SELECT_BATTLECMD && _comboSearch != null &&
                    Difficulty == AIDifficulty.Master && UsesTacticalRules)
                    _comboPreparation = PrepareBattleDecision(session, prompt).GetEnumerator();
                else if (_comboSearch != null && IsFieldInvestmentPrompt(prompt))
                    _comboPreparation = PrepareFieldInvestment(session, prompt).GetEnumerator();
            }
            if (_comboPreparation == null) return true;
            if (_comboPreparation.MoveNext()) return false;
            _comboPreparation.Dispose();
            _comboPreparation = null;
            return true;
        }

        internal void CancelComboPlanning()
        {
            ReleaseDetachedIterator();
            _preparingCombo = null;
            _preparedBattlePrompt = null;
            _preparedFieldInvestmentPrompt = null;
            _verifiedFieldInvestments = null;
        }

        internal void ReleaseDetachedIterator()
        {
            _comboPreparation?.Dispose();
            _comboPreparation = null;
        }

        private IEnumerable<bool> PrepareFieldInvestment(DuelSession session, DuelPrompt prompt)
        {
            _preparedFieldInvestmentPrompt = prompt;
            _verifiedFieldInvestments = new List<int>();
            var options = IsBrandedInRedFusion(prompt) ? new[] { (action: 1, code: DuelCombat.BrandedInRed) } :
                prompt.candidates.Select((card, action) => (card, action))
                    .Where(choice => IsOptionalFieldInvestment(choice.card.code) && CanActivate(session, prompt, choice.card))
                    .Select(choice => (choice.action, choice.card.code)).ToArray();

            var clock = Stopwatch.StartNew();
            long sliceStarted = 0;
            bool SliceDue() => clock.ElapsedMilliseconds - sliceStarted >= ComboSearch.PlanningSliceMilliseconds;
            foreach (var (action, code) in options)
            {
                if (!NeedsFieldInvestmentProof(session, prompt, code)) continue;
                foreach (bool verified in DuelCombat.VerifyFieldInvestment(session, prompt, action, this, SliceDue,
                    temporaryFusion: code == DuelCombat.FlashFusion, defensiveLink: IsIpMasquerena(code)))
                {
                    if (verified) { _verifiedFieldInvestments.Add(action); break; }
                    yield return true;
                    sliceStarted = clock.ElapsedMilliseconds;
                }
            }
        }

        private bool CanApproveFieldInvestment(DuelSession session, DuelPrompt prompt, int action, uint code)
        {
            if (!NeedsFieldInvestmentProof(session, prompt, code)) return true;
            if (ReferenceEquals(_preparedFieldInvestmentPrompt, prompt)) return _verifiedFieldInvestments?.Contains(action) == true;
            return !_skipSpeculation && _comboSearch != null && DuelCombat.VerifyFieldInvestment(session, prompt,
                action, this, () => false, temporaryFusion: code == DuelCombat.FlashFusion,
                defensiveLink: IsIpMasquerena(code)).Any(verified => verified);
        }

        private IEnumerable<bool> PrepareBattleDecision(DuelSession session, DuelPrompt prompt)
        {
            _preparedBattlePrompt = prompt;
            _verifiedDirectAttacker = null;
            _verifiedBattleTarget = false;
            _verifiedBattleEffect = -1;
            bool canLeave = prompt.canM2 || prompt.canEp;
            if (canLeave && _battleActions >= 25) yield break;
            var clock = Stopwatch.StartNew();
            long sliceStarted = 0;
            bool SliceDue() => clock.ElapsedMilliseconds - sliceStarted >= ComboSearch.PlanningSliceMilliseconds;

            _preparedBattleLethal = DuelCombat.FindLethal(session, prompt, _attackerSequence);
            if (_preparedBattleLethal is { } lethal)
            {
                if (_checkedDirectAttackOrder || lethal.Target != null) yield break;
                foreach (int? attacker in DuelCombat.VerifyDirectAttackOrderInSlices(session, prompt, lethal.Attacker, this, SliceDue))
                {
                    if (attacker.HasValue) { _verifiedDirectAttacker = attacker; yield break; }
                    yield return true;
                    sliceStarted = clock.ElapsedMilliseconds;
                }
                yield break;
            }

            if (NextBattleEffect(session, prompt) >= 0) yield break;
            int investment = NextBattleEffect(session, prompt, requiresProjection: true);
            if (investment >= 0)
            {
                foreach (bool verified in DuelCombat.VerifyBattleEffectUpgrade(session, prompt, investment, this, SliceDue))
                {
                    if (verified) { _verifiedBattleEffect = investment; yield break; }
                    yield return true;
                    sliceStarted = clock.ElapsedMilliseconds;
                }
            }
            int index = DuelCombat.ChooseAttacker(session, prompt, !canLeave);
            if (index < 0 || DuelCombat.AllocateExtraBattleRemoval(session, prompt, index, _attackerSequence) is not { } allocation ||
                allocation.Attacker == index) yield break;
            foreach (bool? verified in DuelCombat.VerifyAllocatedTargetInSlices(session, prompt, allocation.Attacker, allocation.Target, SliceDue))
            {
                if (verified.HasValue) { _verifiedBattleTarget = verified.Value; yield break; }
                yield return true;
                sliceStarted = clock.ElapsedMilliseconds;
            }
        }

        private IEnumerable<bool> PrepareMainDecision(DuelSession session, DuelPrompt prompt, int masterBudget)
        {
            if (HasVerifiedFlambergeBattle(session, prompt)) yield break;
            bool planLinks = PlanLinks(session, prompt);
            if (ChooseAccesscodeBattleContinuation(session, prompt, planLinks).HasValue) yield break;
            bool master = Difficulty == AIDifficulty.Master;
            var clock = master ? Stopwatch.StartNew() : null;
            if (master && !ReferenceEquals(_effectWinPrompt, prompt) && !HasVisibleBattleWin(session, prompt) &&
                FindPotentialEffectWin(session, prompt, planLinks) is { } effect)
            {
                _effectWinPrompt = prompt;
                _verifiedEffectWin = false;
                long sliceStarted = 0;
                bool SliceDue() => clock.ElapsedMilliseconds - sliceStarted >= ComboSearch.PlanningSliceMilliseconds;
                int proofBudget = (int)Math.Max(0, masterBudget - clock.ElapsedMilliseconds);
                foreach (bool? verified in DuelCombat.VerifyEffectWinInSlices(session, prompt, effect.Command,
                    this, effect.AllowBattle, SliceDue, proofBudget))
                {
                    if (verified.HasValue)
                    {
                        _verifiedEffectWin = verified.Value;
                        break;
                    }
                    yield return true;
                    sliceStarted = clock.ElapsedMilliseconds;
                }
                if (SliceDue()) yield return true;
            }

            if (!CanSearchCombo(session, prompt, planLinks)) yield break;
            int remaining = master ? (int)Math.Max(0, masterBudget - clock.ElapsedMilliseconds) : masterBudget;
            foreach (bool paused in _comboSearch.Prepare(session, prompt, this, remaining))
                yield return paused;
        }

        private bool CanSearchCombo(DuelSession session, DuelPrompt prompt, bool planLinks) =>
            _comboSearch != null && UsesAdvancedDifficulty && session.RetryCount == 0 && _actionsThisTurn < 48 &&
            !HasVisibleBattleWin(session, prompt) &&
            ChoosePriorityMainAction(session, prompt, planLinks) == null &&
            ReferenceEquals(session.ActivePrompt, prompt) && (IsRecovering(session, prompt) || planLinks ||
                DddTurnPlan.IsDddDeck(session.Players[prompt.playerId]) ||
                ComboSearch.CanDevelop(prompt) ||
                Difficulty == AIDifficulty.Master && prompt.activatable.Any(item =>
                    item.controller == prompt.playerId &&
                    (DuelTactics.CanProjectCostedBreakerLethal(session, prompt, item) ||
                     DuelAiPolicy.NeedsAceFusionProjection(session.Players[prompt.playerId], item) ||
                     ComboSearch.IsPublicFieldDraw(session.Players[prompt.playerId], item))) ||
                prompt.summonable.Any(item => DuelTactics.NeedsTributeProjection(session, prompt, item)));

        private bool IsRecovering(DuelSession session, DuelPrompt prompt) =>
            _comboSearch != null && UsesTacticalRules && session.TurnPlayer == prompt.playerId && session.TurnInterruptions > 0;

        private static bool HasVisibleBattleWin(DuelSession session, DuelPrompt prompt) =>
            prompt.canBp && session.Players[1 - prompt.playerId].szone.All(card => card == null) &&
            DuelCombat.CanCloseBattleFromMain(session, prompt.playerId);

        private bool HasVerifiedFlambergeBattle(DuelSession session, DuelPrompt prompt) =>
            _flambergeBattleTurn == session.TurnNumber && prompt.canBp && DuelCombat.CanCloseBattleFromMain(session, prompt.playerId);

        internal void MarkAccesscodeBattlePlan(int turn)
        {
            ResetTurnState(turn);
            _accesscodeBattleTurn = turn;
            _accesscodeBattleRemovalUsed = false;
        }

        private int? ChooseAccesscodeBattleContinuation(DuelSession session, DuelPrompt prompt, bool planLinks)
        {
            if (_accesscodeBattleTurn != session.TurnNumber || !prompt.canBp) return null;
            if (DuelCombat.CanCloseBattleFromMain(session, prompt.playerId)) return 6;
            if (!_accesscodeBattleRemovalUsed && DuelCombat.ChooseAccesscodeBattleRemoval(session, prompt) is int removal &&
                CanUseMainAction(session, prompt, planLinks, 5, prompt.activatable[removal]))
                return (removal << 16) | 5;
            return null;
        }

        private byte[] BuildIdleCmd(DuelSession s, DuelPrompt p, bool fallback, int? plannedMainAction)
        {
            _lastAnnouncedEffect = _calledByTarget = 0;
            _zeroMachinexEntitiesFollowup = false;
            bool finishFlambergeBattle = HasVerifiedFlambergeBattle(s, p);
            _flambergeBattleTurn = -1;
            if (!fallback && finishFlambergeBattle) return BitConverter.GetBytes(6);
            if (UsesTacticalRules && !fallback && HasVisibleBattleWin(s, p)) return BitConverter.GetBytes(6);
            bool planLinks = PlanLinks(s, p);
            if (!fallback && ChooseAccesscodeBattleContinuation(s, p, planLinks) is int accesscodeAction)
            {
                if (accesscodeAction == 6)
                {
                    _accesscodeBattleTurn = -1;
                    return BitConverter.GetBytes(6);
                }
                _accesscodeBattleRemovalUsed = true;
                _actionsThisTurn++;
                return EncodeIdleAction(s, p, 5, accesscodeAction >> 16);
            }
            _accesscodeBattleTurn = -1;
            int? preparation = plannedMainAction == null && UsesTacticalRules && !fallback && _actionsThisTurn < 48
                ? ChoosePriorityMainAction(s, p, planLinks) : null;
            if (preparation == null && plannedMainAction == null && CanSearchCombo(s, p, planLinks))
                plannedMainAction = _skipSpeculation ? _comboSearch.TakePreparedAction(s, p) : _comboSearch.Choose(s, p, this);

            _unselectCount = 0;
            _actionsThisTurn++;
            _linkSummon = 0;
            bool CanUse(int command, SelectableCardItem item) => CanUseMainAction(s, p, planLinks, command, item);

            if (preparation is int ready)
            {
                if (ReferenceEquals(_baitPrompt, p) && _baitAction == ready) _usedBait = true;
                if (_verifiedEffectWin && ReferenceEquals(_effectWinPrompt, p))
                {
                    if ((ready & 0xffff) == 2) _comboSearch?.ClearPreparedLine();
                    if ((ready & 0xffff) == 5 && DuelCombat.IsFlambergePlacement(p.activatable[ready >> 16]))
                        _flambergeBattleTurn = s.TurnNumber;
                    if ((ready & 0xffff) == 1 && p.spSummonable[ready >> 16].code == DuelTactics.Accesscode)
                        MarkAccesscodeBattlePlan(s.TurnNumber);
                }
                return EncodeIdleAction(s, p, ready & 0xffff, ready >> 16);
            }
            if (!fallback && !_comboProjection && _actionsThisTurn < 48 && Difficulty == AIDifficulty.Master &&
                plannedMainAction is null or ComboSearch.KeepSetup or 7 && IsRecovering(s, p) &&
                DuelTactics.ChooseRecoveryRestart(s, p, CanUse) is int restart)
            {
                _comboSearch.ClearPreparedLine();
                return EncodeIdleAction(s, p, 5, restart >> 16);
            }
            if (fallback || _actionsThisTurn > 56)
            {
                if (p.canBp && HasWorthwhileAttack(s, p.playerId)) return StartBattle(s, p);
                if (p.canEp) return EndMainPhase(s, p, allowStabilization: false);
            }
            else if (plannedMainAction is int action && UsePlannedMainAction(s, p, action,
                (command, item) => CanUseMainAction(s, p, planLinks, command, item, projected: true)) is byte[] response)
            {
                return response;
            }
            else if ((plannedMainAction == ComboSearch.KeepSetup || IsRecovering(s, p)) && (p.canEp || p.canBp))
            {
                if (IsRecovering(s, p) && s.Players[p.playerId].deckCount >= 2)
                {
                    int draw = p.activatable.FindIndex(effect => effect.code == PotOfGreed && CanUse(5, effect));
                    if (draw >= 0) return EncodeIdleAction(s, p, 5, draw);
                }
                if (plannedMainAction == null && Difficulty == AIDifficulty.Master &&
                    DuelTactics.ChooseRecoverySummon(s, p, CanUse) is int recovery)
                    return EncodeIdleAction(s, p, 0, recovery >> 16);
                return FinishMainPhase(s, p, p.canBp && HasWorthwhileAttack(s, p.playerId), preserveHand: true);
            }
            else if (((planLinks ? _linkPolicy.Choose(s, p, CanUse, _comboProjection) : null) ?? ChoosePlannedIdle(s, p, CanUse)) is int planned)
            {
                int index = planned >> 16;
                if (!_comboProjection && UsesComboPlanning && (planned & 0xffff) == 0 &&
                    DuelTactics.ChooseDefensiveSet(s, p, p.summonable[index], followupUnproven: true) is int setIndex &&
                    CanUse(3, p.mSetable[setIndex]))
                    return EncodeIdleAction(s, p, 3, setIndex);
                return EncodeIdleAction(s, p, planned & 0xffff, planned >> 16);
            }

            bool canBattle = p.canBp && HasWorthwhileAttack(s, p.playerId);
            bool preserveBoard = p.spSummonable.Count > 0 && FusionXyzTurnPlan.PreserveOpeningBoard(s, p.playerId);
            var policy = UsesTrainedPolicy ? _policy.ForStyle(DuelDeckStrategy.For(s, p.playerId)) : null;
            bool usePolicy = policy?.UsesMainPhase == true && !fallback;
            if (usePolicy && canBattle && CanFinishWithAromaGarden(s, p))
            {
                int garden = p.activatable.FindIndex(item => item.code == AromaGarden && CanUse(5, item));
                if (garden >= 0) return EncodeIdleAction(s, p, 5, garden);
            }

            int? genericAction = usePolicy
                ? policy.ChooseMainAction(s, p, canBattle, preserveBoard, CanUse, Difficulty == AIDifficulty.Master)
                : ChooseRuleMainAction(s, p, preserveBoard, CanUse);
            if (genericAction is int selected)
            {
                int command = selected & 0xffff;
                int index = selected >> 16;
                if (command == 6) return StartBattle(s, p);
                if (UsesPositioningRules && command == 0 &&
                    DuelTactics.ChooseDefensiveSet(s, p, p.summonable[index], followupUnproven: UsesComboPlanning && !_comboProjection) is int setIndex &&
                    CanUse(3, p.mSetable[setIndex]))
                    return EncodeIdleAction(s, p, 3, setIndex);
                return EncodeIdleAction(s, p, command, index);
            }

            return FinishMainPhase(s, p, canBattle, preserveHand: UsesTacticalRules &&
                ExtensionRisk(s, p) != DuelTactics.ExtensionRisk.None);
        }

        private (int Command, bool AllowBattle)? FindPotentialEffectWin(DuelSession session, DuelPrompt prompt, bool planLinks)
        {
            int? gift = DuelTactics.FindGiftCardWin(session, prompt,
                (command, item) => CanUseMainAction(session, prompt, planLinks, command, item));
            if (gift.HasValue) return (gift.Value, false);
            if (!_comboProjection && Difficulty == AIDifficulty.Master && _comboSearch?.HasVerifiedWin != true &&
                DuelCombat.ChooseFinishingReposition(session, prompt) is int move)
                return (move, true);
            if (!_comboProjection && Difficulty == AIDifficulty.Master &&
                DuelCombat.ChooseFlambergeBattleWin(session, prompt) is int flamberge)
                return (flamberge << 16 | 5, true);
            var rival = session.Players[1 - prompt.playerId];
            if (!_comboProjection && Difficulty == AIDifficulty.Master && prompt.canBp && rival.lp is > 0 and <= 2300 &&
                rival.mzone.Count(card => card != null) == 1)
            {
                var own = session.Players[prompt.playerId];
                if (own.grave.Concat(own.mzone).Any(card => card != null && LinkComboPolicy.Rank(card.code) > 0))
                {
                    int accesscode = prompt.spSummonable.FindIndex(item => item.controller == prompt.playerId &&
                        item.location == YgoConstants.LOCATION_EXTRA && item.code == DuelTactics.Accesscode &&
                        CanUseMainAction(session, prompt, planLinks, 1, item, projected: true));
                    if (accesscode >= 0) return ((accesscode << 16) | 1, true);
                }
            }
            if (!_comboProjection && prompt.canBp && rival.szone.All(card => card == null))
            {
                if (Difficulty == AIDifficulty.Master && rival.hand.Count == 0 &&
                    session.HasGrantedDirectAttackLethal(prompt.playerId))
                    return (6, true);
                int bond = prompt.activatable.FindIndex(item => item.code == DuelAiPolicy.PowerBond);
                if (bond >= 0 && !DuelAiPolicy.CanRiskPowerBond(session, prompt))
                    return ((bond << 16) | 5, true);
            }
            return null;
        }

        private int? ChoosePriorityMainAction(DuelSession session, DuelPrompt prompt, bool planLinks)
        {
            bool CanUse(int command, SelectableCardItem item) => CanUseMainAction(session, prompt, planLinks, command, item);
            if (FindPotentialEffectWin(session, prompt, planLinks) is { } effectWin)
            {
                if (_comboProjection) return effectWin.Command;
                if (!ReferenceEquals(_effectWinPrompt, prompt))
                {
                    _effectWinPrompt = prompt;
                    _verifiedEffectWin = !_skipSpeculation && DuelCombat.VerifyEffectWin(session, prompt, effectWin.Command, this, effectWin.AllowBattle);
                }
                if (_verifiedEffectWin) return effectWin.Command;
            }

            if (DddTurnPlan.ChooseUpkeepRescue(session, prompt,
                CanUse) is int rescue)
                return rescue;

            if (UsesTacticalRules && Difficulty == AIDifficulty.Master &&
                DuelTactics.ChooseBoardBreaker(session, prompt, CanUse) is int breaker)
            {
                if (!_comboProjection && !_usedBait &&
                    DuelTactics.ShouldBaitBeforeBreaker(session, prompt, prompt.activatable[breaker >> 16]))
                {
                    if (!ReferenceEquals(_baitPrompt, prompt))
                    {
                        _baitPrompt = prompt;
                        _baitAction = DuelTactics.ChooseGoingSecondBait(session, prompt, CanUse);
                    }
                    if (_baitAction is int breakerBait) return breakerBait;
                }
                return breaker;
            }

            if (session.CurrentPhase == YgoConstants.PHASE_MAIN1 && session.TurnPlayer == prompt.playerId)
            {
                var ownField = session.Players[prompt.playerId].mzone;
                var rivalField = session.Players[1 - prompt.playerId].mzone;
                if (ownField.Count(card => card != null) == 1 &&
                    ownField.First(card => card != null) is { code: NeosConnector, IsFaceUp: true, IsAttack: true } exposed &&
                    rivalField.Any(card => card is { IsFaceUp: true, IsAttack: true } && card.attack > exposed.attack))
                {
                    // Connector's field ignition can replace an exposed attacker with a defender.
                    int revival = prompt.activatable.FindIndex(item => item.code == NeosConnector &&
                        item.controller == prompt.playerId && item.location == YgoConstants.LOCATION_MZONE && CanUse(5, item));
                    if (revival >= 0) return (revival << 16) | 5;
                }
            }

            if (!_comboProjection && !_usedBait && session.TurnNumber == 2)
            {
                if (!ReferenceEquals(_baitPrompt, prompt))
                {
                    _baitPrompt = prompt;
                    _baitAction = null;
                    bool hasStorm = prompt.activatable.Any(item => item.code == DuelTactics.LightningStorm &&
                        CanUse(5, item) && DuelTactics.ShouldLeadWithLightningStorm(session, prompt));
                    if (!hasStorm) _baitAction = DuelTactics.ChooseGoingSecondBait(session, prompt, CanUse);
                }
                if (_baitAction is int bait) return bait;
            }

            if (Difficulty == AIDifficulty.Master && planLinks && _comboSearch?.HasVerifiedWin != true &&
                LinkComboPolicy.PrepareFirewall(session, prompt, (command, item) =>
                    CanUseMainAction(session, prompt, planLinks, command, item, projected: _comboProjection)) is int firewall)
                return firewall;

            if (Difficulty == AIDifficulty.Master && UsesTacticalRules && _comboSearch?.HasVerifiedWin != true &&
                DuelistPlan.PrepareOpening(session, prompt, CanUse) is int preparation)
                return preparation;

            if (Difficulty == AIDifficulty.Master && _comboSearch?.HasVerifiedWin != true &&
                SignatureTurnPlan.ChooseReadyOpening(session, prompt, (command, item) =>
                    CanUseMainAction(session, prompt, planLinks, command, item, projected: _comboProjection)) is int opening)
                return opening;

            if (Difficulty == AIDifficulty.Master && UsesTacticalRules &&
                SignatureTurnPlan.ChooseCrystalAction(session, prompt, CanUse) is int crystalSetup)
                return crystalSetup;

            if (SignatureTurnPlan.ChooseMonarchOpening(session, prompt, CanUse) is int tributeSetup)
                return tributeSetup;

            if (DuelTactics.ChooseArchfiendEndPhaseUpgrade(session, prompt) is int upgrade &&
                CanUseMainAction(session, prompt, planLinks, 1, prompt.spSummonable[upgrade]))
                return (upgrade << 16) | 1;

            var own = session.Players[prompt.playerId];
            // These Malefic monsters can appear in the summon menu with no Field Spell,
            // but they destroy themselves on arrival. Prepare the field before simulating the summon.
            bool needsMaleficField = session.Players.All(player =>
                    player.szone[YgoConstants.FIELD_ZONE_SEQUENCE]?.IsFaceUp != true) &&
                prompt.spSummonable.Any(item => item.controller == prompt.playerId &&
                    item.location == YgoConstants.LOCATION_HAND &&
                    item.code is 598988 or 1710476 or 9433350 or 36521459 or 55343236);
            bool exposedOpening = session.TurnNumber <= 2 && own.lp > 1000 && own.mzone.All(card => card == null) &&
                prompt.summonable.Any(card => (CardDatabase.Get(card.code)?.atk ?? 0) <
                    DuelTactics.StrongestAttacker(session.Players[1 - prompt.playerId]));
            bool canSpendHandtrap = session.TurnNumber <= 2 && prompt.summonable.Any(card => ComboSearch.IsHandDisruption(card.code));
            bool usableRitualDraw = canSpendHandtrap &&
                CardDatabase.Get(session.GetObservedOwnDeckTop(prompt.playerId)) is { IsSpell: true } top &&
                (top.type & YgoConstants.TYPE_RITUAL) != 0 &&
                own.hand.Any(card => (card.type & YgoConstants.TYPE_RITUAL) != 0 && (card.type & YgoConstants.TYPE_MONSTER) != 0) &&
                own.mzone.All(card => card == null || card.code == SignatureTurnPlan.MagiciansSouls) &&
                own.szone.All(card => card == null || card is { code: 47222536, IsFaceUp: true });
            int best = -1, priority = 0;
            for (int i = 0; i < prompt.activatable.Count; i++)
            {
                var item = prompt.activatable[i];
                bool drawRitual = usableRitualDraw && item.location == YgoConstants.LOCATION_MZONE &&
                    item.code == SignatureTurnPlan.MagiciansSouls &&
                    item.description == (((ulong)SignatureTurnPlan.MagiciansSouls << 20) | 1);
                bool sigmaBeforeLink = planLinks && item.code == LinkTurnPlan.MathmechSigma && item.location == YgoConstants.LOCATION_GRAVE;
                if (item.controller != prompt.playerId || (!drawRitual && !sigmaBeforeLink &&
                    item.location is not (YgoConstants.LOCATION_HAND or YgoConstants.LOCATION_SZONE)))
                    continue;
                int value = item.code switch
                {
                    DuelTactics.LightningStorm when DuelTactics.ShouldLeadWithLightningStorm(session, prompt) => 5,
                    PotOfGreed when own.deckCount >= 2 => 4,
                    GracefulCharity when own.deckCount >= 3 => 3,
                    MaleficTerritory when needsMaleficField &&
                        session.HasCardInDeck(prompt.playerId, card => card.code == MaleficWorld) => 3,
                    MaleficWorld when needsMaleficField => 2,
                    Terraforming when needsMaleficField => 1,
                    SignatureTurnPlan.MagiciansSouls when drawRitual => 2,
                    LinkTurnPlan.CynetCodec when session.TurnNumber <= 2 && planLinks => 2,
                    LinkTurnPlan.MathmechSigma when item.location == YgoConstants.LOCATION_GRAVE &&
                        prompt.spSummonable.Any(summon => summon.location == YgoConstants.LOCATION_EXTRA &&
                            LinkComboPolicy.Rank(summon.code) > 0) => 2,
                    _ when CardDatabase.Get(item.code) is { IsSpell: true } ritual &&
                        (ritual.type & YgoConstants.TYPE_RITUAL) != 0 => 2,
                    // See the result of the search before committing a vulnerable D/D to a Normal Summon or Set.
                    _ when exposedOpening && DddTurnPlan.IsContractSearch(item) => 2,
                    AHeroLives when session.TurnNumber == 1 && own.lp >= 4000 => 2,
                    Faris when session.TurnNumber <= 2 && own.hand.Any(card => card.code is ShadowMist or Malicious) => 2,
                    Scheiren when session.TurnNumber <= 2 && own.deckCount >= 3 &&
                        own.hand.Any(card => card.code is 74078255 or 73956664 or 37961969) => 2,
                    Tuning when session.TurnNumber <= 2 && prompt.summonable.Count != 0 => 1,
                    _ when DuelDeckStrategy.CanRevealAnkhForSummon(own, item) => 2,
                    _ => 0,
                };
                if (value <= priority || !CanUseMainAction(session, prompt, planLinks, 5, item)) continue;
                best = i;
                priority = value;
            }
            if (best >= 0) return (best << 16) | 5;
            if (DddTurnPlan.ChooseScalesAgainstBackrow(session, prompt, CanUse) is int scales)
                return scales;
            if (DddTurnPlan.ChooseEarlyPendulumRecovery(session, prompt,
                (command, item) => CanUseMainAction(session, prompt, planLinks, command, item)) is int pendulum)
                return pendulum;
            if (DuelDeckStrategy.For(session, prompt.playerId) == DuelDeckStyle.Resource &&
                SignatureTurnPlan.ChooseResourceOpening(session, prompt,
                    (command, item) => CanUseMainAction(session, prompt, planLinks, command, item)) is int resource)
                return resource;
            if (session.TurnNumber <= 2 && !DddTurnPlan.IsDddDeck(own) &&
                DuelDeckStrategy.For(session, prompt.playerId) == DuelDeckStyle.Development)
                return PendulumTurnPlan.ChooseIdle(session, prompt,
                    (command, item) => CanUseMainAction(session, prompt, planLinks, command, item));
            return null;
        }

        private byte[] FinishMainPhase(DuelSession s, DuelPrompt p, bool canBattle, bool preserveHand)
        {
            // Prepare defenders for battle. Smart AI considers defensive changes when it ends its turn.
            if (p.repositionable.Count > 0 && s.CurrentPhase == YgoConstants.PHASE_MAIN1)
            {
                for (int i = 0; i < p.repositionable.Count; i++)
                {
                    var rep = p.repositionable[i];
                    if (_repositionedSeqs.Contains(rep.sequence)) continue;
                    var live = s.Players[p.playerId].mzone[rep.sequence];
                    if (live == null) continue;
                    int oppMax = MaxOpponentAtk(s, p.playerId);
                    if (live.IsDefense && live.attack >= oppMax && live.attack >= 1400 && p.canBp &&
                        !DuelCombat.GivesForcedYubelHeal(live, s.Players[1 - p.playerId]) &&
                        !DuelCombat.HasCompulsoryReflectionLethal(s, p.playerId, live.attack))
                        return EncodeIdleAction(s, p, 2, i);
                    if (!UsesPositioningRules && !live.IsDefense && live.attack < oppMax && live.defense > live.attack + 400)
                        return EncodeIdleAction(s, p, 2, i);
                }
            }

            if (canBattle) return StartBattle(s, p);

            // 6. Monster Set only if no Normal Summon was possible & monster has solid DEF
            if (p.mSetable.Count > 0 && CountOwnMonsters(s, p.playerId) == 0 &&
                (_comboProjection || Difficulty != AIDifficulty.Master || !UsesTacticalRules || !DuelTactics.OpenFieldInDanger(s, p)) &&
                (!preserveHand || MaxOpponentAtk(s, p.playerId) >= s.Players[p.playerId].lp))
            {
                int bestIdx = -1;
                int bestDef = -1;
                for (int i = 0; i < p.mSetable.Count; i++)
                {
                    if (UsesTacticalRules && !DuelDeckStrategy.CanFillMainMonsterZone(s, p, p.mSetable[i], setting: true)) continue;
                    if (UsesTacticalRules && Difficulty == AIDifficulty.Master && !_comboProjection &&
                        DuelTactics.ShouldKeepDefenderInHand(p.mSetable[i].code)) continue;
                    if (UsesTacticalRules && DuelDeckStrategy.IsExodiaPiece(p.mSetable[i].code) &&
                        MaxOpponentAtk(s, p.playerId) < s.Players[p.playerId].lp) continue;
                    var ci = CardDatabase.Get(p.mSetable[i].code);
                    int df = ci != null ? ci.def : 0;
                    if (df > bestDef) { bestDef = df; bestIdx = i; }
                }
                if (bestIdx >= 0) return BitConverter.GetBytes((bestIdx << 16) | 3);
            }

            // 7. Set Spell/Trap cards cleanly (Traps/Quick-Plays) in S/T zones
            if (p.sSetable.Count > 0)
            {
                for (int i = 0; i < p.sSetable.Count; i++)
                {
                    var ci = CardDatabase.Get(p.sSetable[i].code);
                    if (ci != null && (ci.IsTrap || (ci.type & YgoConstants.TYPE_QUICKPLAY) != 0) &&
                        (!UsesTacticalRules || DuelDeckStrategy.CanSetBackrow(s, p.playerId, ci.code)))
                    {
                        return BitConverter.GetBytes((i << 16) | 4);
                    }
                }
            }

            if (p.canEp) return EndMainPhase(s, p);
            if (p.canBp) return StartBattle(s, p);
            return BitConverter.GetBytes(7);
        }

        private byte[] EndMainPhase(DuelSession session, DuelPrompt prompt, bool allowStabilization = true)
        {
            if (UsesTacticalRules && !_comboProjection && prompt.canBp &&
                DuelCombat.CanCloseBattleFromMain(session, prompt.playerId))
                return BitConverter.GetBytes(6);

            // Apply end-of-turn positioning after the live AI has committed to ending the Main Phase.
            if (UsesPositioningRules &&
                DuelTactics.ChooseDefensiveReposition(session, prompt) is int index)
                return EncodeIdleAction(session, prompt, 2, index);

            if (allowStabilization && UsesTacticalRules && Difficulty == AIDifficulty.Master && !_comboProjection &&
                _actionsThisTurn < 48 && SignatureTurnPlan.ChooseAbyssBeforeEnd(session, prompt,
                    item => CanUseMainAction(session, prompt, PlanLinks(session, prompt), 1, item, projected: true)) is int abyss)
            {
                _comboSearch?.ClearPreparedLine();
                return EncodeIdleAction(session, prompt, 1, abyss);
            }
            if (allowStabilization && UsesTacticalRules && Difficulty == AIDifficulty.Master && !_comboProjection &&
                DddTurnPlan.ChooseMachinexBeforeEnd(session, prompt,
                    item => CanUseMainAction(session, prompt, PlanLinks(session, prompt), 1, item, projected: true)) is int machinex)
            {
                _comboSearch?.ClearPreparedLine();
                return EncodeIdleAction(session, prompt, 1, machinex);
            }
            if (allowStabilization && !_comboProjection && UsesTacticalRules && Difficulty == AIDifficulty.Master &&
                _actionsThisTurn < 48 && DuelTactics.ChooseEmptyFieldPlay(session, prompt,
                    (command, item) => CanUseMainAction(session, prompt, PlanLinks(session, prompt), command, item),
                    continuousOnly: _usedLearnedRecovery) is int comeback)
            {
                // A continuous spell first enters the field, then issues a separate once-per-turn command.
                _usedLearnedRecovery = true;
                _comboSearch?.ClearPreparedLine();
                return EncodeIdleAction(session, prompt, 5, comeback >> 16);
            }
            if (allowStabilization && !_comboProjection && UsesTacticalRules && Difficulty == AIDifficulty.Master &&
                _actionsThisTurn < 48 && DuelTactics.ChooseEmergencySet(session, prompt,
                    (command, item) => CanUseMainAction(session, prompt, PlanLinks(session, prompt), command, item)) is int defender)
            {
                _comboSearch?.ClearPreparedLine();
                return EncodeIdleAction(session, prompt, 3, defender);
            }
            if (allowStabilization && !_comboProjection && Difficulty == AIDifficulty.Master && !_usedLearnedRecovery &&
                _actionsThisTurn < 48)
            {
                bool CanUse(int command, SelectableCardItem item) =>
                    CanUseMainAction(session, prompt, PlanLinks(session, prompt), command, item);
                int? action = _policy?.ChooseLearnedRecovery(session, prompt, CanUse);
                if (UsesTacticalRules) action ??= DuelTactics.ChooseOpeningRefill(session, prompt, CanUse);
                if (action is int restart)
                {
                    _usedLearnedRecovery = true;
                    _comboSearch?.ClearPreparedLine();
                    return EncodeIdleAction(session, prompt, restart & 0xffff, restart >> 16);
                }
            }
            if (allowStabilization && !_comboProjection && UsesTacticalRules && Difficulty == AIDifficulty.Master &&
                _actionsThisTurn < 48 && DuelTactics.ChooseCoverSet(session, prompt,
                    (command, item) => CanUseMainAction(session, prompt, PlanLinks(session, prompt), command, item)) is int cover)
            {
                _comboSearch?.ClearPreparedLine();
                return EncodeIdleAction(session, prompt, 3, cover);
            }
            return BitConverter.GetBytes(7);
        }

        private byte[] StartBattle(DuelSession session, DuelPrompt prompt)
        {
            if (UsesTacticalRules && prompt.canEp &&
                DuelCombat.ForcesReflectorTargets(session.Players[1 - prompt.playerId]) &&
                !HasWorthwhileAttack(session, prompt.playerId))
                return EndMainPhase(session, prompt);
            // An attacker cannot change its position after battle. Close a threatened lethal lane first.
            if (UsesPositioningRules && DuelTactics.ChooseDefensiveReposition(session, prompt, beforeBattle: true) is int defender)
                return EncodeIdleAction(session, prompt, 2, defender);
            return BitConverter.GetBytes(6);
        }

        private byte[] UsePlannedMainAction(DuelSession session, DuelPrompt prompt, int action, Func<int, SelectableCardItem, bool> canUse)
        {
            if (action == 6 && prompt.canBp) return StartBattle(session, prompt);
            if (action == 7 && prompt.canEp) return EndMainPhase(session, prompt);
            int command = action & 0xffff;
            int index = action >> 16;
            var options = command switch
            {
                0 => prompt.summonable,
                1 => prompt.spSummonable,
                2 => prompt.repositionable,
                3 => prompt.mSetable,
                4 => prompt.sSetable,
                5 => prompt.activatable,
                _ => null,
            };
            if (options == null || index < 0 || index >= options.Count || !canUse(command, options[index])) return null;
            if (command == 5 && UsesTacticalRules && Difficulty == AIDifficulty.Master && !_comboProjection &&
                _comboSearch?.HasVerifiedWin != true && !SignatureTurnPlan.CanBoostRainbowDark(session, prompt, options[index]))
            {
                _comboSearch?.ClearPreparedLine();
                return null;
            }
            if (command == 0 && Difficulty == AIDifficulty.Master && UsesTacticalRules &&
                _comboSearch is { ClearsBattleLethal: false } && DuelTactics.NeedsTributeBattleCheck(session, prompt, options[index]))
            {
                _comboSearch.ClearPreparedLine();
                return null;
            }
            if (command == 0 && UsesTacticalRules && _comboSearch is { ClearsBattleLethal: false } &&
                DuelTactics.ChooseDefensiveSet(session, prompt, options[index], followupUnproven: true, lethalOnly: true) is int defender &&
                canUse(3, prompt.mSetable[defender]))
                return EncodeIdleAction(session, prompt, 3, defender);
            return EncodeIdleAction(session, prompt, command, index,
                preservePlannedAction: _comboProjection || _comboSearch?.HasVerifiedWin == true);
        }

        private int? ChooseRuleMainAction(DuelSession session, DuelPrompt prompt, bool preserveBoard,
            Func<int, SelectableCardItem, bool> canUse)
        {
            int? bestChoice = null;
            int bestScore = int.MinValue;

            void Consider(List<SelectableCardItem> items, int command)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    if (!canUse(command, item) || (command == 1 && preserveBoard && item.location == YgoConstants.LOCATION_EXTRA))
                        continue;
                    var card = CardDatabase.Get(item.code);
                    int score = command switch
                    {
                        1 => (card?.atk ?? 1500) + (card?.IsExtra == true ? 1200 : 400),
                        5 => 500 + (card?.IsMonster == true ? 900 : card?.IsSpell == true ? 800 : card?.IsTrap == true ? 450 : 0) +
                            (card?.IsPendulum == true && item.location == YgoConstants.LOCATION_HAND ? 300 : 0),
                        _ => (card?.atk ?? 1000) + (card?.IsMonster == true && (card.type & YgoConstants.TYPE_EFFECT) != 0 ? 400 : 0),
                    };
                    if (score < bestScore) continue;
                    // The shipped model delegates main-phase scoring to these rules. Only break
                    // ties inside the already selected command and keep the first preferred option.
                    if (score == bestScore && (Difficulty != AIDifficulty.Master || bestChoice == null ||
                        !DuelistPlan.Prefers(session, prompt.playerId, item.code) ||
                        DuelistPlan.Prefers(session, prompt.playerId, items[bestChoice.Value >> 16].code))) continue;
                    bestScore = score;
                    bestChoice = (i << 16) | command;
                }
            }

            if (prompt.spSummonable.Count > 0 && CountOwnMonsters(session, prompt.playerId) < 5)
                Consider(prompt.spSummonable, 1);
            if (!bestChoice.HasValue) Consider(prompt.activatable, 5);
            if (!bestChoice.HasValue) Consider(prompt.summonable, 0);
            return bestChoice;
        }

        private static int? ChoosePlannedIdle(DuelSession session, DuelPrompt prompt, Func<int, SelectableCardItem, bool> canUse)
        {
            return DddTurnPlan.ChooseIdle(session, prompt, canUse)
                ?? LinkTurnPlan.ChooseIdle(session, prompt, canUse)
                ?? SynchroTurnPlan.ChooseIdle(session, prompt, canUse)
                ?? FusionXyzTurnPlan.ChooseIdle(session, prompt, canUse)
                ?? SignatureTurnPlan.ChooseIdle(session, prompt, canUse)
                ?? PendulumTurnPlan.ChooseIdle(session, prompt, canUse);
        }

        private bool CanActivate(DuelSession session, DuelPrompt prompt, SelectableCardItem item, bool projected = false) =>
            DuelAiPolicy.CanActivateRitual(session.Players[prompt.playerId], item) &&
            (!UsesTacticalRules ||
                (Difficulty != AIDifficulty.Master || SignatureTurnPlan.CanBoostRainbowDark(session, prompt, item, projected || _comboProjection) &&
                    SignatureTurnPlan.CanSearchAdvancedDark(session, prompt, item) &&
                    SignatureTurnPlan.CanUseBridgeSearch(session.Players[prompt.playerId], prompt, item)) &&
                (!DuelAiPolicy.IsDrytronReleaseEffect(item.code) ||
                    DuelAiPolicy.CanSpendForDrytron(session.Players[prompt.playerId], item)) &&
                (item.code != DuelTactics.Accesscode || item.description != (((ulong)DuelTactics.Accesscode << 20) | 1) ||
                    CanPayForAccesscode(session.Players[prompt.playerId]))) &&
            SynchroTurnPlan.CanActivate(session, prompt, item) && (UsesTacticalRules
                ? DuelTactics.CanActivate(session, prompt, item) &&
                    (Difficulty != AIDifficulty.Master || DuelTactics.CanSpendBattleTrick(session, prompt, item) &&
                        DuelTactics.CanSpendMasterInterruption(session, prompt, item, projected))
                : !DuelTactics.IsTemporaryFieldNegation(item) || DuelTactics.CanSpendFieldNegation(session, prompt, item));

        private bool CanPayForAccesscode(PlayerFieldSnapshot own) => own.grave.Concat(own.mzone.Where(card =>
                card is { IsFaceUp: true } && !DuelTactics.IsEstablishedFieldAce(card)))
            .Any(card => CardDatabase.Get(card.code) is { IsLink: true } link &&
                (_accesscodeSpentAttributes & link.attr) == 0);

        private bool CanPlayFieldSpell(DuelSession session, DuelPrompt prompt, SelectableCardItem item)
        {
            if (item.location != YgoConstants.LOCATION_HAND || item.controller != prompt.playerId ||
                CardDatabase.Get(item.code) is not CardInfo incoming || (incoming.type & YgoConstants.TYPE_FIELD) == 0)
                return true;

            var own = session.Players[prompt.playerId];
            var current = own.szone[YgoConstants.FIELD_ZONE_SEQUENCE];
            // Replacement removes the old field before the new one is face-up. Do not trigger
            // self-destruction, even when the old field is negated or the monster has a Union equip.
            if (current?.IsFaceUp == true)
            {
                var other = session.Players[1 - prompt.playerId].szone[YgoConstants.FIELD_ZONE_SEQUENCE];
                foreach (var monster in own.mzone)
                {
                    if (monster is not { IsFaceUp: true, effectsDisabled: false }) continue;
                    // Paradox Dragon needs Malefic World specifically, even with a second Field Spell.
                    if (monster.code == 8310162 && current.code == MaleficWorld &&
                        other is not { IsFaceUp: true, code: MaleficWorld }) return false;
                    if (other?.IsFaceUp != true && monster.code is
                        598988 or 1710476 or 9433350 or 36521459 or 37115575 or 55343236 or
                        10875327 or 15187079 or 33537328 or 41181774 or 46263076 or 69931927 or 79798060)
                        return false;
                }
            }
            if (current == null || current.effectsDisabled) return true;

            // Flip a set field or use an available effect of the existing field before replacing it.
            if (prompt.activatable.Any(effect => effect.controller == prompt.playerId &&
                YgoConstants.IsFieldZone(effect.location, effect.sequence) &&
                CanUseIdleAction(session, 5, effect))) return false;

            if (!current.IsFaceUp) return true;
            var existing = CardDatabase.Get(current.code);
            uint code = CardDatabase.GetArchetypeCollectionKey(incoming);
            uint currentCode = existing == null ? current.code : CardDatabase.GetArchetypeCollectionKey(existing);
            return code != currentCode || CanGainFromFieldReactivation(session, prompt, code);
        }

        private static bool CanGainFromFieldReactivation(DuelSession session, DuelPrompt prompt, uint code)
        {
            byte player = prompt.playerId;
            return code switch
            {
                // Keep Light Stage in play when it can be holding a set card inactive.
                TrickstarLightStage => !session.Players[1 - player].szone.Take(YgoConstants.FIELD_ZONE_SEQUENCE)
                    .Any(card => card is { IsFaceUp: false }) &&
                    session.HasCardInDeck(player, card => IsMonsterInSet(card, TrickstarSet)),
                PrimevalPlanetPerlereino => session.HasCardInDeck(player,
                    card => card.code == VisasStarfrost || IsMonsterInSet(card, TearlamentsSet)),
                TheHiddenCity => session.HasCardInDeck(player, card => IsMonsterInSet(card, SubterrorSet)),
                UnionHangar => session.HasCardInDeck(player, card => (card.type & YgoConstants.TYPE_UNION) != 0 &&
                    card.race == YgoConstants.RACE_MACHINE && card.attr == YgoConstants.ATTRIBUTE_LIGHT),
                AromaGarden => CanFinishWithAromaGarden(session, prompt),
                _ => false,
            };
        }

        private static bool CanFinishWithAromaGarden(DuelSession session, DuelPrompt prompt)
        {
            var own = session.Players[prompt.playerId];
            var rival = session.Players[1 - prompt.playerId];
            if (!prompt.canBp || rival.mzone.Any(card => card != null)) return false;

            var faceUp = own.mzone.Where(card => card?.IsFaceUp == true).ToArray();
            if (!faceUp.Any(card => CardDatabase.Get(card.code) is CardInfo info && IsMonsterInSet(info, AromaSet)))
                return false;

            var attackers = faceUp.Where(card => card.IsAttack).ToArray();
            int damage = attackers.Sum(card => Math.Max(0, card.attack));
            return damage < rival.lp && damage + 500 * attackers.Length >= rival.lp;
        }

        private static bool IsMonsterInSet(CardInfo card, ushort setcode) =>
            card.IsMonster && CardDatabase.ExtractSetcodes(card.setcode).Any(code => (code & 0xfff) == setcode);

        private static string IdleActionKey(DuelSession session, int command, SelectableCardItem item)
        {
            if (command == 1) return $"sp:{item.code}";
            if (YgoConstants.IsFieldZone(item.location, item.sequence) ||
                (item.location == YgoConstants.LOCATION_HAND && CardDatabase.Get(item.code) is CardInfo card &&
                    (card.type & YgoConstants.TYPE_FIELD) != 0))
            {
                // A replacement can have its own effect, and a second hand copy can move into the first copy's slot.
                int version = session.Players[item.controller].FieldZoneVersion;
                return $"field:{item.controller}:{version}:{item.code}:{item.description}:{item.location}:{item.sequence}";
            }
            return $"act:{item.code}:{item.description}:{item.location}:{item.sequence}";
        }

        private bool CanUseIdleAction(DuelSession session, int command, SelectableCardItem item) =>
            (command != 1 && command != 5) ||
            !_effectCounts.TryGetValue(IdleActionKey(session, command, item), out int count) || count < (command == 1 ? 2 : 1);

        private byte[] EncodeIdleAction(DuelSession session, DuelPrompt prompt, int command, int index, bool preservePlannedAction = false)
        {
            if (command == 5 && UsesTacticalRules && !preservePlannedAction &&
                DuelDeckStrategy.ChooseShieldBeforeMillenniumPayment(session, prompt, prompt.activatable[index]) is int shield &&
                CanUseMainAction(session, prompt, PlanLinks(session, prompt), 5, prompt.activatable[shield]))
            {
                _comboSearch?.ClearPreparedLine();
                index = shield;
            }
            if (command == 2) _repositionedSeqs.Add(prompt.repositionable[index].sequence);
            if (command == 1 || command == 5)
            {
                var item = command == 1 ? prompt.spSummonable[index] : prompt.activatable[index];
                if (command == 5 && UsesTacticalRules)
                {
                    _lastAnnouncedEffect = item.code;
                    _zeroMachinexEntitiesFollowup = DddTurnPlan.HasZeroMachinexEntitiesFollowup(session, prompt, item);
                }
                if (UsesTacticalRules && (_linkDeck == true || UsesComboPlanning) && command == 1 &&
                    item.location == YgoConstants.LOCATION_EXTRA && LinkComboPolicy.Rank(item.code) > 0)
                    _linkSummon = item.code;
                BumpKey(IdleActionKey(session, command, item));
            }
            return BitConverter.GetBytes((index << 16) | command);
        }

        private static string BattleEffectKey(SelectableCardItem item) => $"bpact:{item.code}:{item.description}:{item.sequence}";

        private int NextBattleEffect(DuelSession duel, DuelPrompt prompt, bool requiresProjection = false) =>
            prompt.activatable.FindIndex(item => CanActivate(duel, prompt, item) && !_effectCounts.ContainsKey(BattleEffectKey(item)) &&
                requiresProjection == (UsesTacticalRules && Difficulty == AIDifficulty.Master &&
                    DuelAiPolicy.NeedsAceFusionProjection(duel.Players[prompt.playerId], item)));

        private byte[] BuildBattleCmd(DuelSession s, DuelPrompt p, bool fallback)
        {
            _battleActions++;
            uint previousAttacker = _attackerSequence;
            _attackerSequence = uint.MaxValue;
            _plannedAttackTargetSequence = uint.MaxValue;
            bool canLeaveBattle = p.canM2 || p.canEp;
            if (canLeaveBattle && (fallback || _battleActions > 25))
                return BitConverter.GetBytes(p.canM2 ? 2 : 3);
            bool prepared = ReferenceEquals(_preparedBattlePrompt, p);
            if (UsesTacticalRules && !fallback && (prepared ? _preparedBattleLethal :
                DuelCombat.FindLethal(s, p, _comboProjection ? uint.MaxValue : previousAttacker)) is { } lethal)
            {
                int attacker = lethal.Attacker;
                if (_comboSearch != null && !_checkedDirectAttackOrder && lethal.Target == null &&
                    (prepared ? _verifiedDirectAttacker :
                        _skipSpeculation ? null : DuelCombat.VerifyDirectAttackOrder(s, p, attacker, this)) is int verified)
                {
                    _checkedDirectAttackOrder = true;
                    attacker = verified;
                }
                _attackerSequence = p.attackable[attacker].sequence;
                _plannedAttackTargetSequence = lethal.Target ?? uint.MaxValue;
                return BitConverter.GetBytes((attacker << 16) | 1);
            }
            int effect = prepared && _verifiedBattleEffect >= 0 ? _verifiedBattleEffect : NextBattleEffect(s, p);
            if (effect < 0 && !prepared && !_skipSpeculation && _comboSearch != null &&
                NextBattleEffect(s, p, requiresProjection: true) is int investment && investment >= 0 &&
                DuelCombat.VerifyBattleEffectUpgrade(s, p, investment, this, () => false).Any(verified => verified))
                effect = investment;
            if (effect >= 0)
            {
                BumpKey(BattleEffectKey(p.activatable[effect]));
                _attackerSequence = previousAttacker;
                return BitConverter.GetBytes(effect << 16);
            }

            if (UsesTacticalRules)
            {
                int index = DuelCombat.ChooseAttacker(s, p, !canLeaveBattle);
                if (index < 0) return BitConverter.GetBytes(p.canM2 ? 2 : 3);
                if ((_comboProjection || _comboSearch != null) &&
                    DuelCombat.AllocateExtraBattleRemoval(s, p, index, previousAttacker) is { } allocation &&
                    // For the existing attacker, the target prompt can reject the alternative without changing the attack.
                    (_comboProjection || allocation.Attacker == index ||
                        (prepared ? _verifiedBattleTarget : !_skipSpeculation &&
                            DuelCombat.VerifyAllocatedTarget(s, p, allocation.Attacker, allocation.Target))))
                {
                    index = allocation.Attacker;
                    _plannedAttackTargetSequence = allocation.Target;
                }
                _attackerSequence = p.attackable[index].sequence;
                return BitConverter.GetBytes((index << 16) | 1);
            }

            if (p.attackable.Count > 0)
            {
                int opp = 1 - p.playerId;
                var oppMonsters = s.Players[opp].mzone.Where(m => m != null).ToList();

                // Pick attacker with guaranteed direct attack or favorable battle
                // A mandatory attacker still has to attack when no matchup is favorable.
                int bestIdx = canLeaveBattle ? -1 : 0;
                int bestGain = -1;

                for (int i = 0; i < p.attackable.Count; i++)
                {
                    var atkItem = p.attackable[i];
                    var live = s.Players[p.playerId].mzone[atkItem.sequence];
                    int myAtk = live != null ? live.attack : (CardDatabase.Get(atkItem.code)?.atk ?? 0);

                    if (atkItem.directAttackable)
                    {
                        int gain = myAtk + 500;
                        if (gain > bestGain)
                        {
                            bestGain = gain;
                            bestIdx = i;
                        }
                        continue;
                    }

                    foreach (var om in oppMonsters)
                    {
                        if (!om.IsFaceUp)
                        {
                            // Attack face-down conservatively with >= 1400 ATK or in Smart mode >= 1500
                            if (myAtk >= 1400)
                            {
                                int gain = myAtk - 800;
                                if (gain > bestGain) { bestGain = gain; bestIdx = i; }
                            }
                        }
                        else if (om.IsDefense)
                        {
                            if (myAtk > om.defense)
                            {
                                int gain = 600 + om.defense / 4;
                                if (gain > bestGain) { bestGain = gain; bestIdx = i; }
                            }
                        }
                        else
                        {
                            if (myAtk > om.attack)
                            {
                                int gain = (myAtk - om.attack) + 1200;
                                if (gain > bestGain) { bestGain = gain; bestIdx = i; }
                            }
                            else if (myAtk == om.attack && myAtk >= 1800 && CountOwnMonsters(s, p.playerId) > oppMonsters.Count)
                            {
                                int gain = 200;
                                if (gain > bestGain) { bestGain = gain; bestIdx = i; }
                            }
                        }
                    }
                }

                if (bestIdx >= 0)
                {
                    _attackerSequence = p.attackable[bestIdx].sequence;
                    return BitConverter.GetBytes((bestIdx << 16) | 1);
                }
            }

            return BitConverter.GetBytes(p.canM2 ? 2 : 3);
        }

        private int PickChain(DuelSession s, DuelPrompt p, bool fallback)
        {
            if (p.candidates.Count == 0) return -1;
            if (fallback) return p.forced ? 0 : -1;
            string ChainKey(SelectableCardItem effect) =>
                Difficulty == AIDifficulty.Master && DuelTactics.IsSarcophagusBattle(effect)
                    ? $"sarcophagus:{s.TurnNumber}:{effect.sequence}"
                    : $"ch:{s.TurnNumber}:{effect.code}:{effect.description}:{s.CurrentChain.Count}";
            if (p.IsTriggerChain && UsesTacticalRules)
            {
                int trigger = -1, value = int.MinValue;
                for (int i = 0; i < p.candidates.Count; i++)
                {
                    var choice = p.candidates[i];
                    if (!p.forced && (_effectCounts.ContainsKey(ChainKey(choice)) || !CanActivate(s, p, choice))) continue;
                    int priority = DuelTactics.ChainProtectionPriority(choice);
                    if (priority <= value) continue;
                    trigger = i;
                    value = priority;
                }
                if (trigger >= 0) BumpKey(ChainKey(p.candidates[trigger]));
                return trigger;
            }
            if (p.forced) return 0;
            if (_actionsThisTurn > 48 && !p.candidates.Any(card => card.isTriggeredEffect)) return -1;

            // Avoid chaining a fast/quick effect to our own card if opponent hasn't responded,
            // UNLESS this is a simultaneous trigger chain (SEGOC: speCount == 0x7f, e.g. Tearlaments GY triggers).
            bool ownLastLink = !p.IsTriggerChain && s.CurrentChain.Count > 0 && s.CurrentChain[^1].triggerPlayer == p.playerId;
            if (ownLastLink && !p.candidates.Any(card => card.isTriggeredEffect))
                return -1;

            if (UsesTacticalRules)
            {
                int winged = p.candidates.FindIndex(card => (!ownLastLink || card.isTriggeredEffect) &&
                    DuelTactics.ChooseWingedKuribohTiming(s, p, card) == true &&
                    !_effectCounts.ContainsKey(ChainKey(card)));
                if (winged >= 0)
                {
                    BumpKey(ChainKey(p.candidates[winged]));
                    return winged;
                }
            }
            if (UsesTacticalRules && !p.IsTriggerChain &&
                s.CurrentChain.LastOrDefault() is { negated: false, triggerLoc: YgoConstants.LOCATION_MZONE } opposing &&
                opposing.triggerPlayer != p.playerId)
            {
                var field = s.Players[opposing.triggerPlayer].mzone;
                const uint ashBlossom = 14558127;
                // Ash answers the Deck effect even after the monster leaves the field as a cost.
                var source = opposing.triggerSeq < field.Length ? field[opposing.triggerSeq] : null;
                if (source?.IsFaceUp != true || source.code != opposing.code)
                {
                    int ash = p.candidates.FindIndex(card => card.code == ashBlossom &&
                        !_effectCounts.ContainsKey(ChainKey(card)) && CanActivate(s, p, card));
                    if (ash >= 0)
                    {
                        BumpKey(ChainKey(p.candidates[ash]));
                        return ash;
                    }
                }
            }

            var policy = UsesTrainedPolicy ? _policy.ForStyle(DuelDeckStrategy.For(s, p.playerId)) : null;
            bool compareNegations = Difficulty == AIDifficulty.Master && policy?.UsesChains == true &&
                !p.IsTriggerChain && !ownLastLink && s.CurrentChain.Count > 0 &&
                p.candidates.Count(c => !c.isTriggeredEffect && DuelTactics.IsResponseNegate(c.code)) > 1;
            if (!compareNegations && !p.IsTriggerChain && !ownLastLink && s.CurrentChain.Count > 0)
            {
                int negater = p.candidates.FindIndex(card => DuelTactics.IsTemporaryFieldNegation(card) &&
                    !_effectCounts.ContainsKey(ChainKey(card)) && CanActivate(s, p, card));
                if (negater >= 0)
                {
                    BumpKey(ChainKey(p.candidates[negater]));
                    return negater;
                }
            }

            int preferred = -1;
            float bestPriority = 0;
            string preferredKey = null;
            for (int i = 0; i < p.candidates.Count; i++)
            {
                var c = p.candidates[i];
                if (ownLastLink && !c.isTriggeredEffect) continue;
                if (!CanActivate(s, p, c)) continue;
                if (IsOptionalFieldInvestment(c.code) && !CanApproveFieldInvestment(s, p, i, c.code)) continue;
                string key = ChainKey(c);
                if (_effectCounts.ContainsKey(key)) continue;
                if (policy?.UsesChains != true || p.IsTriggerChain || c.isTriggeredEffect)
                {
                    BumpKey(key);
                    return i;
                }

                float priority = policy.ChainPriority(s, p, c) + DuelTactics.ControlChainPriority(s, p, c) +
                    DuelTactics.ChokepointPriority(s, p, c);
                if (priority <= bestPriority) continue;
                bestPriority = priority;
                preferred = i;
                preferredKey = key;
            }
            if (preferredKey != null) BumpKey(preferredKey);
            return preferred;
        }

        private static byte[] SortSimultaneousTriggers(DuelPrompt prompt)
        {
            int count = prompt.candidates.Count;
            if (count < 2 || count > sbyte.MaxValue) return new byte[] { unchecked((byte)-1) };
            var order = Enumerable.Range(0, count).OrderByDescending(index =>
                DuelTactics.ChainProtectionPriority(prompt.candidates[index])).ToArray();
            var response = new byte[count];
            // The wire format maps each original candidate index to its new chain position.
            for (int i = 0; i < count; i++) response[order[i]] = (byte)i;
            return response;
        }

        private int DecideEffectYesNo(DuelSession s, DuelPrompt p)
        {
            if (p.IsDirectAttackChoice) return _plannedAttackTargetSequence == uint.MaxValue ? 1 : 0;
            if (UsesTacticalRules && !CanActivate(s, p, new SelectableCardItem
                {
                    code = p.promptCardCode, controller = p.playerId, location = p.promptLoc, sequence = p.promptSeq,
                    description = p.promptEffectDesc != 0 ? p.promptEffectDesc : p.promptDesc,
                    isTriggeredEffect = p.IsTriggerActivationConfirmation,
                })) return 0;
            string key = $"eyn:{s.TurnNumber}:{p.promptCardCode}:{p.promptDesc}";
            if (_effectCounts.TryGetValue(key, out int cnt) && cnt >= 3) return 0;
            BumpKey(key);
            return 1;
        }

        private byte[] BuildSelectCard(DuelSession s, DuelPrompt p)
        {
            if (UsesTacticalRules && p.IsAttackTargetSelection)
            {
                if (_plannedAttackTargetSequence != uint.MaxValue)
                {
                    int plannedTarget = p.candidates.FindIndex(card => card.controller == 1 - p.playerId &&
                        card.location == YgoConstants.LOCATION_MZONE && card.sequence == _plannedAttackTargetSequence);
                    if (plannedTarget >= 0) return PackIndexList(new[] { plannedTarget });
                }
                int target = DuelCombat.ChooseTarget(s, p, _attackerSequence);
                if (target >= 0) return PackIndexList(new[] { target });
            }

            ulong hint = UsesTacticalRules ? p.SelectionHint : s.LastHintMsg;
            if (UsesTacticalRules && Difficulty == AIDifficulty.Master &&
                DuelTactics.ChooseBattleTrickTarget(s, p) is int combatTarget && combatTarget >= 0)
                return PackIndexList(new[] { combatTarget });
            uint effect = SelectionEffect(s, p);
            if (UsesTacticalRules && DuelTactics.WindsCost(s, p, effect) is int plant)
                return PackIndexList(new[] { plant });
            if (UsesTacticalRules && Difficulty == AIDifficulty.Master &&
                (DuelistPlan.LimiterDiscard(s, p) ??
                 LinkComboPolicy.FirewallSearch(s, p, effect) ?? DuelistPlan.InsightChoice(s, p) ??
                 SignatureTurnPlan.ChooseCrystalMill(s, p, effect) ??
                 SignatureTurnPlan.ChooseCrystalSetup(s, p) ??
                 (_usedLearnedRecovery ? LinkComboPolicy.MiningChoice(s, p, effect) : null)) is int setup)
                return PackIndexList(new[] { setup });
            if (UsesTacticalRules && ChooseCyberDragonDuplicationCopies(s, p) is int[] duplicated)
                return PackIndexList(duplicated);
            if (UsesTacticalRules && effect == DuelTactics.MeklordAssembly && p.candidates.Count > 0 && p.min == 1 && p.max == 1)
            {
                var own = s.Players[p.playerId];
                var indices = Enumerable.Range(0, p.candidates.Count);
                if (hint == DuelTactics.Destroy && p.candidates.All(card => card.controller == p.playerId &&
                    card.location == YgoConstants.LOCATION_MZONE && card.sequence < own.mzone.Length))
                {
                    int target = indices.OrderByDescending(index => DuelTactics.MeklordDestructionPriority(
                        s, p.playerId, own.mzone[p.candidates[index].sequence], beforeDiscard: false))
                        .ThenByDescending(index => DuelTactics.SelectionPriority(s, p.playerId, p.candidates[index], hint))
                        .First();
                    return PackIndexList(new[] { target });
                }
                if (hint == DuelTactics.Discard && p.candidates.Any(card => DuelTactics.IsDestructionSummonedEmperor(card.code)))
                {
                    int discard = indices.OrderBy(index => DuelTactics.IsDestructionSummonedEmperor(p.candidates[index].code))
                        .ThenByDescending(index => DuelTactics.SelectionPriority(s, p.playerId, p.candidates[index], hint))
                        .First();
                    return PackIndexList(new[] { discard });
                }
            }
            if (UsesTacticalRules && effect == DuelTactics.RedEyesBurn && DuelTactics.ChooseRedEyesBurnTarget(s, p) is int burnTarget)
                return PackIndexList(new[] { burnTarget });
            if (UsesTacticalRules && effect == DuelTactics.AquaDolphin && DuelTactics.ChooseAquaDolphinTarget(s, p) is int dolphinTarget)
                return PackIndexList(new[] { dolphinTarget });
            if (_accesscodeBattleTurn == s.TurnNumber && effect == DuelTactics.Accesscode &&
                DuelCombat.ChooseAccesscodeBattleTarget(s, p) is int accesscodeTarget)
                return PackIndexList(new[] { accesscodeTarget });
            if (UsesTacticalRules && effect == DuelTactics.Accesscode && hint == DuelTactics.Banish &&
                p.min == 1 && p.max == 1 && p.candidates.Count != 0 && p.candidates.All(card => card.controller == p.playerId))
            {
                int cost = Enumerable.Range(0, p.candidates.Count)
                    .OrderByDescending(i => p.candidates[i].location == YgoConstants.LOCATION_GRAVE)
                    .ThenBy(i => p.candidates[i].code == DuelTactics.Accesscode)
                    .ThenBy(i => CardDatabase.Get(p.candidates[i].code)?.atk ?? 0).First();
                _accesscodeSpentAttributes |= CardDatabase.Get(p.candidates[cost].code)?.attr ?? 0;
                return PackIndexList(new[] { cost });
            }
            if (UsesTacticalRules && hint == DuelTactics.Banish && p.min == 1 && p.max == 1)
            {
                int graveTarget = DuelTactics.ChooseCalledByTarget(s, p);
                if (graveTarget < 0 && _lastAnnouncedEffect == DuelTactics.CalledBy && _calledByTarget != 0)
                    graveTarget = p.candidates.FindIndex(card => card.controller != p.playerId &&
                        card.location == YgoConstants.LOCATION_GRAVE && card.code == _calledByTarget);
                if (graveTarget >= 0) return PackIndexList(new[] { graveTarget });
            }
            if ((UsesTacticalRules || DuelAiPolicy.IsMachineAngelRitual(effect)) &&
                DuelAiPolicy.ChooseSummonTarget(s, p, effect) is int ace)
                return PackIndexList(new[] { ace });
            if (UsesTacticalRules && effect == DuelAiPolicy.Nasateiya && p.min == 1 && p.max == 1 &&
                p.candidates.Count > 1 && p.candidates.All(card => card.controller != p.playerId && card.location == YgoConstants.LOCATION_MZONE))
                return PackIndexList(new[] { Enumerable.Range(0, p.candidates.Count).OrderByDescending(index =>
                    DuelTactics.SelectionPriority(s, p.playerId, p.candidates[index], DuelTactics.Destroy)).First() });
            bool material = ShouldRankThemedMaterials(effect, hint);
            bool dropletCost = UsesTacticalRules && effect == DuelTactics.ForbiddenDroplet && hint == DuelTactics.SendToGrave &&
                p.candidates.All(card => card.controller == p.playerId);
            if (material || dropletCost)
            {
                if (p.min == 0 && p.cancelable) return BitConverter.GetBytes(-1);
                return PackIndexList(Enumerable.Range(0, p.candidates.Count).OrderByDescending(index =>
                    DuelTactics.SummonMaterialPriority(s, p.playerId, p.candidates[index], effect, hint))
                    .Take(Math.Max(1, (int)p.min)));
            }
            if (UsesTacticalRules && hint == DuelTactics.AddToHand)
            {
                int winged = DuelTactics.FindWingedKuribohSearch(s, p);
                if (winged >= 0) return PackIndexList(new[] { winged });
            }
            if (p.min == 1 && p.max == 1 && p.SelectionHint == DuelTactics.Negate)
            {
                if (effect == DuelTactics.BetrayalSilvia && s.TurnPlayer == p.playerId &&
                    s.CurrentPhase is >= YgoConstants.PHASE_BATTLE_START and <= YgoConstants.PHASE_BATTLE &&
                    DuelTactics.ChooseSilviaBattleTarget(s, p) is int battleTarget)
                    return PackIndexList(new[] { battleTarget });
                int target = DuelTactics.ChooseHandtrapTarget(s, p);
                if (target >= 0) return PackIndexList(new[] { target });
            }

            if (UsesTacticalRules && DuelTactics.ChooseResourceCard(s, p) is int resource)
                return PackIndexList(new[] { resource });

            if (UsesTacticalRules && Difficulty == AIDifficulty.Master &&
                SignatureTurnPlan.ChooseCrystalDiscards(s, p) is int[] crystalDiscards)
                return PackIndexList(crystalDiscards);
            if (UsesTacticalRules && SignatureTurnPlan.ChooseMonarchSetupCards(s, p) is int[] tributeSetup)
                return PackIndexList(tributeSetup);

            if (p.min == 1 && p.max == 1 &&
                ((_linkDeck == true ? LinkComboPolicy.ChooseSupport(s, p) : null) ??
                LinkComboPolicy.ChooseMaterial(s, p, _linkSummon, _linkDeck == true) ??
                DddTurnPlan.ChooseCard(s, p) ?? LinkTurnPlan.ChooseCard(s, p) ??
                SynchroTurnPlan.ChooseCard(s, p) ?? FusionXyzTurnPlan.ChooseCard(s, p) ??
                SignatureTurnPlan.ChooseCard(s, p)) is int planned)
                return PackIndexList(new[] { planned });

            if (UsesTacticalRules && p.min == 1 && p.max == 1 && hint == DuelTactics.AddToHand &&
                DuelDeckStrategy.For(s, p.playerId) == DuelDeckStyle.Lock)
            {
                int keyPiece = p.candidates.FindIndex(card => card.controller == p.playerId && DuelDeckStrategy.IsKeyPiece(card.code) &&
                    !s.Players[p.playerId].hand.Any(owned => owned.code == card.code));
                if (keyPiece >= 0) return PackIndexList(new[] { keyPiece });
            }
            if (hint == DuelTactics.Negate && p.min == 1 && p.max == 1 &&
                s.CurrentChain.LastOrDefault() is ChainLinkInfo opposingEffect && opposingEffect.triggerPlayer != p.playerId &&
                opposingEffect.triggerLoc == YgoConstants.LOCATION_MZONE)
            {
                int target = p.candidates.FindIndex(card => card.controller == opposingEffect.triggerPlayer &&
                    card.location == opposingEffect.triggerLoc && card.sequence == opposingEffect.triggerSeq &&
                    card.code == opposingEffect.code);
                if (target >= 0) return PackIndexList(new[] { target });
            }

            bool removalHint = UsesTacticalRules ? DuelTactics.IsRemoval(hint) : hint is 500 or 501 or 502 or 504 or DuelTactics.Negate;
            int opp = 1 - p.playerId;

            var ranked = p.candidates
                .Select((c, idx) => (idx, score: UsesTacticalRules
                    ? DuelTactics.SelectionPriority(s, p.playerId, c, hint) : ScoreSelectCandidate(c, p.playerId, opp, removalHint)))
                .OrderByDescending(x => x.score)
                .ToList();

            if (UsesTacticalRules && hint == DuelTactics.AddToHand && p.min == 1 && p.max == 1 && ranked.Count > 1 &&
                ChooseIdleRecovery(s, p, ranked[0].idx) is int recoveryPick)
                return PackIndexList(new[] { recoveryPick });

            int pickCount = (int)p.min;
            if (removalHint && p.max > p.min)
            {
                // Pick opponent targets up to p.max without touching own good cards
                int goodTargets = ranked.Count(r => r.score > 0);
                pickCount = Math.Max((int)p.min, Math.Min((int)p.max, goodTargets));
            }
            if (pickCount == 0 && p.cancelable && p.min == 0)
            {
                return BitConverter.GetBytes(-1);
            }
            pickCount = Math.Max(1, Math.Min(ranked.Count, pickCount));

            return PackIndexList(ranked.Take(pickCount).Select(x => x.idx));
        }

        private static int[] ChooseCyberDragonDuplicationCopies(DuelSession duel, DuelPrompt prompt)
        {
            const uint duplication = 63995093, cyberDragon = 70095154, nova = 58069384, infinity = 10443957;
            if (prompt.messageType != YgoConstants.MSG_SELECT_CARD || prompt.SelectionHint != 509 ||
                prompt.min != 1 || prompt.max != 2 || prompt.candidates.Count < 2 ||
                duel.SelectionChainLink is not { code: duplication, negated: false } source ||
                source.triggerPlayer != prompt.playerId || source.triggerLoc != YgoConstants.LOCATION_SZONE ||
                source.PublicTargets is not { Count: 1 } targets ||
                prompt.candidates.Any(card => card.controller != prompt.playerId ||
                    card.location != YgoConstants.LOCATION_DECK || card.code != cyberDragon)) return null;

            var target = targets[0];
            var own = duel.Players[prompt.playerId];
            if (target.Controller != prompt.playerId || target.Location != YgoConstants.LOCATION_MZONE || target.Sequence >= 5 ||
                own.mzone[target.Sequence] is not { IsFaceUp: true, effectsDisabled: false, attack: <= 500 } machine ||
                (machine.race & YgoConstants.RACE_MACHINE) == 0 ||
                own.mzone.Take(5).Count(card => card == null) < 2 ||
                !own.extra.Any(card => card.code == nova) || !own.extra.Any(card => card.code == infinity)) return null;

            // The native effect summons the group simultaneously, including under Maxx "C".
            // Two legal Level 5 copies complete Nova's material pair instead of stopping at one body.
            return new[] { 0, 1 };
        }

        private int? ChooseIdleRecovery(DuelSession duel, DuelPrompt prompt, int defaultPick)
        {
            if (_checkedIdleRecovery || _comboSearch == null || duel.TurnPlayer != prompt.playerId ||
                duel.CurrentPhase is not (YgoConstants.PHASE_MAIN1 or YgoConstants.PHASE_MAIN2) ||
                CardDatabase.Get(prompt.candidates[defaultPick].code)?.IsExtra != true)
                return null;

            int handPick = -1;
            int handValue = int.MinValue;
            for (int index = 0; index < prompt.candidates.Count; index++)
            {
                var item = prompt.candidates[index];
                if (item.controller != prompt.playerId ||
                    item.location is not (YgoConstants.LOCATION_GRAVE or YgoConstants.LOCATION_REMOVED) ||
                    (item.location == YgoConstants.LOCATION_REMOVED && (item.position & YgoConstants.POS_FACEUP) == 0) ||
                    CardDatabase.Get(item.code) is not CardInfo card)
                    return null;
                if (card.IsExtra) continue;
                int score = DuelTactics.SelectionPriority(duel, prompt.playerId, item, prompt.SelectionHint);
                if (score <= handValue) continue;
                handPick = index;
                handValue = score;
            }
            if (handPick < 0) return null;

            _checkedIdleRecovery = true;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            bool Expired() => clock.ElapsedMilliseconds >= IdleRecoveryBudgetMilliseconds;
            using var trial = duel.ReplayForPlanning(Expired);
            if (trial == null || Expired() || trial.ActivePrompt is not { } replay || replay.playerId != prompt.playerId ||
                replay.messageType != prompt.messageType || replay.SelectionHint != prompt.SelectionHint ||
                replay.min != prompt.min || replay.max != prompt.max || replay.cancelable != prompt.cancelable ||
                replay.candidates.Count != prompt.candidates.Count)
                return null;
            for (int index = 0; index < prompt.candidates.Count; index++)
            {
                var original = prompt.candidates[index];
                var copy = replay.candidates[index];
                if (original.code != copy.code || original.controller != copy.controller ||
                    original.location != copy.location || original.sequence != copy.sequence || original.position != copy.position)
                    return null;
            }

            // Prefer the recovery that reaches the hand only when the Extra Deck choice yields no immediate play.
            if (Expired()) return null;
            trial.BeginSpeculation(prompt.playerId, stopAfterTurn: true);
            trial.SubmitPlanningResponse(PackIndexList(new[] { defaultPick }));
            var next = trial.ActivePrompt;
            bool replace = !Expired() && !trial.SpeculationUncertain && !trial.IsFinished && trial.RetryCount == 0 &&
                trial.TurnNumber == duel.TurnNumber && trial.CurrentPhase == duel.CurrentPhase &&
                trial.CurrentChain.Count == 0 && next?.messageType == YgoConstants.MSG_SELECT_IDLECMD &&
                next.playerId == prompt.playerId && next.summonable.Count == 0 &&
                next.spSummonable.Count == 0 && next.activatable.Count == 0;
            return replace ? handPick : null;
        }

        private byte[] BuildSelectUnselect(DuelSession s, DuelPrompt p)
        {
            _unselectCount++;
            // Bullet Train gives the option to cancel, but declaring the attack requires two cards.
            var monsters = s.Players[p.playerId].mzone;
            if (p.SelectionHint == DuelTactics.SendToGrave && p.min == 0 && p.max == 2 &&
                s.CurrentPhase == YgoConstants.PHASE_BATTLE_START && s.SelectionChainLink == null &&
                _attackerSequence < monsters.Length && DuelCombat.HasBulletTrainAttackCost(monsters[_attackerSequence]) &&
                p.unselectCandidates.Count < 2 && p.candidates.Count >= 2 - p.unselectCandidates.Count &&
                p.candidates.All(card => card.controller == p.playerId && card.location is
                    YgoConstants.LOCATION_MZONE or YgoConstants.LOCATION_SZONE or
                    YgoConstants.LOCATION_FZONE or YgoConstants.LOCATION_PZONE))
            {
                int cost = Enumerable.Range(0, p.candidates.Count).OrderByDescending(i =>
                    DuelTactics.SelectionPriority(s, p.playerId, p.candidates[i], DuelTactics.SendToGrave)).First();
                if (p.unselectCandidates.Count == 1) _unselectCount = 0;
                return PackTwoInts(1, cost);
            }
            if (UsesTacticalRules && _unselectCount <= 4 && p.SelectionHint == 506 &&
                s.SelectionChainLink is { code: MelffyFootsteps } source && source.triggerPlayer == p.playerId &&
                p.candidates.Count > 0 && p.candidates.All(item => item.controller == p.playerId && item.location == YgoConstants.LOCATION_DECK))
            {
                int target = p.candidates.FindIndex(item => item.code is 98416533 or 20003027 or 93018428);
                return PackTwoInts(1, target >= 0 ? target : 0);
            }
            if (UsesComboPlanning && _comboSearch?.ClearsBattleLethal != true &&
                ChooseReflectionLinkMaterial(s, p) is int saferMaterial)
                return PackTwoInts(1, saferMaterial);
            if (p.finishable && (p.unselectCandidates.Count > 0 || p.candidates.Count == 0 || _unselectCount >= p.candidates.Count + 2))
            {
                _unselectCount = 0;
                return BitConverter.GetBytes(-1);
            }
            if (p.cancelable && _unselectCount >= p.candidates.Count + 4)
            {
                _unselectCount = 0;
                return BitConverter.GetBytes(-1);
            }
            if (p.candidates.Count > 0)
            {
                if (UsesTacticalRules && Difficulty == AIDifficulty.Master &&
                    DuelTactics.ChooseBattleTrickTarget(s, p) is int combatTarget && combatTarget >= 0)
                    return PackTwoInts(1, combatTarget);
                uint effect = SelectionEffect(s, p);
                if (UsesTacticalRules && DddTurnPlan.ChooseOrthrosRescueTarget(s, p, effect) is int contract)
                    return PackTwoInts(1, contract);
                if (SignatureTurnPlan.ChooseWingmanMaterial(s, p, _wingmanFusion) is int hero)
                    return PackTwoInts(1, hero);
                if (ShouldRankThemedMaterials(effect, p.SelectionHint) ||
                    (UsesTacticalRules && p.SelectionHint == DuelTactics.SendToGrave && effect == DuelTactics.ForbiddenDroplet))
                {
                    int index = Enumerable.Range(0, p.candidates.Count).OrderByDescending(i =>
                        DuelTactics.SummonMaterialPriority(s, p.playerId, p.candidates[i], effect, p.SelectionHint)).First();
                    return PackTwoInts(1, index);
                }
                if ((LinkComboPolicy.ChooseMaterial(s, p, _linkSummon, _linkDeck == true) ??
                    DddTurnPlan.ChooseScale(s, p) ?? LinkTurnPlan.ChooseLinkMaterial(s, p) ??
                    FusionXyzTurnPlan.ChooseLinkMaterial(s, p)) is int material)
                    return PackTwoInts(1, material);

                int bestIdx = 0;
                int bestScore = int.MinValue;
                bool removal = s.LastHintMsg == 500 || s.LastHintMsg == 501 || s.LastHintMsg == 502 || s.LastHintMsg == 504;
                for (int i = 0; i < p.candidates.Count; i++)
                {
                    int sc = UsesTacticalRules ? DuelTactics.SelectionPriority(s, p.playerId, p.candidates[i], p.SelectionHint) :
                        ScoreSelectCandidate(p.candidates[i], p.playerId, 1 - p.playerId, removal);
                    if (sc > bestScore) { bestScore = sc; bestIdx = i; }
                }
                return PackTwoInts(1, bestIdx);
            }
            return p.finishable ? BitConverter.GetBytes(-1) : PackTwoInts(1, 0);
        }

        private int? ChooseReflectionLinkMaterial(DuelSession duel, DuelPrompt prompt)
        {
            if (!duel.MainPhaseRequiresBattle || prompt.SelectionHint != LinkComboPolicy.LinkMaterial ||
                CardDatabase.Get(_linkSummon) is not { IsLink: true, atk: > 0 } summon ||
                !DuelCombat.HasCompulsoryReflectionLethal(duel, prompt.playerId)) return null;

            var field = duel.Players[prompt.playerId].mzone;
            int AttackRemoved(SelectableCardItem card) => card.controller == prompt.playerId &&
                card.location == YgoConstants.LOCATION_MZONE && card.sequence < field.Length &&
                field[card.sequence] is { IsFaceUp: true, IsAttack: true, attack: > 0 } monster &&
                !DuelCombat.HasBulletTrainAttackCost(monster) ? monster.attack : 0;

            int attackChange = summon.atk - prompt.unselectCandidates.Sum(AttackRemoved);
            if (!DuelCombat.HasCompulsoryReflectionLethal(duel, prompt.playerId, attackChange)) return null;

            // The engine restricts this list to materials that can still complete the Link Summon.
            return prompt.candidates.Select((card, index) => (index, attack: AttackRemoved(card)))
                .Where(candidate => candidate.attack > 0 && (!prompt.finishable ||
                    !DuelCombat.HasCompulsoryReflectionLethal(duel, prompt.playerId, attackChange - candidate.attack)))
                .OrderByDescending(candidate => candidate.attack).Select(candidate => (int?)candidate.index).FirstOrDefault();
        }

        private byte[] BuildSelectTribute(DuelSession s, DuelPrompt p)
        {
            var sorted = p.candidates
                .Select((c, idx) => (idx, rel: Math.Max(1, (int)c.releaseParam), value: UsesTacticalRules
                    ? DuelTactics.SelectionPriority(s, p.playerId, c, DuelTactics.Release) : -(CardDatabase.Get(c.code)?.atk ?? 1000)))
                .OrderByDescending(x => x.value)
                .ToList();

            var chosen = new List<int>();
            int accRel = 0;
            foreach (var item in sorted)
            {
                if (chosen.Count >= p.max) break;
                chosen.Add(item.idx);
                accRel += item.rel;
                if (accRel >= p.min) break;
            }
            return PackIndexList(chosen);
        }

        private uint SelectionEffect(DuelSession duel, DuelPrompt prompt) =>
            duel.SelectionChainLink is { } link && link.triggerPlayer == prompt.playerId ? link.code : _lastAnnouncedEffect;

        private bool ShouldRankThemedMaterials(uint effect, ulong hint) =>
            hint == DuelTactics.Release && (DuelAiPolicy.IsMachineAngelRitual(effect) ||
                UsesTacticalRules && DuelAiPolicy.IsRitualSpell(effect)) ||
            UsesTacticalRules && (DuelTactics.IsGxFieldCost(effect, hint) || hint == 511 && effect is
                DuelAiPolicy.BrandedFusion or DuelAiPolicy.Lubellion or DuelAiPolicy.Albion or DuelAiPolicy.FusionDestiny or
                DuelAiPolicy.MiracleFusion or DuelAiPolicy.SuperPoly or DuelAiPolicy.PowerBond);

        private byte[] BuildSelectSum(DuelSession s, DuelPrompt p)
        {
            int n = p.candidates.Count;
            int minCnt = (int)p.min;
            int target = (int)(p.acc & 0xFFFF);

            var mustParams = p.mustSelect.Select(m => ((int)(m.sumParam & 0xFFFF), (int)((m.sumParam >> 16) & 0xFFFF))).ToList();
            uint effect = SelectionEffect(s, p);
            var order = Enumerable.Range(0, n);
            bool keepRitualAces = DuelAiPolicy.IsMachineAngelRitual(effect) ||
                UsesTacticalRules && DuelAiPolicy.IsRitualSpell(effect);
            if (keepRitualAces)
                order = order.OrderByDescending(i => DuelTactics.SummonMaterialPriority(
                    s, p.playerId, p.candidates[i], effect, DuelTactics.Release));
            else if (UsesTacticalRules)
                order = order.OrderByDescending(i => DuelTactics.SelectionPriority(
                    s, p.playerId, p.candidates[i], p.SelectionHint != 0 ? p.SelectionHint : 512));
            int[] indices = order.ToArray();
            if (keepRitualAces)
            {
                var own = s.Players[p.playerId];
                var reserveAce = indices.Where(i => !DuelAiPolicy.IsProtectedRitualMaterial(own, p.playerId, p.candidates[i])).ToArray();
                if (reserveAce.Length != indices.Length && Select(reserveAce) is { } safe) return safe;
            }
            else if (UsesTacticalRules)
            {
                var own = s.Players[p.playerId];
                var reserveFieldAce = indices.Where(i =>
                {
                    var cand = p.candidates[i];
                    return cand.controller != p.playerId || cand.location != YgoConstants.LOCATION_MZONE ||
                        cand.sequence >= own.mzone.Length || !DuelTactics.IsEstablishedFieldAce(own.mzone[cand.sequence]);
                }).ToArray();
                if (reserveFieldAce.Length > 0 && reserveFieldAce.Length != indices.Length && Select(reserveFieldAce) is { } safeSynchro)
                    return safeSynchro;
            }

            return Select(indices) ?? PackIndexList(Enumerable.Range(0, Math.Min(n, Math.Max(1, minCnt))));

            byte[] Select(int[] pool)
            {
                var candParams = pool.Select(i => p.candidates[i]).Select(c =>
                    ((int)(c.sumParam & 0xFFFF), (int)((c.sumParam >> 16) & 0xFFFF))).ToList();
                var picked = new List<int>();
                bool solved = !p.sumExactCountZeroAny && p.max > 0
                    ? SolveExactSum(mustParams, candParams, target, minCnt, Math.Min(pool.Length, (int)p.max), picked)
                    : SolveOverflowSum(mustParams, candParams, target, picked);
                return solved ? PackIndexList(picked.Select(i => pool[i])) : null;
            }
        }

        private static bool CanReachExact(List<(int o1, int o2)> items, int idx, int rem)
        {
            if (rem == 0 && idx == items.Count) return true;
            if (idx >= items.Count || rem < 0) return false;
            var (o1, o2) = items[idx];
            if (o1 > 0 && CanReachExact(items, idx + 1, rem - o1)) return true;
            if (o2 > 0 && CanReachExact(items, idx + 1, rem - o2)) return true;
            return false;
        }

        private static bool SolveExactSum(
            List<(int o1, int o2)> must, List<(int o1, int o2)> cands,
            int target, int minCnt, int maxCnt, List<int> outIndices)
        {
            var cur = new List<int>();
            bool Dfs(int pos)
            {
                if (cur.Count >= minCnt && cur.Count <= maxCnt)
                {
                    var all = new List<(int, int)>(must.Count + cur.Count);
                    all.AddRange(must);
                    foreach (int i in cur) all.Add(cands[i]);
                    if (all.Count > 0 && CanReachExact(all, 0, target))
                    {
                        outIndices.AddRange(cur);
                        return true;
                    }
                }
                if (cur.Count >= maxCnt || pos >= cands.Count) return false;
                for (int i = pos; i < cands.Count; i++)
                {
                    cur.Add(i);
                    if (Dfs(i + 1)) return true;
                    cur.RemoveAt(cur.Count - 1);
                }
                return false;
            }
            return Dfs(0);
        }

        private static bool SolveOverflowSum(
            List<(int o1, int o2)> must, List<(int o1, int o2)> cands,
            int target, List<int> outIndices)
        {
            int mSumMin = 0, mSumMax = 0, mSmallest = int.MaxValue;
            foreach (var (o1, o2) in must)
            {
                int lo = (o2 > 0 && o2 < o1) ? o2 : o1;
                int hi = o2 > o1 ? o2 : o1;
                mSumMin += lo;
                mSumMax += hi;
                if (lo < mSmallest) mSmallest = lo;
            }

            var cur = new List<int>();
            bool Dfs(int pos, int sumMin, int sumMax, int smallest)
            {
                if ((cur.Count > 0 || must.Count > 0) && sumMax >= target && (sumMin - smallest) < target)
                {
                    outIndices.AddRange(cur);
                    return true;
                }
                if (sumMax >= target) return false;
                for (int i = pos; i < cands.Count; i++)
                {
                    var (o1, o2) = cands[i];
                    int lo = (o2 > 0 && o2 < o1) ? o2 : o1;
                    int hi = o2 > o1 ? o2 : o1;
                    cur.Add(i);
                    if (Dfs(i + 1, sumMin + lo, sumMax + hi, Math.Min(smallest, lo))) return true;
                    cur.RemoveAt(cur.Count - 1);
                }
                return false;
            }
            return Dfs(0, mSumMin, mSumMax, mSmallest);
        }

        private byte[] BuildSelectPlace(DuelSession session, DuelPrompt p)
        {
            int needed = Math.Max(1, (int)p.min);
            uint avail = ~p.placeFlag;
            byte me = p.playerId;
            byte opp = (byte)(1 - me);
            if (UsesTacticalRules && needed == 1 && p.messageType == YgoConstants.MSG_SELECT_PLACE && (avail & 0x60) != 0 &&
                DuelDeckStrategy.For(session, me) == DuelDeckStyle.Resource)
                return new[] { me, (byte)YgoConstants.LOCATION_MZONE, (byte)((avail & 0x20) != 0 ? 5 : 6) };
            if (_linkDeck == true && session.TurnPlayer == me && needed == 1 && p.messageType == YgoConstants.MSG_SELECT_PLACE &&
                LinkComboPolicy.ChooseMonsterZone(session.Players[me], avail & 0x7f, _linkSummon) is int zone)
                return new[] { me, (byte)YgoConstants.LOCATION_MZONE, (byte)zone };
            var resp = new List<byte>(needed * 3);

            int[] mOrder = { 5, 6, 2, 1, 3, 0, 4 };
            int[] sOrder = { 2, 1, 3, 0, 4, 5, 6, 7 };

            void Scan(byte con, uint loc, int shift, int[] order)
            {
                foreach (int idx in order)
                {
                    if (resp.Count >= needed * 3) break;
                    if (((avail >> (shift + idx)) & 1u) != 0)
                    {
                        resp.Add(con);
                        resp.Add((byte)loc);
                        resp.Add((byte)idx);
                    }
                }
            }

            Scan(me, YgoConstants.LOCATION_MZONE, 0, mOrder);
            Scan(me, YgoConstants.LOCATION_SZONE, 8, sOrder);
            Scan(opp, YgoConstants.LOCATION_MZONE, 16, mOrder);
            Scan(opp, YgoConstants.LOCATION_SZONE, 24, sOrder);

            while (resp.Count < needed * 3)
            {
                resp.Add(me);
                resp.Add((byte)YgoConstants.LOCATION_MZONE);
                resp.Add(0);
            }
            return resp.ToArray();
        }

        private byte[] BuildSelectCounter(DuelPrompt p)
        {
            int rem = (int)p.min;
            byte[] buf = new byte[p.candidates.Count * 2];
            for (int i = 0; i < p.candidates.Count && rem > 0; i++)
            {
                int take = Math.Min(rem, (int)p.candidates[i].currentCounter);
                rem -= take;
                byte[] sbytes = BitConverter.GetBytes((short)take);
                buf[i * 2] = sbytes[0];
                buf[i * 2 + 1] = sbytes[1];
            }
            return buf;
        }

        private static int PickPosition(DuelSession s, DuelPrompt p)
        {
            var ci = CardDatabase.Get(p.promptCardCode);
            int oppMax = s != null ? MaxOpponentAtk(s, p.playerId) : 0;
            bool preferAtk = ci == null || (ci.atk >= oppMax && ci.atk >= ci.def);
            if (preferAtk && (p.allowedPositions & 0x1) != 0) return 0x1; // POS_FACEUP_ATTACK
            if (!preferAtk && (p.allowedPositions & 0x4) != 0) return 0x4; // POS_FACEUP_DEFENSE
            if ((p.allowedPositions & 0x1) != 0) return 0x1;
            if ((p.allowedPositions & 0x4) != 0) return 0x4;
            if ((p.allowedPositions & 0x8) != 0) return 0x8;
            return 0x2;
        }

        private static int ScoreSelectCandidate(SelectableCardItem item, byte self, int opp, bool isRemoval)
        {
            var ci = CardDatabase.Get(item.code);
            int atk = ci != null ? ci.atk : 1000;
            bool isOpp = item.controller == opp;
            if (isRemoval)
            {
                return (isOpp ? 10000 : -5000) + (isOpp ? atk : -atk);
            }
            return (isOpp ? -5000 : 10000) + atk + (item.location == YgoConstants.LOCATION_EXTRA ? 500 : 0);
        }

        internal static bool HasWorthwhileAttack(DuelSession s, int playerId)
        {
            if (s.TurnNumber <= 1) return false;
            int opp = 1 - playerId;
            var own = s.Players[playerId];
            var rival = s.Players[opp];
            var oppMons = rival.mzone.Where(m => m != null).ToList();
            bool forcedTargets = DuelCombat.ForcesReflectorTargets(rival);
            foreach (var m in own.mzone)
            {
                if (m?.IsFaceUp != true || !m.IsAttack) continue;
                if (oppMons.Count == 0 && DuelCombat.HasWorthwhileDirectAttack(m)) return true;
                if (oppMons.Any(om => DuelCombat.HasFavorableBattle(m, om, own, rival, forcedTargets))) return true;
            }
            return false;
        }

        private static int CountOwnMonsters(DuelSession s, int playerId)
        {
            int c = 0;
            foreach (var m in s.Players[playerId].mzone) if (m != null) c++;
            return c;
        }

        private static int MaxOpponentAtk(DuelSession s, int playerId)
        {
            int max = 0;
            foreach (var m in s.Players[1 - playerId].mzone)
            {
                if (m != null && m.IsFaceUp && m.attack > max) max = m.attack;
            }
            return max;
        }

        private static ulong PickBits64(ulong avail, int count)
        {
            ulong res = 0;
            int picked = 0;
            for (int b = 0; b < 64 && picked < count; b++)
            {
                if (((avail >> b) & 1UL) != 0)
                {
                    res |= 1UL << b;
                    picked++;
                }
            }
            return res;
        }

        private void BumpKey(string key)
        {
            _effectCounts[key] = _effectCounts.TryGetValue(key, out int c) ? c + 1 : 1;
        }

        private static byte[] PackTwoInts(int a, int b)
        {
            byte[] buf = new byte[8];
            Buffer.BlockCopy(BitConverter.GetBytes(a), 0, buf, 0, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(b), 0, buf, 4, 4);
            return buf;
        }

        internal void RememberFusionChoice(DuelSession duel, DuelPrompt prompt, int selected)
        {
            if (prompt.messageType != YgoConstants.MSG_SELECT_CARD || prompt.SelectionHint != 509 ||
                duel.OwnAce(prompt.playerId) != SignatureTurnPlan.ShiningNeos) return;
            _wingmanFusion = (uint)selected < (uint)prompt.candidates.Count &&
                prompt.candidates[selected] is { location: YgoConstants.LOCATION_EXTRA,
                    code: SignatureTurnPlan.ShiningNeos or SignatureTurnPlan.FlameShoot }
                ? duel.SelectionChainLink : null;
        }

        internal static byte[] EncodePlannedSelection(DuelPrompt prompt, int index) => prompt.messageType switch
        {
            YgoConstants.MSG_SELECT_CARD => DuelSession.PackCardSelection(index),
            YgoConstants.MSG_SELECT_UNSELECT_CARD => PackTwoInts(1, index),
            _ => BitConverter.GetBytes(index),
        };

        private static byte[] PackIndexList(IEnumerable<int> indices)
        {
            var list = indices.ToList();
            using (var ms = new MemoryStream(8 + list.Count * 4))
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(0); // format type 0
                bw.Write(list.Count);
                foreach (int idx in list) bw.Write(idx);
                return ms.ToArray();
            }
        }
    }
}
