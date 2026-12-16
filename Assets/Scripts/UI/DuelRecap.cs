using System;
using System.Collections.Generic;
using YGOPortable.AI;
using YGOPortable.Core;

namespace YGOPortable.UI
{
    // Public, in-memory events for one free duel. Never retain the session, decks or private prompts.
    internal sealed class DuelRecap
    {
        internal sealed class Activity
        {
            internal long Damage, Battle, Effect, Cost, Heal;
            internal int Attacks, Arrivals;
            internal uint Highlight;
            internal bool Ace;

            internal void Life(int delta, LifePointChangeKind kind)
            {
                if (kind == LifePointChangeKind.Recovery) { Heal += Math.Max(0, delta); return; }
                if (delta >= 0 || kind == LifePointChangeKind.Adjustment) return;
                long value = -(long)delta;
                if (kind == LifePointChangeKind.Payment) { Cost += value; return; }
                Damage += value;
                if (kind == LifePointChangeKind.BattleDamage) Battle += value;
                if (kind == LifePointChangeKind.EffectDamage) Effect += value;
            }

            internal void Arrive(uint code, uint signature)
            {
                if (code == 0) return;
                Arrivals++;
                if (Ace) return;
                Highlight = code;
                Ace = signature != 0 && CardDatabase.GetDeckPrintingKey(code) == signature;
            }
        }

        internal sealed class Turn
        {
            internal readonly Activity Mine = new(), Rival = new();
            internal int Number;
            internal bool MyTurn;
        }

        internal readonly List<Turn> Turns = new();
        private readonly int _human;
        private readonly uint _signature;
        private Turn _now;

        internal DuelRecap(DuelSession duel, uint signature)
        {
            _human = duel.HumanPlayerIndex;
            _signature = signature == 0 ? 0 : CardDatabase.GetDeckPrintingKey(signature);
            duel.OnTurnStarted += Begin;
            duel.OnCardMoved += Move;
            duel.OnLifePointChange += Life;
            duel.OnAttackDeclared += Attack;
        }

        private Activity Side(int player) => player == _human ? _now.Mine : _now.Rival;

        internal void Begin(int number, int player)
        {
            _now = new Turn { Number = number, MyTurn = player == _human };
            Turns.Add(_now);
        }

        internal void Move(CardMoveEvent move)
        {
            if (_now == null || move.toCon > 1 || move.toLoc != YgoConstants.LOCATION_MZONE ||
                (move.toPos & YgoConstants.POS_FACEUP) == 0) return;
            // A flip or a battle reveal is a new public arrival. Movement between slots,
            // changes of control and attack/defense changes of visible cards are not.
            if (move.fromLoc == YgoConstants.LOCATION_MZONE &&
                (!move.ChangesPositionInPlace || (move.fromPos & YgoConstants.POS_FACEDOWN) == 0)) return;
            Side(move.toCon).Arrive(move.code, move.toCon == _human ? 0 : _signature);
        }

        private void Life(byte player, int delta, int lp, LifePointChangeKind kind)
        {
            if (_now != null && player <= 1) Side(player).Life(delta, kind);
        }

        private void Attack(byte player, uint loc, uint seq, byte target, uint targetLoc, uint targetSeq)
        {
            if (_now != null && player <= 1) Side(player).Attacks++;
        }

        // Default to the losing side's biggest damage turn (latest on ties). Do not infer a cause of defeat.
        internal int Focus(bool won)
        {
            int chosen = -1;
            long peak = 0;
            for (int i = 0; i < Turns.Count; i++)
            {
                var side = won ? Turns[i].Rival : Turns[i].Mine;
                if (side.Damage < peak) continue;
                chosen = i;
                peak = side.Damage;
            }
            return chosen;
        }

        internal static string Advice(DuelSession duel)
        {
#if YGO_HEADLESS_AI
            // The console runner can compile this UI against a previous generation of the AI.
            return string.Empty;
#else
            var plan = new DuelDeckStrategy.OpponentPlan(duel, (byte)duel.HumanPlayerIndex);
            if (plan.Crystal) return "보옥수  ·  마법·함정 존에 쌓인 보옥수도 다음 전개의 자원입니다.";
            if (plan.Ritual) return "의식  ·  의식 마법과 소재 중 상대가 다시 구하기 어려운 쪽을 견제하세요.";
            if (plan.LinkEngine) return "링크  ·  추가로 소재를 불러오는 첫 효과에 견제를 쓸지 살펴보세요.";
            if (plan.Synchro) return "싱크로  ·  튜너와 짝이 되는 몬스터가 모이는 턴에 주목하세요.";
            if (plan.Fusion) return "융합  ·  소재를 확보하는 효과와 융합 효과 중 어디를 막을지 비교하세요.";
            if (plan.GraveEngine) return "묘지 활용  ·  소생 대상을 고르는 효과에 맞춰 제외할 기회를 찾으세요.";
            if (plan.TrapHeavy) return "함정  ·  핵심 몬스터를 내기 전에 세트 카드부터 확인하세요.";
            if (plan.SpellHeavy) return "마법  ·  패를 늘리거나 전개를 시작하는 마법을 우선 견제하세요.";
            return "공개 카드만으로는 상대 전략을 좁히기 어렵습니다.";
#endif
        }
    }
}
