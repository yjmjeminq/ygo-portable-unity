using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using YGOPortable.Core;

namespace YGOPortable.AI
{
    internal enum DuelDeckStyle { Development, Control, Lock, Resource }

    internal static class DuelDeckStrategy
    {
        internal const int StyleCount = (int)DuelDeckStyle.Resource + 1;
        internal const uint Engage = 63166095, Afterburners = 99550630, WidowAnchor = 98338152;
        internal const uint RunickFountain = 92107604, RunickTip = 31562086;
        internal const uint StrikerShizuku = 90673288, StrikerZero = 76072561;
        private const ushort SkyStriker = 0x115, SkyStrikerAce = 0x1115, Runick = 0x180;
        private const uint Damage = 1u << 9, Draw = 1u << 4, DeckOut = 1u << 15;
        private const uint DestinyBoard = 94212438, DarkSanctuary = 16625614;
        internal const uint MillenniumAnkh = 37613663;
        private const uint MillenniumShield = 1164211, MillenniumSengenjin = 38775407, MillenniumGolem = 74169516;
        private const uint Mistake = 59305593, DeckLockdown = 1149109, ThunderDragonColossus = 15291624;
        private static readonly uint[] SpiritMessages = { 31893528, 67287533, 94772232, 30170981 };
        private static readonly HashSet<uint> WinConditions = new()
        {
            33396948, 7902349, 8124921, 44519536, 70903634, // Exodia
            94212438, 31893528, 67287533, 94772232, 30170981, // Destiny Board and Spirit Messages
            95308449, 81171949, 8062132, // Final Countdown, Jackpot 7, Vennominaga
        };
        private static readonly HashSet<uint> LockPieces = new()
        {
            84171830, 82732705, 61740673, 53334471, 76375976, 35059553, 47084486, 24207889,
            5851097, 15397015, 90846359, 30241314, 42009836, 23516703, 58921041, 47355498,
        };
        private static readonly HashSet<uint> BurnPieces = new() { 67316075, 40633297, 91623717, 39526584 };
        private static readonly HashSet<uint> TrapEngines = new()
        {
            5380979, 92714517, 2347656, 81497285, // Labrynth
            95440946, 20612097, // Eldlich
            16428514, 5697558, // Subterror
        };
        private static readonly ConditionalWeakTable<IReadOnlyList<uint>, Profile> Profiles = new();

        private sealed class Profile
        {
            internal readonly DuelDeckStyle Style;
            internal readonly bool StrikerEngine;

            internal Profile(DuelDeckStyle style, bool strikerEngine)
            {
                Style = style;
                StrikerEngine = strikerEngine;
            }
        }

        // Only public cards, including cards known to still be in hand. Never classify the opponent's list.
        internal readonly struct OpponentPlan
        {
            private readonly int _graveEngines, _synchro, _fusion, _links, _spells, _traps, _crystal, _ritual;
            internal bool Crystal => _crystal >= 2;
            internal bool Ritual => _ritual >= 2;
            internal bool GraveEngine => _graveEngines >= 2;
            internal bool Synchro => _synchro >= 2;
            internal bool Fusion => _fusion >= 2;
            internal bool LinkEngine => _links >= 2;
            internal bool SpellHeavy => _spells >= 3;
            internal bool TrapHeavy => _traps >= 2;

            internal OpponentPlan(DuelSession duel, byte observer) : this(duel.Players[1 - observer])
            {
                // This ledger forgets a revealed card when it leaves the hand or is no longer identifiable.
                if (duel.KnownOpposingHandCodes(observer) is not { Count: > 0 } revealed) return;
                foreach (uint id in revealed)
                {
                    uint code = Printing(id);
                    if (IsCrystalPlay(code)) _crystal = Math.Max(_crystal, 2);
                    if (IsRitualPlay(code)) _ritual = Math.Max(_ritual, 2);
                    if (IsFusionPlay(code)) _fusion = Math.Max(_fusion, 2);
                    if (IsSynchroPlay(code)) _synchro = Math.Max(_synchro, 2);
                    if (IsLinkPlay(code)) _links = Math.Max(_links, 2);
                    if (IsRevival(code)) _graveEngines = Math.Max(_graveEngines, 2);
                    if (IsImportantSpell(code)) _spells = Math.Max(_spells, 3);
                }
            }

            // Preserve cards with a rules alias and a different printed name (e.g. Fusion Substitute).
            private static uint Printing(uint code) => CardDatabase.Get(code) is { alias: > 0 } card
                ? CardDatabase.GetArchetypeCollectionKey(card) : code;
            private static bool IsCrystalPlay(uint code) => code is
                9334391 or 12877076 or 12644061 or 63945693 or 10938846 or 5611760 or 95326659;
            private static bool IsRitualPlay(uint code) =>
                CardDatabase.Get(code) is { } info && (info.type & YgoConstants.TYPE_RITUAL) != 0;
            private static bool IsFusionPlay(uint code) => code is DuelAiPolicy.MiracleFusion or DuelAiPolicy.PowerBond or
                DuelAiPolicy.BrandedFusion or DuelAiPolicy.FusionDestiny or 24094653 or 74063034 or 21143940;
            private static bool IsSynchroPlay(uint code) => code is 63977008 or 96363153 or 91351370 or
                62991792 or 77075360 or 66141736 or 98173209 or 34761841 or 93708824 or 26118970 or 25845518;
            private static bool IsLinkPlay(uint code) => code is LinkComboPolicy.MicroCoder or LinkComboPolicy.CodeGenerator or
                LinkComboPolicy.LadyDebug or LinkTurnPlan.CynetCodec or 57160136 or 91953000 or 15808381 or 11962031 or
                16020923 or 59054773 or 57329501 or 91027843 or 30342076;
            private static bool IsRevival(uint code) => code is 83764718 or 83764719 or 66957584 or 2204140 or 42502956;
            private static bool IsImportantSpell(uint code) => IsFusionPlay(code) || IsRevival(code) ||
                code is 18144506 or 12580477 or 79571449 or 55144522 or 96363153 or 9334391;

            internal OpponentPlan(PlayerFieldSnapshot rival)
            {
                int grave = 0, synchro = 0, fusion = 0, links = 0, spells = 0, traps = 0, crystal = 0, ritual = 0;
                foreach (var card in rival.mzone) if (card?.IsFaceUp == true) Observe(card.code);
                foreach (var card in rival.szone) if (card?.IsFaceUp == true) Observe(card.code);
                foreach (var card in rival.grave) Observe(card.code);
                foreach (var card in rival.banished) if (card.IsFaceUp) Observe(card.code);
                _crystal = crystal;
                _ritual = ritual;
                _graveEngines = grave;
                _synchro = synchro;
                _fusion = fusion;
                _links = links;
                _spells = spells;
                _traps = traps;

                void Observe(uint code)
                {
                    if (CardDatabase.Get(code) is not { } info) return;
                    if (info.alias != 0) code = CardDatabase.GetArchetypeCollectionKey(info);
                    if (IsArchetype(info, 0x34) || IsCrystalPlay(code)) crystal++;
                    if ((info.type & YgoConstants.TYPE_RITUAL) != 0) ritual++;
                    if (info.IsSpell) spells++;
                    if (info.IsTrap) traps++;
                    if (info.IsLink || IsLinkPlay(code)) links++;
                    // Infernity, Synchron, Resonator, Blackwing, HERO and Cyber Dragon.
                    bool revival = IsArchetype(info, 0x0b) || code is 63977008 or 66141736;
                    if (revival || DuelAiPolicy.HasGraveyardValue(info)) grave++;
                    if ((info.type & YgoConstants.TYPE_SYNCHRO) != 0 || IsArchetype(info, 0x1017) ||
                        IsArchetype(info, 0x57) || IsArchetype(info, 0x33) || IsSynchroPlay(code)) synchro++;
                    if ((info.type & YgoConstants.TYPE_FUSION) != 0 || IsArchetype(info, 0x8) ||
                        IsArchetype(info, 0x1093) || IsFusionPlay(code) || code is 86120751 or 86120752 or 47679935) fusion++;
                }
            }

            internal double CounterValue(DuelSession duel, byte player, uint code)
            {
                bool spells = Fusion || SpellHeavy || Crystal || Ritual;
                if (code == DuelAiPolicy.Mechaba)
                {
                    uint costs = DuelAiPolicy.MechabaCosts(duel, player);
                    // One activation. Matching several signals must not count as several negations.
                    if (spells && (costs & YgoConstants.TYPE_SPELL) != 0 ||
                        TrapHeavy && (costs & YgoConstants.TYPE_TRAP) != 0 ||
                        (Synchro || GraveEngine || LinkEngine) && (costs & YgoConstants.TYPE_MONSTER) != 0) return .72;
                    return 0;
                }
                if (code == DuelAiPolicy.DawnDragster && (spells || TrapHeavy)) return .72;
                if (code == DuelAiPolicy.Barkion && TrapHeavy) return .72;
                if (LinkEngine && code is 4280258 or 9753964) return .78;
                if (Synchro && code is 50954680 or 59822133 or 4280258 or 97836203 or 9753964) return .78;
                if (spells && code is 33198837 or 29981921 or 44852429) return .82;
                if (TrapHeavy && code is 29981921 or 44852429) return .63;
                return 0;
            }

            // Only an exposed, functioning support card can earn a removal bonus. Avoid
            // replacing a defense against lethal damage with speculative setup denial.
            internal int RemovalBonus(PlayerFieldSnapshot rival, LiveCardState target)
            {
                if (target is not { IsFaceUp: true, effectsDisabled: false }) return 0;
                switch (Printing(target.code))
                {
                    case 12644061 when Crystal: // Advanced monsters cannot stay without their field.
                        return rival.mzone.Any(c => c is { IsFaceUp: true, effectsDisabled: false } &&
                            CardDatabase.Get(c.code) is { } beast && IsArchetype(beast, 0x5034)) ? 5600 : 0;
                    case 65261141: // Nightmare Pain forces attacks into a reflector.
                        return rival.mzone.Any(c => c?.IsFaceUp == true && DuelCombat.IsYubel(c.code)) ? 5000 : 0;
                    case 91027843 when LinkEngine: // Battle Ocean grants its protection and ATK.
                        return rival.mzone.Any(c => c?.IsFaceUp == true && CardDatabase.Get(c.code) is { IsLink: true } link &&
                            IsArchetype(link, 0x12b)) ? 4200 : 0;
                    case LinkTurnPlan.CynetCodec or 59054773 when LinkEngine:
                    case 98173209 when Synchro:
                    case 10938846 when Crystal:
                        return 1900;
                    default:
                        return 0;
                }
            }

            internal bool KeyPlay(uint code) => Printing(code) switch
            {
                77075360 or 34761841 or DuelAiPolicy.BrandedFusion or DuelAiPolicy.FusionDestiny => true,
                63977008 or 62991792 or 66141736 or 91351370 or 93708824 or 48686504 or 25784595 or 98173209 or
                    50750868 or 25845518 => Synchro || GraveEngine,
                71620241 or 83575471 or 36795102 or 7093411 or 9334391 or 95326659 or 5611760 or 45236142 => Crystal,
                95492061 or 92919429 or 96729612 or 77235086 => Ritual,
                99177923 or 56209279 or 66957584 => GraveEngine,
                LinkTurnPlan.TranscodeTalker or 30691817 or 16020923 or 79130389 or 42429678 => LinkEngine,
                var key when IsLinkPlay(key) => LinkEngine,
                40044918 or 40044919 or 23893227 or 22908820 or 18094166 or 86120751 or 86120752 or 93347961 or
                    59392529 or 63060238 or 45195443 or
                    DuelAiPolicy.PowerBond or 74063034 => Fusion,
                _ => false,
            };
        }

        private static Profile GetProfile(DuelSession duel, byte player)
        {
            var deck = duel.StartingMainDeck(player);
            if (Profiles.TryGetValue(deck, out var profile)) return profile;
            return Profiles.GetValue(deck, cards => Analyze(cards, duel.StartingExtraCount(player)));
        }

        internal static DuelDeckStyle For(DuelSession duel, byte player) => GetProfile(duel, player).Style;

        internal static DuelDeckStyle Classify(IReadOnlyList<uint> deck, int extraCount) => Analyze(deck, extraCount).Style;

        private static Profile Analyze(IReadOnlyList<uint> deck, int extraCount)
        {
            int traps = 0, lockCards = 0, burn = 0, mill = 0, draw = 0, burnEngines = 0, trapEngines = 0;
            int spells = 0, strikerSpells = 0, runickSpells = 0;
            bool alternateWin = false, domain = false;
            foreach (uint code in deck)
            {
                if (CardDatabase.Get(code) is not CardInfo card) continue;
                uint name = CardDatabase.GetArchetypeCollectionKey(card);
                uint effects = card.DeckEffectCategories;
                // Infinite Impermanence serves as a hand trap in combo decks.
                if (card.IsTrap && name != 10045474) traps++;
                if (WinConditions.Contains(name)) alternateWin = true;
                if (LockPieces.Contains(name)) lockCards++;
                if (BurnPieces.Contains(name)) burnEngines++;
                if (TrapEngines.Contains(name)) trapEngines++;
                domain |= name == 84171830;
                if (card.IsSpell)
                {
                    spells++;
                    if (IsArchetype(card, SkyStriker)) strikerSpells++;
                    if (IsArchetype(card, Runick)) runickSpells++;
                }
                if ((effects & Damage) != 0) burn++;
                if ((effects & DeckOut) != 0) mill++;
                if ((effects & Draw) != 0) draw++;
            }
            if (alternateWin || (domain && extraCount == 0)) return new Profile(DuelDeckStyle.Lock, false);
            bool striker = strikerSpells >= 5 && extraCount > 0;
            if (spells >= deck.Count / 3 && (striker || runickSpells >= 5))
                return new Profile(DuelDeckStyle.Resource, striker);
            if (lockCards >= 5 || burnEngines >= 3 ||
                (burn >= 9 && (traps >= 7 || draw >= 5)) || mill >= 10)
                return new Profile(DuelDeckStyle.Lock, false);
            return new Profile(traps >= System.Math.Max(8, deck.Count / 4) || (traps >= 5 && trapEngines >= 4)
                ? DuelDeckStyle.Control : DuelDeckStyle.Development, false);
        }

        internal static bool IsArchetype(CardInfo card, ushort archetype)
        {
            for (ulong codes = card.setcode; codes != 0; codes >>= 16)
                if ((codes & 0x0fff) == (uint)(archetype & 0x0fff) && (codes & archetype) == archetype)
                    return true;
            return false;
        }

        internal static bool IsStrikerSpell(CardInfo card) => card?.IsSpell == true && IsArchetype(card, SkyStriker);
        internal static bool IsRunickCard(CardInfo card) => IsArchetype(card, Runick);

        internal static bool RequiresOpenMainZone(uint code) => code is
            9726840 or 9726841 or 21623008 or 25733157 or 25955749 or 46271408 or 51227866 or 52340444 or
            Engage or 63166096 or 63166097 or WidowAnchor or 98338153 or Afterburners;

        internal static bool CanFillMainMonsterZone(DuelSession duel, DuelPrompt prompt, SelectableCardItem item, bool setting)
        {
            byte player = prompt.playerId;
            if (!ShouldKeepMainMonsterZoneOpen(duel, player)) return true;
            var own = duel.Players[player];

            // Raye and Roze can become an Extra Monster Zone Link and reopen the main zones.
            if (!setting && CardDatabase.Get(item.code) is CardInfo card &&
                (IsArchetype(card, SkyStrikerAce) && own.extra.Any(candidate => CardDatabase.Get(candidate.code) is CardInfo ace &&
                    ace.IsLink && IsArchetype(ace, SkyStrikerAce)) ||
                prompt.canBp && DuelCombat.CanTestLethalPosition(duel, player, card.atk)))
                return true;

            return own.mzone.All(card => card == null) && DuelCombat.VisibleAttackTotal(duel.Players[1 - player]) >= own.lp;
        }

        internal static bool ShouldKeepMainMonsterZoneOpen(DuelSession duel, byte player) =>
            GetProfile(duel, player).StrikerEngine && CountMainMonsters(duel.Players[player]) == 0 &&
            HasOpenZoneSpell(duel.Players[player]);

        internal static bool BlocksMainMonsterZoneSpells(DuelSession duel, byte player) =>
            GetProfile(duel, player).StrikerEngine && CountMainMonsters(duel.Players[player]) > 0 &&
            HasOpenZoneSpell(duel.Players[player]);

        private static int CountMainMonsters(PlayerFieldSnapshot field) => field.mzone.Take(5).Count(card => card != null);

        private static bool HasOpenZoneSpell(PlayerFieldSnapshot field) => field.hand.Any(card => RequiresOpenMainZone(card.code)) ||
            field.szone.Any(card => card != null && !card.IsFaceUp && RequiresOpenMainZone(card.code));

        internal static double ResourcePosition(DuelSession duel, byte player)
        {
            var own = duel.Players[player];
            if (GetProfile(duel, player).StrikerEngine)
            {
                int spells = own.grave.Count(card => (card.type & YgoConstants.TYPE_SPELL) != 0);
                int occupied = CountMainMonsters(own);
                return .26 * System.Math.Min(5, spells) + (spells >= 3 ? .50 : 0) +
                    (occupied == 0 ? .65 : HasOpenZoneSpell(own) ? -1.75 - .2 * occupied : -.40);
            }

            bool fountain = own.szone[YgoConstants.FIELD_ZONE_SEQUENCE] is { code: RunickFountain, IsFaceUp: true, effectsDisabled: false };
            int recoverable = own.grave.Count(card => (card.type & YgoConstants.TYPE_QUICKPLAY) != 0 &&
                CardDatabase.Get(card.code) is CardInfo spell && IsArchetype(spell, Runick));
            return (fountain ? 1.15 : 0) + (fountain ? .46 : .18) * System.Math.Min(3, recoverable);
        }

        internal static bool IsKeyPiece(uint code) => CardDatabase.Get(code) is CardInfo card &&
            (WinConditions.Contains(CardDatabase.GetArchetypeCollectionKey(card)) ||
             LockPieces.Contains(CardDatabase.GetArchetypeCollectionKey(card)) ||
             BurnPieces.Contains(CardDatabase.GetArchetypeCollectionKey(card)) || card.code is 92107604 or MillenniumAnkh);

        internal static bool IsExodiaPiece(uint code) => CardDatabase.Get(code) is CardInfo card &&
            CardDatabase.GetArchetypeCollectionKey(card) is 33396948 or 7902349 or 8124921 or 44519536 or 70903634;

        internal static bool IsMillenniumMonster(uint code) => code is MillenniumShield or MillenniumSengenjin or MillenniumGolem;

        private static bool IsMillenniumZoneSummon(SelectableCardItem effect) =>
            effect.location == YgoConstants.LOCATION_SZONE && effect.description == (((ulong)effect.code << 20) | 1);

        internal static bool CanRevealAnkhForSummon(PlayerFieldSnapshot own, SelectableCardItem effect) =>
            IsMillenniumMonster(effect.code) && IsMillenniumZoneSummon(effect) &&
            own.hand.Any(card => card.code == MillenniumAnkh);

        internal static int? ChooseShieldBeforeMillenniumPayment(DuelSession duel, DuelPrompt prompt, SelectableCardItem selected)
        {
            if (selected.code is not (MillenniumSengenjin or MillenniumGolem) || !IsMillenniumZoneSummon(selected) ||
                selected.controller != prompt.playerId || duel.HasResolvedDrollThisTurn) return null;

            var own = duel.Players[prompt.playerId];
            if (own.lp <= 2000 || own.hand.Any(card => card.code == MillenniumAnkh)) return null;
            int shield = prompt.activatable.FindIndex(effect => effect.code == MillenniumShield &&
                effect.controller == prompt.playerId && IsMillenniumZoneSummon(effect));
            if (shield < 0) return null;

            var rival = duel.Players[1 - prompt.playerId];
            if (rival.mzone.Any(card => card is { code: ThunderDragonColossus, IsFaceUp: true, effectsDisabled: false }) ||
                own.szone.Concat(rival.szone).Any(card => card is { IsFaceUp: true, effectsDisabled: false } &&
                    card.code is Mistake or DeckLockdown)) return null;

            // Shield finds the same Ankh that the other two monsters can reveal instead of paying 2000 LP each.
            return duel.CountOwnDeckCopies(prompt.playerId, MillenniumAnkh) > 0 ? shield : null;
        }

        internal static bool CanSetBackrow(DuelSession duel, byte player, uint code)
        {
            var startingDeck = duel.StartingMainDeck(player);
            if (code == DestinyBoard || !startingDeck.Contains(DestinyBoard) || !SpiritMessages.All(startingDeck.Contains))
                return true;
            var own = duel.Players[player];
            bool placed = own.szone.Any(card => card?.code == DestinyBoard);
            if (!placed && !own.hand.Any(card => card.code == DestinyBoard)) return true;
            int pending = SpiritMessages.Count(message => !own.mzone.Any(card => card?.code == message) &&
                !own.szone.Any(card => card?.code == message));
            if (own.szone[YgoConstants.FIELD_ZONE_SEQUENCE] is { code: DarkSanctuary, IsFaceUp: true, effectsDisabled: false })
                pending = System.Math.Max(0, pending - own.mzone.Take(5).Count(card => card == null));
            return own.szone.Take(5).Count(card => card == null) > pending + (placed ? 0 : 1);
        }
    }
}
