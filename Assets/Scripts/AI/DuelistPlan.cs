using System;
using System.Linq;
using YGOPortable.Core;

namespace YGOPortable.AI
{
    // Character preferences and sequencing of the pilot's own legal options.
    // Never infer a rival's plan from their character or deck ID.
    internal static class DuelistPlan
    {
        private const int Judai = 119, Ryo = 137, Asuka = 107, Yubel = 136;
        private const int Yusei = 35, Jack = 16, Aki = 1, Crow = 10, Kiryu = 19, DarkSignerKiryu = 3200;
        private const int Johann = 120, Edo = 109, Fubuki = 111, Antinomy = 3, Sherry = 32;
        private const int Playmaker = 143, BlueMaiden = 181;
        private const uint Insight = 92353449, BlackMeteor = 27657173, RedEyesFusion = 6172122;
        private const uint MeteorBlack = 30086349, BlackDragon = 74677422, MeteorDragon = 64271667;
        private const uint RedEyesSoul = 6556909, RedEyesMeteor = 17871506;
        private const ushort Hero = 0x8, Blackwing = 0x33, Infernity = 0xb, TechGenus = 0x27;
        private const ushort CrystalBeast = 0x1034, Marincess = 0x12b, CodeTalker = 0x101;

        private static bool BelongsTo(LiveCardState card, ushort set) =>
            CardDatabase.Get(card.code) is CardInfo info && DuelDeckStrategy.IsArchetype(info, set);

        private static bool HasFieldSpell(PlayerFieldSnapshot side) =>
            side.szone[YgoConstants.FIELD_ZONE_SEQUENCE] is { IsFaceUp: true };

        // These decide which equivalent opening to explore first. Do not add any new legal moves.
        internal static bool Prefers(DuelSession duel, byte player, uint code)
        {
            var own = duel.Players[player];
            switch (duel.OwnCharacter(player))
            {
                case Johann:
                    return code is 9334391 or 7093411 or 10938846 ||
                        code == 45236142 && !HasAdvancedDark(duel) ||
                        code is 71620241 or 83575471 && HasAdvancedDark(duel);
                case Edo:
                    return code is 52947044 or 60461804 || code == 9411399 && own.deckCount > 0;
                case Fubuki:
                    return code is Insight or RedEyesFusion or MeteorBlack;
                case Antinomy:
                    return code is 77392987 or 28189908 or 68989420 ||
                        code == 11234702 && own.grave.Any(card => BelongsTo(card, TechGenus) &&
                            card.code != code && CardDatabase.Get(card.code) is { IsMonster: true, level: <= 4 });
                case Sherry:
                    return code is 19642774 or 45037489 or 84815190;
                case Playmaker:
                    return code is 16188701 or 2347477 or 60018643 or 1861629 or 46947713;
                case BlueMaiden:
                    return code is 91953000 or 43735670 or 79130389 or 5524387 ||
                        code == 36492575 && own.mzone.Any(c => c?.IsFaceUp == true && BelongsTo(c, Marincess));
                case Judai: // Find fusion materials before committing them.
                    return code is 40044918 or 213326 || code == 22908820 && own.deckCount > 0;
                case Ryo: // Cyber searchers, then a multi-attack or piercing Fusion.
                    return code is 23893227 or 60600126 or 1546123 or 74157028 or 84058253;
                case Asuka:
                    return code is 92919429 or 96729612 or 95492061 or 77235086;
                case Yubel:
                    return code is 62318994 or 80453041 || code == 65261141 && !DuelCombat.HasNightmarePain(own);
                case Yusei:
                    return code is 96363153 or 11069680 or 77075360 ||
                        code == 63977008 && own.grave.Any(c => CardDatabase.Get(c.code) is
                            { IsMonster: true, level: > 0 and <= 2, IsXyz: false, IsLink: false });
                case Jack:
                    return code is 62991792 or 23008320 or 98173209 or 66141736 or 9753964;
                case Aki:
                    return code is 48686504 or 93708824 || code == 73580471 && CanGainFromReset(duel, player);
                case Crow:
                    return code is 91351370 or 2009101 ||
                        code == 22835145 && own.grave.Any(c => BelongsTo(c, Blackwing) && CardDatabase.Get(c.code).level <= 4);
                case Kiryu:
                case DarkSignerKiryu:
                    bool supported = HasFieldSpell(own) || HasFieldSpell(duel.Players[1 - player]);
                    if (duel.OwnCharacter(player) == DarkSignerKiryu && !supported &&
                        code == 44710391 && own.hand.Any(c => c.code == 46263076)) return true;
                    return code == 46263076 && supported ||
                        code is 99177923 or 56209279 or 66957584 && own.hand.Count <= 1;
                default:
                    return false;
            }
        }

        // Search costs and summon restrictions can close a line before the planner has
        // seen its payoff. Give the setup spell priority only while both plays are legal.
        internal static int? PrepareOpening(DuelSession duel, DuelPrompt prompt, Func<int, SelectableCardItem, bool> canUse)
        {
            const uint allClear = 54573517, limiter = 28189908;
            byte player = prompt.playerId;
            int pilot = duel.OwnCharacter(player);
            if (pilot is not (Antinomy or Fubuki) || duel.TurnPlayer != player || duel.TurnNumber > 2 ||
                duel.CurrentPhase != YgoConstants.PHASE_MAIN1 || duel.TurnInterruptions != 0 ||
                duel.HasResolvedDrollThisTurn || duel.SummonedMonstersThisTurn(player) != 0) return null;
            var own = duel.Players[player];
            if (own.mzone.Any(card => card != null)) return null;
            int HandAction(uint code) => prompt.activatable.FindIndex(item => item.controller == player &&
                item.code == code && item.location == YgoConstants.LOCATION_HAND && canUse(5, item));
            if (pilot == Antinomy)
            {
                // Protect the extra Normal Summon from Limiter's discard, leaving room
                // for the search spell and a real discard even after All Clear is placed.
                int index = HandAction(allClear);
                if (index < 0 || own.hand.Count < 3 || own.szone.Take(5).Count(c => c == null) < 2 ||
                    own.szone.Any(c => c is { code: allClear, IsFaceUp: true }) || HandAction(limiter) < 0) return null;
                return index << 16 | 5;
            }

            // Black Meteor's Special Summon locks Red-Eyes Fusion for the rest of the turn.
            // Keep both options open, then let the next native prompt choose the payoff.
            int search = HandAction(Insight);
            if (search < 0 || HandAction(BlackMeteor) < 0 || !own.extra.Any(c => c.code == MeteorBlack) ||
                own.hand.Any(c => c.code == RedEyesFusion) || duel.CountOwnDeckCopies(player, RedEyesFusion) == 0) return null;
            // Insight itself is legal even if paying for it removes the last material.
            // Black Meteor is in hand here, so only count an additional level 6 or
            // a separate cost in the deck. Otherwise leave the order to the planner.
            bool reserve = HasMaterial(duel, player, code => code is MeteorDragon or RedEyesMeteor) ||
                duel.HasCardInDeck(player, info => info.code is BlackMeteor or RedEyesSoul) ||
                own.hand.Count(c => c.code == BlackMeteor) > 1;
            if (!reserve || !HasMaterial(duel, player, code => code == BlackDragon)) return null;
            return search << 16 | 5;
        }

        private static bool HasMaterial(DuelSession duel, byte player, Func<uint, bool> matches) =>
            duel.Players[player].hand.Any(card => matches(CardDatabase.GetDeckPrintingKey(card.code))) ||
            duel.HasCardInDeck(player, info => matches(CardDatabase.GetDeckPrintingKey(info.code)));

        internal static int? LimiterDiscard(DuelSession duel, DuelPrompt prompt)
        {
            const uint limiter = 28189908, allClear = 54573517, close = 2339825, cat = 14878871;
            byte player = prompt.playerId;
            if (prompt.SelectionHint != DuelTactics.Discard || prompt.min != 1 || prompt.max != 1 ||
                prompt.messageType != YgoConstants.MSG_SELECT_CARD || duel.OwnCharacter(player) != Antinomy ||
                duel.SelectionChainLink is not { code: limiter, negated: false } link || link.triggerPlayer != player ||
                duel.TurnPlayer != player || duel.CurrentPhase != YgoConstants.PHASE_MAIN1 ||
                duel.HasResolvedDrollThisTurn || duel.TurnInterruptions != 0) return null;

            var own = duel.Players[player];
            // All Clear makes a T.G. a Machine for Close. Preserve both that interaction
            // and an extender instead of keeping a second, unrelated Normal Summon.
            if (own.mzone.Any(c => c != null) || !own.szone.Any(c => c is { code: allClear, IsFaceUp: true, effectsDisabled: false }) ||
                own.szone.Take(5).All(c => c != null) || own.hand.Count(c => c.code == close) != 1 ||
                !own.hand.Any(c => c.code == 48633301) || own.szone.Any(c => c?.code == close)) return null;
            int discard = prompt.candidates.FindIndex(c => c.controller == player && c.location == YgoConstants.LOCATION_HAND && c.code == cat);
            return discard >= 0 ? discard : null;
        }

        internal static int? InsightChoice(DuelSession duel, DuelPrompt prompt)
        {
            const ulong send = 504, add = 506;
            byte player = prompt.playerId;
            if (prompt.messageType != YgoConstants.MSG_SELECT_CARD || prompt.min != 1 || prompt.max != 1 ||
                prompt.SelectionHint is not (send or add) || duel.OwnCharacter(player) != Fubuki ||
                duel.SelectionChainLink is not { code: Insight, negated: false } link || link.triggerPlayer != player ||
                duel.TurnPlayer != player || duel.CurrentPhase != YgoConstants.PHASE_MAIN1 ||
                duel.HasResolvedDrollThisTurn || duel.SummonedMonstersThisTurn(player) != 0) return null;

            var own = duel.Players[player];
            if (!own.extra.Any(c => c.code == MeteorBlack) || own.hand.Any(c => c.code == RedEyesFusion) ||
                own.mzone.Any(c => c != null)) return null;
            if (!HasMaterial(duel, player, code => code == BlackDragon)) return null;
            int Find(uint id, uint location) => prompt.candidates.FindIndex(item => item.controller == player &&
                item.code == id && item.location == location);

            // The search and its cost are two separate engine prompts. Save one level 6
            // Dragon and the Black Dragon for the Fusion, even if both are in hand.
            bool spare = HasMaterial(duel, player, code => code is MeteorDragon or RedEyesMeteor);
            if (prompt.SelectionHint == send)
            {
                if (duel.CountOwnDeckCopies(player, RedEyesFusion) == 0) return null;
                // Preserve the hand where an equivalent deck copy is also offered.
                int deck = Find(BlackMeteor, YgoConstants.LOCATION_DECK);
                int hand = Find(BlackMeteor, YgoConstants.LOCATION_HAND);
                int meteors = prompt.candidates.Count(item => item.controller == player && item.code == BlackMeteor &&
                    item.location is YgoConstants.LOCATION_DECK or YgoConstants.LOCATION_HAND);
                if (spare || meteors >= 2)
                {
                    if (deck >= 0) return deck;
                    if (hand >= 0) return hand;
                }
                int soul = Find(RedEyesSoul, YgoConstants.LOCATION_DECK);
                return soul >= 0 && (spare || meteors > 0) ? soul : null;
            }
            int search = Find(RedEyesFusion, YgoConstants.LOCATION_DECK);
            return search >= 0 && (spare || HasMaterial(duel, player, code => code == BlackMeteor)) ? search : null;
        }

        private static bool HasAdvancedDark(DuelSession duel) => duel.Players.Any(side =>
            side.szone[YgoConstants.FIELD_ZONE_SEQUENCE] is { code: 12644061, IsFaceUp: true, effectsDisabled: false });

        private static int FieldCount(PlayerFieldSnapshot side) =>
            side.mzone.Count(c => c != null) + side.szone.Count(c => c != null);

        private static bool CanGainFromReset(DuelSession duel, byte player) =>
            FieldCount(duel.Players[1 - player]) > FieldCount(duel.Players[player]) &&
            duel.Players[player].hand.Count > 0;

        // Only called on a complete, verified turn. A nominal ace alone does not establish a plan.
        internal static bool Established(DuelSession start, DuelSession end, byte player)
        {
            var own = end.Players[player];
            bool Active(LiveCardState c) => c is { IsFaceUp: true, effectsDisabled: false };
            switch (end.OwnCharacter(player))
            {
                case Johann:
                    // Count actual Beast names, not spells or duplicate copies. Do not reward
                    // Advanced Beasts that are about to be lost with their field spell.
                    bool supportedBeasts = HasAdvancedDark(end);
                    bool Beast(LiveCardState c) => c?.IsFaceUp == true && CardDatabase.Get(c.code) is { IsMonster: true } info &&
                        DuelDeckStrategy.IsArchetype(info, CrystalBeast) && (supportedBeasts || !DuelDeckStrategy.IsArchetype(info, 0x5034));
                    return own.mzone.Any(c => Active(c) && Beast(c)) &&
                        own.mzone.Concat(own.szone).Where(Beast).Select(c => CardDatabase.GetDeckPrintingKey(c.code))
                            .Distinct().Take(3).Count() == 3;
                case Edo:
                    return own.mzone.Any(c => Active(c) && c.code == 60461804) &&
                        own.grave.Any(c => c.code is 9411399 or 16605586);
                case Fubuki:
                    return own.mzone.Any(c => Active(c) && c.code is MeteorBlack or 45349196 or 21140872) &&
                        own.grave.Any(c => CardDatabase.GetDeckPrintingKey(c.code) == 74677422);
                case Antinomy:
                    return own.mzone.Any(c => Active(c) && c.code == 97836203) ||
                        own.mzone.Any(c => Active(c) && BelongsTo(c, TechGenus) && (c.type & YgoConstants.TYPE_SYNCHRO) != 0) &&
                        own.mzone.Any(c => Active(c) && BelongsTo(c, TechGenus) && (c.type & YgoConstants.TYPE_TUNER) != 0 &&
                            (c.type & YgoConstants.TYPE_SYNCHRO) == 0);
                case Sherry:
                    return own.mzone.Any(c => Active(c) && c.code is 45037489 or 84815190) &&
                        (own.hand.Count > 0 || own.mzone.Count(Active) >= 2);
                case Playmaker:
                    return own.mzone.Any(c => Active(c) && BelongsTo(c, CodeTalker) && CardDatabase.Get(c.code).IsLink) &&
                        own.szone.Any(c => c is { code: 7403341, IsFaceUp: false } || Active(c) && c.code == 60018643);
                case BlueMaiden:
                    return own.mzone.Any(c => Active(c) && BelongsTo(c, Marincess) && CardDatabase.Get(c.code).IsLink) &&
                        (own.szone[YgoConstants.FIELD_ZONE_SEQUENCE] is { code: 91027843, IsFaceUp: true, effectsDisabled: false } ||
                         own.hand.Any(c => BelongsTo(c, Marincess)));
                case Judai:
                    return own.mzone.Any(c => Active(c) && BelongsTo(c, Hero) && CardDatabase.Get(c.code).IsFusion) &&
                        own.hand.Any(c => c.code is 45906428 or 213326 or 40044918 || BelongsTo(c, Hero));
                case Ryo:
                    return own.mzone.Any(c => Active(c) && c.IsAttack && c.attack >= 2000 &&
                        c.code is 1546123 or 74157028 or 84058253);
                case Asuka:
                    return own.mzone.Any(c => Active(c) && (c.type & YgoConstants.TYPE_RITUAL) != 0) &&
                        (own.hand.Any(c => c.code is 77235086 or 96729612) ||
                         own.grave.Any(c => c.code == DuelAiPolicy.MachineAngelRitual));
                case Yubel:
                    return DuelCombat.HasNightmarePain(own) && own.mzone.Any(c => Active(c) && DuelCombat.IsYubel(c.code));
                case Yusei:
                    return own.mzone.Any(c => Active(c) && (c.type & YgoConstants.TYPE_SYNCHRO) != 0) &&
                        (own.hand.Any(c => c.code is 96363153 or 63977008 or 11069680) ||
                         own.mzone.Any(c => Active(c) && (c.type & YgoConstants.TYPE_TUNER) != 0));
                case Jack:
                    return own.mzone.Any(c => Active(c) && c.IsAttack && c.attack >= 3000 &&
                        c.code is 70902743 or 80666118 or 87451661 or 9753964 or 99585850);
                case Aki:
                    return CanGainFromReset(start, player) && FieldCount(start.Players[1 - player]) -
                        FieldCount(end.Players[1 - player]) >= 2 && own.hand.Count > 0 && own.mzone.Any(Active);
                case Crow:
                    return own.mzone.Count(c => Active(c) && c.IsAttack && c.attack > 0 && BelongsTo(c, Blackwing)) >= 2;
                case Kiryu:
                case DarkSignerKiryu:
                    if (own.mzone.Any(c => Active(c) && c.code == 46263076) &&
                        (HasFieldSpell(own) || HasFieldSpell(end.Players[1 - player]))) return true;
                    return own.hand.Count == 0 && own.mzone.Any(c => Active(c) && c.IsAttack && BelongsTo(c, Infernity)) &&
                        own.szone.Any(c => c is { code: 9059700, IsFaceUp: false });
                default:
                    return false;
            }
        }
    }
}
