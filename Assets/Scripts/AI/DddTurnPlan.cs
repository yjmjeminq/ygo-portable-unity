using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using YGOPortable.Core;

namespace YGOPortable.AI
{
    internal static class DddTurnPlan
    {
        private const uint Gate = 46372010;
        private const uint ContractLaundering = 46259438;
        private const uint SwampKing = 73360025;
        private const uint SpiritKing = 32665564;
        internal const uint Entities = 60168186;
        private const uint DifferentDimensionContract = 54936778;
        private const uint ForbiddenSwampKing = 10833828;
        private const uint Kepler = 11609969;
        private const uint Copernicus = 46796664;
        private const uint SwirlSlime = 45206713;
        private const uint NecroSlime = 72291412;
        private const uint Griffin = 28406301;
        private const uint CountSurveyor = 5997110;
        private const uint ScaleSurveyor = 42382265;
        private const uint Lamia = 19580308;
        private const uint Orthros = 72181263;
        private const uint LanceSoldier = 67322708;
        private const uint Leonidas = 92536468;
        private const uint OracleKing = 82956492;
        private const uint Ragnarok = 74069667;
        private const uint Genghis = 74583607;
        private const uint HighGenghis = 16006416;
        private const uint Gilgamesh = 9024198;
        private const uint Solomon = 32232538;
        private const uint Machinex = 46593546;
        private const uint ZeusRagnarok = 30998403;
        private const uint ZeroMachinex = 20715411;
        private const uint Siegfried = 44852429;

        private const uint DdSet = 0xaf;
        private const uint DddSet = 0x10af;
        private const uint DarkContractSet = 0xae;

        private const int NormalSummon = 0;
        private const int SpecialSummon = 1;
        private const int Activate = 5;
        private const ulong PlaceInSpellTrapZone = 527;
        private const ulong PlacePendulumScale = 1160;
        private const ulong DescriptionIndexMask = (1UL << 20) - 1;
        private const ulong SendToGrave = 504;

        private sealed class UpkeepRescue
        {
            internal IntPtr native;
            internal int turn;
            internal byte player;
        }

        private static readonly ConditionalWeakTable<DuelSession, UpkeepRescue> UpkeepRescues = new();

        internal static bool IsContractSearch(SelectableCardItem item) => item.code == Gate &&
            item.location is YgoConstants.LOCATION_HAND or YgoConstants.LOCATION_SZONE;

        internal static bool IsEntitiesPlacement(PlayerFieldSnapshot own, SelectableCardItem item) =>
            item.code == Entities && IsPlacingContract(own, item);

        internal static int EntitiesUpkeep(PlayerFieldSnapshot own, uint sequence) =>
            sequence < own.szone.Length && own.szone[sequence]?.code == Entities && !HasActiveUpkeepPrevention(own)
                ? ActiveContractDamage(own.szone[sequence]) : 0;

        internal static int? PreferEntitiesPayoffOverDraw(DuelSession duel, DuelPrompt prompt, int selected)
        {
            if (prompt.messageType != YgoConstants.MSG_SELECT_CHAIN || prompt.forced || (uint)selected >= prompt.candidates.Count ||
                prompt.candidates[selected] is not { code: Entities, location: YgoConstants.LOCATION_SZONE } draw ||
                !IsDescription(draw.description, Entities, 3)) return null;

            // An Xyz/Pendulum summon can offer both triggers. A hidden draw would stop the proof
            // before the already-available public payoff resolves.
            bool PublicPayoff(ulong description) => (description >> 20) == Entities &&
                (description & DescriptionIndexMask) <= 2;
            int payoff = prompt.candidates.FindIndex(item => item.code == Entities && item.controller == draw.controller &&
                item.location == draw.location && item.sequence == draw.sequence && PublicPayoff(item.description));
            if (payoff >= 0) return payoff;
            return duel.CurrentChain.Any(link => link is { code: Entities, negated: false, Resolved: false } &&
                link.triggerPlayer == draw.controller && link.triggerLoc == draw.location && link.triggerSeq == draw.sequence &&
                PublicPayoff(link.description)) ? -1 : null;
        }

        internal static bool ShouldAvoidContractPlacement(DuelSession duel, DuelPrompt prompt, SelectableCardItem effect)
        {
            if (!IsOwnMainPhase(duel, prompt.playerId) ||
                prompt.messageType != YgoConstants.MSG_SELECT_IDLECMD || effect.controller != prompt.playerId)
                return false;

            int addedDamage = StandbyDamage(effect.code);
            if (addedDamage == 0) return false;
            var own = duel.Players[prompt.playerId];
            if (!IsPlacingContract(own, effect)) return false;
            // Gate's search is shared by all copies, but each face-up copy adds its own upkeep.
            if (effect.code == Gate && own.szone.Any(card => card is { code: Gate, IsFaceUp: true, effectsDisabled: false }))
                return true;
            if (effect.code == Gate && ShouldDeferThirdContract(duel, prompt, addedDamage)) return true;
            if (effect.code == Entities && !CanUseEntitiesThisTurn(own, prompt)) return true;
            if (effect.code == SpiritKing && !CanUseZeroKingContractNow(own, prompt)) return true;

            return IsUnsafeUpkeep(duel, prompt.playerId, addedDamage) &&
                !(duel.CurrentPhase == YgoConstants.PHASE_MAIN1 && prompt.canBp &&
                    DuelCombat.CanCloseBattleFromMain(duel, prompt.playerId));
        }

        private static bool ShouldDeferThirdContract(DuelSession duel, DuelPrompt prompt, int addedDamage)
        {
            byte player = prompt.playerId;
            int rival = 1 - player;
            var own = duel.Players[player];
            if (!prompt.canBp && duel.CurrentPhase != YgoConstants.PHASE_MAIN2 ||
                own.szone.Count(card => ActiveContractDamage(card) > 0) < 2 || HasActiveUpkeepPrevention(own) ||
                duel.Players[rival].mzone.Any(card => card != null) || duel.PotentialReturningAttack(rival) <= 0 ||
                !own.mzone.Any(card => card is { IsFaceUp: true, IsAttack: true } && DuelCombat.HasWorthwhileDirectAttack(card)))
                return false;

            int exposure = PublicAttackExposure(duel, player);
            int lifeAfterUpkeep = own.lp - ScheduledUpkeep(own) - addedDamage - exposure;
            if (exposure <= 0 || lifeAfterUpkeep >= addedDamage) return false;

            // A returning monster leaves little margin for another fee, even after taking the open attack.
            // Keep native-legal ways to spend a Contract available for planned development.
            return !prompt.activatable.Any(item => item.controller == player && (item.code switch
            {
                Lamia => IsDescription(item.description, Lamia, 0),
                LanceSoldier => item.location == YgoConstants.LOCATION_GRAVE && IsDescription(item.description, LanceSoldier, 1),
                Orthros => item.location is YgoConstants.LOCATION_SZONE or YgoConstants.LOCATION_PZONE &&
                    IsDescription(item.description, Orthros, 0),
                ZeusRagnarok => item.location == YgoConstants.LOCATION_MZONE && IsDescription(item.description, ZeusRagnarok, 0),
                ContractLaundering => item.location == YgoConstants.LOCATION_SZONE,
                _ => false,
            }));
        }

        internal static bool ShouldHoldLethalContractFlip(DuelSession duel, DuelPrompt prompt, SelectableCardItem effect)
        {
            byte player = prompt.playerId;
            if (effect.code != DifferentDimensionContract || effect.controller != player ||
                effect.location != YgoConstants.LOCATION_SZONE || prompt.messageType != YgoConstants.MSG_SELECT_CHAIN || prompt.forced ||
                duel.TurnPlayer == player && duel.CurrentPhase is not (YgoConstants.PHASE_DRAW or YgoConstants.PHASE_STANDBY))
                return false;

            var own = duel.Players[player];
            if (effect.sequence >= own.szone.Length ||
                own.szone[effect.sequence] is not { code: DifferentDimensionContract, IsFaceUp: false } ||
                ScheduledUpkeep(own) + StandbyDamage(DifferentDimensionContract) < own.lp || HasActiveUpkeepPrevention(own))
                return false;

            // Flipping without two Contracts in the graveyard cannot banish an immediate threat.
            if (own.grave.Count(card => IsDarkContract(card.code)) < 2) return true;
            // During our Draw and Standby Phases, battle pressure on the next turn can wait.
            if (duel.TurnPlayer != player && PublicAttackExposure(duel, player) >= own.lp)
                return false;

            const uint immediateThreat = 0xf | (1u << 6) | (1u << 7) | (1u << 9) | (1u << 13) | (1u << 15) | (1u << 18);
            return !duel.CurrentChain.Any(link => link.triggerPlayer != player && !link.negated && !link.Resolved &&
                (link.PublicTargets?.Any(target => target.Controller == player && target.Location == YgoConstants.LOCATION_MZONE) == true ||
                 CardDatabase.Get(link.code) is not { DeckEffectCategories: > 0 } info ||
                 (info.DeckEffectCategories & immediateThreat) != 0));
        }

        private static bool CanUseZeroKingContractNow(PlayerFieldSnapshot own, DuelPrompt prompt)
        {
            bool CanDestroyForSummon(LiveCardState card) => card is { IsFaceUp: true } &&
                card.code != SpiritKing && IsSet(card.code, DdSet);
            var mainZones = own.mzone.Take(5);
            // The ignition needs a face-up D/D card and a Main Monster Zone after that card is destroyed.
            if (mainZones.Any(CanDestroyForSummon) || mainZones.Any(card => card == null) &&
                own.mzone.Skip(5).Concat(own.szone).Any(CanDestroyForSummon)) return true;

            // An already legal Laundering turns the new Contract into a draw and recovery this turn.
            return own.deckCount > own.szone.Count(card => card is { IsFaceUp: true } && IsDarkContract(card.code)) &&
                prompt.activatable.Any(card => card.controller == prompt.playerId &&
                    card.code == ContractLaundering && card.location == YgoConstants.LOCATION_SZONE);
        }

        private static bool IsUnsafeUpkeep(DuelSession duel, byte player, int addedDamage)
        {
            var own = duel.Players[player];
            return !HasActiveUpkeepPrevention(own) &&
                ScheduledUpkeep(own) + addedDamage + PublicAttackExposure(duel, player) >= own.lp;
        }

        internal static bool HasZeroMachinexEntitiesFollowup(DuelSession duel, DuelPrompt prompt, SelectableCardItem effect)
        {
            if (effect.code != ZeroMachinex || !IsDescription(effect.description, ZeroMachinex, 0)) return false;
            var rival = duel.Players[1 - prompt.playerId];
            bool hasXyzPayoff = rival.mzone.Concat(rival.szone).Any(card => card != null);
            return CanUseEntitiesThisTurn(duel.Players[prompt.playerId], prompt, hasXyzPayoff);
        }

        internal static int? ChooseZeroMachinexContractPlacement(DuelSession duel, DuelPrompt prompt, bool hasEntitiesFollowup)
        {
            if (prompt.messageType != YgoConstants.MSG_SELECT_CARD || prompt.SelectionHint != PlaceInSpellTrapZone ||
                prompt.min != 1 || prompt.max != 1 || !IsOwnMainPhase(duel, prompt.playerId) ||
                OwnChainSource(duel, prompt.playerId) is not { code: ZeroMachinex } source ||
                !IsDescription(source.description, ZeroMachinex, 0) ||
                !prompt.candidates.Any(card => card.code == Entities) ||
                prompt.candidates.Any(card => card.controller != prompt.playerId ||
                    card.location != YgoConstants.LOCATION_DECK || !IsDarkContract(card.code))) return null;

            var own = duel.Players[prompt.playerId];
            int entitiesDamage = StandbyDamage(Entities);
            // Zero Machinex bypasses the idle-command check. Budget a second bill unless a known follow-up survived the chain.
            bool canUseEntities = hasEntitiesFollowup && duel.CurrentChain.All(link => link.triggerPlayer == prompt.playerId);
            if (!IsUnsafeUpkeep(duel, prompt.playerId, entitiesDamage) &&
                (canUseEntities || HasActiveUpkeepPrevention(own) || (ScheduledUpkeep(own) + entitiesDamage) * 2 < own.lp))
                return null;

            bool HasActiveCopy(uint code) => own.szone.Any(card =>
                card is { IsFaceUp: true, effectsDisabled: false } && card.code == code);
            var alternatives = prompt.candidates.Select((card, index) => (card.code, index))
                .Where(entry => StandbyDamage(entry.code) < entitiesDamage &&
                    !IsUnsafeUpkeep(duel, prompt.playerId, StandbyDamage(entry.code)))
                .OrderByDescending(entry => entry.code == Gate && !HasActiveCopy(Gate))
                .ThenBy(entry => HasActiveCopy(entry.code))
                .ThenBy(entry => StandbyDamage(entry.code));
            return alternatives.Select(entry => (int?)entry.index).FirstOrDefault();
        }

        private static bool IsPlacingContract(PlayerFieldSnapshot own, SelectableCardItem effect) =>
            effect.location == YgoConstants.LOCATION_HAND || effect.location == YgoConstants.LOCATION_SZONE &&
                effect.sequence < own.szone.Length && own.szone[effect.sequence]?.IsFaceUp == false;

        private static bool CanUseEntitiesThisTurn(PlayerFieldSnapshot own, DuelPrompt prompt, bool hasXyzPayoff = true)
        {
            uint eligibleTypes = YgoConstants.TYPE_FUSION | YgoConstants.TYPE_SYNCHRO | YgoConstants.TYPE_PENDULUM;
            if (hasXyzPayoff) eligibleTypes |= YgoConstants.TYPE_XYZ;
            var extraOptions = prompt.spSummonable.Where(item => item.controller == prompt.playerId &&
                item.location == YgoConstants.LOCATION_EXTRA).ToArray();
            // An offered D/D/D alternative does not pay the upkeep if the line ends on another monster.
            if (extraOptions.Length > 0 && extraOptions.All(item => IsSet(item.code, DddSet) &&
                (CardDatabase.Get(item.code).type & eligibleTypes) != 0)) return true;

            var left = own.szone[6] ?? own.szone[0];
            var right = own.szone[7] ?? own.szone[4];
            if (left != null && right != null && prompt.spSummonable.Any(item => item.controller == prompt.playerId &&
                item.location is YgoConstants.LOCATION_SZONE or YgoConstants.LOCATION_PZONE &&
                CardDatabase.Get(item.code)?.IsPendulum == true) && own.extra.Any(card => card.IsFaceUp &&
                    IsSet(card.code, DddSet) && CardDatabase.Get(card.code) is { IsPendulum: true } pendulum &&
                    pendulum.level > Math.Min(left.lscale, right.rscale) && pendulum.level < Math.Max(left.lscale, right.rscale)))
                return true;

            return own.extra.Any(card => IsSet(card.code, DddSet) && CardDatabase.Get(card.code)?.IsFusion == true) &&
                prompt.activatable.Any(item => item.controller == prompt.playerId && (item.code switch
                {
                    SwirlSlime => item.location == YgoConstants.LOCATION_HAND,
                    NecroSlime => item.location == YgoConstants.LOCATION_GRAVE,
                    SwampKing => item.location == YgoConstants.LOCATION_SZONE && IsDescription(item.description, SwampKing, 0),
                    ForbiddenSwampKing => item.location == YgoConstants.LOCATION_SZONE &&
                        IsDescription(item.description, ForbiddenSwampKing, 1),
                    _ => false,
                }));
        }

        private static int ScheduledUpkeep(PlayerFieldSnapshot own) => own.szone.Sum(ActiveContractDamage);

        internal static bool HasLethalUpkeepAfterLifeCost(PlayerFieldSnapshot own, int lifeCost)
        {
            int upkeep = ScheduledUpkeep(own);
            return upkeep > 0 && own.lp - lifeCost <= upkeep && !HasActiveUpkeepPrevention(own);
        }

        internal static bool HasMachinexResponse(DuelPrompt prompt) =>
            prompt.candidates.Any(item => item.controller == prompt.playerId && item.code == Machinex &&
                item.location == YgoConstants.LOCATION_MZONE && IsDescription(item.description, Machinex, 2));

        private static bool HasActiveUpkeepPrevention(PlayerFieldSnapshot own) => own.mzone.Any(card =>
            card is { IsFaceUp: true, effectsDisabled: false } &&
            card.code is OracleKing or Leonidas or 12298909 or 9637706);

        private static int ActiveContractDamage(LiveCardState card) =>
            card is { IsFaceUp: true, effectsDisabled: false } ? StandbyDamage(card.code) : 0;

        internal static int? ChooseMachinexBeforeEnd(DuelSession duel, DuelPrompt prompt,
            Func<SelectableCardItem, bool> canSummon)
        {
            byte player = prompt.playerId;
            if (!prompt.canEp || prompt.canBp || prompt.messageType != YgoConstants.MSG_SELECT_IDLECMD ||
                duel.TurnPlayer != player || duel.CurrentPhase != YgoConstants.PHASE_MAIN2)
                return null;

            var own = duel.Players[player];
            var rival = duel.Players[1 - player];
            int index = prompt.spSummonable.FindIndex(item => item.controller == player && item.code == Machinex &&
                item.location == YgoConstants.LOCATION_EXTRA &&
                !own.extra.Any(card => card.sequence == item.sequence && card.IsFaceUp));
            if (index < 0 || !ShouldSpendContractOnAvailableCost(duel, player) ||
                !own.szone.Any(card => card is { IsFaceUp: true } && IsDarkContract(card.code)))
                return null;

            var publicMonsters = own.mzone.Where(card => card is { IsFaceUp: true }).ToArray();
            // Require an unambiguous overlay. Leave other Xyz material combinations to the planner.
            if (publicMonsters.Count(card => IsSet(card.code, DddSet)) != 1 ||
                publicMonsters.Count(card => card.level == 10 && card.race == YgoConstants.RACE_FIEND) >= 2 ||
                CardDatabase.Get(Machinex) is not { } stats)
                return null;

            int blocker = publicMonsters.Max(card => card.IsDefense ? card.defense : card.attack);
            int threat = Math.Max(DuelTactics.StrongestAttacker(rival), duel.PotentialReturningAttack(1 - player));
            if (threat <= blocker || threat > stats.def)
                return null;

            // An on-field Monster Card can give Machinex a chance to spend the Contract. Effect
            // categories show whether interacting matters, without assuming an activation will occur.
            const uint relevantEffects = (1u << 11) - 1 | (1u << 13) | (1u << 18);
            bool usefulPublicSource = rival.mzone.Concat(rival.szone).Any(card =>
                card is { IsFaceUp: true, effectsDisabled: false } &&
                (card.location == YgoConstants.LOCATION_MZONE || card.IsPendulumScale) &&
                CardDatabase.Get(card.code) is { IsMonster: true } info &&
                (info.DeckEffectCategories & relevantEffects) != 0);
            return usefulPublicSource && canSummon(prompt.spSummonable[index]) ? index : null;
        }

        private static bool ShouldSpendContractOnAvailableCost(DuelSession duel, byte player)
        {
            var own = duel.Players[player];
            int upkeep = ScheduledUpkeep(own);
            return upkeep > 0 && !HasActiveUpkeepPrevention(own) &&
                (upkeep >= own.lp - upkeep || upkeep + PublicAttackExposure(duel, player) >= own.lp);
        }

        private static bool NeedsUpkeepRescue(DuelSession duel, byte player)
        {
            var own = duel.Players[player];
            int upkeep = ScheduledUpkeep(own);
            if (upkeep <= 0 || own.lp <= 0 || HasActiveUpkeepPrevention(own)) return false;
            if (upkeep >= own.lp) return true;
            return upkeep + PublicAttackExposure(duel, player) >= own.lp &&
                !(duel.CurrentPhase == YgoConstants.PHASE_MAIN1 && DuelCombat.CanCloseBattleFromMain(duel, player));
        }

        private static int PublicAttackExposure(DuelSession duel, byte player)
        {
            int rival = 1 - player;
            var own = duel.Players[player];
            var rivalField = duel.Players[rival];
            int returningAttack = duel.PotentialReturningAttack(rival);
            if (own.mzone.All(card => card == null))
                return Math.Max(returningAttack, rivalField.mzone.Where(card => card is { IsFaceUp: true, IsAttack: true })
                    .Sum(card => Math.Max(0, card.attack)));
            int attack = Math.Max(DuelTactics.StrongestAttacker(rivalField), returningAttack);
            if (attack <= 0) return attack;

            // Budget one attack with public information. Do not predict that defenders are removed.
            bool pain = DuelCombat.HasNightmarePain(own);
            int weakest = own.mzone.Where(card => card is { IsFaceUp: true, IsAttack: true } &&
                    !DuelCombat.ReflectsAttack(card, pain))
                .Select(card => Math.Max(0, card.attack)).DefaultIfEmpty(attack).Min();
            return Math.Max(0, attack - weakest);
        }

        private static bool IsOwnMainPhase(DuelSession duel, byte player) => duel.TurnPlayer == player &&
            duel.CurrentPhase is YgoConstants.PHASE_MAIN1 or YgoConstants.PHASE_MAIN2;

        internal static int? ChooseUpkeepRescue(DuelSession session, DuelPrompt prompt,
            Func<int, SelectableCardItem, bool> canUse)
        {
            UpkeepRescues.Remove(session);
            if (prompt.messageType != YgoConstants.MSG_SELECT_IDLECMD || !IsOwnMainPhase(session, prompt.playerId))
                return null;

            var own = session.Players[prompt.playerId];
            if (!NeedsUpkeepRescue(session, prompt.playerId)) return null;

            if (own.mzone.Take(5).Any(card => card == null))
            {
                int lamia = prompt.activatable.FindIndex(item => item.controller == prompt.playerId && item.code == Lamia &&
                    item.location is YgoConstants.LOCATION_HAND or YgoConstants.LOCATION_GRAVE &&
                    IsDescription(item.description, Lamia, 0) && canUse(Activate, item));
                if (lamia >= 0)
                {
                    // The cost prompt arrives before CHAINING names Lamia as its source.
                    UpkeepRescues.Add(session, new UpkeepRescue
                        { native = session.NativePtr, turn = session.TurnNumber, player = prompt.playerId });
                    return (lamia << 16) | Activate;
                }
                if (ScheduledUpkeep(own) >= own.lp)
                {
                    int lance = prompt.activatable.FindIndex(item => item.controller == prompt.playerId &&
                        item.code == LanceSoldier && item.location == YgoConstants.LOCATION_GRAVE &&
                        IsDescription(item.description, LanceSoldier, 1) && canUse(Activate, item));
                    if (lance >= 0) return (lance << 16) | Activate;
                }
            }

            if (!CanTradeOrthrosForContract(session, prompt.playerId)) return null;
            int orthros = prompt.activatable.FindIndex(item => item.controller == prompt.playerId && item.code == Orthros &&
                item.location is YgoConstants.LOCATION_SZONE or YgoConstants.LOCATION_PZONE &&
                IsDescription(item.description, Orthros, 0) && canUse(Activate, item));
            if (orthros < 0)
                orthros = prompt.activatable.FindIndex(item => item.controller == prompt.playerId && item.code == Orthros &&
                    item.location == YgoConstants.LOCATION_HAND && item.description == PlacePendulumScale && canUse(Activate, item));
            return orthros < 0 ? null : (orthros << 16) | Activate;
        }

        private static bool CanTradeOrthrosForContract(DuelSession session, byte player) =>
            ScheduledUpkeep(session.Players[player]) >= session.Players[player].lp ||
            session.Players[1 - player].szone.Any(card => card != null);

        internal static int? ChooseOrthrosRescueTarget(DuelSession session, DuelPrompt prompt, uint announcedEffect)
        {
            if (announcedEffect != Orthros || prompt.SelectionHint != DuelTactics.Destroy ||
                !IsOwnMainPhase(session, prompt.playerId) || !NeedsUpkeepRescue(session, prompt.playerId))
                return null;

            var own = session.Players[prompt.playerId];
            int selectedRelief = prompt.unselectCandidates.Sum(item => ContractDamage(own, prompt.playerId, item));
            if (selectedRelief > 0 && ScheduledUpkeep(own) - selectedRelief < own.lp)
                return null;
            return FindUpkeepPayment(own, prompt);
        }

        private static int? ChooseUpkeepRescueCost(DuelSession session, DuelPrompt prompt, uint announcedEffect)
        {
            bool pending = UpkeepRescues.TryGetValue(session, out var rescue) &&
                rescue.native == session.NativePtr && rescue.turn == session.TurnNumber && rescue.player == prompt.playerId;
            UpkeepRescues.Remove(session);
            var source = session.SelectionChainLink;
            bool knownLamia = source is { code: Lamia, negated: false } && source.triggerPlayer == prompt.playerId &&
                source.triggerLoc is YgoConstants.LOCATION_HAND or YgoConstants.LOCATION_GRAVE;
            bool beforeChain = (pending || announcedEffect == Lamia) && source == null && session.CurrentChain.Count == 0;
            if ((!knownLamia && !beforeChain) ||
                prompt.SelectionHint != SendToGrave || !IsOwnMainPhase(session, prompt.playerId) ||
                prompt.candidates.Any(item => item.controller != prompt.playerId ||
                    item.location is not (YgoConstants.LOCATION_HAND or YgoConstants.LOCATION_MZONE or YgoConstants.LOCATION_SZONE)))
                return null;

            var own = session.Players[prompt.playerId];
            if (ShouldSpendContractOnAvailableCost(session, prompt.playerId)) return FindUpkeepPayment(own, prompt);

            int upkeep = ScheduledUpkeep(own);
            int exposure = PublicAttackExposure(session, prompt.playerId);
            if (upkeep <= StandbyDamage(DifferentDimensionContract) || exposure <= 0 ||
                upkeep * 2 + exposure < own.lp || HasActiveUpkeepPrevention(own) ||
                own.grave.Any(card => IsDarkContract(card.code)))
                return null;

            // Sending one Contract from hand still cannot fund the two-card banish effect from an empty Contract graveyard.
            return FindIndex(prompt.candidates, item => item.code == DifferentDimensionContract &&
                ContractDamage(own, prompt.playerId, item) > 0);
        }

        private static int ContractDamage(PlayerFieldSnapshot own, byte player, SelectableCardItem item) =>
            item.controller == player && item.location == YgoConstants.LOCATION_SZONE &&
            item.sequence < own.szone.Length && own.szone[item.sequence]?.code == item.code
                ? ActiveContractDamage(own.szone[item.sequence]) : 0;

        private static int? FindUpkeepPayment(PlayerFieldSnapshot own, DuelPrompt prompt) =>
            prompt.candidates.Select((item, index) => (item, index, damage: ContractDamage(own, prompt.playerId, item)))
                .Where(entry => entry.damage > 0).OrderByDescending(entry => entry.damage)
                .ThenBy(entry => entry.item.code == Gate).Select(entry => (int?)entry.index).FirstOrDefault();

        private static int StandbyDamage(uint code) => code switch
        {
            Gate or SwampKing or SpiritKing or 37209439 or 45974017 or DifferentDimensionContract or 9030160 or 9765723 => 1000,
            ForbiddenSwampKing or Entities => 2000,
            _ => 0,
        };

        internal static int? ChooseScalesAgainstBackrow(DuelSession session, DuelPrompt prompt,
            Func<int, SelectableCardItem, bool> canUse)
        {
            if (session.CurrentPhase != YgoConstants.PHASE_MAIN1 || session.TurnPlayer != prompt.playerId) return null;
            var own = session.Players[prompt.playerId];
            var rival = session.Players[1 - prompt.playerId];
            if (!NeedsScalesAgainstBackrow(own, rival) ||
                own.mzone.Any(card => card?.code == Gilgamesh) ||
                !(own.hand.Any(card => IsLevelMonster(card.code) && CardDatabase.Get(card.code)?.IsPendulum == true) ||
                    own.mzone.Any(card => card?.IsFaceUp == true && CardDatabase.Get(card.code)?.IsPendulum == true)))
                return null;
            // Scales leave a way to rebuild if the opponent answers the first attackers with set cards.
            int index = prompt.spSummonable.FindIndex(item => item.code == Gilgamesh && item.controller == prompt.playerId &&
                canUse(SpecialSummon, item));
            return index < 0 ? null : (index << 16) | SpecialSummon;
        }

        internal static bool ReserveScalesForGilgamesh(DuelSession session, DuelPrompt prompt, SelectableCardItem effect)
        {
            if (effect.description != PlacePendulumScale || !IsSet(effect.code, DdSet)) return false;
            var own = session.Players[prompt.playerId];
            if (!NeedsScalesAgainstBackrow(own, session.Players[1 - prompt.playerId]) ||
                !own.extra.Any(card => card.code == Gilgamesh)) return false;
            bool ready = prompt.spSummonable.Any(card => card.code == Gilgamesh);
            // Griffin can follow a normal D/D summon without placing a scale first.
            return ready || own.hand.Any(card => card.code == Griffin) &&
                prompt.summonable.Any(card => card.code != Griffin && IsSet(card.code, DdSet));
        }

        private static bool NeedsScalesAgainstBackrow(PlayerFieldSnapshot own, PlayerFieldSnapshot rival) =>
            own.lp > 1000 && own.szone[0] == null && own.szone[4] == null && own.szone[6] == null && own.szone[7] == null &&
            !rival.mzone.Any(card => card?.IsFaceUp == true) && rival.szone.Count(card => card?.IsFaceUp == false) >= 2;

        internal static int? ChooseEarlyPendulumRecovery(DuelSession session, DuelPrompt prompt,
            Func<int, SelectableCardItem, bool> canUse)
        {
            if (prompt.messageType != YgoConstants.MSG_SELECT_IDLECMD || session.TurnNumber > 2 ||
                session.TurnPlayer != prompt.playerId || session.CurrentPhase != YgoConstants.PHASE_MAIN1)
                return null;

            var own = session.Players[prompt.playerId];
            if (!IsDddDeck(own) || !own.mzone.Any(card =>
                card is { code: Gilgamesh, IsFaceUp: true, effectsDisabled: false }))
                return null;

            var left = own.szone[6] ?? own.szone[0];
            var right = own.szone[7] ?? own.szone[4];
            bool ActiveScale(LiveCardState card) => card is { IsFaceUp: true, effectsDisabled: false } &&
                IsSet(card.code, DdSet) && CardDatabase.Get(card.code)?.IsPendulum == true;
            if (!ActiveScale(left) || !ActiveScale(right) || PendulumTurnPlan.ReadyFollowUps(own) <= 0 ||
                !own.extra.Any(card => card.IsFaceUp && IsLevelMonster(card.code) &&
                    CardDatabase.Get(card.code)?.IsPendulum == true &&
                    IsBetween(card.level, (int)left.lscale, (int)right.rscale)))
                return null;

            // Recover an available body before ending the turn and setting its supporting Quick-Play cards.
            int index = prompt.spSummonable.FindIndex(item => item.controller == prompt.playerId &&
                item.location is YgoConstants.LOCATION_SZONE or YgoConstants.LOCATION_PZONE &&
                IsSet(item.code, DdSet) && CardDatabase.Get(item.code)?.IsPendulum == true &&
                canUse(SpecialSummon, item));
            return index < 0 ? null : (index << 16) | SpecialSummon;
        }

        internal static int? ChooseIdle(DuelSession session, DuelPrompt prompt, Func<int, SelectableCardItem, bool> canUse)
        {
            if (prompt.messageType != YgoConstants.MSG_SELECT_IDLECMD) return null;
            var own = session.Players[prompt.playerId];
            if (ChooseUpkeepRescue(session, prompt, canUse) is int rescue) return rescue;
            if (!IsDddDeck(own)) return null;

            var rival = session.Players[1 - prompt.playerId];
            var board = own.mzone.Where(card => card != null && card.IsFaceUp).ToArray();
            var left = own.szone[6] ?? own.szone[0];
            var right = own.szone[7] ?? own.szone[4];
            bool openScales = left == null && right == null;
            bool opponentHasMonster = rival.mzone.Any(card => card != null && card.IsFaceUp);
            bool opponentHasBackrow = rival.szone.Any(card => card != null);
            bool hasContract = own.szone.Any(card => card != null && card.IsFaceUp && IsDarkContract(card.code));
            bool hasDdd = board.Any(card => IsSet(card.code, DdSet));
            bool hasSpareBody = board.Count(card => IsSet(card.code, DdSet)) >= 2;
            bool hasFusion = board.Any(card => card.code is Genghis or HighGenghis);
            bool hasPendulumTargets = own.hand.Any(card => IsLevelMonster(card.code)) ||
                own.extra.Any(card => card.IsFaceUp && IsLevelMonster(card.code));
            bool hasLinkMaterialToRecover = board.Any(card => IsLevelMonster(card.code) && CardDatabase.Get(card.code).IsPendulum);

            int? Action(List<SelectableCardItem> list, int command, Func<SelectableCardItem, bool> fits)
            {
                int index = list.FindIndex(item => item.controller == prompt.playerId && fits(item) && canUse(command, item));
                return index < 0 ? null : (index << 16) | command;
            }

            int? Normal(uint code) => Action(prompt.summonable, NormalSummon, item => item.code == code);
            int? Special(uint code) => Action(prompt.spSummonable, SpecialSummon, item => item.code == code);
            int? Effect(uint code, uint location, int index = -1) => Action(prompt.activatable, Activate, item =>
                item.code == code && item.location == location && item.description != PlacePendulumScale &&
                (index < 0 || IsDescription(item.description, code, index)));

            // Establish a way to find the part of the combo that the hand is missing.
            var search = Effect(Gate, YgoConstants.LOCATION_HAND) ?? Effect(Gate, YgoConstants.LOCATION_SZONE)
                ?? Effect(Solomon, YgoConstants.LOCATION_MZONE);
            if (search.HasValue) return search;
            if (!own.hand.Any(card => card.code == Gate) && !own.szone.Any(card => card?.code == Gate))
            {
                var starter = Normal(Kepler);
                if (starter.HasValue) return starter;
            }

            // Free monsters already available in hand or in the scales can unlock a new line.
            // Resolving the revival first leaves the Fusion monster alive for its follow-up.
            var pendulum = Action(prompt.spSummonable, SpecialSummon, item =>
                (item.location is YgoConstants.LOCATION_SZONE or YgoConstants.LOCATION_PZONE) &&
                IsSet(item.code, DdSet) && CardDatabase.Get(item.code)?.IsPendulum == true);
            if (pendulum.HasValue) return pendulum;
            var extension = Effect(SwirlSlime, YgoConstants.LOCATION_GRAVE) ??
                Effect(Griffin, YgoConstants.LOCATION_HAND, 1) ??
                Effect(ScaleSurveyor, YgoConstants.LOCATION_HAND, 0);
            if (extension.HasValue) return extension;

            // Clear a visible opposing monster once a spare D/D can pay Ragnarok's cost.
            if (opponentHasMonster && hasSpareBody)
            {
                var removal = Effect(Ragnarok, YgoConstants.LOCATION_MZONE, 2);
                if (removal.HasValue) return removal;
            }

            // Use the Rank 4 to find a Contract before committing it as material.
            if (!hasContract && Special(Solomon) is int contractSearch) return contractSearch;

            // Link into scales before overlaying the same bodies into an end-board monster.
            if (openScales && own.deckCount >= 2 && own.lp > 1000 &&
                !board.Any(card => card.code == Gilgamesh) && (hasPendulumTargets || hasLinkMaterialToRecover))
            {
                var openPendulumLine = Special(Gilgamesh);
                if (openPendulumLine.HasValue) return openPendulumLine;
            }

            // Rebuild missing bodies from hand or grave. The native prompt reflects interruptions
            // and summon locks, so an effect that failed does not make later steps mandatory.
            if (!hasFusion || !hasSpareBody)
            {
                var fusionFromHand = Effect(SwirlSlime, YgoConstants.LOCATION_HAND);
                if (fusionFromHand.HasValue) return fusionFromHand;
            }

            var normal = Normal(Copernicus) ?? Normal(Kepler);
            if (normal.HasValue) return normal;

            var extensionFromGrave = Effect(NecroSlime, YgoConstants.LOCATION_GRAVE) ??
                Effect(SwirlSlime, YgoConstants.LOCATION_HAND) ??
                Effect(SwampKing, YgoConstants.LOCATION_SZONE) ??
                Effect(SwampKing, YgoConstants.LOCATION_HAND);
            if (extensionFromGrave.HasValue) return extensionFromGrave;

            var buildScaleFromHand = Action(prompt.activatable, Activate, item =>
                item.location == YgoConstants.LOCATION_HAND && item.description == PlacePendulumScale &&
                CanBuildUsefulScales(own, item, left, right));
            if (buildScaleFromHand.HasValue) return buildScaleFromHand;

            // Choose interaction that addresses the current board, and check its costs.
            var siegfried = Special(Siegfried);
            var machinex = Special(Machinex);
            bool canPayForMachinex = hasContract || board.Any(card =>
                IsSet(card.code, DddSet) && card.overlayCodes.Count >= 1);
            if (opponentHasBackrow && siegfried.HasValue && !board.Any(card => card.code == Siegfried))
                return siegfried;
            if (machinex.HasValue && canPayForMachinex && (opponentHasMonster || !siegfried.HasValue))
                return machinex;
            if (siegfried.HasValue && !board.Any(card => card.code == Siegfried)) return siegfried;

            // A one-material Machinex without a Contract cannot use its interaction. If
            // overlaying now is the only move left, preserve the established D/D board.
            if (machinex.HasValue && !canPayForMachinex && hasDdd && prompt.canEp && !prompt.canBp &&
                prompt.spSummonable.All(item => item.code == Machinex || !canUse(SpecialSummon, item)) &&
                !prompt.summonable.Any() && !prompt.sSetable.Any() &&
                !prompt.activatable.Any(item => canUse(Activate, item)))
                return 7;
            return null;
        }

        internal static int? ChooseContractRescueCard(DuelSession session, DuelPrompt prompt, uint announcedEffect)
        {
            if (prompt.messageType != YgoConstants.MSG_SELECT_CARD || prompt.min != 1 || prompt.max != 1 ||
                prompt.candidates.Count == 0)
                return null;

            if (ChooseUpkeepRescueCost(session, prompt, announcedEffect) is int rescue) return rescue;
            var source = OwnChainSource(session, prompt.playerId);
            if (!IsOwnMainPhase(session, prompt.playerId) || !NeedsUpkeepRescue(session, prompt.playerId))
                return null;

            var own = session.Players[prompt.playerId];
            if (prompt.SelectionHint == DuelTactics.Destroy && (source?.code ?? announcedEffect) == LanceSoldier)
                return FindUpkeepPayment(own, prompt);
            if (source == null ||
                prompt.candidates.Any(card => card.controller != prompt.playerId || card.location != YgoConstants.LOCATION_DECK))
                return null;

            bool hasSummonSpace = own.mzone.Take(5).Any(card => card == null);
            if (prompt.SelectionHint == DuelTactics.AddToHand && source.code is Gate or Solomon or CountSurveyor)
            {
                if (hasSummonSpace && own.hand.Concat(own.grave).Any(card => card.code == Lamia)) return null;
                if (hasSummonSpace &&
                    FindIndex(prompt.candidates, card => card.code == Lamia) is int lamia)
                    return lamia;
                if (CanTradeOrthrosForContract(session, prompt.playerId) && (own.szone[0] == null || own.szone[4] == null) &&
                    !own.hand.Concat(own.szone).Any(card => card?.code == Orthros))
                    return FindIndex(prompt.candidates, card => card.code == Orthros);
            }
            if (prompt.SelectionHint == SendToGrave && source.code == Copernicus && hasSummonSpace && ScheduledUpkeep(own) >= own.lp &&
                !own.grave.Any(card => card.code == LanceSoldier))
                return FindIndex(prompt.candidates, card => card.code == LanceSoldier);
            return null;
        }

        internal static int? ChooseCard(DuelSession session, DuelPrompt prompt)
        {
            if (prompt.messageType != YgoConstants.MSG_SELECT_CARD || prompt.min != 1 || prompt.max != 1 ||
                prompt.candidates.Count == 0)
                return null;

            var source = OwnChainSource(session, prompt.playerId);
            if (source == null) return null;
            var own = session.Players[prompt.playerId];
            if (source.code == Machinex && IsDescription(source.description, Machinex, 2) &&
                prompt.SelectionHint == DuelTactics.Destroy && ShouldSpendContractOnAvailableCost(session, prompt.playerId) &&
                FindUpkeepPayment(own, prompt) is int destroyContract)
                return destroyContract;
            if (!IsDddDeck(own)) return null;
            bool OnlyFrom(uint location) => prompt.candidates.All(card =>
                card.controller == prompt.playerId && (card.location & ~YgoConstants.LOCATION_OVERLAY) == location);
            bool HasInHand(uint code) => own.hand.Any(card => card.code == code);
            bool OnField(uint code) => own.mzone.Any(card => card?.IsFaceUp == true && card.code == code);
            int? Find(uint code) => FindIndex(prompt.candidates, card => card.code == code);

            if (source.code is Gate or Solomon or CountSurveyor && OnlyFrom(YgoConstants.LOCATION_DECK))
            {
                bool hasDddBody = own.mzone.Any(card => card != null && card.IsFaceUp && IsSet(card.code, DdSet));
                bool hasPendulum = own.mzone.Concat(own.szone).Any(card =>
                    card?.IsFaceUp == true && CardDatabase.Get(card.code)?.IsPendulum == true && IsSet(card.code, DdSet));
                if (hasPendulum && !HasInHand(ScaleSurveyor) && !OnField(ScaleSurveyor) && Find(ScaleSurveyor) is int freeBody)
                    return freeBody;
                if (hasDddBody && !HasInHand(Griffin))
                {
                    var extender = Find(Griffin);
                    if (extender.HasValue) return extender;
                }
                if (!HasInHand(SwirlSlime) && own.hand.Any(card => IsSet(card.code, DdSet)) &&
                    own.extra.Any(card => card.code == Genghis))
                {
                    var starter = Find(SwirlSlime);
                    if (starter.HasValue) return starter;
                }
                if (!HasInHand(CountSurveyor) && !OnField(CountSurveyor) &&
                    own.hand.Any(card => IsSet(card.code, DdSet)) && Find(CountSurveyor) is int deployable)
                    return deployable;
                if (!HasInHand(Copernicus) && Find(Copernicus) is int millStarter) return millStarter;
                if (source.code == Solomon && !HasInHand(Gate) && !own.szone.Any(card => card?.IsFaceUp == true && card.code == Gate))
                    return Find(Gate) ?? Find(Kepler);
                return Find(Kepler);
            }

            if (source.code == SpiritKing && OnlyFrom(YgoConstants.LOCATION_DECK))
                return (!OnField(CountSurveyor) ? Find(CountSurveyor) : null) ?? Find(Kepler) ?? Find(ScaleSurveyor);

            if (source.code == Kepler && OnlyFrom(YgoConstants.LOCATION_DECK) &&
                prompt.candidates.All(card => IsDarkContract(card.code)))
            {
                bool gateAlreadyAvailable = HasInHand(Gate) || own.szone.Any(card => card?.code == Gate);
                if (!gateAlreadyAvailable) return Find(Gate) ?? Find(SpiritKing) ?? Find(SwampKing);
                if (!HasInHand(SpiritKing) && !own.szone.Any(card => card?.code == SpiritKing) && Find(SpiritKing) is int deployFromDeck)
                    return deployFromDeck;
                if (!HasInHand(SwampKing) && !own.szone.Any(card => card?.code == SwampKing))
                    return Find(SwampKing);
            }

            if (source.code == Copernicus && OnlyFrom(YgoConstants.LOCATION_DECK) &&
                prompt.candidates.All(card => IsSet(card.code, DdSet) || IsDarkContract(card.code)))
            {
                if (own.grave.Any(card => IsSet(card.code, DdSet) && card.code != NecroSlime) &&
                    !own.grave.Any(card => card.code == NecroSlime))
                    return Find(NecroSlime) ?? Find(SwirlSlime);
                if (own.hand.Any(card => IsSet(card.code, DdSet)))
                    return Find(SwirlSlime) ?? Find(NecroSlime);
            }

            bool fusionEffect = source.code is SwirlSlime or NecroSlime or SwampKing;
            if (fusionEffect && OnlyFrom(YgoConstants.LOCATION_EXTRA))
            {
                bool alreadyHasReviver = own.mzone.Any(card => card != null && card.IsFaceUp && card.code == Genghis);
                return alreadyHasReviver ? Find(HighGenghis) ?? Find(Genghis) : Find(Genghis) ?? Find(HighGenghis);
            }

            if (source.code == SwirlSlime && source.triggerLoc == YgoConstants.LOCATION_GRAVE &&
                OnlyFrom(YgoConstants.LOCATION_HAND))
                return Find(Ragnarok) ?? Find(Copernicus) ?? Find(Griffin) ?? Find(Kepler);

            if ((source.code is Genghis or HighGenghis or Ragnarok) && OnlyFrom(YgoConstants.LOCATION_GRAVE))
                return Find(Ragnarok) ?? Find(Griffin) ?? Find(Lamia) ?? Find(Copernicus);

            return null;
        }

        internal static int? ChooseOption(DuelSession session, DuelPrompt prompt)
        {
            if (prompt.messageType != YgoConstants.MSG_SELECT_OPTION || prompt.options.Count != 2)
                return null;
            int destroyContract = prompt.options.FindIndex(description => IsDescription(description, Machinex, 5));
            if (destroyContract >= 0 && IsDescription(prompt.options[1 - destroyContract], Machinex, 4) &&
                OwnChainSource(session, prompt.playerId) is { code: Machinex } source &&
                IsDescription(source.description, Machinex, 2) && ShouldSpendContractOnAvailableCost(session, prompt.playerId))
                return destroyContract;
            int search = prompt.options.FindIndex(description => IsDescription(description, Kepler, 3));
            if (search < 0 || !IsDescription(prompt.options[1 - search], Kepler, 2))
                return null;

            var own = session.Players[prompt.playerId];
            bool Available(uint code) => own.hand.Any(card => card.code == code) || own.szone.Any(card => card?.code == code);
            bool canUseModernContract = own.extra.Concat(own.mzone).Concat(own.grave).Any(card => card?.code == Solomon);
            return IsDddDeck(own) &&
                (!Available(Gate) || (canUseModernContract && !Available(SwampKing) && !Available(SpiritKing))) ? search : null;
        }

        internal static int? ChooseScale(DuelSession session, DuelPrompt prompt)
        {
            if (prompt.messageType != YgoConstants.MSG_SELECT_UNSELECT_CARD || prompt.finishable ||
                prompt.min != 2 || prompt.max != 2 || prompt.unselectCandidates.Count > 1 ||
                prompt.candidates.Count == 0)
                return null;
            var source = OwnChainSource(session, prompt.playerId);
            if (source?.code != Gilgamesh || !IsDescription(source.description, Gilgamesh, 0)) return null;
            bool IsScale(SelectableCardItem item) => item.controller == prompt.playerId &&
                item.location == YgoConstants.LOCATION_DECK && IsSet(item.code, DdSet) &&
                CardDatabase.Get(item.code)?.IsPendulum == true;
            if (!prompt.candidates.All(IsScale) || !prompt.unselectCandidates.All(IsScale)) return null;

            var own = session.Players[prompt.playerId];
            var levels = own.hand.Concat(own.extra.Where(card => card.IsFaceUp))
                .Where(card => IsLevelMonster(card.code))
                .Select(card => CardDatabase.Get(card.code).level)
                .ToArray();

            int best = -1, mostReachable = -1, widest = -1;
            for (int i = 0; i < prompt.candidates.Count; i++)
            {
                var candidate = prompt.candidates[i];
                IEnumerable<SelectableCardItem> partners = prompt.unselectCandidates.Count == 0
                    ? prompt.candidates : prompt.unselectCandidates;
                foreach (var partner in partners)
                {
                    if (candidate.code == partner.code) continue;
                    int a = (int)CardDatabase.Get(candidate.code).lscale;
                    int b = (int)CardDatabase.Get(partner.code).lscale;
                    int reachable = levels.Count(level => IsBetween(level, a, b));
                    int width = Math.Abs(a - b);
                    if (reachable < mostReachable || reachable == mostReachable && width <= widest) continue;
                    best = i;
                    mostReachable = reachable;
                    widest = width;
                }
            }
            return best < 0 ? null : best;
        }

        private static bool CanBuildUsefulScales(PlayerFieldSnapshot own, SelectableCardItem item, LiveCardState left, LiveCardState right)
        {
            var card = CardDatabase.Get(item.code);
            if (card?.IsPendulum != true || !IsSet(item.code, DdSet) || left != null && right != null) return false;
            var existing = left ?? right;
            if (existing != null && (!existing.IsFaceUp || CardDatabase.Get(existing.code)?.IsPendulum != true))
                return false;

            bool CanSummonWith(int first, int second, LiveCardState partner)
            {
                return own.hand.Any(target => target.sequence != item.sequence && target != partner &&
                        IsLevelMonster(target.code) && IsBetween(CardDatabase.Get(target.code).level, first, second)) ||
                    own.extra.Any(target => target.IsFaceUp && IsLevelMonster(target.code) &&
                        IsBetween(CardDatabase.Get(target.code).level, first, second));
            }

            if (existing != null)
            {
                int first = left != null ? (int)existing.lscale : (int)card.lscale;
                int second = right != null ? (int)existing.rscale : (int)card.rscale;
                return CanSummonWith(first, second, null);
            }
            return own.hand.Any(partner => partner.sequence != item.sequence &&
                IsSet(partner.code, DdSet) && CardDatabase.Get(partner.code)?.IsPendulum == true &&
                CanSummonWith((int)card.lscale, (int)CardDatabase.Get(partner.code).rscale, partner));
        }

        private static bool IsBetween(uint level, int a, int b) => level > Math.Min(a, b) && level < Math.Max(a, b);

        private static bool IsLevelMonster(uint code) =>
            CardDatabase.Get(code) is CardInfo info && info.IsMonster && !info.IsXyz && !info.IsLink && info.level != 0 && IsSet(code, DdSet);

        internal static bool IsDarkContract(uint code) => IsSet(code, DarkContractSet);

        private static bool IsSet(uint code, uint target)
        {
            ulong sets = CardDatabase.Get(code)?.setcode ?? 0;
            uint subtype = target & 0xf000;
            while (sets != 0)
            {
                uint entry = (uint)(sets & 0xffff);
                if ((entry & 0x0fff) == (target & 0x0fff) && (entry & subtype) == subtype)
                    return true;
                sets >>= 16;
            }
            return false;
        }

        internal static bool IsDddDeck(PlayerFieldSnapshot own) =>
            own.extra.Count(card => IsSet(card.code, DddSet)) >= 2 &&
            (own.extra.Any(card => card.code is Gilgamesh or Machinex) ||
             own.mzone.Any(card => card != null && card.IsFaceUp && (card.code is Gilgamesh or Machinex)));

        // Some target prompts arrive before the effect appears in the chain.
        // Keep the generic chooser whenever the engine has not identified a unique source.
        private static ChainLinkInfo OwnChainSource(DuelSession session, byte player)
        {
            var link = session.SelectionChainLink;
            return link != null && link.triggerPlayer == player && !link.negated ? link : null;
        }

        private static bool IsDescription(ulong description, uint code, int index) =>
            CardDatabase.GetDescriptionCardCode(description) == code && (description & DescriptionIndexMask) == (uint)index;

        private static int? FindIndex(List<SelectableCardItem> items, Predicate<SelectableCardItem> predicate)
        {
            int index = items.FindIndex(predicate);
            return index < 0 ? null : index;
        }
    }
}
