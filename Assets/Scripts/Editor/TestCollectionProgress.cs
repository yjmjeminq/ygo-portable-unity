using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;
using YGOPortable.Core;
using YGOPortable.UI;

namespace YGOPortable.Editor
{
    internal static class TestCollectionProgress
    {
        private const string SupportPack = "support-staples";
        private const uint AshBlossom = 14558127;
        private const uint GracefulCharity = 79571449;
        private static readonly uint[] DrawSpells = { 42664989, 511001126, GracefulCharity };
        private static readonly CardRarity[] Rarities = (CardRarity[])Enum.GetValues(typeof(CardRarity));

        internal static void Run(string streamingPath)
        {
            bool openDecks = CollectionProgress.AllDeckCardsAvailable;
            CollectionProgress.AllDeckCardsAvailable = false;
            try { VerifyCollectionProgress(streamingPath); }
            finally { CollectionProgress.AllDeckCardsAvailable = openDecks; }
        }

        private static void VerifyCollectionProgress(string streamingPath)
        {
            string save = Path.Combine(Path.GetTempPath(), "ygo-collection-test-" + Guid.NewGuid().ToString("N"));
            string profile = Path.Combine(save, "collection-profile.json");
            DeckRepository.Load(streamingPath, save, seedDefaultDecks: false);
            CollectionProgress.Load(save);
            Require(!CollectionProgress.HasStarter && !CollectionProgress.TryBuyPack(SupportPack, out _, out _),
                "A fresh profile bought a pack without choosing a starter.");
            VerifyOpponentAccess();

            var starters = CollectionProgress.Starters;
            Require(starters.Count >= 400 && starters.Select(option => option.Id).Distinct().Count() == starters.Count &&
                starters.All(option => option.MainCount >= 40 && option.MainCount <= 60 && option.ExtraCount <= 15),
                "A starter pack was missing, duplicated, or had an illegal deck size.");
            var selection = starters.First(option => option.Name.Contains("상검"));
            string blockedDeckPath = Path.Combine(save, "Decks", "collection_" + selection.Id + ".json");
            Directory.CreateDirectory(blockedDeckPath);
            Require(!CollectionProgress.TryChooseStarter(selection.Id, out _, out _) &&
                !CollectionProgress.HasStarter && !File.Exists(profile) && DeckRepository.UserDecks.Count == 0,
                "A failed starter save committed the collection without the deck.");
            Directory.Delete(blockedDeckPath);

            Require(CollectionProgress.TryChooseStarter(selection.Id, out var starter, out string error), error);
            Require(!CollectionProgress.TryChooseStarter(selection.Id, out _, out _) &&
                CollectionProgress.CanUseDeck(starter, out _) && CollectionProgress.Balance == 5_000 &&
                DeckRepository.UserDecks.Single().id == starter.id && File.Exists(blockedDeckPath),
                "Starter selection did not grant the deck and starting DP exactly once.");

            VerifyWindowsSaveRetry(save);
            VerifySaveSyncCredential(save);
            VerifySaveSync(streamingPath, save, starter);
            var materials = LoadLegacyProfile(save, profile);
            VerifyCrafting(materials, starter, profile);
            VerifyPurchasesAndRewards(save, profile);
            VerifyMyDeckPicker(starter, save);
            VerifyDeckCopyLimitAndFullDisassembly(starter, profile);
            Debug.Log($"[VERIFY COLLECTION] {starters.Count} starter deck sizes, legacy saves, uncapped inventory, shared crafting dust, " +
                "deck copy limits, full disassembly, pack ownership, rollback and opponent access passed.");
        }

        private static void VerifyWindowsSaveRetry(string save)
        {
            if (Application.platform != RuntimePlatform.WindowsEditor) return;
            string path = Path.Combine(save, "save-sharing-probe.json");
            SaveSyncFiles.WriteAtomic(path, "before");
            using var reader = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var release = new Thread(() =>
            {
                Thread.Sleep(45);
                reader.Dispose();
            }) { IsBackground = true };
            release.Start();
            try { SaveSyncFiles.WriteAtomic(path, "after"); }
            finally { release.Join(); }
            Require(File.ReadAllText(path) == "after", "A transient Windows file lock lost the committed save.");
            Debug.Log("[VERIFY ATOMIC SAVE] Windows reader temporarily blocking replacement passed.");
        }

        private static void VerifySaveSyncCredential(string save)
        {
            if (Application.platform != RuntimePlatform.WindowsEditor) return;
            const string Prefix = "github_pat_";
            string dummy = Prefix + new string('X', 42);
            string encryptedFile = Path.Combine(save, "cloud-save-token.dpapi");
            var files = new SaveSyncFiles(save);
            string localBefore = files.Capture().Hash;
            SaveSyncCredential.Write(save, dummy);
            try
            {
                using var restarted = new GitHubSaveSync(null, save, files, () => false, () => { });
                Require(restarted.Connected && SaveSyncCredential.Read(save) == dummy &&
                    !File.ReadAllText(encryptedFile).Contains(dummy, StringComparison.Ordinal),
                    "The protected credential must reload automatically without plaintext.");
                Require(!restarted.ResetRejectedCredential(403) && restarted.Connected &&
                    !restarted.ResetRejectedCredential(0) && restarted.Connected,
                    "Uncertain access or offline results must keep the credential.");
                Require(restarted.ResetRejectedCredential(401) && !restarted.Connected &&
                    !File.Exists(encryptedFile) && localBefore == files.Capture().Hash,
                    "A rejected credential must require reconnection while keeping the local save.");
            }
            finally { SaveSyncCredential.Write(save, null); }
            Debug.Log("[VERIFY CLOUD CREDENTIAL] Protected restart, offline and expired-token reconnection passed.");
        }

        private static void VerifyOpponentAccess()
        {
            var series = new[] { 1, 2, 5 };
            var excludedGx = new HashSet<int>
            {
                108, 110, 123, 134, 199, 207, 209, 213, 214, 215, 225, 3100, 3101, 3102, 3103
            };
            var opponentsWithDecks = DeckRepository.Characters.Where(character =>
                OpponentDeckLevels.GetDecks(character.id).Count > 0).ToArray();
            var opponents = opponentsWithDecks.Where(character => series.Contains(character.seriesIdx) &&
                !character.isMeta2026 && (character.seriesIdx != 1 || !excludedGx.Contains(character.id))).ToArray();
            Require(series.All(id => opponents.Any(character => character.seriesIdx == id)) &&
                    CollectionProgress.UnlockedOpponentCount == opponents.Length,
                "Free Duel must show the approved GX, 5D's, and VRAINS roster.");
            foreach (var opponent in opponents)
            {
                var original = OpponentDeckLevels.GetDecks(opponent.id);
                var decks = OpponentDeckLevels.GetFreeDuelDecks(opponent.id);
                Require(original.Select(deck => deck.id).SequenceEqual(decks.Select(deck => deck.id)),
                    $"Free Duel lost a level for {opponent.name}.");
                Require(opponent.seriesIdx == 5 ? original.SequenceEqual(decks) :
                    decks.All(deck => deck.seriesIdx == opponent.seriesIdx && OpponentDeckLevels.IsEraRecipe(deck)),
                    $"Free Duel era or VRAINS isolation failed for {opponent.name}.");
                Require(CollectionProgress.GetUnlockedDeckCount(opponent.id) == decks.Count &&
                    decks.All(deck => CollectionProgress.IsOpponentDeckUnlocked(opponent.id, deck.id)),
                    $"Some decks for {opponent.name} require a prior win.");
            }
            var (training, holdout) = DuelAiTraining.TrainingPools();
            Require(!training.Select(d => d.id).Intersect(holdout.Select(d => d.id)).Any() &&
                OpponentDeckLevels.FreeDuelRoster.All(d => training.Contains(d) || holdout.Contains(d)),
                "Live Free Duel recipes are missing from the disjoint training and validation pools.");
            foreach (var blocked in opponentsWithDecks.Except(opponents))
            {
                Require(!CollectionProgress.IsOpponentUnlocked(blocked.id) &&
                        CollectionProgress.GetUnlockedDeckCount(blocked.id) == 0 &&
                        OpponentDeckLevels.GetDecks(blocked.id).All(deck => !CollectionProgress.IsOpponentDeckUnlocked(blocked.id, deck.id)),
                    $"Free Duel admitted a blocked opponent or deck for {blocked.name}.");
            }
            Debug.Log($"[VERIFY OPPONENT ACCESS] {opponents.Length} opponents and " +
                $"{opponents.Sum(opponent => OpponentDeckLevels.GetDecks(opponent.id).Count)} decks available.");
        }

        private static void VerifySaveSync(string streamingPath, string save, UserDeck starter)
        {
            string secondDevice = Path.Combine(save, "second-device");
            Directory.CreateDirectory(secondDevice);
            var source = new SaveSyncFiles(save);
            var destination = new SaveSyncFiles(secondDevice);
            var otherDeck = CollectionProgress.CopyDeck(starter);
            otherDeck.id = "another-deck";
            DeckRepository.SaveUserDeck(otherDeck);
            var start = source.Capture();
            var empty = destination.Capture();
            Require(SaveSyncSnapshot.Decide(start, start.Hash, null, null) == SaveSyncAction.Upload &&
                SaveSyncSnapshot.Decide(empty, empty.Hash, start.Hash, null) == SaveSyncAction.Download,
                "A first connection could not seed the cloud or restore a fresh device.");
            Require(destination.Restore(start, empty.Hash) && destination.Capture().Hash == start.Hash,
                "The destination did not get the profile and all decks.");
            destination.SetBaseline(start.Hash);
            Require(destination.Baseline == start.Hash, "The last synced version did not persist.");

            int balance = CollectionProgress.Balance;
            uint starterCard = starter.main[0];
            int quantity = CollectionProgress.GetOwnedCount(starterCard);
            DeckRepository.DeleteUserDeck(starter.id);
            var changed = source.Capture();
            DeckRepository.Load(streamingPath, save, seedDefaultDecks: false);
            CollectionProgress.Load(save);
            Require(DeckRepository.UserDecks.Single().id == otherDeck.id &&
                CollectionProgress.HasStarter && CollectionProgress.Balance == balance &&
                CollectionProgress.GetOwnedCount(starterCard) == quantity && source.Capture().Hash == changed.Hash,
                "Reloading a local save restored a deleted starter or changed its collection.");
            Require(SaveSyncSnapshot.Decide(changed, changed.Hash, start.Hash, start.Hash) == SaveSyncAction.Upload &&
                SaveSyncSnapshot.Decide(start, start.Hash, changed.Hash, start.Hash) == SaveSyncAction.Download &&
                SaveSyncSnapshot.Decide(changed, changed.Hash, start.Hash, null) == SaveSyncAction.Conflict &&
                SaveSyncSnapshot.Decide(changed, changed.Hash, start.Hash, empty.Hash) == SaveSyncAction.Conflict,
                "The sync rules did not distinguish one-sided changes from conflicts.");
            Require(!destination.Restore(changed, empty.Hash) && destination.Capture().Hash == start.Hash,
                "A stale download replaced a locally changed save.");
            DeckRepository.Load(streamingPath, secondDevice, seedDefaultDecks: false);
            Require(DeckRepository.UserDecks.Any(deck => deck.id == starter.id), "The initial cloud save lacked the starter deck.");
            Require(destination.Restore(changed, start.Hash) && destination.Capture().Hash == changed.Hash &&
                SaveSyncSnapshot.Parse(File.ReadAllText(Path.Combine(secondDevice, "cloud-save-previous-local.json"))).Hash == start.Hash,
                "Cloud deck deletion or local backup did not work.");
            DeckRepository.ReloadUserDecks();
            CollectionProgress.Load(secondDevice);
            Require(DeckRepository.UserDecks.Single().id == otherDeck.id &&
                CollectionProgress.HasStarter && CollectionProgress.Balance == balance &&
                CollectionProgress.GetOwnedCount(starterCard) == quantity && destination.Capture().Hash == changed.Hash,
                "Reloading a cloud save restored a deleted starter or changed its collection.");
            DeckRepository.Load(streamingPath, save, seedDefaultDecks: false);
            CollectionProgress.Load(save);
            DeckRepository.DeleteUserDeck(otherDeck.id);

            SaveSyncFiles.WriteAtomic(Path.Combine(secondDevice, "cloud-save-restore.pending"), start.Serialize());
            destination.Recover();
            Require(destination.Capture().Hash == start.Hash && !File.Exists(Path.Combine(secondDevice, "cloud-save-restore.pending")),
                "Recovery left an interrupted cloud restore unfinished.");
            Require(!SaveSyncSnapshot.ValidDeckId("../outside") && !SaveSyncSnapshot.ValidDeckId("C:outside"),
                "A remote deck could escape the game's deck folder.");

            if (SaveSyncCredential.Supported)
            {
                const string placeholder = "fixture-credential-never-sent";
                SaveSyncCredential.Write(secondDevice, placeholder);
                var stored = File.ReadAllText(Path.Combine(secondDevice, "cloud-save-token.dpapi"));
                Require(!stored.Contains(placeholder) && SaveSyncCredential.Read(secondDevice) == placeholder,
                    "The Windows credential could not be read from encrypted storage.");
                SaveSyncCredential.Write(secondDevice, null);
                Require(SaveSyncCredential.Read(secondDevice) == null, "Disconnect did not remove the local credential.");
            }
            Debug.Log("[VERIFY SAVE SYNC] First launch, starter deletion across reloads, handoff, conflict, stale writes, restore recovery and credential storage passed.");
        }


        private static uint[] LoadLegacyProfile(string save, string profile)
        {
            var materials = Rarities.Select(rarity => CardDatabase.AllCards.First(card =>
                card.code != AshBlossom && card.alias == 0 && card.IsMonster && CollectionProgress.IsCraftableCard(card) &&
                CollectionProgress.GetOwnedCount(card.code) == 0 &&
                CardRarityCatalog.GetRarity(card.code) == rarity).code).ToArray();

            string json = File.ReadAllText(profile);
            json = Regex.Replace(json, "\"version\"\\s*:\\s*\\d+", "\"version\": 3");
            json = Regex.Replace(json, "\"balance\"\\s*:\\s*\\d+", "\"balance\": 3000");
            json = Regex.Replace(json, "\"craftDust\"\\s*:\\s*\"[^\"]*\",\\s*", "");
            for (int i = 0; i < materials.Length; i++)
                json = WithOwnership(json, materials[i], i == (int)CardRarity.UltraRare ? 15 : 3);
            foreach (uint code in DrawSpells) json = WithOwnership(json, code, 4);
            File.WriteAllText(profile, json);
            CollectionProgress.Load(save);
            Require(CollectionProgress.HasStarter && CollectionProgress.Balance == 3000 &&
                CollectionProgress.CraftDust == 0 &&
                CollectionProgress.GetOwnedCount(materials[(int)CardRarity.UltraRare]) == 15 &&
                DrawSpells.All(code => CollectionProgress.GetOwnedCount(code) == 4),
                "A legacy profile without crafting balances did not load correctly.");
            string legacy = Regex.Replace(json, "\"version\"\\s*:\\s*\\d+",
                "\"version\": 5,\n    \"craftPoints\": [5, 7, 12, 16]");
            string maxBalances = legacy.Replace("[5, 7, 12, 16]",
                $"[{long.MaxValue}, {long.MaxValue}, {long.MaxValue}, {long.MaxValue}]");
            File.WriteAllText(profile, maxBalances);
            CollectionProgress.Load(save);
            Require(CollectionProgress.CraftDust == 4m * long.MaxValue,
                "Adding the old rarity balances overflowed.");
            File.WriteAllText(profile, legacy);
            Require(new SaveSyncFiles(save).Capture().profile == legacy, "Cloud sync rejected an old crafting save.");
            CollectionProgress.Load(save);
            Require(CollectionProgress.CraftDust == 40, "The old rarity balances did not migrate to a single pool.");
            Require(CardRarityCatalog.GetRarity(AshBlossom, out bool sourced) == CardRarity.UltraRare && sourced,
                "The bundled rarity catalog did not yield the expected UR test card.");
            return materials;
        }

        private static void VerifyCrafting(uint[] materials, UserDeck starter, string profile)
        {
            int balanceBeforeCrafting = CollectionProgress.Balance;
            uint normal = materials[(int)CardRarity.Normal];
            uint rare = materials[(int)CardRarity.Rare];
            uint super = materials[(int)CardRarity.SuperRare];
            uint ultra = materials[(int)CardRarity.UltraRare];
            DeckRepository.SaveUserDeck(new UserDeck
            {
                name = "Collection reserve fixture",
                main = new List<uint> { normal },
                side = new List<uint> { normal },
            });
            DeckRepository.SaveUserDeck(new UserDeck
            {
                name = "Collection second reserve fixture",
                main = new List<uint> { normal },
            });
            Require(CollectionProgress.GetDisassembleLimit(normal) == 3 &&
                CollectionProgress.GetDisassembleLimit(starter.main[0]) == CollectionProgress.GetOwnedCount(starter.main[0]),
                "Cards placed in a deck were excluded from disassembly.");

            string before = File.ReadAllText(profile);
            Require(!CollectionProgress.TryDisassembleCards(new Dictionary<uint, int> { [rare] = 1, [normal] = 4 }, out _) &&
                File.ReadAllText(profile) == before && CollectionProgress.GetOwnedCount(rare) == 3,
                "A batch that exceeded ownership partially disassembled cards.");
            Require(CollectionProgress.TryDisassembleCards(new Dictionary<uint, int>
            {
                [normal] = 3,
                [rare] = 3,
                [super] = 2,
                [ultra] = 15,
            }, out string error), error);
            Require(CollectionProgress.CraftDust == 4025 &&
                materials.Select(CollectionProgress.GetDisassemblyDustPerCard).SequenceEqual(new[] { 5, 20, 80, 250 }) &&
                Rarities.Select(CollectionProgress.GetCraftDustCost).SequenceEqual(new[] { 30, 100, 300, 900 }),
                "Bulk disassembly did not award shared dust or crafting costs did not increase by rarity.");
            Require(!CollectionProgress.TryCraftCard(AshBlossom, 0, out _), "A zero craft quantity was accepted.");
            Require(CollectionProgress.TryCraftCard(AshBlossom, 1, out error) &&
                CollectionProgress.GetOwnedCount(AshBlossom) == 1 &&
                CollectionProgress.CraftDust == 3125, error);
            Require(!CollectionProgress.TryCraftCard(rare, 32, out _) && CollectionProgress.CraftDust == 3125 &&
                CollectionProgress.GetOwnedCount(rare) == 0, "Crafting used more dust than the shared balance.");
            Require(CollectionProgress.TryCraftCard(normal, 104, out error) &&
                CollectionProgress.GetOwnedCount(normal) == 104 && CollectionProgress.CraftDust == 5, error);
            Require(!CollectionProgress.TryCraftCard(AshBlossom, 1, out _) &&
                CollectionProgress.Balance == balanceBeforeCrafting &&
                !File.ReadAllText(profile).Contains("\"craftPoints\""),
                "Crafting changed DP, accepted an overspend, or saved the old rarity balances.");
        }

        private static void VerifyPurchasesAndRewards(string save, string profile)
        {
            int expectedDp = CollectionProgress.Balance;
            decimal expectedDust = CollectionProgress.CraftDust;
            var pack = CollectionProgress.Packs.Single(item => item.Id == SupportPack);
            string stockedProfile = File.ReadAllText(profile);
            foreach (uint code in pack.CardPool)
                stockedProfile = WithOwnership(stockedProfile, code, Math.Max(3, CollectionProgress.GetOwnedCount(code)));
            File.WriteAllText(profile, stockedProfile);
            CollectionProgress.Load(save);
            var beforePurchase = pack.CardPool.ToDictionary(code => code, CollectionProgress.GetTotalOwnedCount);
            Require(CollectionProgress.TryBuyPack(SupportPack, out var single, out string error), error);
            expectedDp -= CollectionProgress.PackCost;
            Require(ValidPack(single, pack) && CollectionProgress.Balance == expectedDp,
                "A single pack did not contain eight cards from its own pool at the shown price.");
            Require(CollectionProgress.TryBuyPacks(SupportPack, CollectionProgress.PackBundleSize, out var bundle, out error), error);
            expectedDp -= CollectionProgress.PackBundleSize * CollectionProgress.PackCost;
            Require(bundle.Count == CollectionProgress.PackBundleSize && bundle.All(pulls => ValidPack(pulls, pack)) &&
                bundle.SelectMany(pulls => pulls).Any(code => CardRarityCatalog.GetRarity(code) >= CardRarity.SuperRare) &&
                CollectionProgress.Balance == expectedDp &&
                single.Concat(bundle.SelectMany(pulls => pulls)).GroupBy(code => code).All(group =>
                    CollectionProgress.GetTotalOwnedCount(group.Key) == beforePurchase[group.Key] + group.Count()),
                "A bundle did not retain every pull above the former three-copy inventory cap.");

            var opponent = CollectionProgress.AvailableOpponents.Last(character => OpponentDeckLevels.GetDecks(character.id).Count > 1);
            var levels = OpponentDeckLevels.GetDecks(opponent.id);
            var finalDeck = levels[^1];
            const int retiredDeckId = int.MaxValue - 1;
            File.WriteAllText(profile, Regex.Replace(File.ReadAllText(profile), "\"opponentDeckProgress\"\\s*:\\s*\\[\\s*\\]",
                $"\"opponentDeckProgress\": [{{\"opponentId\":{opponent.id},\"unlockedDeckIds\":[],\"clearedDeckIds\":[{retiredDeckId}]}}]"));
            CollectionProgress.Load(save);
            VerifyOpponentAccess();
            Require(!CollectionProgress.TryAwardDuel(true, opponent.id, int.MaxValue, out _, out _) &&
                CollectionProgress.Balance == expectedDp, "An unknown deck accepted a reward.");
            Require(CollectionProgress.TryAwardDuel(false, opponent.id, finalDeck.id, out int loss, out error) &&
                loss == 150 && !CollectionProgress.IsOpponentDeckCleared(opponent.id, finalDeck.id), error);
            Require(CollectionProgress.TryAwardDuel(true, opponent.id, finalDeck.id, out int win, out error) &&
                win == 300 && CollectionProgress.IsOpponentCleared(opponent.id), error);
            expectedDp += loss + win;

            File.AppendAllText(profile, "\n");
            string changedExternally = File.ReadAllText(profile);
            Require(!CollectionProgress.TryAwardDuel(true, out _, out _) && CollectionProgress.Balance == expectedDp &&
                File.ReadAllText(profile) == changedExternally, "A stale profile overwrote a newer save.");
            CollectionProgress.Load(save);
            Require(CollectionProgress.Balance == expectedDp &&
                CollectionProgress.CraftDust == expectedDust &&
                CollectionProgress.GetOwnedCount(AshBlossom) > 0 &&
                CollectionProgress.IsOpponentDeckCleared(opponent.id, finalDeck.id) &&
                CollectionProgress.IsOpponentDeckCleared(opponent.id, retiredDeckId) &&
                !CollectionProgress.IsOpponentDeckCleared(opponent.id, levels[0].id) &&
                CollectionProgress.IsOpponentCleared(opponent.id),
                "Reload lost crafted ownership, dust, DP, or the completed duel.");
        }

        internal static string WithOwnership(string json, uint code, int count)
        {
            var existing = new Regex("\\{\\s*\"code\"\\s*:\\s*" + code + "\\s*,\\s*\"count\"\\s*:\\s*\\d+\\s*\\}");
            string entry = $"{{\"code\":{code},\"count\":{count}}}";
            return existing.IsMatch(json) ? existing.Replace(json, entry) :
                new Regex("\"cards\"\\s*:\\s*\\[").Replace(json, "\"cards\":[" + entry + ",", 1);
        }

        private static void VerifyDeckCopyLimitAndFullDisassembly(UserDeck starter, string profile)
        {
            var deck = new UserDeck
            {
                main = starter.main.Where(code => !DrawSpells.Contains(code)).Take(31)
                    .Concat(DrawSpells.SelectMany(code => Enumerable.Repeat(code, 3))).ToList(),
            };
            Require(CollectionProgress.CanUseDeck(deck, out string reason),
                $"Three copies of the draw spells were rejected: {reason}");
            deck.side.Add(GracefulCharity);
            Require(!CollectionProgress.CanUseDeck(deck, out reason) && reason.Contains("3장"),
                "A fourth copy in Side bypassed the total deck copy limit.");
            deck.side.Clear();

            VerifyMixedDeckEditions(deck, profile);
            int copies = CollectionProgress.GetOwnedCount(GracefulCharity);
            Require(CollectionProgress.TryDisassembleCards(new Dictionary<uint, int> { [GracefulCharity] = copies },
                    out string error) && CollectionProgress.GetOwnedCount(GracefulCharity) == 0 &&
                !CollectionProgress.CanUseDeck(deck, out reason) && reason.Contains("보유 0장"),
                $"Full disassembly did not update deck eligibility: {error}");
        }

        private static void VerifyMixedDeckEditions(UserDeck deck, string profile)
        {
            string original = File.ReadAllText(profile);
            string save = Path.GetDirectoryName(profile);
            string mixed = Regex.Replace(WithOwnership(original, GracefulCharity, 1),
                "\"overframeCards\"\\s*:\\s*\\[[^\\]]*\\]",
                $"\"overframeCards\":[{{\"code\":{GracefulCharity},\"count\":2}}]");
            int start = deck.main.IndexOf(GracefulCharity);
            try
            {
                File.WriteAllText(profile, mixed);
                CollectionProgress.Load(save);
                deck.SetAppearance(deck.main, start, new DeckCardAppearance { overframe = true });
                deck.SetAppearance(deck.main, start + 2, new DeckCardAppearance { destinyDraw = true });
                Require(CollectionProgress.CanUseDeck(deck, out string reason), reason);
                Require(CollectionProgress.TryPrepareDeckForDuel(deck, out var prepared, out reason) &&
                    prepared.main.SequenceEqual(deck.main) &&
                    prepared.GetAppearance(prepared.main, start).overframe &&
                    !prepared.GetAppearance(prepared.main, start + 1).overframe &&
                    prepared.GetAppearance(prepared.main, start + 2).overframe &&
                    prepared.GetAppearance(prepared.main, start + 2).destinyDraw &&
                    !deck.GetAppearance(deck.main, start + 2).overframe && File.ReadAllText(profile) == mixed,
                    $"Mixed editions did not preserve the saved deck and assign both owned Overframes. {reason}");
                deck.SetAppearance(deck.main, start + 1, new DeckCardAppearance { overframe = true });
                deck.SetAppearance(deck.main, start + 2, new DeckCardAppearance { overframe = true });
                Require(CollectionProgress.TryPrepareDeckForDuel(deck, out prepared, out reason) &&
                    prepared.GetAppearance(prepared.main, start).overframe &&
                    prepared.GetAppearance(prepared.main, start + 1).overframe &&
                    !prepared.GetAppearance(prepared.main, start + 2).overframe &&
                    deck.GetAppearance(deck.main, start + 2).overframe,
                    $"A regular copy did not substitute for a requested Overframe. {reason}");

                const uint blueEyes = 89631139, alternateArt = 89631140;
                File.WriteAllText(profile, WithOwnership(mixed, alternateArt, 1));
                CollectionProgress.Load(save);
                int ownedBlueEyes = CollectionProgress.GetOwnedCount(blueEyes);
                if (ownedBlueEyes > 0)
                    Require(CollectionProgress.TryDisassembleCards(new Dictionary<uint, int> { [blueEyes] = ownedBlueEyes },
                        out string disassemblyError), disassemblyError);
                var alternateDeck = CollectionProgress.CopyDeck(deck);
                alternateDeck.main[start] = blueEyes;
                alternateDeck.SetAppearance(alternateDeck.main, start, new DeckCardAppearance { overframe = true, destinyDraw = true });
                Require(CollectionProgress.TryPrepareDeckForDuel(alternateDeck, out prepared, out reason) &&
                    prepared.main[start] == alternateArt && !prepared.GetAppearance(prepared.main, start).overframe &&
                    prepared.GetAppearance(prepared.main, start).destinyDraw && alternateDeck.main[start] == blueEyes,
                    $"An owned alternate illustration did not replace the unavailable printing in the duel. {reason}");
                alternateDeck.side.Add(blueEyes);
                Require(!CollectionProgress.CanUseDeck(alternateDeck, out reason) && reason.Contains("보유 1장 / 필요 2장"),
                    "One physical copy cannot satisfy two deck slots across sections.");
                Debug.Log("[VERIFY MIXED DECK EDITIONS] Alternate artwork and both editions substitute without changing the saved deck.");
            }
            finally
            {
                for (int i = start; i < start + 3; i++) deck.SetAppearance(deck.main, i, default);
                File.WriteAllText(profile, original);
                CollectionProgress.Load(save);
            }
        }

        private static void VerifyMyDeckPicker(UserDeck starter, string save)
        {
            UserDeck Copy(string id, string name) => new UserDeck
            {
                id = id,
                name = name,
                main = starter.main.ToList(),
                extra = starter.extra.ToList(),
                side = starter.side.ToList(),
            };

            var first = Copy("picker-first", "First playable");
            var second = Copy("picker-second", "Second playable");
            var incomplete = new UserDeck { id = "picker-short", name = "Incomplete deck" };
            var missingCard = Copy("picker-unowned", "Unowned card deck");
            var presentKeys = new HashSet<uint>(starter.main.Concat(starter.extra).Concat(starter.side)
                .Select(CollectionProgress.GetDeckCopyKey));
            missingCard.main[0] = CardDatabase.AllCards.First(card => CollectionProgress.IsCraftableCard(card) &&
                !card.IsExtra && CollectionProgress.GetOwnedCount(card.code) == 0 &&
                !presentKeys.Contains(CollectionProgress.GetDeckCopyKey(card.code))).code;
            Require(!CollectionProgress.CanUseDeck(missingCard, out string reason) && reason.Contains("보유 0장"),
                "The ownership fixture must fail solely for a missing card.");

            var savedDecks = DeckRepository.UserDecks.ToArray();
            var canvas = new GameObject("Playable Deck Picker", typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(1600f, 900f);
            try
            {
                DeckRepository.UserDecks.Clear();
                DeckRepository.UserDecks.AddRange(new[] { incomplete, first, missingCard, second });
                var ui = new OpponentSelectUI(null, canvas.transform);
                void BrowseAndSelect()
                {
                    ui.Open();
                    Require(!ui.IsDeckSetupOpen, "Opening Free Duel skipped the character browser.");
                    ui.Root.transform.Find("OpponentBrowser/CharGridPanel/GridArea/CharSlot_0_0")
                        .GetComponent<Button>().onClick.Invoke();
                    Require(ui.IsDeckSetupOpen, "Confirming a character did not open the deck choices.");
                }
                BrowseAndSelect();
                var setup = ui.Root.transform.Find("DuelSetup");
                var list = setup.Find("MyDeck/DeckList/Viewport/Content");
                var start = setup.Find("StartDuelBtn/B").GetComponent<Button>();
                Text RowName(int index) => list.GetChild(index).Find("Name/Value").GetComponent<Text>();
                Require(list.GetComponentsInChildren<Button>().Length == 2 && RowName(0).text == first.name &&
                    RowName(1).text == second.name && start.interactable,
                    "The list included an unplayable deck or omitted a playable deck.");

                list.GetChild(1).GetComponent<Button>().onClick.Invoke();
                Require(RowName(1).color == DuelUiKit.GoldAccent && string.IsNullOrEmpty(CollectionProgress.LastDuelDeckId),
                    "Browsing a deck did not highlight it, or was saved as a played deck.");
                CollectionProgress.RememberDuelDeck(second.id);
                CollectionProgress.Load(save);
                Require(CollectionProgress.LastDuelDeckId == second.id &&
                    new SaveSyncFiles(save).Capture().profile.Contains(second.id), "The last played deck did not round-trip through the profile.");
                var updated = Copy(second.id, "Renamed last played deck");
                DeckRepository.UserDecks.Remove(second);
                DeckRepository.UserDecks.Insert(1, updated);
                BrowseAndSelect();
                Require(RowName(0).text == updated.name && RowName(0).color == DuelUiKit.GoldAccent,
                    "Reopening the screen did not retain the selected deck after a reorder or edit.");

                updated.main.Clear();
                BrowseAndSelect();
                Require(list.GetComponentsInChildren<Button>().Length == 1 && RowName(0).text == first.name && start.interactable,
                    "The picker did not fall back to an eligible deck after the selection became unusable.");
                DeckRepository.UserDecks.Remove(first);
                BrowseAndSelect();
                string emptyMessage = setup.Find("MyDeck/DeckList/Empty/Value").GetComponent<Text>().text;
                Require(list.GetComponentsInChildren<Button>().Length == 0 && !start.interactable &&
                    emptyMessage.Contains("사용 가능한 덱 없음") && emptyMessage.Contains(updated.name) &&
                    emptyMessage.Contains("40~60장") &&
                    DuelDeckAvailability.ExplainEmptyList(missingCard.id).Contains("보유 0장 / 필요 1장"),
                    "The empty state did not disable Duel Start and explain that no deck can be used.");

                uint unowned = missingCard.main[0];
                string profileBeforeOpenAccess = File.ReadAllText(Path.Combine(save, CollectionProgress.ProfileFileName));
                CollectionProgress.AllDeckCardsAvailable = true;
                try
                {
                    BrowseAndSelect();
                    Require(list.GetComponentsInChildren<Button>().Length == 1 && RowName(0).text == missingCard.name &&
                        start.interactable && GameAppController.CanStartWithDeck(missingCard, out _) &&
                        CollectionProgress.GetDisassembleLimit(unowned) == 0 &&
                        File.ReadAllText(Path.Combine(save, CollectionProgress.ProfileFileName)) == profileBeforeOpenAccess,
                        "Open deck access did not admit the unowned card deck or affected the saved collection.");
                    Debug.Log("[VERIFY OPEN CARD ACCESS] Free Duel accepted a complete deck containing an unowned card.");
                }
                finally { CollectionProgress.AllDeckCardsAvailable = false; }

                var manyDecks = Enumerable.Range(0, 12).Select(i => Copy($"picker-many-{i}", $"Deck {i + 1}")).ToArray();
                DeckRepository.UserDecks.AddRange(manyDecks);
                CollectionProgress.RememberDuelDeck(manyDecks[^1].id);
                BrowseAndSelect();
                var scroll = setup.Find("MyDeck/DeckList").GetComponent<ScrollRect>();
                Require(RowName(manyDecks.Length - 1).color == DuelUiKit.GoldAccent && scroll.verticalNormalizedPosition < .01f,
                    "The list did not bring the last played deck into view.");
                Debug.Log("[VERIFY MY DECK PICKER] Playable decks, saved selection, empty state and scrolling passed.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvas);
                DeckRepository.UserDecks.Clear();
                DeckRepository.UserDecks.AddRange(savedDecks);
            }
        }

        private static bool ValidPack(IReadOnlyList<uint> pulls, CollectionPack pack) =>
            pulls.Count == CollectionProgress.CardsPerPack && pulls.All(code =>
                pack.CardPool.Contains(code) && CollectionProgress.GetOwnedCount(code) > 0);

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
