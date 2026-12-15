using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using YGOPortable.Core;

namespace YGOPortable.AI
{
    internal static class DuelCombat
    {
        private const int Lethal = 100000;
        internal const int EstimatedSetMonsterDefense = 1550;
        private const int BattleReplayBudgetMilliseconds = 80;
        private const int EffectReplayBudgetMilliseconds = 200;
        private const int AccesscodeReplayBudgetMilliseconds = 300;
        private const uint UtopiaDragonar = 95134948;
        private const uint NightmarePain = 65261141;
        private const uint LovingDefender = 47172959;
        internal const uint FlashFusion = 17236839;
        internal const uint BrandedInRed = 82738008;
        internal const uint FlambergeDragon = 48452496;
        internal const uint IpMasquerena = 65741786;
        internal const uint BulletTrain = 52481437;
        private const ulong ReduceAttackerToZero = ((ulong)UtopiaDragonar << 20) | 1;

        internal static bool OpenLethal(DuelSession duel, byte player)
        {
            var rival = duel.Players[1 - player];
            return rival.lp > 0 && rival.mzone.All(card => card == null) && rival.szone.All(card => card == null) &&
                VisibleAttackTotal(duel.Players[player]) >= rival.lp;
        }

        internal static int VisibleAttackTotal(PlayerFieldSnapshot field) => field.mzone
            .Where(card => card?.IsFaceUp == true && card.IsAttack).Sum(card => Math.Max(0, card.attack));

        internal static bool IsYubel(uint code) => code is 78371393 or 4779091 or 31764700 or 90829280 or 80453041 or 47172959;

        internal static bool HasNightmarePain(PlayerFieldSnapshot side) =>
            side.szone.Any(card => card is { code: NightmarePain, IsFaceUp: true, effectsDisabled: false });

        internal static bool ForcesReflectorTargets(PlayerFieldSnapshot side) =>
            HasNightmarePain(side) && side.mzone.Any(card => card?.IsFaceUp == true && IsYubel(card.code));

        // Geistgrinder gives the opposing player 3000 LP when it battles a Yubel monster.
        internal static bool GivesForcedYubelHeal(LiveCardState card, PlayerFieldSnapshot rival) =>
            card is { code: 26913989, IsFaceUp: true, effectsDisabled: false } && ForcesReflectorTargets(rival);

        internal static bool OnlyReflectingTargets(DuelSession duel, byte player)
        {
            var rival = duel.Players[1 - player];
            if (!HasNightmarePain(rival) || HasNightmarePain(duel.Players[player])) return false;

            // Nightmare Pain redirects battle damage. Loving Defender also burns for the attacker's
            // ATK at the end of the Damage Step, even when it is in Defense Position.
            bool forced = false;
            foreach (var card in rival.mzone)
            {
                if (card?.IsFaceUp != true || !IsYubel(card.code)) continue;
                if (!(card.IsAttack && card.attack == 0) && (card.code != LovingDefender || card.effectsDisabled))
                    return false;
                forced = true;
            }
            return forced;
        }

        internal static bool HasCompulsoryReflectionLethal(DuelSession duel, byte player, int addedAttack = 0)
        {
            var own = duel.Players[player];
            if (own.lp <= 0 || !OnlyReflectingTargets(duel, player)) return false;

            long attack = own.mzone.Where(card => card is { IsFaceUp: true, IsAttack: true, attack: > 0 } &&
                !HasBulletTrainAttackCost(card)).Sum(card => (long)card.attack);
            return attack + addedAttack >= own.lp;
        }

        internal static bool AddsCompulsoryReflectionLethal(DuelSession duel, byte player, int attack) =>
            attack > 0 && !HasCompulsoryReflectionLethal(duel, player) && HasCompulsoryReflectionLethal(duel, player, attack);

        internal static bool IsLethalCompulsoryBattlePrompt(DuelSession duel, DuelPrompt prompt)
        {
            if (prompt.canM2 || prompt.canEp || prompt.activatable.Count != 0 ||
                !HasCompulsoryReflectionLethal(duel, prompt.playerId)) return false;

            var own = duel.Players[prompt.playerId];
            return prompt.attackable.Where(card => !card.directAttackable).Select(card => card.sequence).Distinct()
                .Select(sequence => GetMonster(own, sequence))
                .Where(card => card is { IsFaceUp: true, IsAttack: true, attack: > 0 } && !HasBulletTrainAttackCost(card))
                .Sum(card => (long)card.attack) >= own.lp;
        }

        internal static int? ChooseCompulsoryReflectionRemoval(DuelSession duel, DuelPrompt prompt)
        {
            byte player = prompt.playerId;
            if (!duel.MainPhaseRequiresBattle || duel.CurrentPhase != YgoConstants.PHASE_MAIN1 || duel.TurnPlayer != player ||
                prompt.messageType != YgoConstants.MSG_SELECT_CARD ||
                prompt.min != 1 || prompt.max != 1 || prompt.SelectionHint is not
                    (DuelTactics.Destroy or DuelTactics.Banish or DuelTactics.SendToGrave or DuelTactics.ReturnToHand) ||
                (duel.SelectionChainLink ?? duel.CurrentChain.LastOrDefault(link => !link.Resolved))?.triggerPlayer != player ||
                !HasCompulsoryReflectionLethal(duel, player))
                return null;

            int index = prompt.candidates.FindIndex(card => card.code == NightmarePain &&
                IsOpposingPainSlot(duel, player, card.controller, card.location, card.sequence));
            return index >= 0 ? index : null;
        }

        internal static bool IsOptionalPhantomAgainstPainRemoval(DuelSession duel, DuelPrompt prompt, byte player,
            SelectableCardItem response)
        {
            const uint phantomOfYubel = 80453041;
            if (prompt.forced || response.code != phantomOfYubel || !HasCompulsoryReflectionLethal(duel, player) ||
                duel.CurrentChain.LastOrDefault() is not { PublicTargets: { Count: 1 } } removal ||
                duel.Players[1 - player].mzone.Count(card => card?.IsFaceUp == true && IsYubel(card.code)) != 1)
                return false;

            // Declining leaves the Spell exposed. Responding Tributes the only visible forced target.
            var target = removal.PublicTargets[0];
            return IsOpposingPainSlot(duel, player, target.Controller, target.Location, target.Sequence);
        }

        private static bool IsOpposingPainSlot(DuelSession duel, byte player, byte controller, uint location, uint sequence) =>
            controller == 1 - player && location == YgoConstants.LOCATION_SZONE &&
            sequence < duel.Players[controller].szone.Length &&
            duel.Players[controller].szone[sequence] is { code: NightmarePain, IsFaceUp: true, effectsDisabled: false };

        internal static bool ReflectsAttack(LiveCardState defender, bool pain) => defender.IsFaceUp &&
            (pain && IsYubel(defender.code) || !defender.effectsDisabled &&
                (defender.code == LovingDefender || defender.IsAttack && defender.code is 78371393 or 4779091 or 31764700));

        internal static LiveCardState FindNightmarePainTarget(PlayerFieldSnapshot own, PlayerFieldSnapshot rival,
            uint attackerCode, int attack, int minimumDamage)
        {
            if (!IsYubel(attackerCode) || !HasNightmarePain(own) || ForcesReflectorTargets(rival)) return null;
            bool rivalPain = HasNightmarePain(rival);
            return rival.mzone.FirstOrDefault(defender => defender?.IsFaceUp == true &&
                !ReflectsAttack(defender, rivalPain) && BattleDefense(defender) - Math.Max(0, attack) >= minimumDamage);
        }

        internal static bool BattleTrickImprovesOutcome(DuelSession duel, byte player, DuelTactics.BattleTrick trick)
        {
            if (!duel.HasActiveAttack || duel.AttackerCon >= duel.Players.Length ||
                duel.AttackerLoc != YgoConstants.LOCATION_MZONE ||
                duel.AttackerSeq >= duel.Players[duel.AttackerCon].mzone.Length ||
                duel.Players[duel.AttackerCon].mzone[duel.AttackerSeq] is not { IsFaceUp: true } attacker)
                return false;

            var own = duel.Players[player];
            var rival = duel.Players[1 - player];
            bool attacking = duel.AttackerCon == player;
            int originalAttack = Math.Max(0, attacker.attack);
            if (duel.TargetLoc == 0)
                return trick.AppliesTo(attacker) &&
                    ((attacking && originalAttack < rival.lp && Adjust(originalAttack, 0) >= rival.lp &&
                    !trick.DefenseOnly && !trick.ReducesStat && !trick.OpponentOnly) ||
                    (attacking && trick.Change == DuelTactics.BattleChange.DoubleDamage &&
                        originalAttack < rival.lp && originalAttack * 2 >= rival.lp) ||
                    (!attacking && PreventsDirectLethal()));

            if (duel.TargetCon >= duel.Players.Length || duel.TargetLoc != YgoConstants.LOCATION_MZONE ||
                duel.TargetSeq >= duel.Players[duel.TargetCon].mzone.Length ||
                duel.Players[duel.TargetCon].mzone[duel.TargetSeq] is not { IsFaceUp: true } defender ||
                ReflectsAttack(defender, HasNightmarePain(duel.Players[duel.TargetCon])))
                return false;

            int originalDefense = Math.Max(0, defender.IsDefense ? defender.defense : defender.attack);
            int newAttack = originalAttack, newDefense = originalDefense;
            if (attacking != trick.ReducesStat)
            {
                if (trick.DefenseOnly || (attacking && trick.OpponentOnly) || !trick.AppliesTo(attacker)) return false;
                newAttack = Adjust(originalAttack, originalDefense);
            }
            else
            {
                if (trick.DefenseOnly && !defender.IsDefense || !attacking && trick.OpponentOnly || !trick.AppliesTo(defender))
                    return false;
                newDefense = Adjust(originalDefense, originalAttack);
            }
            int before = attacking ? originalAttack - originalDefense : originalDefense - originalAttack;
            int after = attacking ? newAttack - newDefense : newDefense - newAttack;
            int oppDamage = attacking && (!defender.IsDefense || Pierces(attacker)) ? Math.Max(0, before) : 0;
            int newOppDamage = attacking && (!defender.IsDefense || Pierces(attacker) || trick.Change == DuelTactics.BattleChange.Pierce)
                ? Math.Max(0, after) : 0;
            if (trick.Change == DuelTactics.BattleChange.DoubleDamage) newOppDamage *= 2;
            if (trick.EndPhaseDestruction)
                return oppDamage < rival.lp && newOppDamage >= rival.lp || before <= -own.lp && after > -own.lp;
            return after > before && (before < 0 && after >= 0 || before == 0 && after > 0 ||
                before <= -own.lp && after > -own.lp) || oppDamage < rival.lp && newOppDamage >= rival.lp;

            bool PreventsDirectLethal() => trick.ReducesStat && !trick.DefenseOnly &&
                originalAttack >= own.lp && Adjust(originalAttack, 0) < own.lp;

            int Adjust(int stat, int other) => Math.Max(0, trick.Change switch
            {
                DuelTactics.BattleChange.Increase => stat + trick.Amount,
                DuelTactics.BattleChange.Decrease => stat - trick.Amount,
                DuelTactics.BattleChange.Double => stat * 2,
                DuelTactics.BattleChange.Half => stat / 2,
                DuelTactics.BattleChange.Zero => 0,
                DuelTactics.BattleChange.OpposingAttack => stat + other,
                _ => stat,
            });
        }

        internal static bool CanWinWithExoddBlaze(PlayerFieldSnapshot own, PlayerFieldSnapshot rival, uint sequence)
        {
            if (sequence >= own.mzone.Length || own.mzone[sequence] is not { IsFaceUp: true, IsAttack: true } attacker)
                return false;
            var blockers = rival.mzone.Where(card => card != null).ToArray();
            if (blockers.Length > 1) return false;
            int damage = Math.Max(0, attacker.baseAttack) + 10000;
            if (blockers.Length == 0) return damage >= rival.lp;
            var blocker = blockers[0];
            return blocker.IsFaceUp && !ReflectsAttack(blocker, HasNightmarePain(rival)) &&
                damage - Math.Max(0, blocker.IsDefense ? blocker.defense : blocker.attack) >= rival.lp;
        }

        internal static int CountFavorableBattles(IEnumerable<int> attacks, IEnumerable<int> defenses)
        {
            var thresholds = defenses.OrderBy(value => value).ToArray();
            int matched = 0;
            foreach (int attack in attacks.OrderBy(value => value))
            {
                if (matched == thresholds.Length) break;
                if (attack > thresholds[matched]) matched++;
            }
            return matched;
        }

        internal static bool IsWeakBattleLiability(int attack, int opposingAttack, int lifePoints) =>
            attack < 1800 && opposingAttack > Math.Max(0, attack) && opposingAttack >= lifePoints;

        // Project the optional Ritual trigger on a separate board. Actual battles always use engine prompts.
        internal static bool ProjectVishnu(DuelSession duel, byte player, out bool lethal)
        {
            lethal = false;
            var rival = duel.Players[1 - player];
            if (rival.szone.Any(SkillDrain) || duel.Players[player].szone.Any(SkillDrain)) return false;
            static bool SkillDrain(LiveCardState field) => field is { code: 82732705, IsFaceUp: true, effectsDisabled: false };
            var zones = (LiveCardState[])rival.mzone.Clone();
            int removed = 0;
            for (int i = 0; i < zones.Length; i++)
            {
                var card = zones[i];
                if (!duel.WasSummonedFromExtra(card) || DuelTactics.IsProtectedCyberEternity(card, rival)) continue;
                var text = CardDatabase.Get(card.code)?.desc ?? "";
                if (!card.effectsDisabled && (text.Contains("효과로는 파괴되지") || text.Contains("효과로 파괴되지") ||
                    text.Contains("효과를 받지 않"))) continue;
                zones[i] = null;
                removed++;
            }
            if (removed == 0) return false;
            var after = new PlayerFieldSnapshot { lp = rival.lp - removed * 1000, mzone = zones, szone = rival.szone };
            if (after.lp <= 0) lethal = true;
            else if (duel.TurnNumber > 1 && duel.TurnPlayer == player && duel.CurrentPhase == YgoConstants.PHASE_MAIN1)
            {
                var info = CardDatabase.Get(DuelAiPolicy.Vishnu);
                var added = new LiveCardState { code = info.code, attack = info.atk, type = info.type,
                    position = YgoConstants.POS_FACEUP_ATTACK };
                bool open = zones.All(card => card == null);
                var attacks = VisibleBattleAttackers(duel.Players[player], open)
                    .Append((index: 7, live: added, direct: open)).Append((index: 8, live: added, direct: open))
                    .OrderBy(entry => entry.live.attack).ToArray();
                lethal = FindLethal(after, attacks).HasValue;
            }
            return true;
        }

        internal static bool CanTestLethalPosition(DuelSession duel, byte player, int addedAttack)
        {
            var own = duel.Players[player];
            var rival = duel.Players[1 - player];
            var blockers = rival.mzone.Where(card => card != null).ToArray();
            if (rival.lp <= 0 || blockers.Any(card => !card.IsFaceUp)) return false;
            int availableAttack = own.mzone.Where(card => card?.IsFaceUp == true && card.IsAttack)
                .Sum(card => Math.Max(0, card.attack));
            int damageThreshold = rival.lp + blockers.Sum(card => Math.Max(0, card.IsDefense ? card.defense : card.attack));
            return availableAttack < damageThreshold && availableAttack + addedAttack >= damageThreshold;
        }

        internal static bool CanAddVisibleLethalAttacker(DuelSession duel, byte player, CardInfo candidate)
        {
            var own = duel.Players[player];
            var rival = duel.Players[1 - player];
            if (rival.lp <= 0) return false;
            bool reflectedLethal = FindNightmarePainTarget(own, rival, candidate.code, candidate.atk, rival.lp) != null;
            if (!reflectedLethal && (candidate.atk <= 0 || VisibleAttackTotal(own) + candidate.atk < rival.lp)) return false;
            if (CanCloseBattleFromMain(duel, player)) return false;
            if (reflectedLethal) return true;

            bool openField = rival.mzone.All(card => card == null);
            var added = new LiveCardState { code = candidate.code, attack = candidate.atk, type = candidate.type,
                position = YgoConstants.POS_FACEUP_ATTACK };
            var attackers = VisibleBattleAttackers(own, openField).Append((index: own.mzone.Length, live: added, direct: openField))
                .OrderBy(entry => entry.live.attack).ToArray();
            return FindLethal(rival, attackers).HasValue;
        }

        internal static (int Attacker, uint? Target)? FindLethal(DuelSession duel, DuelPrompt prompt,
            uint previousAttacker = uint.MaxValue)
        {
            var own = duel.Players[prompt.playerId];
            var rival = duel.Players[1 - prompt.playerId];
            var attackers = prompt.attackable.Select((option, index) =>
                    (index, live: GetMonster(own, option.sequence), direct: option.directAttackable))
                .Where(entry => entry.live?.attack > 0).OrderBy(entry => entry.live.attack).ToArray();
            var conventional = attackers.Any(entry => HasBulletTrainAttackCost(entry.live))
                ? FindLethal(rival, attackers.Where(entry => !HasBulletTrainAttackCost(entry.live)).ToArray(), previousAttacker)
                : null;
            conventional ??= FindLethal(rival, attackers, previousAttacker);
            if (conventional.HasValue || rival.lp <= 0 || !HasNightmarePain(own)) return conventional;
            for (int i = 0; i < prompt.attackable.Count; i++)
                if (GetMonster(own, prompt.attackable[i].sequence) is { } attacker &&
                    FindNightmarePainTarget(own, rival, attacker.code, attacker.attack, rival.lp) is { } target)
                    return (i, target.sequence);
            return null;
        }

        internal static bool HasBulletTrainAttackCost(LiveCardState attacker) =>
            attacker is { code: BulletTrain, IsFaceUp: true, effectsDisabled: false };

        internal static int? ChoosePublicAttackNegation(DuelSession duel, DuelPrompt prompt, byte attacker)
        {
            byte defender = prompt.playerId;
            if (defender == attacker || !duel.HasActiveAttack || duel.AttackerCon != attacker ||
                duel.TargetCon != defender || duel.TargetLoc != YgoConstants.LOCATION_MZONE) return null;

            var field = duel.Players[defender];
            if (GetMonster(field, duel.TargetSeq) is not { IsFaceUp: true } target ||
                (target.type & YgoConstants.TYPE_RITUAL) == 0) return null;

            // Natasha can negate every attack on a face-up Ritual without spending a hidden resource.
            bool IsPublicStop(uint code, uint location, uint sequence, ulong description) =>
                code == DuelAiPolicy.Nasateiya && location == YgoConstants.LOCATION_MZONE &&
                description == ((ulong)DuelAiPolicy.Nasateiya << 20 | 1) &&
                GetMonster(field, sequence) is { code: DuelAiPolicy.Nasateiya, IsFaceUp: true, effectsDisabled: false };

            if (prompt.messageType == YgoConstants.MSG_SELECT_EFFECTYN && prompt.promptCon == defender &&
                IsPublicStop(prompt.promptCardCode, prompt.promptLoc, prompt.promptSeq,
                    prompt.promptEffectDesc != 0 ? prompt.promptEffectDesc : prompt.promptDesc)) return 1;
            if (prompt.messageType != YgoConstants.MSG_SELECT_CHAIN || prompt.forced) return null;
            int answer = prompt.candidates.FindIndex(item => item.controller == defender &&
                IsPublicStop(item.code, item.location, item.sequence, item.description));
            return answer >= 0 ? answer : null;
        }

        // Only propose damage from face-up monsters the engine still allows us to move.
        // The native replay must then reach a win. Printed ATK cannot prove attack eligibility.
        internal static int? ChooseFinishingReposition(DuelSession duel, DuelPrompt prompt)
        {
            if (!prompt.canBp || prompt.repositionable.Count == 0 || duel.TurnPlayer != prompt.playerId ||
                duel.CurrentPhase != YgoConstants.PHASE_MAIN1) return null;
            var rival = duel.Players[1 - prompt.playerId];
            if (rival.lp <= 0 || rival.mzone.Any(c => c != null) || rival.szone.Any(c => c != null)) return null;

            var own = duel.Players[prompt.playerId];
            int missing = rival.lp - VisibleAttackTotal(own);
            if (missing <= 0) return null;
            int best = -1, strongest = 0, selected = 0;
            for (int i = 0; i < prompt.repositionable.Count; i++)
            {
                var option = prompt.repositionable[i];
                if (option.controller != prompt.playerId || option.location != YgoConstants.LOCATION_MZONE ||
                    GetMonster(own, option.sequence) is not { IsFaceUp: true, IsDefense: true, attack: > 0 } card ||
                    card.code != option.code || HasBulletTrainAttackCost(card)) continue;
                int bit = 1 << (int)option.sequence;
                if ((selected & bit) != 0) continue;
                selected |= bit;
                missing -= card.attack;
                if (card.attack <= strongest) continue;
                strongest = card.attack;
                best = i;
            }
            return missing <= 0 ? (best << 16) | 2 : null;
        }

        internal static bool CanCloseBattleFromMain(DuelSession duel, byte player)
        {
            var own = duel.Players[player];
            var rival = duel.Players[1 - player];
            if (rival.lp <= 0) return false;
            if (own.mzone.Any(card => card is { IsFaceUp: true, IsAttack: true } &&
                FindNightmarePainTarget(own, rival, card.code, card.attack, rival.lp) != null)) return true;
            if (VisibleAttackTotal(own) < rival.lp) return false;
            bool openField = rival.mzone.All(card => card == null);
            return FindLethal(rival, VisibleBattleAttackers(own, openField).OrderBy(entry => entry.live.attack).ToArray()).HasValue;
        }

        internal static bool IsFlambergePlacement(SelectableCardItem effect) =>
            effect.code == FlambergeDragon && effect.location == YgoConstants.LOCATION_MZONE &&
            effect.description == (ulong)FlambergeDragon << 20;

        internal static int? ChooseFlambergeBattleWin(DuelSession duel, DuelPrompt prompt)
        {
            var rival = duel.Players[1 - prompt.playerId];
            var blockers = rival.mzone.Where(card => card != null).ToArray();
            if (!prompt.canBp || blockers.Length is 0 or > 2 || blockers.Any(card => !card.IsFaceUp) ||
                !rival.szone.Take(5).Any(card => card == null) || CanCloseBattleFromMain(duel, prompt.playerId)) return null;

            int index = prompt.activatable.FindIndex(effect => effect.controller == prompt.playerId && IsFlambergePlacement(effect));
            return index >= 0 && blockers.Any(blocker => CanCloseBattleRemoving(duel, prompt.playerId, blocker)) ? index : null;
        }

        internal static int? ChooseFlambergeBattleTarget(DuelSession duel, DuelPrompt prompt)
        {
            if (duel.CurrentPhase != YgoConstants.PHASE_MAIN1 || duel.TurnPlayer != prompt.playerId ||
                prompt.messageType != YgoConstants.MSG_SELECT_CARD || prompt.SelectionHint != 551 || prompt.min != 1 || prompt.max != 1 ||
                duel.SelectionChainLink is not { code: FlambergeDragon, negated: false } source ||
                source.triggerPlayer != prompt.playerId || source.description != (ulong)FlambergeDragon << 20) return null;

            int index = prompt.candidates.FindIndex(card => card.controller != prompt.playerId &&
                card.location == YgoConstants.LOCATION_MZONE &&
                GetMonster(duel.Players[1 - prompt.playerId], card.sequence) is { IsFaceUp: true } blocker &&
                CanCloseBattleRemoving(duel, prompt.playerId, blocker));
            return index >= 0 ? index : null;
        }

        internal static bool IsAccesscodeRemoval(SelectableCardItem effect) =>
            effect.code == DuelTactics.Accesscode && effect.location == YgoConstants.LOCATION_MZONE &&
            effect.description == (((ulong)DuelTactics.Accesscode << 20) | 1);

        internal static int? ChooseAccesscodeBattleRemoval(DuelSession duel, DuelPrompt prompt)
        {
            if (!prompt.canBp || AccesscodeLethalBlocker(duel, prompt.playerId) == null) return null;
            int action = prompt.activatable.FindIndex(effect => effect.controller == prompt.playerId && IsAccesscodeRemoval(effect));
            return action >= 0 ? action : null;
        }

        internal static int? ChooseAccesscodeBattleTarget(DuelSession duel, DuelPrompt prompt)
        {
            if (prompt.SelectionHint != DuelTactics.Destroy || prompt.min != 1 || prompt.max != 1 ||
                duel.SelectionChainLink is not { code: DuelTactics.Accesscode, negated: false } source ||
                source.triggerPlayer != prompt.playerId || source.description != (((ulong)DuelTactics.Accesscode << 20) | 1) ||
                AccesscodeLethalBlocker(duel, prompt.playerId) is not { } blocker) return null;
            int target = prompt.candidates.FindIndex(card => card.controller != prompt.playerId &&
                card.location == YgoConstants.LOCATION_MZONE && card.sequence == blocker.sequence);
            return target >= 0 ? target : null;
        }

        private static LiveCardState AccesscodeLethalBlocker(DuelSession duel, byte player)
        {
            if (duel.CurrentPhase != YgoConstants.PHASE_MAIN1 || duel.TurnPlayer != player ||
                CanCloseBattleFromMain(duel, player)) return null;
            var monsters = duel.Players[1 - player].mzone;
            if (monsters.Count(card => card != null) != 1) return null;
            var blocker = monsters.First(card => card != null);
            return CanCloseBattleRemoving(duel, player, blocker) ? blocker : null;
        }

        private static bool CanCloseBattleRemoving(DuelSession duel, byte player, LiveCardState removed)
        {
            var own = duel.Players[player];
            var rival = duel.Players[1 - player];
            if (rival.lp <= 0 || VisibleAttackTotal(own) < rival.lp) return false;
            bool openField = rival.mzone.All(card => card == null || ReferenceEquals(card, removed));
            var attackers = VisibleBattleAttackers(own, openField).OrderBy(entry => entry.live.attack).ToArray();
            return FindLethal(rival, attackers, removed: removed).HasValue;
        }

        internal static bool IsSupportedSilviaBattleTarget(DuelSession duel, byte player, LiveCardState target)
        {
            if (target is not { IsFaceUp: true, effectsDisabled: false }) return false;
            var rival = duel.Players[1 - player];
            var attackers = VisibleBattleAttackers(duel.Players[player], openField: false);
            if (target.code == NightmarePain && target.location == YgoConstants.LOCATION_SZONE && ForcesReflectorTargets(rival))
                return attackers.Any();
            if (target.location != YgoConstants.LOCATION_MZONE || HasNightmarePain(rival) && IsYubel(target.code)) return false;
            if (CardDatabase.Get(target.code) is { } info &&
                DuelAiPolicy.HasReadyMonsterInteraction(duel, (byte)(1 - player), target, info, inspectPrivateCards: false)) return true;
            return attackers.Any(attacker => attacker.live.attack > BattleDefense(target) &&
                (ReflectsAttack(target, pain: false) || !CanDestroyByBattle(target, attacker.live)));
        }

        private static IEnumerable<(int index, LiveCardState live, bool direct)> VisibleBattleAttackers(
            PlayerFieldSnapshot field, bool openField) => field.mzone.Select((live, index) => (index, live, direct: openField))
            .Where(entry => entry.live is { IsFaceUp: true, IsAttack: true, attack: > 0 });

        internal static IEnumerable<bool> VerifyBattleEffectUpgrade(DuelSession duel, DuelPrompt prompt, int effectIndex,
            TacticalAI advisor, Func<bool> sliceDue) => VerifyFieldInvestment(duel, prompt, effectIndex << 16,
                advisor, sliceDue, prompt.activatable[effectIndex].code == FlashFusion);

        internal static IEnumerable<bool> VerifyFieldInvestment(DuelSession duel, DuelPrompt prompt, int action,
            TacticalAI advisor, Func<bool> sliceDue, bool temporaryFusion, bool defensiveLink = false)
        {
            var clock = Stopwatch.StartNew();
            bool Expired() => clock.ElapsedMilliseconds >= EffectReplayBudgetMilliseconds;
            DuelSession snapshot = null;
            foreach (var copy in duel.ReplayForPlanning(Expired, sliceDue))
            {
                if (copy != null) { snapshot = copy; break; }
                yield return false;
                if (Expired()) yield break;
            }
            using var trial = snapshot;
            byte player = prompt.playerId;
            if (trial?.ActivePrompt is not { } start || start.messageType != prompt.messageType || start.playerId != player ||
                start.promptDesc != prompt.promptDesc || ComboSearch.Fingerprint(trial, start) != ComboSearch.Fingerprint(duel, prompt))
                yield break;
            byte opponent = (byte)(1 - player);
            bool threatenedOnPass = defensiveLink && duel.TurnPlayer == opponent &&
                duel.CurrentPhase == YgoConstants.PHASE_MAIN1 && CanCloseBattleFromMain(duel, opponent);

            bool spentAce = false;
            trial.OnCardMoved += move => spentAce |= move.fromCon == player &&
                DuelAiPolicy.SpentEstablishedFieldAce(move, trial.SelectionChainLink);
            double before = ComboSearch.BoardValue(trial, player, canBattle: false, master: true);
            var pilot = advisor.ForkForComboSearch();
            trial.BeginSpeculation(player, stopAfterTurn: true);
            byte[] response = BitConverter.GetBytes(action);
            for (int step = 0; step < 24 && !Expired(); step++)
            {
                foreach (bool paused in trial.SubmitPlanningResponse(response, sliceDue))
                {
                    yield return false;
                    if (Expired()) yield break;
                }
                if (Expired() || trial.RetryCount != 0 || trial.SpeculationUncertain) yield break;
                if (trial.IsFinished)
                {
                    if (trial.Winner == player) yield return true;
                    yield break;
                }
                if (trial.ActivePrompt is not { } next || trial.TurnNumber != duel.TurnNumber) yield break;
                if (next.messageType is YgoConstants.MSG_SELECT_BATTLECMD or YgoConstants.MSG_SELECT_IDLECMD)
                {
                    double after = ComboSearch.BoardValue(trial, player, canBattle: false, master: true);
                    if (!spentAce || !temporaryFusion &&
                        ComboSearch.IsPaidAceUpgrade(before, after, finalPositionVerified: true, gainsLethal: false))
                    {
                        yield return true;
                        yield break;
                    }
                    if (threatenedOnPass && next.messageType == YgoConstants.MSG_SELECT_IDLECMD && next.playerId == opponent &&
                        next.canBp && !CanCloseBattleFromMain(trial, opponent))
                    {
                        foreach (bool? lethal in VerifyBattleLethalAfterChainPass(duel, prompt, opponent, Expired, sliceDue))
                        {
                            if (lethal == true) { yield return true; yield break; }
                            if (lethal == null) yield return false;
                        }
                    }
                    // An expiring Fusion can still pay for an ace if it wins this battle.
                    if (next.playerId != player) yield break;
                    if (next.messageType == YgoConstants.MSG_SELECT_IDLECMD && next.canBp && CanCloseBattleFromMain(trial, player))
                    {
                        response = BitConverter.GetBytes(6);
                        continue;
                    }
                    if (next.messageType != YgoConstants.MSG_SELECT_BATTLECMD || FindLethal(trial, next) == null)
                        yield break;
                }
                if (next.playerId != player)
                {
                    if (next.messageType != YgoConstants.MSG_SELECT_CHAIN || next.forced) yield break;
                    response = BitConverter.GetBytes(DuelTactics.FindPublicPlanningNegate(trial, next, player));
                    continue;
                }
                if (next.candidates.Any(card => card.controller != player &&
                    card.location is YgoConstants.LOCATION_HAND or YgoConstants.LOCATION_DECK or YgoConstants.LOCATION_EXTRA))
                    yield break;
                response = pilot.ComputeResponse(trial, next);
                if (response.Length == 0) yield break;
            }
        }

        private static IEnumerable<bool?> VerifyBattleLethalAfterChainPass(DuelSession duel, DuelPrompt prompt, byte opponent,
            Func<bool> expired, Func<bool> sliceDue)
        {
            DuelSession snapshot = null;
            foreach (var copy in duel.ReplayForPlanning(expired, sliceDue))
            {
                if (copy != null) { snapshot = copy; break; }
                yield return null;
                if (expired()) yield break;
            }
            using var pass = snapshot;
            if (pass?.ActivePrompt is not { messageType: YgoConstants.MSG_SELECT_CHAIN, forced: false } start ||
                ComboSearch.Fingerprint(pass, start) != ComboSearch.Fingerprint(duel, prompt)) yield break;

            pass.BeginSpeculation(prompt.playerId, stopAfterTurn: true);
            int response = -1;
            for (int step = 0; step < 12 && !expired(); step++)
            {
                foreach (bool paused in pass.SubmitPlanningResponse(BitConverter.GetBytes(response), sliceDue, preserveDeckSelection: false))
                {
                    yield return null;
                    if (expired()) yield break;
                }
                if (expired() || pass.IsFinished || pass.RetryCount != 0 || pass.SpeculationUncertain ||
                    pass.TurnNumber != duel.TurnNumber || pass.ActivePrompt is not { } next) yield break;
                if (next.messageType == YgoConstants.MSG_SELECT_IDLECMD)
                {
                    yield return next.playerId == opponent && next.canBp && CanCloseBattleFromMain(pass, opponent);
                    yield break;
                }
                if (next.messageType == YgoConstants.MSG_SELECT_CHAIN && !next.forced) response = -1;
                else if (next.messageType == YgoConstants.MSG_SELECT_EFFECTYN) response = 0;
                else yield break;
            }
        }

        internal static bool VerifyEffectWin(DuelSession duel, DuelPrompt prompt, int firstAction, TacticalAI advisor,
            bool allowBattle = false)
        {
            foreach (bool? result in VerifyEffectWinInSlices(duel, prompt, firstAction, advisor, allowBattle, () => false))
                if (result.HasValue) return result.Value;
            return false;
        }

        internal static IEnumerable<bool?> VerifyEffectWinInSlices(DuelSession duel, DuelPrompt prompt, int firstAction,
            TacticalAI advisor, bool allowBattle, Func<bool> sliceDue, int maxMilliseconds = int.MaxValue)
        {
            const int enterBattle = 6;
            bool preparingAttacks = (firstAction & 0xffff) == 2;
            int firstIndex = firstAction >> 16;
            bool accesscodeSummon = (firstAction & 0xffff) == 1 && (uint)firstIndex < prompt.spSummonable.Count &&
                prompt.spSummonable[firstIndex] is { code: DuelTactics.Accesscode, location: YgoConstants.LOCATION_EXTRA };
            bool requireUnopposed = accesscodeSummon || (firstAction & 0xffff) == 5 && (uint)firstIndex < prompt.activatable.Count &&
                IsFlambergePlacement(prompt.activatable[firstIndex]);
            var clock = Stopwatch.StartNew();
            int budget = Math.Min(maxMilliseconds, accesscodeSummon ? AccesscodeReplayBudgetMilliseconds : EffectReplayBudgetMilliseconds);
            bool Expired() => clock.ElapsedMilliseconds >= budget;
            DuelSession restored = null;
            foreach (var copy in duel.ReplayForPlanning(Expired, sliceDue))
            {
                if (copy != null)
                {
                    restored = copy;
                    break;
                }
                yield return null;
                if (Expired()) yield break;
            }
            using var trial = restored;
            if (trial?.ActivePrompt is not { messageType: YgoConstants.MSG_SELECT_IDLECMD } start ||
                start.playerId != prompt.playerId)
                yield break;

            var pilot = advisor.ForkForComboSearch();
            if (accesscodeSummon) pilot.MarkAccesscodeBattlePlan(trial.TurnNumber);
            trial.BeginSpeculation(prompt.playerId, stopAfterTurn: true);
            foreach (bool paused in trial.SubmitPlanningResponse(BitConverter.GetBytes(firstAction), sliceDue,
                preserveDeckSelection: false))
            {
                yield return null;
                if (Expired()) yield break;
            }
            int maxSteps = allowBattle ? 32 : 12;
            bool triedAccesscodeRemoval = false;
            for (int step = 0; step < maxSteps && !Expired() && !trial.IsFinished && !trial.SpeculationUncertain &&
                trial.RetryCount == 0 && trial.TurnNumber == duel.TurnNumber; step++)
            {
                var next = trial.ActivePrompt;
                if (next == null) break;
                if (next.playerId != prompt.playerId)
                {
                    IEnumerable<bool> continuation;
                    if (ChoosePublicAttackNegation(trial, next, prompt.playerId) is int reaction)
                        continuation = trial.SubmitVisiblePlanningReaction(reaction, sliceDue);
                    else if (next.messageType == YgoConstants.MSG_SELECT_CHAIN && !next.forced &&
                        (!requireUnopposed && firstAction != enterBattle || next.candidates.Count == 0))
                        continuation = trial.SubmitPlanningResponse(BitConverter.GetBytes(-1), sliceDue, preserveDeckSelection: false);
                    else break;
                    foreach (bool paused in continuation)
                    {
                        yield return null;
                        if (Expired()) yield break;
                    }
                    continue;
                }
                if (next.candidates.Any(card => card.controller != prompt.playerId &&
                    card.location is YgoConstants.LOCATION_HAND or YgoConstants.LOCATION_DECK or YgoConstants.LOCATION_EXTRA))
                    break;

                if (allowBattle && next.messageType == YgoConstants.MSG_SELECT_IDLECMD)
                {
                    if (!next.canBp) break;
                    int continuation = enterBattle;
                    if (!CanCloseBattleFromMain(trial, prompt.playerId))
                    {
                        if (preparingAttacks && ChooseFinishingReposition(trial, next) is int move)
                            continuation = move;
                        else
                        {
                            if (!accesscodeSummon || triedAccesscodeRemoval ||
                                ChooseAccesscodeBattleRemoval(trial, next) is not int removal) break;
                            continuation = (removal << 16) | 5;
                            triedAccesscodeRemoval = true;
                        }
                    }
                    foreach (bool paused in trial.SubmitPlanningResponse(BitConverter.GetBytes(continuation), sliceDue,
                        preserveDeckSelection: false))
                    {
                        yield return null;
                        if (Expired()) yield break;
                    }
                    continue;
                }
                var response = pilot.ComputeResponse(trial, next);
                if (next.messageType == YgoConstants.MSG_SELECT_IDLECMD && (BitConverter.ToInt32(response, 0) & 0xffff) is 6 or 7)
                    break;
                foreach (bool paused in trial.SubmitPlanningResponse(response, sliceDue))
                {
                    yield return null;
                    if (Expired()) yield break;
                }
            }
            yield return !trial.SpeculationUncertain && trial.RetryCount == 0 && trial.IsFinished && trial.Winner == prompt.playerId;
        }

        private static (int Attacker, uint? Target)? FindLethal(PlayerFieldSnapshot rival,
            (int index, LiveCardState live, bool direct)[] attackers, uint previousAttacker = uint.MaxValue, LiveCardState removed = null)
        {
            foreach (var entry in attackers)
                if (entry.direct && entry.live.attack >= rival.lp) return (entry.index, null);
            if (attackers.Sum(entry => entry.live.attack) < rival.lp) return null;
            var defenders = rival.mzone.Where(card => card != null && !ReferenceEquals(card, removed)).ToArray();
            if (attackers.Length == 0 || defenders.Any(card => !card.IsFaceUp)) return null;
            if (ForcesReflectorTargets(rival)) return null;
            bool pain = HasNightmarePain(rival);
            // An engine-offered consecutive attack can expire once a different monster attacks.
            int repeat = previousAttacker == uint.MaxValue ? -1 :
                Array.FindIndex(attackers, entry => entry.live.sequence == previousAttacker);
            if (defenders.Length == 0)
            {
                if (attackers.Where(entry => entry.direct).Sum(entry => entry.live.attack) < rival.lp) return null;
                if (repeat >= 0 && attackers[repeat].direct) return (attackers[repeat].index, null);
                return (attackers.Last(entry => entry.direct).index, null);
            }

            // Each attacker gets one attack. Recompute from the engine's legal attacks after every battle.
            int aMask = (1 << attackers.Length) - 1, dMask = (1 << defenders.Length) - 1;
            int[,] memo = new int[aMask + 1, dMask + 1];
            var breakable = new bool[attackers.Length, defenders.Length];
            for (int i = 0; i < attackers.Length; i++)
                for (int j = 0; j < defenders.Length; j++)
                    breakable[i, j] = CanDestroyByBattle(defenders[j], attackers[i].live);

            int BestDamage(int available, int blocking)
            {
                if (available == 0) return 0;
                if (memo[available, blocking] != 0) return memo[available, blocking] - 1;
                int best = 0;
                for (int i = 0; i < attackers.Length; i++)
                {
                    if ((available & (1 << i)) == 0) continue;
                    int remaining = available & ~(1 << i);
                    if (blocking == 0 || attackers[i].direct)
                        best = Math.Max(best, attackers[i].live.attack + BestDamage(remaining, blocking));
                    for (int j = 0; j < defenders.Length; j++)
                    {
                        if ((blocking & (1 << j)) == 0 || Damage(i, j) is not int hit) continue;
                        best = Math.Max(best, hit + BestDamage(remaining, AfterHit(blocking, i, j)));
                    }
                }
                memo[available, blocking] = best + 1;
                return best;
            }

            int? Damage(int i, int j)
            {
                var defender = defenders[j];
                if (ReflectsAttack(defender, pain)) return null;
                int difference = attackers[i].live.attack - (defender.IsDefense ? defender.defense : defender.attack);
                return difference > 0 || difference == 0 && !defender.IsDefense && breakable[i, j]
                    ? (defender.IsDefense && !Pierces(attackers[i].live) ? 0 : difference) : null;
            }

            int AfterHit(int blocking, int attacker, int target) =>
                breakable[attacker, target] ? blocking & ~(1 << target) : blocking;

            (int Attacker, uint? Target)? WinningFirstAttack(int i, bool allowTrade)
            {
                int remaining = aMask & ~(1 << i);
                if (attackers[i].direct && attackers[i].live.attack + BestDamage(remaining, dMask) >= rival.lp)
                    return (attackers[i].index, null);
                for (int j = 0; j < defenders.Length; j++)
                {
                    if (!allowTrade && !defenders[j].IsDefense && attackers[i].live.attack == defenders[j].attack) continue;
                    if (Damage(i, j) is int hit && hit + BestDamage(remaining, AfterHit(dMask, i, j)) >= rival.lp)
                        return (attackers[i].index, defenders[j].sequence);
                }
                return null;
            }
            if (repeat >= 0 && WinningFirstAttack(repeat, allowTrade: true) is { } continued) return continued;
            // Trading an attacker can remove effects that the remaining attackers depend on.
            for (int i = 0; i < attackers.Length; i++)
                if (i != repeat && WinningFirstAttack(i, allowTrade: false) is { } attack) return attack;
            for (int i = 0; i < attackers.Length; i++)
                if (i != repeat && WinningFirstAttack(i, allowTrade: true) is { } trade) return trade;
            return null;
        }

        internal static int? VerifyDirectAttackOrder(DuelSession duel, DuelPrompt prompt, int preferred, TacticalAI advisor)
        {
            foreach (int? candidate in VerifyDirectAttackOrderInSlices(duel, prompt, preferred, advisor, () => false))
                return candidate;
            return null;
        }

        internal static IEnumerable<int?> VerifyDirectAttackOrderInSlices(DuelSession duel, DuelPrompt prompt,
            int preferred, TacticalAI advisor, Func<bool> sliceDue)
        {
            var own = duel.Players[prompt.playerId];
            var rival = duel.Players[1 - prompt.playerId];
            if (prompt.attackable.Count < 2 || !prompt.attackable[preferred].directAttackable ||
                GetMonster(own, prompt.attackable[preferred].sequence)?.attack >= rival.lp ||
                rival.mzone.Any(card => card != null) || rival.szone.Any(card => card != null))
                yield break;

            var clock = Stopwatch.StartNew();
            bool Expired() => clock.ElapsedMilliseconds >= BattleReplayBudgetMilliseconds;
            var options = prompt.attackable.Select((card, index) => (card, index))
                .Where(entry => entry.card.directAttackable).OrderBy(entry => entry.index != preferred)
                .Take(3);
            foreach (var option in options)
            {
                DuelSession restored = null;
                foreach (var copy in duel.ReplayForPlanning(Expired, sliceDue))
                {
                    if (copy != null) { restored = copy; break; }
                    yield return null;
                    if (Expired()) break;
                }
                using var trial = restored;
                if (trial?.ActivePrompt is not { messageType: YgoConstants.MSG_SELECT_BATTLECMD } start ||
                    start.playerId != prompt.playerId || option.index >= start.attackable.Count ||
                    start.attackable[option.index].sequence != option.card.sequence ||
                    !start.attackable[option.index].directAttackable)
                    break;

                var pilot = advisor.ForkForComboSearch();
                trial.BeginSpeculation(prompt.playerId, stopAfterTurn: true);
                foreach (bool paused in trial.SubmitPlanningResponse(BitConverter.GetBytes((option.index << 16) | 1),
                    sliceDue, preserveDeckSelection: false))
                {
                    yield return null;
                    if (Expired()) { yield return preferred; yield break; }
                }
                for (int step = 0; step < 16 && !Expired() && !trial.IsFinished && !trial.SpeculationUncertain &&
                    trial.RetryCount == 0 && trial.TurnNumber == duel.TurnNumber; step++)
                {
                    var next = trial.ActivePrompt;
                    if (next == null || next.messageType == YgoConstants.MSG_SELECT_IDLECMD) break;
                    if (next.playerId != prompt.playerId)
                    {
                        if (next.messageType != YgoConstants.MSG_SELECT_CHAIN || next.forced) break;
                        // Project an unanswered attack. Do not look at the other player's optional cards.
                        foreach (bool paused in trial.SubmitPlanningResponse(BitConverter.GetBytes(-1), sliceDue,
                            preserveDeckSelection: false))
                        {
                            yield return null;
                            if (Expired()) { yield return preferred; yield break; }
                        }
                        continue;
                    }
                    if (next.candidates.Any(card => card.controller != prompt.playerId &&
                        card.location is YgoConstants.LOCATION_HAND or YgoConstants.LOCATION_DECK or YgoConstants.LOCATION_EXTRA))
                        break;
                    var response = pilot.ComputeResponse(trial, next);
                    if (next.messageType == YgoConstants.MSG_SELECT_BATTLECMD &&
                        (BitConverter.ToInt32(response, 0) & 0xffff) is 2 or 3)
                        break;
                    foreach (bool paused in trial.SubmitPlanningResponse(response, sliceDue))
                    {
                        yield return null;
                        if (Expired()) { yield return preferred; yield break; }
                    }
                }
                if (!trial.SpeculationUncertain && trial.RetryCount == 0 && trial.IsFinished &&
                    trial.Winner == prompt.playerId)
                {
                    yield return option.index;
                    yield break;
                }
            }
            yield return preferred;
        }

        internal static bool HasWorthwhileDirectAttack(LiveCardState attacker)
        {
            if (attacker.attack > 0) return true;
            if (IsYubel(attacker.code)) return false;
            if (attacker.effectsDisabled || (attacker.type & YgoConstants.TYPE_EFFECT) == 0) return false;
            if (CardDatabase.Get(attacker.code)?.desc is not { Length: > 0 } text) return true;
            return text.Contains("공격 선언") || text.Contains("직접 공격") || text.Contains("데미지 스텝") ||
                text.Contains("데미지 계산") || text.Contains("전투 데미지를 주지") ||
                text.IndexOf("declares an attack", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("declares a direct attack", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("damage step", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("damage calculation", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("inflicts no battle damage", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal static int ChooseAttacker(DuelSession duel, DuelPrompt prompt, bool mustAttack)
        {
            var own = duel.Players[prompt.playerId];
            var rival = duel.Players[1 - prompt.playerId];
            bool forcedTargets = ForcesReflectorTargets(rival);
            if (!mustAttack && prompt.attackable.Count == 1 &&
                GetMonster(own, prompt.attackable[0].sequence) is { attack: < 1800 } &&
                rival.mzone.Any(card => card?.code == UtopiaDragonar && card.IsFaceUp && !card.effectsDisabled) &&
                !duel.HasActivatedMonsterEffect((byte)(1 - prompt.playerId), ReduceAttackerToZero) &&
                VisibleAttackTotal(rival) >= own.lp)
                return -1;

            int best = mustAttack ? int.MinValue : 0;
            int choice = mustAttack && prompt.attackable.Count > 0 ? 0 : -1;
            for (int i = 0; i < prompt.attackable.Count; i++)
            {
                var action = prompt.attackable[i];
                var attacker = GetMonster(own, action.sequence);
                if (attacker == null) continue;
                int value = int.MinValue;
                if (action.directAttackable && (mustAttack || HasWorthwhileDirectAttack(attacker)))
                {
                    value = attacker.attack >= rival.lp ? Lethal + attacker.attack : attacker.attack + 500;
                }
                else
                {
                    foreach (var defender in rival.mzone)
                        if (defender != null && (!forcedTargets || defender.IsFaceUp && IsYubel(defender.code)))
                            value = Math.Max(value, AttackValue(attacker, defender, own, rival));
                }
                if (value <= best) continue;
                best = value;
                choice = i;
            }
            return choice;
        }

        internal static (int Attacker, uint Target)? AllocateExtraBattleRemoval(DuelSession duel, DuelPrompt prompt,
            int greedyIndex, uint previousAttacker)
        {
            if (greedyIndex < 0 || prompt.attackable.Count < 2 || prompt.attackable[greedyIndex].directAttackable ||
                prompt.attackable.Any(action => action.sequence == previousAttacker))
                return null;
            var own = duel.Players[prompt.playerId];
            var rival = duel.Players[1 - prompt.playerId];
            var defenders = rival.mzone.Where(card => card != null).ToArray();
            if (defenders.Length < 2 || defenders.Any(card => !card.IsFaceUp) || ForcesReflectorTargets(rival)) return null;
            bool pain = HasNightmarePain(rival);
            var attackers = prompt.attackable.Select(action => GetMonster(own, action.sequence)).ToArray();
            var destroyable = defenders.Where(card => !ReflectsAttack(card, pain) &&
                attackers.All(attacker => attacker == null || CanDestroyByBattle(card, attacker))).ToArray();
            if (destroyable.Length < 2) return null;
            var greedy = attackers[greedyIndex];
            if (greedy == null) return null;
            var firstTarget = defenders.OrderByDescending(defender => AttackValue(greedy, defender, own, rival)).First();

            int RemovalsAfter(int attackIndex, LiveCardState defeated) => 1 +
                CountFavorableBattles(attackers.Where((card, index) => card != null && index != attackIndex).Select(card => card.attack),
                    destroyable.Where(other => other != defeated).Select(BattleDefense));

            if (greedy.attack <= BattleDefense(firstTarget) || !destroyable.Contains(firstTarget)) return null;
            int original = RemovalsAfter(greedyIndex, firstTarget);
            int possible = CountFavorableBattles(attackers.Where(card => card != null).Select(card => card.attack),
                destroyable.Select(BattleDefense));
            if (possible <= original) return null;

            (int Attacker, uint Target)? best = null;
            int bestValue = int.MinValue;
            for (int i = 0; i < attackers.Length; i++)
            {
                var attacker = attackers[i];
                if (attacker == null) continue;
                foreach (var defender in destroyable)
                {
                    if (attacker.attack <= BattleDefense(defender) || RemovalsAfter(i, defender) != possible) continue;
                    int value = AttackValue(attacker, defender, own, rival);
                    if (value <= bestValue) continue;
                    bestValue = value;
                    best = (i, defender.sequence);
                }
            }
            return best;
        }

        internal static bool VerifyAllocatedTarget(DuelSession duel, DuelPrompt prompt, int attacker, uint target)
        {
            foreach (bool? verified in VerifyAllocatedTargetInSlices(duel, prompt, attacker, target, () => false))
                return verified == true;
            return false;
        }

        internal static IEnumerable<bool?> VerifyAllocatedTargetInSlices(DuelSession duel, DuelPrompt prompt,
            int attacker, uint target, Func<bool> sliceDue)
        {
            var clock = Stopwatch.StartNew();
            bool Expired() => clock.ElapsedMilliseconds >= BattleReplayBudgetMilliseconds;
            DuelSession restored = null;
            foreach (var copy in duel.ReplayForPlanning(Expired, sliceDue))
            {
                if (copy != null) { restored = copy; break; }
                yield return null;
                if (Expired()) yield break;
            }
            using var trial = restored;
            if (trial?.ActivePrompt is not { messageType: YgoConstants.MSG_SELECT_BATTLECMD } start ||
                start.playerId != prompt.playerId || attacker >= start.attackable.Count ||
                start.attackable[attacker].sequence != prompt.attackable[attacker].sequence) yield break;

            byte player = prompt.playerId;
            bool declared = false;
            trial.OnAttackDeclared += (attackerOwner, _, attackerSequence, targetOwner, targetLocation, targetSequence) =>
                declared |= attackerOwner == player && attackerSequence == start.attackable[attacker].sequence &&
                    targetOwner == 1 - player && targetLocation == YgoConstants.LOCATION_MZONE && targetSequence == target;
            trial.BeginSpeculation(player, stopAfterTurn: true);
            foreach (bool paused in trial.SubmitPlanningResponse(BitConverter.GetBytes((attacker << 16) | 1), sliceDue,
                preserveDeckSelection: false))
            {
                yield return null;
                if (Expired()) yield break;
            }
            if (!Expired() && trial.RetryCount == 0 && !trial.SpeculationUncertain &&
                trial.ActivePrompt is { IsDirectAttackChoice: true } direct && direct.playerId == player)
                foreach (bool paused in trial.SubmitPlanningResponse(BitConverter.GetBytes(0), sliceDue,
                    preserveDeckSelection: false))
                {
                    yield return null;
                    if (Expired()) yield break;
                }

            yield return !Expired() && trial.RetryCount == 0 && !trial.SpeculationUncertain &&
                (declared || trial.ActivePrompt is { IsAttackTargetSelection: true } choice && choice.playerId == player &&
                    choice.candidates.Any(card => card.controller == 1 - player &&
                        card.location == YgoConstants.LOCATION_MZONE && card.sequence == target));
        }

        internal static int ChooseTarget(DuelSession duel, DuelPrompt prompt, uint attackerSequence)
        {
            var attacker = GetMonster(duel.Players[prompt.playerId], attackerSequence);
            if (attacker == null) return -1;
            int best = int.MinValue;
            int choice = -1;
            for (int i = 0; i < prompt.candidates.Count; i++)
            {
                var action = prompt.candidates[i];
                if (action.controller == prompt.playerId || action.location != YgoConstants.LOCATION_MZONE) continue;
                var side = duel.Players[action.controller];
                var defender = GetMonster(side, action.sequence);
                if (defender == null) continue;
                int value = AttackValue(attacker, defender, duel.Players[prompt.playerId], side);
                if (value <= best) continue;
                best = value;
                choice = i;
            }
            return choice;
        }

        internal static bool HasFavorableBattle(LiveCardState attacker, LiveCardState defender,
            PlayerFieldSnapshot own, PlayerFieldSnapshot rival, bool forcedTargets) =>
            (!forcedTargets || defender.IsFaceUp && IsYubel(defender.code)) &&
            AttackValue(attacker, defender, own, rival) > 0;

        internal static bool ShouldContinueAttack(DuelSession duel, byte player, uint sequence)
        {
            var own = duel.Players[player];
            var rival = duel.Players[1 - player];
            var attacker = GetMonster(own, sequence);
            if (attacker == null) return false;
            bool forcedTargets = ForcesReflectorTargets(rival);
            return rival.mzone.All(card => card == null) ||
                rival.mzone.Any(card => card != null && HasFavorableBattle(attacker, card, own, rival, forcedTargets));
        }

        private static int AttackValue(LiveCardState attacker, LiveCardState defender,
            PlayerFieldSnapshot own, PlayerFieldSnapshot rival)
        {
            // A set monster's printed stats and effects are hidden.
            if (!defender.IsFaceUp) return attacker.attack - EstimatedSetMonsterDefense;
            bool pain = HasNightmarePain(rival);
            if (ReflectsAttack(defender, pain))
            {
                int effectDamage = !defender.effectsDisabled &&
                    (defender.code == LovingDefender || defender.IsAttack && defender.code is 78371393 or 4779091 or 31764700)
                    ? Math.Max(0, attacker.attack) : 0;
                int redirected = pain && IsYubel(defender.code) && defender.IsAttack
                    ? Math.Max(0, attacker.attack - defender.attack) : 0;
                int total = effectDamage + redirected;
                return -(total >= own.lp ? 200000 : 100000) - total;
            }
            int rivalLp = rival.lp;
            int defense = BattleDefense(defender);
            // The face-up Spell redirects battle damage independently of the attacker's own effects.
            int reflected = IsYubel(attacker.code) && HasNightmarePain(own)
                ? Math.Max(0, defense - Math.Max(0, attacker.attack)) : 0;
            if (reflected > 0 && reflected >= rivalLp) return Lethal + reflected;
            if (attacker.code is LovingDefender or 31764700 && !attacker.effectsDisabled && defender.attack > 0)
                return defender.attack >= rivalLp ? Lethal + defender.attack : 1500 + defender.attack;
            if (reflected > 0) return 900 + reflected;

            int difference = attacker.attack - defense;
            int damage = defender.IsDefense && !Pierces(attacker) ? 0 : difference;
            if (damage > 0 && damage >= rivalLp) return Lethal + damage;
            if (difference > 0)
            {
                if (!CanDestroyByBattle(defender, attacker) && damage == 0) return -1;
                const uint UnstoppableExodia = 83257450;
                int value = 900 + Threat(defender) + damage;
                // Exodia's visible zero DEF is a chance to remove its LP-based attack and
                // Spell/Trap negation in battle. Its printed stats understate that threat.
                if (defender.IsDefense && defender.code == UnstoppableExodia && !defender.effectsDisabled)
                    value += 1800;
                return value;
            }
            if (difference == 0) return defender.IsDefense ? -1 : Threat(defender) - Threat(attacker) - 200;
            return (defender.IsDefense ? 0 : -900 - Threat(attacker)) + difference;
        }

        private static int Threat(LiveCardState card) => Math.Max(card.attack, card.defense) / 3 +
            ((card.type & YgoConstants.TYPE_EXTRA) != 0 ? 500 : 0) +
            ((card.type & YgoConstants.TYPE_EFFECT) != 0 && !card.effectsDisabled ? 250 : 0);

        // Unconditional piercing, including both Cyber End printings. Ignore temporary grants here.
        private static bool Pierces(LiveCardState attacker) => !attacker.effectsDisabled &&
            attacker.code is 1546123 or 1546124 or 51788412 or 83104731;

        private static int BattleDefense(LiveCardState defender) => defender.IsDefense ? defender.defense : defender.attack;

        private static bool CanDestroyByBattle(LiveCardState defender, LiveCardState attacker) =>
            CanDestroyByBattle(defender, (attacker.type & YgoConstants.TYPE_EXTRA) != 0 ||
                CardDatabase.Get(attacker.code)?.IsExtra == true);

        internal static bool CanDestroyByBattle(LiveCardState defender, bool extraDeckAttacker)
        {
            string text = CardDatabase.Get(defender.code)?.desc;
            if (defender.effectsDisabled || text == null) return true;
            const string extraDeckBattle = "엑스트라 덱에서 특수 소환된 몬스터와의 전투로는 파괴되지";
            const string cannotDestroy = "전투로는 파괴되지";
            int condition = text.IndexOf(extraDeckBattle, StringComparison.Ordinal);
            int protection = text.IndexOf(cannotDestroy, StringComparison.Ordinal);
            if (condition >= 0 && !extraDeckAttacker && protection == condition + extraDeckBattle.Length - cannotDestroy.Length)
            {
                // Exclude only the conditional protection clause. A separate battle immunity still applies.
                protection = text.IndexOf(cannotDestroy, condition + extraDeckBattle.Length, StringComparison.Ordinal);
            }
            return protection < 0 &&
                !text.Contains("전투 / 효과로는 파괴되지", StringComparison.Ordinal) &&
                !text.Contains("이 카드는 전투에 의해서는 파괴되지", StringComparison.Ordinal);
        }

        private static LiveCardState GetMonster(PlayerFieldSnapshot player, uint sequence) =>
            sequence < player.mzone.Length ? player.mzone[sequence] : null;
    }
}
