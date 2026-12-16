using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using YGOPortable.Core;

namespace YGOPortable.AI
{
    internal sealed class LinkComboPolicy
    {
        internal const string ResourceName = "LinkComboPolicy";
        internal const ulong LinkMaterial = 533;
        internal const uint CynetConflict = 7403341, DecodeIntegration = 74665150;
        internal const uint MicroCoder = 2347477, CodeGenerator = 30114823, LadyDebug = 16188701;
        private const uint BackupSecretary = 63528891, CodeRadiator = 75130221, CynetMining = 57160136;
        private const uint Dotscaper = 18789533;

        private const uint Draconnet = 62706865;
        private const uint Defenser = 20455229, Guardian = 86605184, Linguriboh = 24842059;
        private const uint Wicckid = 52698008, Protectcode = 58036229;
        internal const uint Darkfluid = 68934651, Singularity = 21637210, NeoTempest = 64211118;

        internal static bool IsFirewallSource(LiveCardState card)
        {
            const uint types = YgoConstants.TYPE_SYNCHRO | YgoConstants.TYPE_XYZ |
                YgoConstants.TYPE_FUSION | YgoConstants.TYPE_RITUAL;
            uint type = card.type != 0 ? card.type : CardDatabase.Get(card.code)?.type ?? 0;
            return (type & YgoConstants.TYPE_MONSTER) != 0 && (type & types) != 0;
        }

        internal static bool HasDarkfluidCounter(LiveCardState card) =>
            Array.Exists(card.Counters, c => c.Type == 0x14c && c.Count > 0);

        private static bool HasFirewallLinks(PlayerFieldSnapshot own) =>
            own.extra.Any(c => c.code == Wicckid) && own.extra.Any(c => c.code == Protectcode) &&
            own.extra.Any(c => c.code == NeoTempest);

        private static bool HasMiningPair(DuelSession duel, byte player)
        {
            var hand = duel.Players[player].hand;
            return hand.Any(c => c.code == BackupSecretary) && duel.CountOwnDeckCopies(player, Defenser) > 0 ||
                hand.Any(c => c.code == Defenser) && duel.CountOwnDeckCopies(player, BackupSecretary) > 0;
        }

        private static bool FirewallOpening(DuelSession duel, byte player) =>
            duel.OwnAce(player) is Darkfluid or 16926971 && duel.TurnNumber <= 2 &&
            duel.TurnPlayer == player && duel.CurrentPhase == YgoConstants.PHASE_MAIN1 &&
            duel.TurnInterruptions == 0 && !duel.HasResolvedDrollThisTurn;

        internal static int? PrepareFirewall(DuelSession duel, DuelPrompt prompt,
            Func<int, SelectableCardItem, bool> canUse)
        {
            byte player = prompt.playerId;
            if (!FirewallOpening(duel, player)) return null;
            var own = duel.Players[player];
            bool Hand(uint code) => own.hand.Any(c => c.code == code);
            int? Command(List<SelectableCardItem> actions, int command, uint code)
            {
                int index = actions.FindIndex(c => c.controller == player && c.code == code && canUse(command, c));
                return index < 0 ? null : (index << 16) | command;
            }

            if (own.mzone.All(c => c == null) && duel.SummonedMonstersThisTurn(player) == 0)
            {
                // Let the planner compare the Invoked line before committing to a Cyberse-only turn.
                if (own.hand.Any(c => CardDatabase.GetDeckPrintingKey(c.code) is 86120751 or 47679935)) return null;
                // Sending Dotscaper for Mining produces a body without using the Normal Summon.
                // Search whichever piece is missing, instead of spending Guardian or Secretary first.
                if (Hand(CynetMining) && Hand(Dotscaper) && CanReviveDotscaper(duel, player) &&
                    HasMiningPair(duel, player) && duel.CountOwnDeckCopies(player, Guardian) > 0 && HasFirewallLinks(own))
                    return Command(prompt.activatable, 5, CynetMining);
                if (Hand(BackupSecretary) && Hand(Defenser) &&
                    own.extra.Any(c => c.code == Linguriboh) && duel.CountOwnDeckCopies(player, Guardian) > 0)
                    return Command(prompt.summonable, 0, Defenser);
                return null;
            }
            // Guardian can come back once as material. Spending it for Link-4 right
            // away strands it next to a boss without a third body for a Link-5.
            bool Active(uint code) => own.mzone.Any(c => c is { IsFaceUp: true, effectsDisabled: false } && c.code == code);
            bool Extra(uint code) => own.extra.Any(c => c.code == code);
            int? Special(uint code) => Command(prompt.spSummonable, 1, code);
            if (Active(NeoTempest) && !duel.HasActivatedMonsterEffect(player, (ulong)NeoTempest << 20))
                return Command(prompt.activatable, 5, NeoTempest);
            if (Active(Guardian) && Extra(NeoTempest))
            {
                int count = own.mzone.Count(c => c != null);
                if (count == 2 && Active(Wicckid) && Hand(BackupSecretary) &&
                    duel.LastActivationTurn(player, Guardian, YgoConstants.LOCATION_GRAVE) != duel.TurnNumber &&
                    Special(BackupSecretary).HasValue)
                    return Special(Protectcode);
                if (count == 2 && Active(Protectcode))
                    return Special(BackupSecretary);
                if (count == 3 && Active(Protectcode) && Active(BackupSecretary))
                {
                    bool powered = own.grave.Any(c => IsFirewallSource(c) &&
                        ((CardDatabase.Get(c.code)?.race ?? 0) & YgoConstants.RACE_CYBERSE) != 0);
                    return powered ? Special(Darkfluid) ?? Special(NeoTempest) : Special(NeoTempest);
                }
            }
            if (duel.LastActivationTurn(player, Dotscaper, YgoConstants.LOCATION_GRAVE) != duel.TurnNumber ||
                !own.mzone.Any(c => c is { code: Dotscaper, IsFaceUp: true }) ||
                own.mzone.Any(c => c != null && c.code is not (Defenser or Dotscaper))) return null;
            if (Hand(BackupSecretary) && duel.CountOwnDeckCopies(player, Guardian) > 0 && HasFirewallLinks(own))
            {
                if (Active(Defenser)) return Special(Wicckid);
                if (own.mzone.All(c => c?.code != Defenser))
                    return Command(prompt.summonable, 0, Defenser);
            }
            return null;
        }

        internal static int? FirewallSearch(DuelSession duel, DuelPrompt prompt, uint effect)
        {
            byte player = prompt.playerId;
            if (effect != CynetMining || !FirewallOpening(duel, player) || prompt.min != 1 || prompt.max != 1 ||
                prompt.messageType != YgoConstants.MSG_SELECT_CARD) return null;
            var own = duel.Players[player];
            if (own.mzone.Any(c => c != null) || duel.SummonedMonstersThisTurn(player) != 0 ||
                !HasFirewallLinks(own) || duel.CountOwnDeckCopies(player, Guardian) == 0) return null;
            int? Pick(uint code, uint zone)
            {
                int i = prompt.candidates.FindIndex(c => c.controller == player && c.location == zone && c.code == code);
                return i >= 0 ? i : null;
            }

            bool secretary = own.hand.Any(c => c.code == BackupSecretary);
            bool starter = own.hand.Any(c => c.code == Defenser);
            if (!secretary && !starter) return null;
            if (prompt.SelectionHint == DuelTactics.SendToGrave && CanReviveDotscaper(duel, player) && HasMiningPair(duel, player))
                return Pick(Dotscaper, YgoConstants.LOCATION_HAND);
            if (prompt.SelectionHint != DuelTactics.AddToHand) return null;
            if (!starter) return Pick(Defenser, YgoConstants.LOCATION_DECK);
            if (!secretary) return Pick(BackupSecretary, YgoConstants.LOCATION_DECK);
            // Both were drawn. Taking the final Guardian here would strand Defenser.
            return duel.CountOwnDeckCopies(player, Guardian) == 1
                ? Pick(Defenser, YgoConstants.LOCATION_DECK) ?? Pick(BackupSecretary, YgoConstants.LOCATION_DECK)
                : null;
        }

        internal static int? MiningFromSpare(DuelSession duel, DuelPrompt prompt, Func<int, SelectableCardItem, bool> canUse)
        {
            var own = duel.Players[prompt.playerId];
            int mining = prompt.activatable.FindIndex(c => c.code == CynetMining && c.location == YgoConstants.LOCATION_HAND &&
                c.controller == prompt.playerId && canUse(5, c));
            if (mining < 0 || own.hand.Any(c => c.code is LadyDebug or Draconnet) ||
                !own.hand.Any(c => c.code != CynetMining && CardDatabase.Get(c.code)?.IsSpell == true &&
                    own.hand.Count(other => other.code == c.code) >= 2) ||
                duel.CountOwnDeckCopies(prompt.playerId, LadyDebug) == 0 &&
                duel.CountOwnDeckCopies(prompt.playerId, Draconnet) == 0) return null;
            return (mining << 16) | 5;
        }

        internal static int? MiningChoice(DuelSession duel, DuelPrompt prompt, uint effect)
        {
            if (effect != CynetMining || prompt.min != 1 || prompt.max != 1) return null;
            var own = duel.Players[prompt.playerId];
            if (own.mzone.Any(c => c != null)) return null;
            if (prompt.SelectionHint == DuelTactics.SendToGrave)
            {
                int spare = prompt.candidates.FindIndex(c => c.location == YgoConstants.LOCATION_HAND &&
                    c.controller == prompt.playerId && CardDatabase.Get(c.code)?.IsSpell == true &&
                    own.hand.Count(other => other.code == c.code) >= 2);
                return spare >= 0 ? spare : null;
            }
            if (prompt.SelectionHint != DuelTactics.AddToHand || own.hand.Any(c => c.code is LadyDebug or Draconnet))
                return null;
            int FromDeck(uint code) => prompt.candidates.FindIndex(c =>
                c.controller == prompt.playerId && c.location == YgoConstants.LOCATION_DECK && c.code == code);
            int starter = FromDeck(LadyDebug);
            if (starter < 0) starter = FromDeck(Draconnet);
            return starter >= 0 ? starter : null;
        }

        internal static bool IsCodeTalker(uint code) => CardDatabase.Get(code) is { IsLink: true } info &&
            DuelDeckStrategy.IsArchetype(info, 0x101);
        private const uint Deploy = (1u << 5) | (1u << 6) | (1u << 7) | (1u << 14);
        private const uint Interaction = (1u << 0) | (1u << 1) | (1u << 3) | (1u << 8) | (1u << 13);

        private enum Feature
        {
            Normal, Starter, Extend, Activate, EngineEffect, OnBoardEffect, Bridge, SmallLink,
            Boss, Rating, Interaction, SpendStrongLink, ExistingPlan, Count,
        }

        [Serializable]
        private sealed class Model
        {
            public int version;
            public float[] weights;
            public float[] goingSecondWeights;
        }

        // Keep the legacy serializer unchanged: planner preferences are an explicit v3 opt-in.
        [Serializable]
        internal sealed class PlannerModel
        {
            public int version;
            public float[] weights;
            public float[] goingSecondWeights;
            public float[] plannerWeights;
            public float[] goingSecondPlannerWeights;
        }

        private readonly float[] _weights;
        private readonly float[] _goingSecondWeights;
        private readonly float[] _plannerWeights;
        private readonly float[] _goingSecondPlannerWeights;

        internal LinkComboPolicy(float[] weights, float[] goingSecondWeights = null)
        {
            _weights = ValidatedWeights(weights);
            if (goingSecondWeights != null)
                _goingSecondWeights = ValidatedWeights(goingSecondWeights);
        }

        private LinkComboPolicy(float[] weights, float[] goingSecondWeights,
            float[] plannerWeights, float[] goingSecondPlannerWeights) : this(weights, goingSecondWeights)
        {
            if (plannerWeights != null) _plannerWeights = ValidatedWeights(plannerWeights);
            if (goingSecondPlannerWeights != null) _goingSecondPlannerWeights = ValidatedWeights(goingSecondPlannerWeights);
        }

        internal bool HasPlannerPreferences => _plannerWeights != null || _goingSecondPlannerWeights != null;
        internal bool HasPlannerPreferencesFor(byte player) => player == 0 ? _plannerWeights != null :
            player == 1 && _goingSecondPlannerWeights != null;
        internal LinkComboPolicy WithPlannerPreferences(float[] first, float[] second) =>
            new LinkComboPolicy(_weights, _goingSecondWeights, first, second);
        internal float[] CopyPlannerWeights(bool goingSecond = false)
        {
            var weights = goingSecond ? _goingSecondPlannerWeights : _plannerWeights;
            return weights == null ? null : (float[])weights.Clone();
        }

        private static float[] ValidatedWeights(float[] weights)
        {
            if (weights?.Length != (int)Feature.Count || weights.Any(w => float.IsNaN(w) || Math.Abs(w) > 8))
                throw new ArgumentException("Invalid Link policy weights.", nameof(weights));
            return (float[])weights.Clone();
        }

        internal static LinkComboPolicy LoadIncluded()
        {
            var asset = Resources.Load<TextAsset>(ResourceName);
            if (asset == null) return null;
            try
            {
                return FromJson(asset.text);
            }
            catch (ArgumentException exception)
            {
                Debug.LogWarning($"[Link AI] Could not load policy. {exception.Message}");
                return null;
            }
        }

        internal static LinkComboPolicy FromJson(string json) => FromModel(JsonUtility.FromJson<PlannerModel>(json));

        internal static LinkComboPolicy FromModel(PlannerModel model) =>
            model?.version switch
            {
                1 => new LinkComboPolicy(model.weights),
                2 when model.goingSecondWeights != null => new LinkComboPolicy(model.weights, model.goingSecondWeights),
                3 => FromPlannerModel(model),
                _ => null,
            };

        private static LinkComboPolicy FromPlannerModel(PlannerModel model)
        {
            // JsonUtility can write null optional arrays as []; an absent seat must stay disabled.
            float[] Optional(float[] weights) => weights is { Length: > 0 } ? weights : null;
            var first = Optional(model.plannerWeights);
            var second = Optional(model.goingSecondPlannerWeights);
            return first == null && second == null ? null : new LinkComboPolicy(model.weights,
                Optional(model.goingSecondWeights), first, second);
        }

        internal string ToJson() => HasPlannerPreferences ? JsonUtility.ToJson(new PlannerModel
        {
            version = 3, weights = _weights, goingSecondWeights = _goingSecondWeights,
            plannerWeights = _plannerWeights, goingSecondPlannerWeights = _goingSecondPlannerWeights,
        }, true) : JsonUtility.ToJson(new Model
        {
            version = _goingSecondWeights == null ? 1 : 2,
            weights = _weights,
            goingSecondWeights = _goingSecondWeights,
        }, true);
        internal float[] CopyWeights(bool goingSecond = false) => (float[])WeightsFor(goingSecond).Clone();
        private float[] WeightsFor(bool goingSecond) => goingSecond ? _goingSecondWeights ?? _weights : _weights;
        internal static float[] InitialWeights() => new[]
        {
            1.2f, 1.1f, 2.5f, 0.9f, 1.0f, .3f, 1.45f, .7f, 1.35f, .32f, .4f, -.8f, .45f,
        };

        internal static bool FitsDeck(PlayerFieldSnapshot player)
        {
            int links = 0, highest = 0;
            foreach (var card in player.extra)
            {
                int rank = Rank(card.code);
                if (rank == 0) continue;
                links++;
                highest = Math.Max(highest, rank);
            }
            return highest >= 3 && links >= 4 && links * 2 >= player.extra.Count;
        }

        // The caller owns legality and safety anchors. This only orders the supplied 0/1/5 actions;
        // unsupported entries keep their positions, equal scores keep their original order.
        internal int[] RankPlannerAlternatives(DuelSession session, DuelPrompt prompt, IReadOnlyList<int> alternatives)
        {
            var result = alternatives.ToArray();
            if (!HasPlannerPreferencesFor(prompt.playerId)) return result;
            var weights = prompt.playerId == 0 ? _plannerWeights : _goingSecondPlannerWeights;
            var features = PlannerActionFeatures(session, prompt, alternatives, out var biases);
            var slots = Enumerable.Range(0, alternatives.Count).Where(index => PlannerItem(prompt, alternatives[index]) != null).ToArray();
            var ordered = slots.OrderByDescending(index => biases[index] +
                features[index].Select((value, feature) => value * weights[feature]).Sum()).ToArray();
            for (int i = 0; i < slots.Length; i++) result[slots[i]] = alternatives[ordered[i]];
            return result;
        }

        internal static float[][] PlannerActionFeatures(DuelSession session, DuelPrompt prompt,
            IReadOnlyList<int> alternatives, out float[] biases)
        {
            var own = session.Players[prompt.playerId];
            var field = own.mzone.Where(card => card?.IsFaceUp == true).ToArray();
            int highest = field.Length == 0 ? 0 : field.Max(card => Rank(card.code));
            bool hasOpposition = session.Players[1 - prompt.playerId].mzone.Any(card => card != null);
            var permitted = alternatives.Select(action => (command: action & 0xffff, item: PlannerItem(prompt, action)))
                .Where(entry => entry.item != null)
                .Select(entry => (entry.command, entry.item.code, entry.item.location, entry.item.sequence, entry.item.description)).ToHashSet();
            int? oldPlan = LinkTurnPlan.ChooseIdle(session, prompt, (command, item) =>
                permitted.Contains((command, item.code, item.location, item.sequence, item.description)));
            biases = new float[alternatives.Count];
            var all = new float[alternatives.Count][];
            for (int index = 0; index < alternatives.Count; index++)
            {
                var features = all[index] = new float[(int)Feature.Count];
                int action = alternatives[index], command = action & 0xffff;
                var item = PlannerItem(prompt, action);
                if (item == null) continue;
                var card = CardDatabase.Get(item.code);
                uint tags = card?.DeckEffectCategories ?? 0;
                bool engine = (tags & Deploy) != 0;
                if (command == 0)
                {
                    features[(int)Feature.Normal] = 1;
                    features[(int)Feature.Starter] = StarterValue(item.code, engine);
                    biases[index] = Math.Max(0, card?.atk ?? 0) / 10000f;
                }
                else if (command == 5)
                {
                    features[(int)Feature.Activate] = 1;
                    features[(int)Feature.EngineEffect] = engine ? 1 : 0;
                    features[(int)Feature.OnBoardEffect] = item.location != YgoConstants.LOCATION_HAND ? 1 : 0;
                    features[(int)Feature.Interaction] = (tags & Interaction) != 0 && hasOpposition ? 1 : 0;
                    if (item.code == 36668118 && item.location == YgoConstants.LOCATION_SZONE)
                        features[(int)Feature.EngineEffect]++;
                }
                else if (item.location != YgoConstants.LOCATION_EXTRA)
                    features[(int)Feature.Extend] = 1;
                else if (card?.IsLink == true)
                {
                    int rank = (int)card.level;
                    features[(int)(rank >= 3 ? Feature.Boss : Feature.SmallLink)] = 1;
                    features[(int)Feature.Rating] = rank;
                    features[(int)Feature.Bridge] = IsBridge(item.code) ? 1 : 0;
                    features[(int)Feature.Interaction] = rank >= 3 && IsInteractive(card) ? 1 : 0;
                    features[(int)Feature.SpendStrongLink] = highest >= 3 && rank <= highest ? 1 : 0;
                    biases[index] = Math.Max(0, card.atk) / 15000f;
                }
                else if (engine) features[(int)Feature.EngineEffect] = 1;
                else biases[index] = .15f;
                features[(int)Feature.ExistingPlan] = action == oldPlan ? 1 : 0;
            }
            return all;
        }

        private static SelectableCardItem PlannerItem(DuelPrompt prompt, int action)
        {
            var choices = (action & 0xffff) switch
            {
                0 => prompt.summonable,
                1 => prompt.spSummonable,
                5 => prompt.activatable,
                _ => null,
            };
            int index = action >> 16;
            return choices != null && (uint)index < (uint)choices.Count ? choices[index] : null;
        }

        internal int? Choose(DuelSession session, DuelPrompt prompt, Func<int, SelectableCardItem, bool> canUse,
            bool projecting = false)
        {
            // DuelSession maps the player who started the duel to engine seat 0.
            var weights = WeightsFor(goingSecond: prompt.playerId == 1);
            float Weight(Feature feature) => weights[(int)feature];
            var own = session.Players[prompt.playerId];
            var rival = session.Players[1 - prompt.playerId];
            var field = own.mzone.Where(card => card?.IsFaceUp == true).ToArray();
            int highest = field.Length == 0 ? 0 : field.Max(card => Rank(card.code));
            bool hasOpposition = rival.mzone.Any(card => card != null);
            bool canClimbAfterRevival = projecting && own.extra.Any(card => Rank(card.code) >= 5) &&
                own.grave.Any(card => Rank(card.code) is >= 1 and <= 3 &&
                    CardDatabase.Get(card.code)?.race == YgoConstants.RACE_CYBERSE);
            if (prompt.canBp && !hasOpposition && field.Where(card => card.IsAttack).Sum(card => Math.Max(0, card.attack)) >= rival.lp)
                return 6;

            int? oldPlan = LinkTurnPlan.ChooseIdle(session, prompt, canUse);
            int? selected = null;
            float best = 0;
            void Consider(List<SelectableCardItem> choices, int command)
            {
                for (int i = 0; i < choices.Count; i++)
                {
                    var item = choices[i];
                    if (item.controller != prompt.playerId || !canUse(command, item)) continue;
                    var card = CardDatabase.Get(item.code);
                    uint tags = card?.DeckEffectCategories ?? 0;
                    bool engine = (tags & Deploy) != 0;
                    float score;
                    if (command == 0)
                    {
                        score = Weight(Feature.Normal) + Weight(Feature.Starter) * StarterValue(item.code, engine);
                        score += Math.Max(0, card?.atk ?? 0) / 10000f;
                    }
                    else if (command == 5)
                    {
                        score = Weight(Feature.Activate) + (engine ? Weight(Feature.EngineEffect) : 0) +
                            (item.location != YgoConstants.LOCATION_HAND ? Weight(Feature.OnBoardEffect) : 0);
                        if ((tags & Interaction) != 0 && hasOpposition) score += Weight(Feature.Interaction);
                        if (item.code == 36668118 && item.location == YgoConstants.LOCATION_SZONE) score += Weight(Feature.EngineEffect);
                    }
                    else if (item.location != YgoConstants.LOCATION_EXTRA)
                    {
                        score = Weight(Feature.Extend);
                    }
                    else if (card?.IsLink == true)
                    {
                        int rank = (int)card.level;
                        score = Weight(rank >= 3 ? Feature.Boss : Feature.SmallLink) + rank * Weight(Feature.Rating);
                        if (IsBridge(item.code)) score += Weight(Feature.Bridge);
                        if (item.code == DecodeIntegration && session.OwnAce(prompt.playerId) == DecodeIntegration &&
                            !hasOpposition && highest < 3 && field.Length == 2 && highest == 2 &&
                            !prompt.spSummonable.Any(c => Rank(c.code) >= 4))
                            score += Weight(Feature.Interaction) + Weight(Feature.ExistingPlan);
                        if (canClimbAfterRevival && item.code == LinkTurnPlan.TranscodeTalker)
                            score += Weight(Feature.Extend) + Weight(Feature.Bridge);
                        if (rank >= 3 && IsInteractive(card)) score += Weight(Feature.Interaction);
                        if (highest >= 3 && rank <= highest) score += Weight(Feature.SpendStrongLink);
                        score += Math.Max(0, card.atk) / 15000f;
                    }
                    else
                    {
                        // An archetype's non-Link extension can still be the best legal route forward.
                        score = engine ? Weight(Feature.EngineEffect) : .15f;
                    }

                    int action = (i << 16) | command;
                    if (action == oldPlan) score += Weight(Feature.ExistingPlan);
                    if (score <= best) continue;
                    best = score;
                    selected = action;
                }
            }

            Consider(prompt.activatable, 5);
            Consider(prompt.spSummonable, 1);
            Consider(prompt.summonable, 0);
            return selected;
        }

        internal static bool CanUseSummon(PlayerFieldSnapshot own, SelectableCardItem summon)
        {
            if (summon.location != YgoConstants.LOCATION_EXTRA) return true;
            int next = Rank(summon.code);
            if (next == 0) return true;
            int largest = 0, spareBodies = 0;
            foreach (var card in own.mzone)
            {
                if (card?.IsFaceUp != true) continue;
                int rank = Rank(card.code);
                if (rank >= 3) largest = Math.Max(largest, rank);
                else spareBodies++;
            }
            if (largest == 0 || next > largest) return true;
            if (summon.code is 57134592 or 31313405 &&
                own.szone[YgoConstants.FIELD_ZONE_SEQUENCE] is { code: 1295111, IsFaceUp: true, effectsDisabled: false })
                return true;
            return spareBodies >= (next == 1 ? 1 : 2);
        }

        private static bool CanReviveDotscaper(DuelSession session, byte player) =>
            session.LastActivationTurn(player, Dotscaper, YgoConstants.LOCATION_GRAVE) < 0 &&
            session.LastActivationTurn(player, Dotscaper, YgoConstants.LOCATION_REMOVED) != session.TurnNumber;

        private static bool HasMaterialReward(DuelSession session, byte player, uint code) =>
            session.LastActivationTurn(player, code, YgoConstants.LOCATION_GRAVE) != session.TurnNumber &&
            (code != CodeGenerator || CanReviveDotscaper(session, player) && session.CountOwnDeckCopies(player, Dotscaper) > 0);

        internal static int? ChooseMaterial(DuelSession session, DuelPrompt prompt, uint linkTarget, bool planLinks)
        {
            if ((prompt.SelectionHint != LinkMaterial && session.LastHintMsg != LinkMaterial) || linkTarget == 0 ||
                prompt.candidates.Count == 0 || prompt.finishable) return null;

            int targetRank = Rank(linkTarget);
            if (!planLinks && !prompt.candidates.Any(card => card.controller == prompt.playerId &&
                IsDowngrade(MaterialRiskRank(card.code, targetRank), targetRank)))
                return null;
            bool talker = planLinks && IsCodeTalker(linkTarget);
            int bodies = session.Players[prompt.playerId].mzone.Count(card => card?.IsFaceUp == true);
            int remaining = targetRank - prompt.unselectCandidates.Sum(card => Math.Max(1, Rank(card.code)));
            int? choice = null;
            int best = int.MinValue;
            for (int i = 0; i < prompt.candidates.Count; i++)
            {
                var item = prompt.candidates[i];
                int rank = Rank(item.code);
                int score = DuelTactics.SelectionPriority(session, prompt.playerId, item, LinkMaterial);
                if (item.controller == prompt.playerId)
                {
                    // The engine offers hand material only with a legal field partner.
                    // Use an unspent search or extender before trading away a second body.
                    if (talker && item.location == YgoConstants.LOCATION_HAND &&
                        item.code is MicroCoder or CodeGenerator &&
                        HasMaterialReward(session, prompt.playerId, item.code))
                        score += item.code == MicroCoder ? 2400 : 2000;
                    if (rank >= targetRank && rank >= 3) score -= 4000;
                    if (MaterialRiskRank(item.code, targetRank) > rank) score -= 20000;
                    if (rank > 1 && rank <= remaining && bodies < targetRank) score += 1300 + 250 * rank;
                    if (item.code is 20455229 or 30342076 or 27520594 ||
                        item.code == Dotscaper && CanReviveDotscaper(session, prompt.playerId)) score += 700;
                }
                if (score <= best) continue;
                best = score;
                choice = i;
            }
            return choice;
        }

        internal static int? ChooseSupport(DuelSession session, DuelPrompt prompt)
        {
            var link = session.SelectionChainLink;
            if (link?.triggerPlayer != prompt.playerId || link.negated || prompt.candidates.Count == 0 ||
                prompt.candidates.Any(card => card.controller != prompt.playerId)) return null;

            var own = session.Players[prompt.playerId];
            bool InHand(uint code) => own.hand.Any(card => card.code == code);
            bool OnField(uint code) => own.mzone.Any(card => card?.code == code);
            int? First(params uint[] codes)
            {
                foreach (uint code in codes)
                {
                    int index = prompt.candidates.FindIndex(card => card.code == code);
                    if (index >= 0) return index;
                }
                return null;
            }

            if (prompt.SelectionHint == DuelTactics.AddToHand && link.code == MicroCoder &&
                own.mzone.Any(c => c is { IsFaceUp: true } && IsCodeTalker(c.code)))
            {
                bool Available(uint code) => InHand(code) || own.szone.Any(c => c?.code == code);
                if (!Available(CynetConflict) && First(CynetConflict) is int counter) return counter;
                if (!Available(LinkTurnPlan.CynetCodec) && own.extra.Any(c => IsCodeTalker(c.code)) &&
                    First(LinkTurnPlan.CynetCodec) is int followUp) return followUp;
                if (!Available(CynetMining) && own.hand.Count > 0) return First(CynetMining);
                return null;
            }
            if (link.code == LadyDebug && prompt.SelectionHint == DuelTactics.AddToHand &&
                own.extra.Any(c => IsCodeTalker(c.code)) && OnField(LadyDebug))
            {
                if (!InHand(MicroCoder) && HasMaterialReward(session, prompt.playerId, MicroCoder)
                    && First(MicroCoder) is int search) return search;
                if (!InHand(CodeGenerator) && HasMaterialReward(session, prompt.playerId, CodeGenerator) &&
                    First(CodeGenerator) is int extender) return extender;
                if (!InHand(BackupSecretary)) return First(BackupSecretary);
            }

            return (link.code, prompt.SelectionHint) switch
            {
                // Codec can find a hand material instead of a body that needs another Normal Summon.
                (LinkTurnPlan.CynetCodec, DuelTactics.AddToHand) =>
                    First(MicroCoder, CodeGenerator, CodeRadiator, 77189532),
                (CodeGenerator, DuelTactics.SendToGrave) when CanReviveDotscaper(session, prompt.playerId) => First(Dotscaper),
                // Blue Tang sends a body that Blue Slug can return, then Sea Horse can summon itself.
                (91953000, DuelTactics.SendToGrave) => InHand(36492575) ? First(21057444, 28174796) : First(36492575, 21057444),
                (43735670, 506) => InHand(36492575) ? First(21057444, 91953000, 36492575) : First(36492575, 21057444, 91953000),
                (30691817, 506) => InHand(91027843) || own.szone[YgoConstants.FIELD_ZONE_SEQUENCE]?.code == 91027843
                    ? First(57329501, 91027843) : First(91027843, 57329501),
                (79130389, 509) => First(43735670, 30691817, 91953000, 36492575),
                (84546257, 506) => First(52945066),
                (31443476 or 68464358, 509) => OnField(68464358) ? First(5969957, 26655293, 67127799) : First(68464358, 5969957),
                (67748760, 506) => InHand(68464358) || OnField(68464358) ? First(67127799, 5969957) : First(68464358),
                (11969228, 506) => First(62265044),
                (Defenser, 509) => First(Guardian),
                (16020923 or 74567889, 506) => InHand(59054773) ? First(30118811) : First(59054773),
                (15808381, 506) => InHand(16020923) ? First(30118811, 41306080) : First(16020923, 30118811),
                _ => null,
            };
        }

        internal static int? ChooseMonsterZone(PlayerFieldSnapshot own, uint allowed, uint linkTarget)
        {
            int occupied = 0, linked = 0;
            for (int i = 0; i < own.mzone.Length; i++)
            {
                if (own.mzone[i] is not LiveCardState card) continue;
                occupied |= 1 << i;
                if (card.IsFaceUp) linked |= LinkedMainZones(i, card.linkMarker);
            }
            int? best = null;
            int bestValue = int.MinValue;
            var next = CardDatabase.Get(linkTarget);
            for (int i = 0; i < own.mzone.Length; i++)
            {
                if ((allowed & (1u << i)) == 0) continue;
                int links = next?.IsLink == true ? LinkedMainZones(i, next.link) & ~occupied : 0;
                int score = 0;
                for (int j = 0; j < 5; j++) if ((links & (1 << j)) != 0) score += 10;
                // Integration's protection and ATK bonus only apply in an Extra Monster Zone.
                if (next?.IsLink == true && i >= 5) score += linkTarget == DecodeIntegration ? 50 : 3;
                if (next == null && (linked & (1 << i)) != 0) score -= 12;
                if (score <= bestValue) continue;
                best = i;
                bestValue = score;
            }
            return best;
        }

        private static int LinkedMainZones(int sequence, uint arrows)
        {
            int mask = 0;
            if (sequence >= 5)
            {
                int column = sequence == 5 ? 1 : 3;
                if ((arrows & 0x1) != 0) mask |= 1 << (column - 1);
                if ((arrows & 0x2) != 0) mask |= 1 << column;
                if ((arrows & 0x4) != 0) mask |= 1 << (column + 1);
            }
            else
            {
                if (sequence > 0 && (arrows & 0x8) != 0) mask |= 1 << (sequence - 1);
                if (sequence < 4 && (arrows & 0x20) != 0) mask |= 1 << (sequence + 1);
            }
            return mask;
        }

        internal static int Rank(uint code) => CardDatabase.Get(code) is { IsLink: true } card ? (int)card.level : 0;
        internal static bool IsDowngrade(int materialRank, int targetRank) => targetRank > 0 && materialRank >= 3 && materialRank > targetRank;
        internal static bool HasStrongerLink(PlayerFieldSnapshot own, int targetRank) => targetRank > 0 && own.mzone.Any(card =>
            card?.IsFaceUp == true && IsDowngrade(Rank(card.code), targetRank));
        internal static int MaterialRiskRank(uint code, int targetRank) =>
            targetRank > 0 && ProtectAsLinkMaterial(code) ? Math.Max(4, targetRank + 1) : Rank(code);
        internal static bool HasAceAtRisk(PlayerFieldSnapshot own, int targetRank) =>
            targetRank > 0 && own.mzone.Any(card => card?.IsFaceUp == true && ProtectAsLinkMaterial(card.code));
        internal static bool ProtectAsLinkMaterial(uint code) =>
            DuelAiPolicy.IsRitualAce(code) || code is DuelAiPolicy.Mirrorjade or 22908820 or 75286621 or 80453041;
        internal static bool NeedsMaterialProjection(PlayerFieldSnapshot own, SelectableCardItem summon) =>
            summon.location == YgoConstants.LOCATION_EXTRA &&
            (HasStrongerLink(own, Rank(summon.code)) || HasAceAtRisk(own, Rank(summon.code)));
        internal static bool IsInteractive(CardInfo card) => (card.DeckEffectCategories & Interaction) != 0 ||
            card.code is 24151924 or 98630720 or 20934852 or 24361622;

        private static float StarterValue(uint code, bool engine) => code switch
        {
            // These starters replace themselves on summon or when first used as Link material.
            20455229 or 62706865 or 16188701 or 91953000 or 99885917 or 36492575 or
            11962031 or 26889158 or 15808381 or 16020923 or 27520594 or 25273572 => 1.8f,
            2347477 or 30114823 or 75130221 => .1f,
            _ => engine ? .85f : 0,
        };

        internal static bool IsBridge(uint code) => code is
            14812471 or 87871125 or 30342076 or 46947713 or 45462149 or 59859086 or 73539069 or 11969228 or
            43735670 or 30691817 or 79130389 or 61668670 or 97053215 or 74567889 or 93896655 or 21200905;

    }
}
