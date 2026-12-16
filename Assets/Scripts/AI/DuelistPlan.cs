using System.Linq;
using YGOPortable.Core;

namespace YGOPortable.AI
{
    // Tie-breaks for a duelist's own legal options. Never infer a rival's plan from their character or deck ID.
    internal static class DuelistPlan
    {
        private const int Judai = 119, Ryo = 137, Asuka = 107, Yubel = 136;
        private const int Yusei = 35, Jack = 16, Aki = 1, Crow = 10, Kiryu = 19, DarkSignerKiryu = 3200;
        private const int Johann = 120, Edo = 109, Fubuki = 111, Antinomy = 3, Sherry = 32;
        private const int Playmaker = 143, BlueMaiden = 181;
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
                    return code is 92353449 or 6172122 or 30086349;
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
                    return own.mzone.Any(c => Active(c) && c.code is 30086349 or 45349196 or 21140872) &&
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
