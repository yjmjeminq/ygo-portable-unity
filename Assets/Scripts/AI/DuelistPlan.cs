using System.Linq;
using YGOPortable.Core;

namespace YGOPortable.AI
{
    // Tie-breaks for a duelist's own legal options. Never infer a rival's plan from their character or deck ID.
    internal static class DuelistPlan
    {
        private const int Judai = 119, Ryo = 137, Asuka = 107, Yubel = 136;
        private const int Yusei = 35, Jack = 16, Aki = 1, Crow = 10, Kiryu = 19, DarkSignerKiryu = 3200;
        private const ushort Hero = 0x8, Blackwing = 0x33, Infernity = 0xb;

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
