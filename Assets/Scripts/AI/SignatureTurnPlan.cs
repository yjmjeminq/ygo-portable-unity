using System;
using System.Collections.Generic;
using System.Linq;
using YGOPortable.Core;

namespace YGOPortable.AI
{
    /// <summary>
    /// Opening combo & endboard routing for iconic Anime + Manga signature archetypes
    /// (HERO / Masked HERO, Dark Magician, Blue-Eyes, Stardust / Junk Synchron, Red Dragon Archfiend).
    /// </summary>
    internal static class SignatureTurnPlan
    {
        private const int NormalSummon = 0;
        private const int SpecialSummon = 1;
        private const int Activate = 5;

        // HERO / Vision / Masked HERO (Judai / Edo)
        private const uint Faris = 18094166;
        private const uint Increase = 22865492;
        private const uint Vyon = 27780618;
        private const uint ShadowMist = 50720316;
        internal const uint Stratos = 40044918;
        private const uint Blazeman = 63060238, LiquidSoldier = 59392529;
        internal const uint FlameShoot = 93347961, ShiningNeos = 56733747;
        private const uint FavoriteHero = 11881272;
        private const uint Neos = 89943723, FavoriteContact = 75047173, EmergencyCall = 213326;
        private const uint AHeroLives = 8949584;
        private const uint FusionDestiny = 52947044;
        private const uint Polymerization = 24094653;
        private const uint MiracleFusion = 45906428;
        private const uint MaskChange = 21143940;
        private const uint DarkLaw = 58481572;
        private const uint DestroyerPhoenix = 60461804;
        private const uint Sunrise = 22908820;
        private const uint WakeUpHero = 32828466;
        private const uint Malicious = 9411399;
        private const uint Denier = 16605586;

        // Dark Magician (Yami Yugi)
        private const uint IllusionOfChaos = 12266229;
        internal const uint MagiciansSouls = 97631303;
        private const uint MagiciansRod = 7084129;
        private const uint DarkMagicalCircle = 47222536;
        private const uint Dragoon = 37818794;
        private const uint DestructionMagician = 59400890;
        private const uint GallopingGaia = 2106266, SpiralFusion = 38590361;
        private const uint MagicalKnightGaia = 34130561, CursedDragon = 61525276, GaiaFusion = 15989522;
        private const uint CatapultTurtle = 7913375;

        // Blue-Eyes (Seto Kaiba)
        private const uint SageWithEyesOfBlue = 8240199;
        private const uint SpiritWithEyesOfBlue = 42097666;
        private const uint BlueEyesSpiritDragon = 59822133;
        private const uint BlueEyesJetDragon = 30576089;
        private const uint BlueEyesTyrant = 11443677;
        private const uint MajestyRoar = 17725109;
        private const uint MaidenOfWhite = 17947697, PrayersWithEyesOfBlue = 80326401, UltimateFusion = 71143015;
        private const uint DragonDictator = 66961194;
        private const uint TrueLight = 62089826, Kaibaman = 67768675;

        private const uint GalaxyHundred = 897409, GalaxyWizard = 98555327, GalaxySummoner = 863795;
        private const uint GalaxyExpedition = 60222582, GalaxyZero = 97617181;
        private const uint PhotonJumper = 97639441, PhotonEmperor = 73478096, PhotonDragon = 93717133;
        private const uint PrimePhoton = 31801517, NeoPrimePhoton = 48348921;
        private const uint Deadnader = 34909328, DuoDrive = 7511613;

        // Stardust / Junk Synchron (Yusei Fudo)
        private const uint Tuning = 96363153;
        private const uint StardustIlluminate = 37750912;
        private const uint SynchroOvertake = 99243014;
        private const uint JunkConverter = 11069680;
        private const uint JunkSynchron = 63977008;
        private const uint Doppelwarrior = 53855409;
        private const uint JunkSpeeder = 77075360;
        private const uint AccelSynchroStardust = 30983281;
        private const uint CrimsonDragon = 63436931;
        private const uint CosmicBlazer = 21123811;
        private const uint StardustChronicle = 89474727;
        private const uint StardustSpark = 83994433;
        private const uint Baronne = 84815190;

        // Red Dragon Archfiend / Resonator (Jack Atlas)
        private const uint SoulResonator = 62991792;
        private const uint VisionResonator = 98396890;
        private const uint CallResonator = 23008320;
        private const uint BoneArchfiend = 25784595;
        private const uint CrimsonGaia = 98173209;
        private const uint RedRisingDragon = 66141736;
        internal const uint ScarredDragonArchfiend = 87451661;
        internal const uint RedDragonAbyss = 9753964;
        private const uint RedDragonBane = 36857073;
        private const uint RedSupernova = 99585850;
        private const uint ScarlightOrHotRed = 39765958;

        // Light and Darkness Dragonlord (Manjoume) & Playmaker Cyberse
        private const uint DragonsMirror = 71490127;
        private const uint LightEndSublimation = 35614780;
        private const uint DarkEndEvaporation = 62002838;
        private const uint LaddLord = 19652159;
        private const uint CynetMining = 57160136;
        private const uint SplashMage = 59859086;
        private const uint TranscodeTalker = 46947713;
        private const uint DecodeTalkerHeatsoul = 61245672;
        private const uint FirewallSingularity = LinkComboPolicy.Singularity;
        private const uint FirewallNeoTempest = LinkComboPolicy.NeoTempest;
        private const uint FirewallDarkfluid = LinkComboPolicy.Darkfluid;
        private const uint FirewallDragon = 5043010;
        private const uint AccesscodeTalker = 86066372;

        // Branded / Despia
        private const uint Aluber = 62962630, BrandedOpening = 36637374, BrandedFusion = 44362883;
        private const uint Cartesia = 95515789, Mirrorjade = 44146295, BrandedInRed = 82738008;

        // Kashtira
        private const uint Wraitsoth = 71832012, KashtiraUnicorn = 68304193, KashtiraFenrir = 32909498;
        private const uint KashtiraTheosis = 34447918, KashtiraBirth = 69540484, KashtiraRiseheart = 31149212;
        private const uint KashtiraShangriIra = 73542331, KashtiraAriseHeart = 48626373;

        // Fiendsmith
        private const uint FiendsmithEngraver = 60764609, FiendsmithTract = 98567237;
        private const uint FiendsmithRequiem = 2463794, FiendsmithSequence = 49867899;
        private const uint FiendsmithDesirae = 82135803, WaveHighKingCaesar = 79559912;

        // Yubel
        private const uint NightmareThrone = 93729896, SpiritGates = 80312545;
        private const uint NightmarePain = 65261141, PhantomOfYubel = 80453041, SpiritOfYubel = 90829280;

        private const uint MonarchDomain = 84171830, MonarchPantheism = 22842126, MonarchPrime = 54241725;
        private const uint GracefulCharity = 79571449;

        private static bool HasMonarchPackage(DuelSession session, byte player)
        {
            var deck = session.StartingMainDeck(player);
            return session.Players[player].extra.Count == 0 && deck.Contains(MonarchDomain) &&
                deck.Contains(MonarchPantheism) && deck.Contains(MonarchPrime);
        }

        private static bool IsMonarchBoss(uint code) => CardDatabase.Get(code) is
            { IsMonster: true, level: >= 6, def: 1000 } card && card.atk is 2400 or 2800;

        private static bool IsMonarchSupport(uint code)
        {
            var card = CardDatabase.Get(code);
            if (card == null || (!card.IsSpell && !card.IsTrap)) return false;
            for (ulong sets = card.setcode; sets != 0; sets >>= 16)
                if ((sets & 0x0fff) == 0xbe) return true;
            return false;
        }

        private static bool HasMonarchDomain(PlayerFieldSnapshot own) =>
            own.hand.Any(card => card.code == MonarchDomain) || own.szone.Any(card => card?.code == MonarchDomain);

        internal static int? ChooseMonarchOpening(DuelSession session, DuelPrompt prompt,
            Func<int, SelectableCardItem, bool> canUse)
        {
            if (prompt.messageType != YgoConstants.MSG_SELECT_IDLECMD || canUse == null ||
                !HasMonarchPackage(session, prompt.playerId)) return null;
            var own = session.Players[prompt.playerId];
            var bosses = own.hand.Where(card => IsMonarchBoss(card.code)).ToArray();
            bool fieldBoss = own.mzone.Any(card => card?.IsFaceUp == true && IsMonarchBoss(card.code));
            if (bosses.Length == 0 && !fieldBoss) return null;

            int? Effect(uint code, uint location) {
                int index = prompt.activatable.FindIndex(card => card.controller == prompt.playerId &&
                    card.code == code && card.location == location && canUse(Activate, card));
                return index >= 0 ? (index << 16) | Activate : null;
            }
            bool missingDomain = !HasMonarchDomain(own);
            bool activeDomain = own.szone.Any(card => card is
                { code: MonarchDomain, IsFaceUp: true, effectsDisabled: false });
            // Do not replace an unrelated Field Spell or spend another copy of an established Domain.
            if (!activeDomain && own.szone[YgoConstants.FIELD_ZONE_SEQUENCE] == null &&
                Effect(MonarchDomain, YgoConstants.LOCATION_HAND) is int domain) return domain;

            // Graceful can put Prime in the GY while retaining Pantheism and its draw cost.
            // Spending Pantheism first instead removes that preparation and changes the draw order.
            if (bosses.Length > 0 && !own.mzone.Take(5).Any(card => card != null) &&
                !own.grave.Any(card => card.code == MonarchPrime) &&
                own.hand.Any(card => card.code == MonarchPantheism) &&
                own.hand.Any(card => card.code != MonarchPantheism && IsMonarchSupport(card.code)) &&
                (own.hand.Any(card => card.code == MonarchPrime) ||
                    session.HasCardInDeck(prompt.playerId, card => card.code == MonarchPrime)) &&
                Effect(GracefulCharity, YgoConstants.LOCATION_HAND) is int prepareGraceful)
                return prepareGraceful;

            if (missingDomain && session.HasCardInDeck(prompt.playerId, card => card.code == MonarchDomain))
            {
                if (Effect(MonarchPantheism, YgoConstants.LOCATION_GRAVE) is int search) return search;
                if (Effect(MonarchPantheism, YgoConstants.LOCATION_HAND) is int draw) return draw;
            }

            // The native list, rather than a guessed tribute count, proves an available Tribute Summon.
            int ready = prompt.summonable.FindIndex(card => card.controller == prompt.playerId &&
                IsMonarchBoss(card.code) && canUse(NormalSummon, card));
            if (ready >= 0) return ready << 16;
            if (bosses.Length == 0) return null;

            int bodies = own.mzone.Take(5).Count(card => card != null);
            bool primeFuel = own.grave.Any(card => card.code == MonarchPrime) &&
                own.grave.Any(card => card.code != MonarchPrime && IsMonarchSupport(card.code));
            bool domainBoss = bosses.Any(card => CardDatabase.Get(card.code) is { atk: 2800, def: 1000 });
            if (activeDomain && domainBoss && (bodies > 0 || primeFuel) &&
                Effect(MonarchDomain, YgoConstants.LOCATION_SZONE) is int reduce) return reduce;

            bool oneBodyHelps = bosses.Any(card => card.level is > 0 and <= 6) || bodies > 0 ||
                (activeDomain && domainBoss);
            if (primeFuel && oneBodyHelps &&
                Effect(MonarchPrime, YgoConstants.LOCATION_GRAVE) is int revive) return revive;

            // Put Prime in the GY through a legal draw cost only when a tribute body is still missing.
            if (bodies == 0 && own.hand.Any(card => card.code == MonarchPrime) &&
                Effect(MonarchPantheism, YgoConstants.LOCATION_HAND) is int prepare) return prepare;
            return null;
        }

        internal static int[] ChooseMonarchSetupCards(DuelSession session, DuelPrompt prompt)
        {
            if (prompt.messageType != YgoConstants.MSG_SELECT_CARD || !HasMonarchPackage(session, prompt.playerId) ||
                session.SelectionChainLink is not { negated: false } source || source.triggerPlayer != prompt.playerId)
                return null;
            var own = session.Players[prompt.playerId];
            if (source.code == MonarchPantheism && source.triggerLoc == YgoConstants.LOCATION_GRAVE &&
                prompt.SelectionHint == DuelTactics.AddToHand && prompt.min == 3 && prompt.max == 3 &&
                !HasMonarchDomain(own) && (own.hand.Any(card => IsMonarchBoss(card.code)) ||
                    own.mzone.Any(card => card?.IsFaceUp == true && IsMonarchBoss(card.code))))
            {
                // All three public choices are Domain: even the opponent's least helpful choice finds it.
                int[] domains = prompt.candidates.Select((card, index) => (card, index))
                    .Where(entry => entry.card.controller == prompt.playerId &&
                        entry.card.location == YgoConstants.LOCATION_DECK && entry.card.code == MonarchDomain)
                    .Take(3).Select(entry => entry.index).ToArray();
                return domains.Length == 3 ? domains : null;
            }

            if (source.code != GracefulCharity || prompt.SelectionHint != DuelTactics.Discard ||
                prompt.min != 2 || prompt.max != 2 ||
                prompt.candidates.Any(card => card.controller != prompt.playerId || card.location != YgoConstants.LOCATION_HAND) ||
                !own.hand.Any(card => IsMonarchBoss(card.code)) ||
                !own.hand.Any(card => card.code == MonarchPantheism) ||
                own.mzone.Take(5).Count(card => card != null) >= 2 ||
                own.grave.Any(card => card.code == MonarchPrime)) return null;

            int prime = prompt.candidates.FindIndex(card => card.code == MonarchPrime);
            if (prime < 0) return null;
            int second = -1, best = int.MinValue;
            for (int i = 0; i < prompt.candidates.Count; i++)
            {
                var card = prompt.candidates[i];
                if (i == prime || card.code is MonarchPantheism or MonarchDomain ||
                    IsMonarchBoss(card.code) || DuelDeckStrategy.IsKeyPiece(card.code)) continue;
                var remaining = prompt.candidates.Where((_, index) => index != prime && index != i).ToArray();
                // Retain both Pantheism and its separate Monarch S/T activation cost.
                if (!remaining.Any(item => item.code == MonarchPantheism) ||
                    !remaining.Any(item => item.code != MonarchPantheism && IsMonarchSupport(item.code) &&
                        (item.code != MonarchDomain || remaining.Count(other => other.code == MonarchDomain) > 1))) continue;

                int value = card.code switch
                {
                    42141493 => 900,
                    87126721 => 850,
                    84192580 => 800,
                    _ when ComboSearch.IsHandDisruption(card.code) => 100,
                    _ when prompt.candidates.Count(other => other.code == card.code) > 1 => 50,
                    _ => int.MinValue,
                };
                if (value <= best) continue;
                best = value;
                second = i;
            }
            return second >= 0 ? new[] { prime, second } : null;
        }

        internal static int? ChooseResourceOpening(DuelSession session, DuelPrompt prompt, Func<int, SelectableCardItem, bool> canUse)
        {
            int best = -1, priority = 0;
            for (int i = 0; i < prompt.activatable.Count; i++)
            {
                var action = prompt.activatable[i];
                if (action.controller != prompt.playerId || action.location is not (YgoConstants.LOCATION_HAND or YgoConstants.LOCATION_SZONE))
                    continue;
                int value = action.code switch
                {
                    DuelDeckStrategy.RunickFountain when action.location == YgoConstants.LOCATION_HAND => 4,
                    DuelDeckStrategy.Engage or 63166096 or 63166097 => 3,
                    DuelDeckStrategy.RunickTip => 2,
                    _ when DuelDeckStrategy.RequiresOpenMainZone(action.code) &&
                        (CardDatabase.Get(action.code)?.type & YgoConstants.TYPE_QUICKPLAY) == 0 => 1,
                    _ => 0,
                };
                if (value <= priority || !canUse(Activate, action)) continue;
                best = i;
                priority = value;
            }
            if (best >= 0) return (best << 16) | Activate;
            if (session.TurnNumber != 1) return null;

            int shizuku = prompt.spSummonable.FindIndex(action => action.controller == prompt.playerId &&
                action.location == YgoConstants.LOCATION_EXTRA && action.code == DuelDeckStrategy.StrikerShizuku &&
                canUse(SpecialSummon, action));
            return shizuku >= 0 ? (shizuku << 16) | SpecialSummon : null;
        }

        internal static int? ChooseIdle(DuelSession session, DuelPrompt prompt, Func<int, SelectableCardItem, bool> canUse)
        {
            if (prompt.messageType != YgoConstants.MSG_SELECT_IDLECMD) return null;

            int? Find(List<SelectableCardItem> list, int command, Func<SelectableCardItem, bool> matches)
            {
                int index = list.FindIndex(item => item.controller == prompt.playerId && matches(item) && canUse(command, item));
                return index < 0 ? null : (index << 16) | command;
            }

            int? Normal(uint code) => Find(prompt.summonable, NormalSummon, item => item.code == code);
            int? Special(uint code) => Find(prompt.spSummonable, SpecialSummon, item => item.code == code);
            int? ExtraSpecial(uint code) => Find(prompt.spSummonable, SpecialSummon,
                item => item.code == code && item.location == YgoConstants.LOCATION_EXTRA);
            int? Effect(uint code, uint location = 0, int effect = -1) => Find(prompt.activatable, Activate,
                item => item.code == code && (location == 0 || item.location == location) &&
                    (effect < 0 || item.description == (((ulong)code << 20) | (uint)effect)));

            var own = session.Players[prompt.playerId];
            var rival = session.Players[1 - prompt.playerId];
            int rivalMonsters = rival.mzone.Count(c => c != null);
            int rivalBackrow = rival.szone.Take(5).Count(c => c != null);
            bool rivalHeavyMonster = rival.mzone.Any(m => m?.IsFaceUp == true && Math.Max(m.attack, m.defense) >= 2200);
            bool isFirstTurnSetup = !prompt.canBp && rivalMonsters == 0 && rivalBackrow == 0;
            bool isBreakerTurn = prompt.canBp && (rivalMonsters > 0 || rivalBackrow > 0);

            // 0. Clear dangerous opponent backrow / board BEFORE committing combo starters!
            if (rivalBackrow > 0)
            {
                var featherDuster = Effect(18144506, YgoConstants.LOCATION_HAND) ?? Effect(18144506, YgoConstants.LOCATION_SZONE);
                if (featherDuster.HasValue) return featherDuster;
            }
            if (rivalHeavyMonster && (Effect(12580477, YgoConstants.LOCATION_HAND) ?? Effect(25311006, YgoConstants.LOCATION_HAND)) is int boardBreak)
                return boardBreak;

            // 0b. Draw & 60-card Grass mill boosters first (Pot of Greed / Graceful Charity / That Grass Looks Greener / Reasoning)
            var drawBoost = Effect(55144522, YgoConstants.LOCATION_HAND)
                ?? Effect(55144522, YgoConstants.LOCATION_SZONE)
                ?? Effect(79571449, YgoConstants.LOCATION_HAND)
                ?? Effect(79571449, YgoConstants.LOCATION_SZONE)
                ?? Effect(11110587, YgoConstants.LOCATION_HAND)
                ?? Effect(11110587, YgoConstants.LOCATION_SZONE)
                ?? Effect(58577036, YgoConstants.LOCATION_HAND);
            if (drawBoost.HasValue) return drawBoost;

            // 1. HERO / Masked HERO line (Adapts between Turn 1 Dark Law / DPE control vs Going-2nd Wake Up / Acid / Sunrise OTK):
            var heroBoss = isFirstTurnSetup
                ? (ExtraSpecial(DarkLaw) ?? ExtraSpecial(DestroyerPhoenix) ?? ExtraSpecial(Sunrise))
                : (ExtraSpecial(DestroyerPhoenix) ?? ExtraSpecial(WakeUpHero) ?? ExtraSpecial(Sunrise) ?? ExtraSpecial(DarkLaw));
            var heroMove =
                Effect(AHeroLives, YgoConstants.LOCATION_HAND)
                ?? Effect(Increase, YgoConstants.LOCATION_SZONE)
                ?? Effect(Faris, YgoConstants.LOCATION_HAND)
                ?? Special(Faris)
                ?? Normal(Stratos)
                ?? Effect(Vyon, YgoConstants.LOCATION_MZONE)
                ?? Normal(Vyon)
                ?? Effect(Malicious, YgoConstants.LOCATION_GRAVE)
                ?? Effect(Denier, YgoConstants.LOCATION_GRAVE)
                ?? Effect(Polymerization, YgoConstants.LOCATION_HAND)
                ?? Effect(MiracleFusion, YgoConstants.LOCATION_HAND)
                ?? heroBoss;
            if (heroMove.HasValue) return heroMove;

            bool hasMaskTarget = own.mzone.Any(m => m?.IsFaceUp == true &&
                m.code is ShadowMist or Faris or Vyon or Increase or Stratos or Malicious or Denier or 59392529);
            if (hasMaskTarget && (!own.mzone.Any(m => m?.IsFaceUp == true && m.code == DarkLaw) || rivalBackrow >= 2))
            {
                var maskChange = Effect(MaskChange, YgoConstants.LOCATION_HAND) ?? Effect(MaskChange, YgoConstants.LOCATION_SZONE);
                if (maskChange.HasValue) return maskChange;
            }

            var fusionDestiny = Effect(FusionDestiny, YgoConstants.LOCATION_HAND);
            if (fusionDestiny.HasValue) return fusionDestiny;

            var gaia = Effect(SpiralFusion, YgoConstants.LOCATION_HAND) ??
                Effect(GallopingGaia, YgoConstants.LOCATION_HAND) ?? Effect(GallopingGaia, YgoConstants.LOCATION_SZONE) ??
                Effect(CatapultTurtle, YgoConstants.LOCATION_MZONE) ??
                Normal(MagicalKnightGaia);
            if (gaia.HasValue) return gaia;

            // 2. Dark Magician line: Illusion of Chaos -> Magicians' Souls -> Rod -> Circle -> Dragoon
            var dmMove =
                Effect(IllusionOfChaos, YgoConstants.LOCATION_HAND)
                ?? Effect(MagiciansSouls, YgoConstants.LOCATION_HAND)
                ?? Effect(DarkMagicalCircle, YgoConstants.LOCATION_HAND)
                ?? Normal(MagiciansRod)
                ?? ExtraSpecial(Dragoon)
                ?? ExtraSpecial(DestructionMagician);
            if (dmMove.HasValue) return dmMove;

            // 3. Blue-Eyes line: Turn 1 prioritizes Spirit Dragon (GY negate + tag-out); Going 2nd vs backrow/board prioritizes Tyrant / Jet!
            var blueEyesBoss = (isBreakerTurn && (rivalBackrow >= 2 || rivalMonsters >= 2))
                ? (ExtraSpecial(BlueEyesTyrant) ?? ExtraSpecial(BlueEyesSpiritDragon))
                : (ExtraSpecial(BlueEyesSpiritDragon) ?? ExtraSpecial(BlueEyesTyrant));
            var blueEyesMove =
                Effect(MaidenOfWhite, YgoConstants.LOCATION_HAND)
                ?? Effect(PrayersWithEyesOfBlue, YgoConstants.LOCATION_HAND)
                ?? Effect(MajestyRoar, YgoConstants.LOCATION_HAND)
                ?? blueEyesBoss
                ?? ExtraSpecial(SpiritWithEyesOfBlue)
                ?? Effect(UltimateFusion, YgoConstants.LOCATION_HAND)
                ?? Effect(DragonDictator, YgoConstants.LOCATION_HAND)
                ?? Effect(DragonDictator, YgoConstants.LOCATION_MZONE)
                ?? Normal(Kaibaman)
                ?? Normal(SageWithEyesOfBlue)
                ?? Effect(BlueEyesJetDragon, YgoConstants.LOCATION_HAND)
                ?? Effect(BlueEyesJetDragon, YgoConstants.LOCATION_GRAVE);
            if (blueEyesMove.HasValue) return blueEyesMove;

            // 4. Stardust / Junk Synchron line: Turn 1 builds Cosmic Blazer / Chronicle / Spark protection; Going 2nd leads with Baronne pop!
            var stardustBoss = isBreakerTurn
                ? (ExtraSpecial(Baronne) ?? ExtraSpecial(CosmicBlazer) ?? ExtraSpecial(StardustChronicle))
                : (ExtraSpecial(CosmicBlazer) ?? ExtraSpecial(StardustChronicle) ?? ExtraSpecial(Baronne));
            var stardustMove =
                Effect(Tuning, YgoConstants.LOCATION_HAND)
                ?? Effect(SynchroOvertake, YgoConstants.LOCATION_HAND)
                ?? Effect(JunkConverter, YgoConstants.LOCATION_HAND)
                ?? Effect(StardustIlluminate, YgoConstants.LOCATION_HAND)
                ?? stardustBoss
                ?? ExtraSpecial(JunkSpeeder)
                ?? ExtraSpecial(AccelSynchroStardust)
                ?? ExtraSpecial(CrimsonDragon)
                ?? ExtraSpecial(StardustSpark)
                ?? Normal(JunkSynchron);
            if (stardustMove.HasValue) return stardustMove;

            bool levelEight = own.mzone.Any(card => card?.IsFaceUp == true && card.level == 8 && card.code != GalaxyWizard);
            var galaxyMove = Effect(GalaxyHundred, YgoConstants.LOCATION_HAND) ?? ExtraSpecial(NeoPrimePhoton) ??
                ExtraSpecial(PrimePhoton) ?? Effect(GalaxyExpedition, YgoConstants.LOCATION_HAND) ??
                (levelEight ? Effect(GalaxyWizard, YgoConstants.LOCATION_MZONE, 0) : null) ??
                Effect(GalaxyZero, YgoConstants.LOCATION_HAND) ??
                (own.grave.Any(card => card.code is PhotonJumper or PhotonEmperor or PhotonDragon) ? Normal(GalaxySummoner) : null) ??
                Effect(GalaxyWizard, YgoConstants.LOCATION_MZONE, 1);
            if (galaxyMove.HasValue) return galaxyMove;

            var ryzeal = Effect(DuoDrive, YgoConstants.LOCATION_MZONE, 1) ?? ExtraSpecial(Deadnader) ?? ExtraSpecial(DuoDrive);
            if (ryzeal.HasValue) return ryzeal;

            // 5. Red Dragon Archfiend / Resonator line:
            //    Search starters first (Crimson Gaia / Call Resonator), summon Soul Resonator / Bone Archfiend,
            //    climb via Red Rising Dragon -> Scarred Dragon Archfiend -> Abyss / Supernova!
            var rdaBoss = (isBreakerTurn && rivalMonsters >= 2)
                ? (ExtraSpecial(RedSupernova) ?? ExtraSpecial(ScarlightOrHotRed) ?? ExtraSpecial(RedDragonAbyss) ?? ExtraSpecial(RedDragonBane))
                : (ExtraSpecial(RedSupernova) ?? ExtraSpecial(RedDragonAbyss) ?? ExtraSpecial(RedDragonBane) ?? ExtraSpecial(ScarlightOrHotRed));
            var rdaMove =
                Effect(CrimsonGaia, YgoConstants.LOCATION_HAND)
                ?? Effect(CrimsonGaia, YgoConstants.LOCATION_SZONE)
                ?? Effect(CallResonator, YgoConstants.LOCATION_HAND)
                ?? Normal(SoulResonator)
                ?? Effect(BoneArchfiend, YgoConstants.LOCATION_HAND)
                ?? Effect(BoneArchfiend, YgoConstants.LOCATION_GRAVE)
                ?? Effect(BoneArchfiend, YgoConstants.LOCATION_MZONE)
                ?? Special(VisionResonator)
                ?? rdaBoss
                ?? ExtraSpecial(ScarredDragonArchfiend)
                ?? ExtraSpecial(RedRisingDragon);
            if (rdaMove.HasValue) return rdaMove;

            // 6. Manjoume Light and Darkness Dragonlord & Playmaker Cyberse Link Climb
            //    Turn 1 Cyberse prioritizes Heatsoul / Darkfluid / Singularity; Going 2nd prioritizes Accesscode Talker / Neo Tempest OTK!
            var cyberseBoss = isFirstTurnSetup
                ? (ExtraSpecial(FirewallSingularity) ?? ExtraSpecial(FirewallDarkfluid) ?? ExtraSpecial(DecodeTalkerHeatsoul) ?? ExtraSpecial(FirewallDragon))
                : (ExtraSpecial(AccesscodeTalker) ?? ExtraSpecial(FirewallNeoTempest) ?? ExtraSpecial(FirewallSingularity) ?? ExtraSpecial(FirewallDarkfluid));
            var laddOrCyberseMove =
                Effect(DragonsMirror, YgoConstants.LOCATION_HAND)
                ?? Effect(LightEndSublimation, YgoConstants.LOCATION_HAND)
                ?? Effect(DarkEndEvaporation, YgoConstants.LOCATION_HAND)
                ?? Effect(LightEndSublimation, YgoConstants.LOCATION_MZONE)
                ?? Effect(DarkEndEvaporation, YgoConstants.LOCATION_MZONE)
                ?? ExtraSpecial(LaddLord)
                ?? Effect(CynetMining, YgoConstants.LOCATION_HAND)
                ?? cyberseBoss
                ?? ExtraSpecial(TranscodeTalker)
                ?? ExtraSpecial(DecodeTalkerHeatsoul)
                ?? Effect(TranscodeTalker, YgoConstants.LOCATION_MZONE)
                ?? ExtraSpecial(SplashMage)
                ?? Effect(SplashMage, YgoConstants.LOCATION_MZONE);
            if (laddOrCyberseMove.HasValue) return laddOrCyberseMove;

            // 7. Branded / Despia Executor: Opening -> Aluber -> Branded Fusion -> Cartesia -> Mirrorjade
            var brandedMove =
                Effect(BrandedOpening, YgoConstants.LOCATION_HAND)
                ?? Normal(Aluber)
                ?? Effect(BrandedFusion, YgoConstants.LOCATION_HAND)
                ?? Special(Cartesia)
                ?? Effect(Cartesia, YgoConstants.LOCATION_HAND)
                ?? ExtraSpecial(Mirrorjade);
            if (brandedMove.HasValue) return brandedMove;

            // 8. Kashtira Executor: Wraitsoth -> Unicorn/Fenrir free Special + search -> Theosis -> Birth -> Riseheart -> Shangri-Ira / Arise-Heart
            var kashtiraMove =
                Effect(Wraitsoth, YgoConstants.LOCATION_HAND)
                ?? Special(KashtiraUnicorn)
                ?? Special(KashtiraFenrir)
                ?? Effect(KashtiraUnicorn, YgoConstants.LOCATION_MZONE)
                ?? Effect(KashtiraFenrir, YgoConstants.LOCATION_MZONE)
                ?? Effect(KashtiraTheosis, YgoConstants.LOCATION_HAND)
                ?? Effect(KashtiraBirth, YgoConstants.LOCATION_HAND)
                ?? Effect(KashtiraBirth, YgoConstants.LOCATION_SZONE)
                ?? Effect(KashtiraRiseheart, YgoConstants.LOCATION_HAND)
                ?? Effect(KashtiraRiseheart, YgoConstants.LOCATION_MZONE)
                ?? ExtraSpecial(KashtiraAriseHeart)
                ?? ExtraSpecial(KashtiraShangriIra);
            if (kashtiraMove.HasValue) return kashtiraMove;

            // 9. Fiendsmith Executor: Engraver -> Tract -> Requiem -> Sequence -> Desirae / Caesar
            var fiendsmithMove =
                Effect(FiendsmithEngraver, YgoConstants.LOCATION_HAND)
                ?? Effect(FiendsmithTract, YgoConstants.LOCATION_HAND)
                ?? ExtraSpecial(FiendsmithDesirae)
                ?? ExtraSpecial(WaveHighKingCaesar)
                ?? Effect(FiendsmithSequence, YgoConstants.LOCATION_MZONE)
                ?? ExtraSpecial(FiendsmithSequence)
                ?? Effect(FiendsmithRequiem, YgoConstants.LOCATION_MZONE)
                ?? ExtraSpecial(FiendsmithRequiem);
            if (fiendsmithMove.HasValue) return fiendsmithMove;

            // 10. Yubel Executor: Nightmare Throne -> Spirit Gates -> Nightmare Pain -> Phantom of Yubel
            var yubelMove =
                Effect(NightmareThrone, YgoConstants.LOCATION_HAND)
                ?? Effect(SpiritGates, YgoConstants.LOCATION_HAND)
                ?? Effect(NightmarePain, YgoConstants.LOCATION_HAND)
                ?? ExtraSpecial(PhantomOfYubel);
            if (yubelMove.HasValue) return yubelMove;

            return null;
        }

        // Ordered search priority when adding a card from Deck to Hand (hint == 506)
        private static readonly uint[] SearchPriority =
        {
            // HERO
            Faris, Stratos, Vyon, ShadowMist, FusionDestiny, MiracleFusion, MaskChange, Polymerization,
            // Dark Magician
            IllusionOfChaos, MagiciansSouls, MagiciansRod, DarkMagicalCircle,
            // Blue-Eyes
            MaidenOfWhite, MajestyRoar, UltimateFusion, Kaibaman, PrayersWithEyesOfBlue, DragonDictator,
            SageWithEyesOfBlue, BlueEyesJetDragon,
            // Gaia
            MagicalKnightGaia, CursedDragon, SpiralFusion, GallopingGaia,
            // Stardust / Synchron
            JunkConverter, JunkSynchron, Doppelwarrior, StardustIlluminate,
            // Red Dragon Archfiend
            SoulResonator, BoneArchfiend, VisionResonator, CrimsonGaia, CallResonator,
            // Galaxy / Photon
            GalaxyHundred, GalaxySummoner, GalaxyExpedition, GalaxyZero,
            // Manjoume LADD
            LightEndSublimation, DarkEndEvaporation, DragonsMirror,
            // Branded / Despia
            BrandedFusion, BrandedOpening, Aluber, Cartesia, BrandedInRed,
            // Kashtira
            KashtiraTheosis, KashtiraUnicorn, KashtiraFenrir, KashtiraBirth, KashtiraRiseheart,
            // Fiendsmith
            FiendsmithEngraver, FiendsmithTract,
            // Yubel
            NightmareThrone, SpiritGates, SpiritOfYubel, NightmarePain,
        };

        private static int? ChooseArmedDragonRecruit(DuelSession session, DuelPrompt prompt)
        {
            const uint thunder3 = 57030525, thunder5 = 21546416, thunder7 = 94141712, thunder10 = 58153103;
            if (prompt.SelectionHint != 509 || prompt.min != 1 || prompt.max != 1 ||
                session.SelectionChainLink is not { negated: false, triggerLoc: YgoConstants.LOCATION_MZONE } source ||
                source.triggerPlayer != prompt.playerId || source.description != ((ulong)source.code << 20) ||
                session.TurnPlayer != prompt.playerId)
                return null;

            uint next = source.code switch
            {
                thunder3 => thunder5,
                thunder5 => thunder7,
                thunder7 => thunder10,
                _ => 0,
            };
            if (next == 0) return null;

            var own = session.Players[prompt.playerId];
            if (own.mzone.Any(card => card is { IsFaceUp: true } && card.code == next)) return null;
            uint after = next switch { thunder5 => thunder7, thunder7 => thunder10, _ => 0 };
            bool canRecruitFromDeck = after != 0 && session.CountOwnDeckCopies(prompt.playerId, after) > 0;
            if (after != 0 && !canRecruitFromDeck && !own.hand.Any(card => card.code == after))
                return null;

            int index = prompt.candidates.FindIndex(card => card.code == next && card.controller == prompt.playerId &&
                card.location == YgoConstants.LOCATION_DECK);
            if (index < 0)
                index = prompt.candidates.FindIndex(card => card.code == next && card.controller == prompt.playerId &&
                    card.location == YgoConstants.LOCATION_HAND);
            if (index < 0 || after == 0) return index >= 0 ? index : null;

            // The next Thunder must have a cost besides its only possible recruit.
            var recruit = prompt.candidates[index];
            int copiesInHand = own.hand.Count(card => card.code == after);
            bool hasPayment = own.hand.Any(card => (card.type & YgoConstants.TYPE_MONSTER) != 0 &&
                (recruit.location != YgoConstants.LOCATION_HAND || card.sequence != recruit.sequence) &&
                (card.code != after || canRecruitFromDeck || copiesInHand > 1));
            return hasPayment ? index : null;
        }

        // On an empty opening board these pairs already make a live boss. Finish
        // before committing more hand extenders or exposing them to a field wipe.
        internal static int? ChooseReadyOpening(DuelSession duel, DuelPrompt prompt,
            Func<int, SelectableCardItem, bool> canUse)
        {
            byte player = prompt.playerId;
            uint ace = duel.OwnAce(player);
            if (duel.TurnNumber != 1 || duel.TurnPlayer != player || duel.TurnInterruptions != 0 ||
                ace is not (ShiningNeos or RedDragonAbyss or LinkComboPolicy.DecodeIntegration) ||
                duel.Players[1 - player].mzone.Any(c => c != null)) return null;
            if (ace == ShiningNeos)
            {
                var field = duel.Players[player];
                // Using Miracle Fusion on the live Wingman loses Sunrise. The native tribute
                // places both materials in the grave while bringing out the searcher first.
                if (field.mzone.Any(c => c is { code: FlameShoot, IsFaceUp: true, effectsDisabled: false }) &&
                    field.grave.Any(c => c.code == Neos) && field.extra.Any(c => c.code == Sunrise) &&
                    field.extra.Any(c => c.code == ShiningNeos) &&
                    (field.hand.Any(c => c.code == MiracleFusion) ||
                     !duel.HasResolvedDrollThisTurn && duel.CountOwnDeckCopies(player, MiracleFusion) > 0))
                {
                    int tribute = prompt.activatable.FindIndex(c => c.code == FlameShoot && c.controller == player &&
                        c.location == YgoConstants.LOCATION_MZONE && c.description == (((ulong)FlameShoot << 20) | 1) &&
                        canUse(Activate, c));
                    if (tribute >= 0) return tribute << 16 | Activate;
                }
                if (!field.mzone.Any(c => c is { code: Stratos, IsFaceUp: true }) ||
                    field.mzone.Any(DuelTactics.IsEstablishedFieldAce) ||
                    !field.hand.Any(c => c.code == Neos) || !field.hand.Any(c => c.code == LiquidSoldier) ||
                    !CanUseLiquidSoldier(duel, player) || !field.extra.Any(c => c.code == FlameShoot) ||
                    !field.extra.Any(c => c.code == Sunrise) || !field.extra.Any(c => c.code == ShiningNeos) ||
                    (!field.hand.Any(c => c.code == MiracleFusion) && duel.CountOwnDeckCopies(player, MiracleFusion) == 0))
                    return null;
                int poly = prompt.activatable.FindIndex(c => c.code == Polymerization &&
                    c.controller == player && c.location == YgoConstants.LOCATION_HAND && canUse(Activate, c));
                return poly < 0 ? null : (poly << 16) | Activate;
            }
            int index = prompt.spSummonable.FindIndex(c => c.code == ace && c.controller == player &&
                c.location == YgoConstants.LOCATION_EXTRA);
            if (index < 0 || !canUse(SpecialSummon, prompt.spSummonable[index])) return null;
            var own = duel.Players[player];
            var bodies = own.mzone.Where(c => c is { IsFaceUp: true }).ToArray();
            if (bodies.Length != 2) return null;
            if (ace == RedDragonAbyss)
            {
                if (!bodies.Any(c => c.code == RedRisingDragon && c.level == 6) ||
                    !bodies.Any(c => c.code == SoulResonator && c.level == 3) ||
                    own.extra.Any(c => c.code == RedSupernova)) return null;
            }
            else
            {
                if (!bodies.Any(c => c.code == 45462149 && c.sequence >= 5) ||
                    bodies.Any(c => LinkComboPolicy.Rank(c.code) >= 3) ||
                    !own.hand.Concat(own.szone).Any(c => c?.code == LinkComboPolicy.CynetConflict) ||
                    prompt.activatable.Any(c => c.code == LinkTurnPlan.CynetCodec) ||
                    prompt.spSummonable.Any(c => LinkComboPolicy.Rank(c.code) >= 4)) return null;
            }
            return (index << 16) | SpecialSummon;
        }

        // Called only when the live planner is about to end the Main Phase. The native
        // summon must already be legal. Limit the upgrade to one unambiguous pair.
        internal static int? ChooseAbyssBeforeEnd(DuelSession duel, DuelPrompt prompt,
            Func<SelectableCardItem, bool> canSummon)
        {
            byte player = prompt.playerId;
            if (duel.OwnAce(player) != RedDragonAbyss || !prompt.canEp || duel.TurnPlayer != player ||
                prompt.messageType != YgoConstants.MSG_SELECT_IDLECMD || duel.CurrentChain.Count != 0) return null;
            int index = prompt.spSummonable.FindIndex(c => c.controller == player && c.code == RedDragonAbyss &&
                c.location == YgoConstants.LOCATION_EXTRA);
            if (index < 0 || !canSummon(prompt.spSummonable[index])) return null;

            var own = duel.Players[player];
            var rival = duel.Players[1 - player];
            if (own.mzone.Any(c => c is { IsFaceUp: true, code: RedDragonAbyss or RedSupernova }) ||
                DuelCombat.ForcesReflectorTargets(rival) ||
                prompt.canBp && DuelCombat.CanCloseBattleFromMain(duel, player)) return null;
            LiveCardState dragon = null;
            foreach (var card in own.mzone)
            {
                if (card is not { IsFaceUp: true } || (card.type & YgoConstants.TYPE_SYNCHRO) == 0) continue;
                if (dragon != null || card.code is not (RedRisingDragon or ScarredDragonArchfiend or
                    ScarlightOrHotRed or 80666118 or 70902743) || card.attack > 3200 ||
                    card.attribute != YgoConstants.ATTRIBUTE_DARK || card.race != YgoConstants.RACE_DRAGON) return null;
                dragon = card;
            }
            if (dragon == null || dragon.level is < 6 or > 8) return null;
            var tuners = own.mzone.Where(c => c is { IsFaceUp: true } && (c.type & YgoConstants.TYPE_TUNER) != 0 &&
                c.level + dragon.level == 9).ToArray();
            if (tuners.Length != 1 || tuners[0].code is not (SoulResonator or VisionResonator or 77360173 or
                83445539 or 40975574 or 34761841)) return null;

            // A 3200 ATK Abyss will be placed in defense (2500) when outmatched.
            // If a visible attacker can clear it, keep both blockers against lethal follow-up.
            var attacks = rival.mzone.Where(c => c is { IsFaceUp: true, IsAttack: true, attack: > 0 })
                .Select(c => c.attack).ToArray();
            if (attacks.Length > 1 && attacks.Max() > 3200 &&
                attacks.Sum() - attacks.Where(a => a > 2500).Min() >= own.lp) return null;
            bool pressure = rival.mzone.Any(c => c is { IsFaceUp: true, effectsDisabled: false } &&
                (c.attack >= dragon.attack || (c.type & YgoConstants.TYPE_EFFECT) != 0));
            if (!pressure && dragon.code != RedRisingDragon && dragon.code != ScarredDragonArchfiend) return null;
            return index;
        }

        internal static bool HoldResonator(DuelSession duel, DuelPrompt prompt, int command, SelectableCardItem item)
        {
            if (item.code is not (VisionResonator or 83445539) || item.location != YgoConstants.LOCATION_HAND ||
                command is not (0 or 1 or 5) || duel.TurnNumber != 1 || duel.OwnAce(prompt.playerId) != RedDragonAbyss ||
                duel.TurnInterruptions != 0 || duel.Players[1 - prompt.playerId].mzone.Any(c => c != null)) return false;
            var own = duel.Players[prompt.playerId];
            if (own.extra.Any(c => c.code == RedSupernova) ||
                own.extra.Any(c => c.level == 9 + CardDatabase.Get(item.code)?.level)) return false;
            return own.mzone.Count(c => c != null) == 1 &&
                own.mzone.Any(c => c is { code: RedDragonAbyss, IsFaceUp: true, effectsDisabled: false });
        }

        internal static bool HoldFavoriteContact(DuelSession duel, DuelPrompt prompt, SelectableCardItem effect)
        {
            byte player = prompt.playerId;
            if (effect.code != FavoriteContact || duel.TurnPlayer == player || duel.OwnAce(player) != ShiningNeos ||
                prompt.forced || duel.CurrentPhase >= YgoConstants.PHASE_BATTLE_START ||
                duel.Players[1 - player].mzone.Any(c => c != null)) return false;
            var own = duel.Players[player];
            if (!own.extra.Any(c => c.code == ShiningNeos) || !own.mzone.Any(c => c?.IsFaceUp == true) ||
                !own.grave.Any(c => c.code == FlameShoot) && !own.banished.Any(c => c.code == FlameShoot && c.IsFaceUp))
                return false;
            // Wait for something to destroy, except when the set trap is itself threatened.
            return duel.CurrentChain.All(link => link.triggerPlayer == player || link.negated ||
                link.code is not (18144506 or 53129443) && link.PublicTargets?.Any(t =>
                    t.Controller == player && t.Location == YgoConstants.LOCATION_SZONE && t.Sequence == effect.sequence) != true);
        }

        // Bone can change either half of a 4+3 pair. 3+3 keeps Soul at level 3
        // in the grave, enabling Red Rising to revive it for a 6+3 Abyss.
        internal static int? ChooseResonatorRoute(DuelSession duel, DuelPrompt prompt)
        {
            byte player = prompt.playerId;
            if (prompt.messageType is not (YgoConstants.MSG_SELECT_OPTION or YgoConstants.MSG_SELECT_CARD) ||
                duel.TurnPlayer != player || duel.OwnAce(player) != RedDragonAbyss ||
                duel.SelectionChainLink is not { negated: false } link || link.triggerPlayer != player ||
                link.code is not (BoneArchfiend or RedRisingDragon)) return null;

            var own = duel.Players[player];
            if (!own.extra.Any(c => c.code == RedDragonAbyss)) return null;
            bool Has(uint code, uint level) => own.mzone.Any(c => c is { IsFaceUp: true } &&
                c.code == code && c.level == level);
            int? Pick(uint code, uint location)
            {
                if (prompt.messageType != YgoConstants.MSG_SELECT_CARD || prompt.min != 1 || prompt.max != 1)
                    return null;
                int index = prompt.candidates.FindIndex(c => c.code == code && c.controller == player && c.location == location);
                return index < 0 ? null : index;
            }
            if (link.code == RedRisingDragon)
                return prompt.SelectionHint == 509 && Has(RedRisingDragon, 6)
                    ? Pick(SoulResonator, YgoConstants.LOCATION_GRAVE) : null;
            // Macro Cosmos, Dimensional Fissure, Necrovalley and Skill Drain
            // respectively cut off the send, the revival or the on-field effect.
            if (!Has(BoneArchfiend, 4) || !Has(SoulResonator, 3) ||
                own.mzone.Count(c => c is { IsFaceUp: true }) != 2 ||
                !own.extra.Any(c => c.code == RedRisingDragon) ||
                duel.Players.Any(side => side.szone.Any(c => c is { IsFaceUp: true, effectsDisabled: false } &&
                    c.code is 30241314 or 81674782 or 47355498 or 82732705))) return null;

            if (prompt.messageType == YgoConstants.MSG_SELECT_OPTION)
            {
                int decrease = prompt.options.IndexOf(((ulong)BoneArchfiend << 20) | 4UL);
                return decrease < 0 ? null : decrease;
            }
            if (prompt.SelectionHint == DuelTactics.SendToGrave &&
                duel.LastActivationTurn(player, VisionResonator, YgoConstants.LOCATION_GRAVE) != duel.TurnNumber)
                return Pick(VisionResonator, YgoConstants.LOCATION_DECK);
            return prompt.SelectionHint == 514 ? Pick(BoneArchfiend, YgoConstants.LOCATION_MZONE) : null;
        }

        private static bool CanUseLiquidSoldier(DuelSession duel, byte player) =>
            duel.Players[player].deckCount >= 4 && !duel.HasResolvedDrollThisTurn &&
            duel.LastActivationTurn(player, LiquidSoldier, YgoConstants.LOCATION_MZONE) != duel.TurnNumber &&
            duel.LastActivationTurn(player, LiquidSoldier, YgoConstants.LOCATION_GRAVE) != duel.TurnNumber &&
            duel.LastActivationTurn(player, LiquidSoldier, YgoConstants.LOCATION_REMOVED) != duel.TurnNumber;

        // Only plan this route for a deck whose declared payoff is actually still available.
        // A Normal Neos used for Flame Wingman enables its tribute into Sunrise. Miracle
        // Fusion can then use both cards from the graveyard without spending Sunrise.
        internal static int? ChooseWingmanRoute(DuelSession duel, DuelPrompt prompt)
        {
            byte player = prompt.playerId;
            if (prompt.messageType != YgoConstants.MSG_SELECT_CARD || prompt.min != 1 || prompt.max != 1 ||
                duel.OwnAce(player) != ShiningNeos || duel.SelectionChainLink is not { negated: false } link ||
                link.triggerPlayer != player || prompt.candidates.Count == 0 ||
                prompt.candidates.Any(item => item.controller != player)) return null;
            var own = duel.Players[player];
            if (!own.extra.Any(c => c.code == ShiningNeos)) return null;
            int? Pick(uint code)
            {
                int i = prompt.candidates.FindIndex(c => c.code == code);
                return i >= 0 ? i : null;
            }
            bool Held(uint code) => own.hand.Any(c => c.code == code);
            bool InPlay(uint code) => own.mzone.Any(c => c is { IsFaceUp: true } && c.code == code);
            bool Grave(uint code) => own.grave.Any(c => c.code == code);
            if (prompt.SelectionHint == 509 && prompt.candidates.All(c => c.location == YgoConstants.LOCATION_EXTRA))
            {
                bool Recyclable(uint code) => Grave(code) || link.code == FavoriteContact &&
                    own.banished.Any(c => c.code == code && c.IsFaceUp);
                if (link.code is MiracleFusion or FavoriteContact && Recyclable(Neos) && Recyclable(FlameShoot))
                    return Pick(ShiningNeos);
                if (link.code == Polymerization && (Held(Neos) || InPlay(Neos)) &&
                    InPlay(FlameShoot)) return Pick(ShiningNeos);
                if (link.code == FlameShoot && Grave(Neos) && Grave(FlameShoot)) return Pick(Sunrise);
                if (link.code != Polymerization || duel.TurnPlayer != player ||
                    !Held(Neos) && !InPlay(Neos) || own.mzone.Any(DuelTactics.IsEstablishedFieldAce)) return null;
                if (own.extra.Any(c => c.code == Sunrise) &&
                    (Held(MiracleFusion) || duel.CountOwnDeckCopies(player, MiracleFusion) > 0))
                    return Pick(FlameShoot);
            }
            if (prompt.SelectionHint != DuelTactics.AddToHand) return null;
            if (link.code == FlameShoot && !Held(FavoriteContact) &&
                !own.szone.Any(c => c?.code == FavoriteContact)) return Pick(FavoriteContact);
            if (link.code is not (Stratos or EmergencyCall) || !own.extra.Any(c => c.code == FlameShoot) ||
                !prompt.candidates.All(c => c.location == YgoConstants.LOCATION_DECK)) return null;
            // With Neos and Polymerization secured, prefer a material that replaces
            // itself instead of another copy of the starter already on the board.
            if (link.code == Stratos && Held(Polymerization) && Held(Neos) && InPlay(Stratos) &&
                !Held(LiquidSoldier) && !InPlay(LiquidSoldier) && CanUseLiquidSoldier(duel, player))
                return Pick(LiquidSoldier);
            if (Held(Polymerization) && !Held(Neos) && !InPlay(Neos) &&
                (InPlay(Stratos) || own.hand.Any(c => c.code is Blazeman or Stratos or LiquidSoldier)))
                return Pick(Neos);
            if (Held(Neos) && !Held(Polymerization) && !Held(Blazeman) && !InPlay(Blazeman) &&
                duel.CountOwnDeckCopies(player, Polymerization) > 0) return Pick(Blazeman);
            return null;
        }

        // A draw stops a speculative replay before its identities can be seen. Do not
        // prefer a smaller field simply because that path is easier to simulate through.
        internal static bool PreserveStratos(DuelSession duel, DuelPrompt prompt)
        {
            if (prompt.SelectionHint != 511 || duel.TurnNumber != 1 || duel.TurnInterruptions != 0 ||
                duel.OwnAce(prompt.playerId) != ShiningNeos ||
                duel.SelectionChainLink is not { code: Polymerization, negated: false } link ||
                link.triggerPlayer != prompt.playerId || !CanUseLiquidSoldier(duel, prompt.playerId)) return false;
            var pair = prompt.candidates.Concat(prompt.unselectCandidates);
            return pair.Any(c => c.code == Neos && c.location == YgoConstants.LOCATION_HAND) &&
                pair.Any(c => c.code == LiquidSoldier && c.location == YgoConstants.LOCATION_HAND);
        }

        internal static int? ChooseWingmanMaterial(DuelSession duel, DuelPrompt prompt, ChainLinkInfo fusion)
        {
            if (fusion == null || !ReferenceEquals(fusion, duel.SelectionChainLink) || prompt.finishable ||
                prompt.SelectionHint != 511 || fusion.negated || fusion.triggerPlayer != prompt.playerId ||
                prompt.candidates.Any(c => c.controller != prompt.playerId)) return null;
            if (fusion.code == MiracleFusion || fusion.code == FavoriteContact)
            {
                if (fusion.code == FavoriteContact)
                {
                    int removed = prompt.candidates.FindIndex(c => c.location == YgoConstants.LOCATION_REMOVED &&
                        c.code is Neos or FlameShoot);
                    if (removed >= 0) return removed;
                }
                int grave = prompt.candidates.FindIndex(c => c.location == YgoConstants.LOCATION_GRAVE &&
                    c.code is Neos or FlameShoot);
                return grave < 0 ? null : grave;
            }
            if (fusion.code != Polymerization) return null;
            int normal = prompt.candidates.FindIndex(c => c.code == Neos);
            if (normal >= 0) return normal;
            if (!CanUseLiquidSoldier(duel, prompt.playerId)) return null;
            int liquid = prompt.candidates.FindIndex(c => c.code == LiquidSoldier);
            return liquid < 0 ? null : liquid;
        }

        private static bool HasFlameShootPayoff(DuelSession session, byte player)
        {
            var own = session.Players[player];
            return own.hand.Any(card => card.code == LiquidSoldier) &&
                own.hand.Concat(own.mzone).Any(card => card != null && card.attribute != YgoConstants.ATTRIBUTE_WATER &&
                    (card.type & YgoConstants.TYPE_NORMAL) != 0 &&
                    CardDatabase.Get(card.code) is { IsMonster: true } info &&
                    CardDatabase.ExtractSetcodes(info.setcode).Contains((ushort)0x3008)) &&
                (own.hand.Concat(own.grave).Any(card => card.code == FavoriteHero) ||
                    session.CountOwnDeckCopies(player, FavoriteHero) > 0) &&
                (own.hand.Any(card => card.code == MiracleFusion) || own.extra.Any(card => card.code == Sunrise) &&
                    session.CountOwnDeckCopies(player, MiracleFusion) > 0);
        }

        private static int? ChooseBlazemanRecruit(DuelSession session, DuelPrompt prompt)
        {
            if (session.TurnNumber != 1 || session.TurnPlayer != prompt.playerId ||
                session.CurrentPhase != YgoConstants.PHASE_MAIN1 || prompt.SelectionHint != 509 ||
                prompt.min != 1 || prompt.max != 1 || session.SelectionChainLink is not { code: AHeroLives, negated: false,
                    IsCardActivation: true, triggerLoc: YgoConstants.LOCATION_SZONE } effect ||
                effect.triggerPlayer != prompt.playerId || prompt.candidates.Any(card => card.controller != prompt.playerId ||
                    card.location != YgoConstants.LOCATION_DECK)) return null;
            var own = session.Players[prompt.playerId];
            int recruit = prompt.candidates.FindIndex(card => card.code == Blazeman);
            if (recruit < 0 || own.hand.Any(card => card.code is Polymerization or MiracleFusion or FusionDestiny) ||
                !own.extra.Any(card => card.code == FlameShoot) ||
                session.HasActivatedMonsterEffect(prompt.playerId, (ulong)Blazeman << 20) ||
                session.CountOwnDeckCopies(prompt.playerId, Polymerization) == 0 ||
                !HasFlameShootPayoff(session, prompt.playerId)) return null;
            // Recruit the Fusion searcher without spending the Normal Summon when the payoff is already supported.
            return recruit;
        }

        private static int? ChooseFlameShoot(DuelSession session, DuelPrompt prompt)
        {
            if (session.TurnNumber != 1 || session.TurnPlayer != prompt.playerId ||
                session.CurrentPhase != YgoConstants.PHASE_MAIN1 ||
                session.SelectionChainLink is not { code: Polymerization, negated: false } effect ||
                effect.triggerPlayer != prompt.playerId) return null;
            var own = session.Players[prompt.playerId];
            int target = prompt.candidates.FindIndex(card => card.code == FlameShoot);
            if (target < 0 || !own.mzone.Any(card => card is { code: Blazeman, IsFaceUp: true }) ||
                own.mzone.Any(DuelTactics.IsEstablishedFieldAce) || !HasFlameShootPayoff(session, prompt.playerId)) return null;
            return target;
        }

        private const uint BridgeOfTheHeart = 10938846;
        private const uint AdvancedDark = 12644061, CrystalRainbow = 36795102, CobaltEagle = 45236142;

        private static bool IsAdvancedBeast(uint code) =>
            code is CobaltEagle or AdvancedPegasus or Ruby or 18847598 or Topaz or 19963185 or 46358784;

        internal static bool CanNormalSummonCrystal(DuelSession session, uint code) =>
            !IsAdvancedBeast(code) || HasAdvancedDark(session);

        private static bool HasAdvancedDark(DuelSession session) => session.Players.Any(p =>
            p.szone[YgoConstants.FIELD_ZONE_SEQUENCE] is { IsFaceUp: true, code: AdvancedDark });

        internal static bool CanSearchAdvancedDark(DuelSession session, DuelPrompt prompt, SelectableCardItem item)
        {
            // Only the first effect spends Eagle. Its on-field recovery effect is independent.
            if (item.code != CobaltEagle || item.description != (ulong)CobaltEagle << 20) return true;
            // Having a second summonable beast does not make a second copy of the field live.
            return !HasAdvancedDark(session) && !prompt.activatable.Any(c => c.code == AdvancedDark &&
                c.controller == prompt.playerId && c.location is YgoConstants.LOCATION_HAND or YgoConstants.LOCATION_SZONE);
        }

        internal const uint Awakening = 12877076;
        private const uint CrystalBond = 9334391, AdvancedPegasus = 71620241;
        private const uint Ruby = 83575471, Topaz = 72843899, RainbowDragon = 79856792;

        // Early on, keep one Ultimate Crystal for Awakening and leave the traps available.
        // A duplicate beast is also useful back in the grave for Pegasus to place.
        internal static int[] ChooseCrystalDiscards(DuelSession session, DuelPrompt prompt)
        {
            const uint salvation = 5611760;
            if (prompt.SelectionHint != DuelTactics.Discard || prompt.min != 2 || prompt.max != 2 ||
                session.SelectionChainLink is not { negated: false, code: GracefulCharity } source ||
                source.triggerPlayer != prompt.playerId ||
                !prompt.candidates.Any(c => IsAdvancedBeast(c.code)) ||
                prompt.candidates.Any(c => c.controller != prompt.playerId || c.location != YgoConstants.LOCATION_HAND))
                return null;
            var own = session.Players[prompt.playerId];
            if (own.grave.Count + own.szone.Count(c => c != null) + own.mzone.Count(c => c != null) >= 7)
                return null;
            var choices = prompt.candidates;
            int spare = choices.FindIndex(c => c.code == salvation);
            if (spare < 0 && choices.Count(c => c.code is RainbowDragon or RainbowDark) > 1)
                spare = choices.FindIndex(c => c.code == RainbowDark);
            if (spare < 0) return null;
            int duplicate = choices.FindIndex(c => IsAdvancedBeast(c.code) &&
                choices.Count(other => other.code == c.code) > 1);
            return duplicate >= 0 ? new[] { spare, duplicate } : null;
        }

        // The native option IDs are stable even when an unavailable mode is omitted.
        internal static int? ChooseAwakeningMode(DuelSession session, DuelPrompt prompt)
        {
            if (prompt.options.Count < 2) return null;
            int Mode(int option) => prompt.options.IndexOf(((ulong)Awakening << 20) | (uint)option);
            int summon = Mode(2);
            if (summon < 0 || DuelTactics.HasLethalSpecialSummonBurn(session, prompt.playerId)) return null;
            int both = Mode(3);
            if (both >= 0) return both;
            var own = session.Players[prompt.playerId];
            bool hasSearch = own.hand.Any(c => c.code is CrystalBond or 63945693);
            bool incomingAttack = session.TurnPlayer != prompt.playerId &&
                DuelCombat.VisibleAttackTotal(session.Players[1 - prompt.playerId]) > 0 &&
                own.mzone.All(c => c == null);
            // Avoid summoning an Advanced beast before the Field Spell can sustain it.
            if ((incomingAttack || hasSearch || session.HasResolvedDrollThisTurn) &&
                (HasAdvancedDark(session) || session.CountOwnDeckCopies(prompt.playerId, CrystalRainbow) > 0))
                return summon;
            return null;
        }

        internal const uint RainbowDark = 79407975;
        private static bool CrystalMonster(uint code) => CardDatabase.Get(code) is { IsMonster: true } card &&
            DuelDeckStrategy.IsArchetype(card, 0x1034);

        private static bool ProvidesDarkMaterial(LiveCardState card, bool darkField) =>
            card.attribute == YgoConstants.ATTRIBUTE_DARK ||
            (CardDatabase.Get(card.code) is { IsMonster: true } info &&
                (info.attr == YgoConstants.ATTRIBUTE_DARK || darkField && CrystalMonster(card.code)));

        // Advanced Dark sends a monster as a cost. A repeat name contributes nothing to
        // Rainbow Dark's seven-name requirement. Keep a searchable Ruby/Pegasus if possible.
        internal static int? ChooseCrystalMill(DuelSession duel, DuelPrompt prompt, uint effect)
        {
            if (effect != AdvancedDark || prompt.SelectionHint != DuelTactics.SendToGrave ||
                prompt.min != 1 || prompt.max != 1 || duel.OwnAce(prompt.playerId) != RainbowDark ||
                !HasAdvancedDark(duel)) return null;
            var own = duel.Players[prompt.playerId];
            int best = -1, score = int.MinValue;
            for (int i = 0; i < prompt.candidates.Count; i++)
            {
                var target = prompt.candidates[i];
                if (target.controller != prompt.playerId || target.location != YgoConstants.LOCATION_DECK ||
                    !CrystalMonster(target.code)) continue;
                if (own.grave.Any(c => c.code == target.code)) continue;
                int value = target.code switch
                {
                    Ruby => 1,
                    AdvancedPegasus or CrystalRainbow => 2,
                    Topaz => 3,
                    _ => 4
                };
                if (!own.mzone.Any(c => c?.code == target.code) && !own.szone.Any(c => c?.code == target.code)) value += 6;
                // A spare name in our own hand makes the corresponding deck copy less
                // valuable. Keep the last searchable enabler without sacrificing a new name.
                if (target.code != Ruby && own.hand.Any(c => c.code == target.code)) value += 2;
                if (value > score) { best = i; score = value; }
            }
            return best < 0 ? null : best;
        }

        // Its ATK effect removes every other DARK on the field and in the grave as cost.
        // Protect a developed board unless this converts a clear attack into lethal.
        internal static bool CanBoostRainbowDark(DuelSession duel, DuelPrompt prompt, SelectableCardItem item,
            bool checkLethal = false)
        {
            if (item.code != RainbowDark || item.location != YgoConstants.LOCATION_MZONE) return true;
            var own = duel.Players[prompt.playerId];
            if (item.sequence >= own.mzone.Length ||
                own.mzone[item.sequence] is not { IsFaceUp: true, IsAttack: true, code: RainbowDark } dragon ||
                !prompt.canBp || dragon.effectsDisabled) return false;
            bool dark = HasAdvancedDark(duel);
            var allies = own.mzone.Where(c => c is { IsFaceUp: true } && c != dragon && ProvidesDarkMaterial(c, dark)).ToArray();
            if (allies.Length == 0) return true;
            var rival = duel.Players[1 - prompt.playerId];
            if (!checkLethal || rival.lp <= 0 || DuelCombat.CanCloseBattleFromMain(duel, prompt.playerId)) return false;
            int boosted = dragon.attack + 500 * (own.grave.Count(c => ProvidesDarkMaterial(c, dark)) + allies.Length);
            if (rival.mzone.All(c => c == null)) return boosted >= rival.lp;
            bool pain = DuelCombat.HasNightmarePain(rival);
            return rival.mzone.Any(c => c is { IsFaceUp: true, IsAttack: true } && !DuelCombat.ReflectsAttack(c, pain) &&
                boosted - Math.Max(0, c.attack) >= rival.lp);
        }

        private static int MissingCrystalName(PlayerFieldSnapshot own, DuelPrompt prompt)
        {
            var seen = new HashSet<uint>();
            foreach (var c in own.grave) if (CrystalMonster(c.code)) seen.Add(c.code);
            foreach (var c in own.mzone) if (c?.IsFaceUp == true && CrystalMonster(c.code)) seen.Add(c.code);
            foreach (var c in own.szone) if (c?.IsFaceUp == true && CrystalMonster(c.code)) seen.Add(c.code);
            if (seen.Count is < 3 or >= 7) return -1;
            // In the middle of the line, prefer a name we cannot already place from hand.
            // An actual seventh name always takes precedence over saving a duplicate.
            int spare = -1;
            for (int i = 0; i < prompt.candidates.Count; i++)
            {
                var c = prompt.candidates[i];
                if (c.controller != prompt.playerId ||
                    c.location is not (YgoConstants.LOCATION_DECK or YgoConstants.LOCATION_REMOVED) ||
                    !IsAdvancedBeast(c.code) || seen.Contains(c.code)) continue;
                if (seen.Count == 6 || !own.hand.Any(h => h.code == c.code)) return i;
                if (spare == -1) spare = i;
            }
            return spare;
        }

        internal static int? ChooseCrystalAction(DuelSession session, DuelPrompt prompt,
            Func<int, SelectableCardItem, bool> canUse)
        {
            if (session.OwnAce(prompt.playerId) is RainbowDark or RainbowDragon &&
                !DuelCombat.ForcesReflectorTargets(session.Players[1 - prompt.playerId]))
            {
                // A legal Rainbow Dragon needs no material payment. Summon it before banishing names.
                int Available(uint code) => prompt.spSummonable.FindIndex(c => c.controller == prompt.playerId &&
                    c.location == YgoConstants.LOCATION_HAND && c.code == code && canUse(SpecialSummon, c));
                int boss = Available(RainbowDragon);
                if (boss < 0) boss = Available(RainbowDark);
                if (boss >= 0) return boss << 16 | SpecialSummon;
            }
            // Pegasus can load a second beast for Ruby. Don't cash Ruby in before that summon.
            if (!prompt.activatable.Any(c => c.code is Ruby or CrystalBond or CrystalRainbow or AdvancedDark))
                return null;
            int ActivateIndex(uint code) => prompt.activatable.FindIndex(c => c.controller == prompt.playerId &&
                c.code == code && canUse(Activate, c));
            if (!HasAdvancedDark(session))
            {
                int field = ActivateIndex(AdvancedDark);
                if (field >= 0 &&
                    (prompt.summonable.Any(c => !CanNormalSummonCrystal(session, c.code)) ||
                     prompt.activatable.Any(c => c.code is CrystalBond or CrystalRainbow or Ruby)))
                    return field << 16 | Activate;
                return null;
            }
            int bond = ActivateIndex(CrystalBond);
            if (bond >= 0) return bond << 16 | Activate;
            if (!prompt.activatable.Any(c => c.code == Ruby && c.location == YgoConstants.LOCATION_SZONE)) return null;
            // Beacon requires two beasts in the back row. Ruby would consume that window.
            int beacon = ActivateIndex(95326659);
            if (beacon >= 0) return beacon << 16 | Activate;
            int summon = prompt.summonable.FindIndex(c => c.code == AdvancedPegasus &&
                c.controller == prompt.playerId && canUse(NormalSummon, c));
            if (summon >= 0) return summon << 16 | NormalSummon;
            var own = session.Players[prompt.playerId];
            if (own.szone.Any(c => c is { IsFaceUp: true, code: Topaz or AdvancedPegasus }) &&
                own.mzone.Take(5).Count(c => c == null) >= 2)
            {
                int ruby = ActivateIndex(Ruby);
                if (ruby >= 0) return ruby << 16 | Activate;
            }
            return null;
        }

        internal static bool CanUseBridgeSearch(PlayerFieldSnapshot own, DuelPrompt prompt, SelectableCardItem item)
        {
            if (item.code != BridgeOfTheHeart || item.description != ((ulong)BridgeOfTheHeart << 20 | 1))
                return true;
            int bodies = own.mzone.Count(c => c != null);
            if (bodies == 0)
                return !prompt.activatable.Any(c => c.code == CrystalRainbow && c.location == YgoConstants.LOCATION_SZONE);
            if (bodies > 1) return true;
            // The search destroys a Crystal Beast, including Advanced Crystal Beasts
            // (0x5034). An Ultimate Crystal monster (0x2034) is not a substitute.
            bool Beast(LiveCardState card)
            {
                for (ulong sets = CardDatabase.Get(card.code)?.setcode ?? 0; sets != 0; sets >>= 16)
                    if ((sets & 0x1fff) == 0x1034) return true;
                return false;
            }
            return own.hand.Any(Beast) || own.szone.Any(c => c?.IsFaceUp == true && Beast(c));
        }

        // A Bridge of Salvation added to hand does not start a Crystal Beast line.
        // Preserve Crystal Bond's two different names for the hand and the back row.
        internal static int? ChooseCrystalSetup(DuelSession session, DuelPrompt prompt)
        {
            const uint rainbowBridge = 63945693, miracle = 11155484, formation = 36328300, beacon = 95326659;
            byte player = prompt.playerId;
            if (prompt.messageType != YgoConstants.MSG_SELECT_CARD || prompt.min != 1 || prompt.max != 1 ||
                session.SelectionChainLink is not { negated: false, code: Awakening or rainbowBridge or CrystalBond or AdvancedPegasus or BridgeOfTheHeart or CrystalRainbow or beacon } link ||
                link.triggerPlayer != player) return null;

            var own = session.Players[player];
            bool Holds(uint code) => own.hand.Any(c => c.code == code);
            int? Find(uint code)
            {
                int i = prompt.candidates.FindIndex(c => c.controller == player && c.code == code &&
                    (c.location == YgoConstants.LOCATION_DECK ||
                     link.code == AdvancedPegasus && c.location is YgoConstants.LOCATION_GRAVE or YgoConstants.LOCATION_REMOVED));
                return i >= 0 ? i : null;
            }
            bool FieldHas(uint code) => own.szone.Any(c => c is { IsFaceUp: true } && c.code == code);
            bool canBond = !Holds(CrystalBond) &&
                session.LastActivationTurn(player, CrystalBond, YgoConstants.LOCATION_SZONE) != session.TurnNumber;
            if (link.code == BridgeOfTheHeart)
            {
                if (prompt.SelectionHint == DuelTactics.AddToHand)
                {
                    if (canBond && Find(CrystalBond) is int starter) return starter;
                    if (!Holds(miracle) && !FieldHas(miracle) && Find(miracle) is int counter) return counter;
                    return !Holds(formation) ? Find(formation) : null;
                }
                if (prompt.SelectionHint != DuelTactics.Destroy || own.mzone.Count(c => c != null) != 1) return null;
                int spare = prompt.candidates.FindIndex(c => c.controller == player &&
                    c.location is YgoConstants.LOCATION_SZONE or YgoConstants.LOCATION_HAND);
                return spare >= 0 ? spare : null;
            }
            if ((link.code is Awakening or rainbowBridge) && prompt.SelectionHint != 509)
            {
                if (link.code == Awakening && prompt.SelectionHint == ((ulong)Awakening << 20 | 4))
                {
                    if (canBond && !Holds(rainbowBridge) && session.CountOwnDeckCopies(player, CrystalBond) > 0 &&
                        Find(rainbowBridge) is int bridge) return bridge;
                    if (!Holds(BridgeOfTheHeart) && !FieldHas(BridgeOfTheHeart)) return Find(BridgeOfTheHeart);
                }
                return link.code == rainbowBridge && canBond && prompt.SelectionHint == DuelTactics.AddToHand
                    ? Find(CrystalBond) : null;
            }

            bool active = HasAdvancedDark(session);
            bool haveDark = active || Holds(AdvancedDark);
            if (link.code == CrystalRainbow)
            {
                if (prompt.SelectionHint == DuelTactics.AddToHand)
                {
                    if (session.OwnAce(player) == RainbowDark && !Holds(RainbowDark) &&
                        (Holds(RainbowDragon) || own.grave.Where(c => ProvidesDarkMaterial(c, active))
                            .Select(c => c.code).Distinct().Count() >= 5) && Find(RainbowDark) is int dark) return dark;
                    return !Holds(RainbowDragon) ? Find(RainbowDragon) : null;
                }
                if (prompt.SelectionHint == 509 && session.OwnAce(player) == RainbowDark &&
                    MissingCrystalName(own, prompt) is int pick && pick >= 0) return pick;
                return null; // The beast summoned by this effect has its abilities negated.
            }
            if ((link.code is Awakening or beacon) && prompt.SelectionHint == 509)
            {
                if (active && (FieldHas(Ruby) || own.mzone.All(c => c == null)) &&
                    Find(AdvancedPegasus) is int extend) return extend;
                return Find(CrystalRainbow) ?? (active ? Find(Topaz) : null);
            }
            if (link.code == CrystalBond && prompt.SelectionHint == DuelTactics.AddToHand)
            {
                if (!haveDark && !Holds(CobaltEagle) && session.CountOwnDeckCopies(player, AdvancedDark) > 0 &&
                    Find(CobaltEagle) is int setup) return setup;
                return !Holds(AdvancedPegasus) ? Find(AdvancedPegasus) : Find(CrystalRainbow);
            }
            if (prompt.SelectionHint != 527 || link.code is not (AdvancedPegasus or CrystalBond)) return null;
            // An opposing set card may stop Eagle's search. Leave a summon that still works
            // without a Field Spell, without identifying any of the facedown cards.
            if (link.code == CrystalBond && !haveDark && Holds(CobaltEagle) &&
                session.Players[1 - player].szone.Take(5).Any(c => c is { IsFaceUp: false }) &&
                !FieldHas(CrystalRainbow) && Find(CrystalRainbow) is int insurance) return insurance;
            if ((haveDark || Holds(CobaltEagle)) && (link.code == AdvancedPegasus || Holds(AdvancedPegasus)))
            {
                if (!FieldHas(Ruby) && Find(Ruby) is int swarm) return swarm;
                // Face-up Ruby brings the chosen beast out with its effects intact. Tiger supplies
                // an 800-point combat swing against an opposing monster, unlike another Pegasus.
                if (FieldHas(Ruby) && (!FieldHas(Topaz) || session.Players[1 - player].mzone.Any(c =>
                    c is { IsFaceUp: true, attack: >= 2600 })) && Find(Topaz) is int boost) return boost;
            }
            if (!Holds(CobaltEagle) && !haveDark && !Holds(AdvancedPegasus)) return null;
            if (session.OwnAce(player) is RainbowDragon or RainbowDark &&
                MissingCrystalName(own, prompt) is int distinct && distinct >= 0) return distinct;
            return Find(CrystalRainbow) ?? (haveDark ? Find(Ruby) : null);
        }

        internal static int? ChooseCard(DuelSession session, DuelPrompt prompt)
        {
            if (ChooseArmedDragonRecruit(session, prompt) is int armedDragon) return armedDragon;
            if (ChooseBlazemanRecruit(session, prompt) is int blazeRecruit) return blazeRecruit;
            const ulong placeInSpellTrapZone = 527;
            if (prompt.SelectionHint == placeInSpellTrapZone && prompt.min == 1 && prompt.max == 1 &&
                session.SelectionChainLink is { code: Faris } faris && faris.triggerPlayer == prompt.playerId &&
                prompt.candidates.All(card => card.controller == prompt.playerId && card.location == YgoConstants.LOCATION_DECK) &&
                prompt.candidates.Any(card => card.code == Vyon) &&
                !session.Players[prompt.playerId].szone.Any(card => card?.code == Increase && card.IsFaceUp))
            {
                int increase = prompt.candidates.FindIndex(card => card.code == Increase);
                if (increase >= 0) return increase;
            }

            if (prompt.SelectionHint == DuelTactics.SendToGrave && prompt.min == 1 && prompt.max == 1 &&
                session.SelectionChainLink is { code: GalaxyHundred } &&
                prompt.candidates.All(card => card.controller == prompt.playerId && card.location == YgoConstants.LOCATION_DECK))
            {
                var field = session.Players[prompt.playerId];
                if (field.mzone.Concat(field.grave).Any(card => card?.code is PhotonJumper or PhotonDragon or GalaxySummoner))
                {
                    int emperor = prompt.candidates.FindIndex(card => card.code == PhotonEmperor);
                    if (emperor >= 0) return emperor;
                }
                int jumper = prompt.candidates.FindIndex(card => card.code == PhotonJumper);
                if (jumper >= 0) return jumper;
            }
            if (prompt.SelectionHint == 509 && prompt.min == 1 && prompt.max == 1 &&
                prompt.candidates.All(card => card.controller == prompt.playerId && card.location == YgoConstants.LOCATION_EXTRA))
            {
                if (ChooseFlameShoot(session, prompt) is int flameShoot) return flameShoot;
                bool attackTurn = session.TurnNumber > 1 && session.CurrentPhase == YgoConstants.PHASE_MAIN1;
                uint[] finishers = attackTurn
                    ? new[] { GaiaFusion, BlueEyesTyrant, WakeUpHero, Sunrise, Dragoon, DestroyerPhoenix }
                    : new[] { Dragoon, DestroyerPhoenix, DarkLaw, BlueEyesSpiritDragon, GaiaFusion };
                foreach (uint code in finishers)
                {
                    int chosen = prompt.candidates.FindIndex(card => card.code == code);
                    if (chosen >= 0) return chosen;
                }
            }
            if (prompt.SelectionHint != DuelTactics.AddToHand || prompt.candidates.Count == 0)
                return null;
            var own = session.Players[prompt.playerId];
            bool canRecoverFromGrave = session.SelectionChainLink is { code: CrimsonGaia } search &&
                search.triggerPlayer == prompt.playerId;
            if (prompt.candidates.Any(c => c.controller != prompt.playerId ||
                (c.location != YgoConstants.LOCATION_DECK && (!canRecoverFromGrave || c.location != YgoConstants.LOCATION_GRAVE))))
                return null;
            bool canUseMaiden = !prompt.candidates.Any(card => card.code == MaidenOfWhite) ||
                own.hand.Concat(own.grave).Concat(own.szone).Any(card => card?.code == TrueLight) ||
                session.HasCardInDeck(prompt.playerId, card => card.code == TrueLight);

            // First pick a priority combo starter not already in hand
            foreach (uint code in SearchPriority)
            {
                if ((code == MaidenOfWhite && !canUseMaiden) || own.hand.Any(h => h.code == code)) continue;
                int idx = prompt.candidates.FindIndex(c => c.code == code);
                if (idx >= 0) return idx;
            }
            // Otherwise pick any priority starter available
            foreach (uint code in SearchPriority)
            {
                if (code == MaidenOfWhite && !canUseMaiden) continue;
                int idx = prompt.candidates.FindIndex(c => c.code == code);
                if (idx >= 0) return idx;
            }
            return null;
        }
    }
}
