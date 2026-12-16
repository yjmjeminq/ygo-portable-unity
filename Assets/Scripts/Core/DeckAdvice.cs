using System;
using System.Collections.Generic;
using System.Linq;

namespace YGOPortable.Core
{
    // Static deck checks only. A route describes requirements, never promises an opening
    // or bypasses the engine. Card ids in the result are the prints actually in the deck.
    internal sealed class DeckAdvice
    {
        internal sealed class Route
        {
            internal string Title, Requirement;
            internal (uint Code, string Action)[] Steps;
            internal bool IsPairing;
            internal double Five, Six;
        }

        internal readonly List<Route> Routes = new();
        internal readonly HashSet<uint> Starters = new();
        internal readonly List<(string Text, uint Card)> Notes = new();
        internal int StarterCopies { get; private set; }
        internal readonly int MainSize;
        internal readonly string Check;
        private readonly Dictionary<uint, uint> _cards = new();
        private readonly Dictionary<uint, int> _counts = new();

        internal double StarterChance(int seen) =>
            MainSize == 0 ? 0 : 1 - DeckRecipe.OpeningHandMissChance(MainSize, StarterCopies, Math.Min(MainSize, seen));

        internal DeckAdvice(UserDeck deck)
        {
            MainSize = deck.main.Count;
            CollectionProgress.CanUseDeck(deck, out Check);
            int monsters = 0, large = 0, tuners = 0, synchros = 0;
            foreach (uint code in deck.main)
            {
                var card = CardDatabase.Get(code);
                if (card == null || card.IsExtra) continue;
                AddCard(code);
                if (!card.IsMonster) continue;
                monsters++;
                if (card.level >= 5) large++;
                if ((card.type & YgoConstants.TYPE_TUNER) != 0) tuners++;
            }
            foreach (uint code in deck.extra)
            {
                var card = CardDatabase.Get(code);
                if (card == null || !card.IsExtra) continue;
                AddCard(code);
                if (card.IsSynchro) synchros++;
            }

            void Hint(uint code, string text, int required = 1) =>
                Notes.Insert(0, (text + "\n" + Shortage(code, required - Count(code), deck.side), code));
            if (MainSize == 0) Notes.Add(("메인 덱에 카드를 넣으면 초동과 연계를 확인할 수 있습니다.", 0));
            if (synchros > 0 && tuners == 0)
                Notes.Add(($"싱크로 {synchros}장 · 메인 덱에 튜너가 없습니다. 튜너를 만드는 효과도 확인하세요.", 0));
            if (monsters > 0 && large * 2 > monsters)
                Notes.Add(($"몬스터 {monsters}장 중 레벨 5 이상이 {large}장입니다. 특수 소환 조건을 확인하세요.", 0));
            if (MainSize > 40)
                Notes.Add(($"메인 덱을 {MainSize - 40}장 줄이면 같은 수의 초동을 더 자주 잡을 수 있습니다.", 0));
            if (Count(80280737) == 0 && Count(88332693) == 0 &&
                _cards.Values.Any(code => CardDatabase.Get(code) is { IsMonster: true } card &&
                    CardDatabase.ExtractSetcodes(card.setcode).Contains(0x104f)))
                Hint(80280737, "버스터 모드로 / 버스터에 대응하는 싱크로 몬스터를 릴리스하세요.");
            if (Count(12644061) == 0 && _cards.Keys.Any(code =>
                code is 71620241 or 83575471 or 72843899 or 19963185 or 18847598 or 46358784 or 45236142))
                Hint(12644061, "A 보옥수 유지에 어드밴스드 다크가 필요합니다.");
            if (Count(63995093) > 0 && Count(23893227) > 0 && Count(70095154) < 2)
                Hint(70095154, "코어와 기계 복제술에 사이버 드래곤 2장이 필요합니다.", 2);
            if (Count(9753964) > 0 && Count(62991792) > 0 && Count(25784595) > 0 && Count(66141736) == 0)
                Hint(66141736, "소울과 본 데몬을 어비스로 잇는 레드 라이징 드래곤");

            FindRoutes(tuners, deck.side);
            StarterCopies = deck.main.Count(code => Starters.Contains(CardDatabase.GetDeckPrintingKey(code)));
            if (Routes.Count == 0 && MainSize > 0) FindPairings();
            if (Notes.Count == 0)
                Notes.Add(($"메인 덱에 몬스터 {monsters}장 · 튜너 {tuners}장 · 마법과 함정 {MainSize - monsters}장이 있습니다.", 0));
        }

        private void AddCard(uint code)
        {
            uint key = CardDatabase.GetDeckPrintingKey(code);
            if (!_cards.ContainsKey(key)) _cards.Add(key, code);
            _counts[key] = _counts.GetValueOrDefault(key) + 1;
        }

        private int Count(uint code) => _counts.GetValueOrDefault(CardDatabase.GetDeckPrintingKey(code));

        // Count draws without replacement. A category may have both a minimum number
        // drawn and a minimum left in the deck for a search, summon or mill.
        private static double Choose(int n, int k)
        {
            if (k < 0 || k > n) return 0;
            double value = 1;
            for (int i = 1; i <= k; i++) value = value * (n - i + 1) / i;
            return value;
        }

        private double Chance(int seen, (uint Code, int Copies, int Draw, int Keep)[] groups)
        {
            if (MainSize < seen) return 0;
            double Ways(int group, int total, int remaining)
            {
                if (group == groups.Length) return Choose(total, remaining);
                var (_, copies, draw, keep) = groups[group];
                double ways = 0;
                for (int n = draw; n <= Math.Min(copies - keep, remaining); n++)
                    ways += Choose(copies, n) * Ways(group + 1, total - copies, remaining - n);
                return ways;
            }
            return Ways(0, MainSize, seen) / Choose(MainSize, seen);
        }

        private static string Shortage(uint code, int missing, IReadOnlyList<uint> side)
        {
            uint key = CardDatabase.GetDeckPrintingKey(code);
            int available = side?.Count(id => CardDatabase.GetDeckPrintingKey(id) == key) ?? 0;
            string section = CardDatabase.Get(code)?.IsExtra == true ? "엑스트라" : "메인";
            return $"{section} 덱에 {missing}장 부족" + (available > 0 ? $" · 사이드에 {available}장" : "");
        }

        private void FindRoutes(int tuners, IReadOnlyList<uint> side)
        {
            (uint, int, int, int) Hand(uint code) => (code, Count(code), 1, 0);
            (uint, int, int, int) Keep(uint code, int copies = 1) => (code, Count(code), 0, copies);
            void Suggest(string title, string need, (uint Id, string Action) open,
                (uint Id, string Action) build, (uint Id, string Action) finish,
                (uint Code, int Copies, int Draw, int Keep)[] more, params uint[] also)
            {
                // Offer a single missing card for inspection, but never mark the incomplete
                // line as playable, count it in the odds or silently add cards to a deck.
                var shortage = new[] { open.Id, build.Id, finish.Id }.Concat(also)
                    .Where(id => Count(id) == 0)
                    .Concat(more.Where(g => g.Copies < g.Draw + g.Keep).Select(g => g.Code))
                    .Distinct().Take(2).ToArray();
                if (shortage.Length != 0)
                {
                    uint missing = shortage[0];
                    if (shortage.Length == 1 && CardDatabase.Get(missing) is { } card &&
                        !Notes.Any(note => note.Card == missing))
                    {
                        int copies = Math.Max(1, more.Where(g => g.Code == missing)
                            .Select(g => g.Draw + g.Keep - g.Copies).DefaultIfEmpty().Max());
                        string hint = Shortage(missing, copies, side);
                        Notes.Add(($"{title} · {card.name}\n{hint}", missing));
                    }
                    return;
                }
                var groups = new[] { Hand(open.Id) }.Concat(more).ToArray();
                double Odds(int seen)
                {
                    if (open.Id == 11069680)
                    {
                        // At least one tuner to discard, leaving a Junk Synchron to search.
                        int others = tuners - Count(63977008);
                        return Chance(seen, groups) - Chance(seen,
                            new[] { Hand(open.Id), Keep(63977008, Count(63977008)), (0u, others, 0, others) });
                    }
                    if (open.Id == 57160136)
                    {
                        // Dotscaper pays the cost. Mining can fetch either half, but the
                        // searched copy and a Guardian must still be in the Deck.
                        var d = Hand(20455229);
                        var s = Hand(63528891);
                        var dot = Hand(18789533);
                        var guardian = Keep(86605184);
                        return Chance(seen, groups) +
                            Chance(seen, new[] { Hand(open.Id), dot, d, Keep(s.Item1), guardian }) -
                            Chance(seen, new[] { Hand(open.Id), dot, (d.Item1, d.Item2, 1, 1),
                                (s.Item1, s.Item2, 1, 1), guardian });
                    }
                    if (open.Id == 76103404)
                    {
                        // Petit searches whichever angel is missing. Either order works.
                        var b = Hand(77235086);
                        var i = Hand(3629090);
                        return Chance(seen, groups) +
                            Chance(seen, new[] { Hand(open.Id), Hand(39996157), i, Keep(77235086) }) -
                            Chance(seen, new[] { Hand(open.Id), Hand(39996157), (b.Item1, b.Item2, 1, 1), (i.Item1, i.Item2, 1, 1) });
                    }
                    return Chance(seen, groups);
                }

                Starters.Add(CardDatabase.GetDeckPrintingKey(open.Id));
                Routes.Add(new Route
                {
                    Title = title, Requirement = need, Five = Odds(5), Six = Odds(6),
                    Steps = new[] { open, build, finish }
                        .Select(step => (_cards[CardDatabase.GetDeckPrintingKey(step.Id)], step.Action)).ToArray()
                });
            }

            int fiendTuners = _cards.Values.Sum(id =>
            {
                var card = CardDatabase.Get(id);
                return !card.IsExtra && (card.type & YgoConstants.TYPE_TUNER) != 0 &&
                    card.race == YgoConstants.RACE_FIEND ? Count(id) : 0;
            });
            if (fiendTuners >= 2)
                Suggest("어비스로 견제 준비", "소울과 비용 1장 · 패나 덱에 악마족 튜너 1장 더 필요 · 어둠 속성 드래곤족 싱크로만 사용",
                    (62991792, "일반 소환해 본 데몬을 찾습니다."),
                    (25784595, "다른 카드 1장을 보내고 특수 소환합니다. 악마족 튜너를 보내 본 데몬을 레벨 3으로 낮춥니다."),
                    (9753964, "두 장으로 레드 라이징을 소환합니다. 소울을 되살려 6＋3으로 잇습니다."), new[] { Keep(25784595) }, 66141736);
            Suggest("레드 데몬즈로 돌파", "크림즌과 와일드 와인드 · 내 몬스터가 없고 엑스트라 덱은 어둠 속성 드래곤족 싱크로만 사용",
                (34761841, "내 필드가 비었을 때 패에서 특수 소환합니다."),
                (52589809, "악마족 튜너가 있으므로 패에서 특수 소환합니다. 둘로 레드 라이징을 소환합니다."),
                (70902743, "레드 라이징으로 크림즌을 되살려 레벨 8을 만듭니다."), new[] { Hand(52589809) }, 66141736);
            if (tuners >= 2)
            {
                void Junk(uint result, string title, string payoff) =>
                    Suggest(title, "컨버터와 튜너 1장 · 덱에 정크 싱크론을 남겨 두세요.",
                        (11069680, "튜너와 함께 버리고 정크 싱크론을 찾습니다."),
                        (63977008, "일반 소환해 묘지의 컨버터를 수비 표시로 되살립니다."), (result, payoff), new[] { Keep(63977008) });
                Junk(77075360, "레벨 5에서 연속 싱크로", "두 장으로 소환합니다. 이 턴에는 싱크로만 사용하고, 덱에 남은 싱크론 튜너가 있으면 꺼냅니다.");
                Junk(60800381, "정크 워리어와 후속 튜너", "3＋2로 소환합니다. 소재로 쓴 컨버터로 묘지의 튜너를 되살립니다.");
            }
            void Assault(uint synchro, uint ace, string title) =>
                Suggest(title, "리플렉터 1장 · 덱에 버스터 모드와 해당 / 버스터가 남아 있어야 합니다.",
                    (74644400, "일반 소환해 버스터 비스트를 찾습니다. 이미 패에 있으면 바로 버려 버스터 모드를 찾습니다."),
                    (synchro, "함정을 보여 주고 비스트를 레벨 7로 되살립니다. 1＋7로 싱크로 소환한 뒤 함정을 세트합니다."),
                    (ace, "다음 턴에 버스터 모드로 싱크로 몬스터를 릴리스하고 덱에서 공격 표시로 소환합니다."),
                    new[] { Keep(80280737), Keep(ace) }, 3431737);
            Assault(44508094, 61257789, "스타더스트에서 / 버스터로");
            Assault(70902743, 77336644, "레드 데몬즈에서 / 버스터로");
            Suggest("필드를 비울 타이밍", "레드 로즈와 화이트 로즈 · 내 필드도 파괴되므로 세트하기 전에 전개하세요.",
                (26118970, "드래곤족 튜너를 일반 소환합니다."),
                (12213463, "튜너가 있으므로 패에서 특수 소환합니다."),
                (73580471, "3＋4로 싱크로 소환합니다. 상대 필드가 더 강할 때 전체 파괴를 선택하세요."), new[] { Hand(12213463) });
            Suggest("블랙 페더의 레벨 조정", "스즈리 1장 · 덱에 바타가 필요합니다.",
                (70465810, "일반 소환해 바타를 패에 넣습니다."),
                (71187462, "다른 BF가 있으므로 패에서 특수 소환합니다."),
                (10602628, "4＋2로 싱크로 소환합니다. 덱에 BF가 남았다면 묘지로 보내 레벨을 맞출 수 있습니다."), new[] { Keep(71187462) });

            Suggest("TG의 연속 싱크로 준비", "로켓 샐러맨더 1장 · 덱에 스크류 서펜트가 필요합니다.",
                (77392987, "일반 소환 후 자신을 릴리스해 덱에서 스크류 서펜트를 꺼냅니다."),
                (11234702, "로켓 샐러맨더를 묘지에서 되살립니다."),
                (68989420, "4＋1로 싱크로 소환해 소재 둘을 다시 꺼냅니다. 이후 TG만 특수 소환합니다."), new[] { Keep(11234702) });
            Suggest("빈 패로 헬 데몬 소환", "어리석은 매장과 네크로맨서 · 다른 패를 모두 쓸 수 있을 때 진행하세요.",
                (81439173, "덱에서 와일드캣을 묘지로 보냅니다."),
                (56209279, "일반 소환하고 패를 비웁니다. 묘지의 와일드캣을 되살립니다."),
                (38904695, "3＋3으로 싱크로 소환합니다. 패가 비면 앞면 카드의 효과를 무효로 하고 파괴할 수도 있습니다."), new[] { Hand(56209279), Keep(74148483) });
            Suggest("상검 토큰을 두 번 활용", "막야와 용연 · 덱에 태아가 필요합니다. 토큰이 있는 동안 엑스트라 덱에서는 싱크로만 가능합니다.",
                (20001443, "일반 소환해 용연을 공개합니다. 레벨 4 토큰을 꺼냅니다."),
                (69248256, "4＋4로 소환해 태아를 찾습니다. 막야의 드로우보다 먼저 서치하세요."),
                (93490856, "태아를 버려 자신과 토큰을 꺼내고, 두 장으로 승영을 싱크로 소환합니다."),
                new[] { Hand(93490856), Keep(56495147) }, 96633955);
            Suggest("용상검현 한 장으로 적소", "용상검현 1장 · 덱에 태아와 용연이 필요합니다.",
                (56465981, "덱에서 태아를 패에 넣습니다."),
                (56495147, "일반 소환 후 묘지의 용상검현을 제외해 토큰을 만듭니다. 레벨은 바꾸지 않습니다."),
                (69248256, "레벨 4 두 장으로 싱크로 소환해 용연을 확보합니다."),
                new[] { Keep(56495147), Keep(93490856) });

            Suggest("피닉스 가이로 교환 준비", "퓨전 데스티니 1장 · 발동 후 어둠 속성 히어로만 특수 소환합니다.",
                (52947044, "패 또는 덱에서 융합 소재를 고릅니다."),
                (9411399, "레벨 6인 디아볼릭과 디나이얼을 소재로 씁니다."),
                (60461804, "자신과 상대 카드를 함께 파괴해 다음 스탠바이 페이즈의 부활을 준비합니다."),
                Array.Empty<(uint, int, int, int)>(), 16605586);
            Suggest("붉은 눈 융합으로 돌파", "인사이트 1장 · 이 턴에는 붉은 눈 융합 이외의 일반 소환과 특수 소환을 할 수 없습니다.",
                (92353449, "패나 덱에서 붉은 눈 소울을 묘지로 보내 붉은 눈 융합을 찾습니다."),
                (6172122, "흑룡과 레벨 6 드래곤족인 메테오 드래곤을 소재로 융합합니다."),
                (30086349, "패나 덱에 붉은 눈 몬스터가 남았다면 묘지로 보내 추가 피해를 줄 수 있습니다."),
                new[] { Keep(6172122) }, 74677422, 64271667, 6556909);

            Suggest("네오스와 윙맨의 두 번째 융합", "에어맨과 융합 · 덱에 네오스와 미러클 퓨전이 필요합니다.",
                (40044918, "일반 소환해 네오스를 찾습니다. 두 장을 융합해 프레임 슛을 꺼냅니다."),
                (93347961, "일반 몬스터인 네오스를 썼으므로 릴리스합니다. 선라이저로 미러클 퓨전을 찾습니다."),
                (56733747, "미러클 퓨전으로 묘지의 네오스와 프레임 슛을 제외해 소환합니다."), new[] { Hand(24094653), Keep(89943723), Keep(45906428) }, 22908820);
            Suggest("히어로의 후속 융합 확보", "브레이즈맨과 네오스 · 덱에 융합과 미러클 퓨전이 필요합니다.",
                (63060238, "일반 소환해 융합을 패에 넣습니다."),
                (24094653, "필드의 브레이즈맨과 패의 네오스를 소재로 사용합니다."),
                (22908820, "미러클 퓨전을 찾아 묘지의 소재를 다음 융합에 활용하세요."), new[] { Hand(89943723), Keep(24094653), Keep(45906428) });
            Suggest("사이버 엔젤의 의식 회수", "쁘띠 엔젤과 벤텐 또는 이다텐 중 1장, 기계천사의 의식이 필요합니다.",
                (76103404, "일반 소환해 벤텐과 이다텐 중 없는 쪽을 찾습니다."),
                (39996157, "패에서 레벨 6인 벤텐을 릴리스합니다."),
                (3629090, "이다텐으로 의식 마법을 회수합니다. 벤텐으로 빛 속성 천사족을 찾을 수 있습니다."), new[] { Hand(39996157), Hand(77235086), Keep(3629090) });
            Suggest("유벨의 소환과 견제", "로터스 1장 · 덱에 스피릿과 나이트메어 페인이 필요합니다.",
                (62318994, "일반 소환 후 자신을 릴리스합니다."),
                (90829280, "덱에서 특수 소환해 나이트메어 페인을 확보합니다."),
                (80453041, "필드의 스피릿과 묘지의 로터스를 덱으로 돌려 특수 소환합니다."), new[] { Keep(90829280), Keep(65261141) });
            if (Count(70095154) >= 2)
                Suggest("노바에서 인피니티로", "코어와 기계 복제술 · 덱에 사이버 드래곤이 2장 이상 남아 있어야 합니다.",
                    (23893227, "일반 소환합니다. 필드에서 사이버 드래곤으로 취급됩니다."),
                    (63995093, "공격력 500 이하의 코어를 지정해 덱에서 사이버 드래곤 2장을 꺼냅니다."),
                    (10443957, "레벨 5 두 장으로 노바를 만들고 그 위에 겹쳐 소환합니다."), new[] { Hand(63995093), Keep(70095154, 2) }, 58069384);
            Suggest("사이버 드래곤으로 연속 공격", "상대만 몬스터를 컨트롤할 때 · 사이버 드래곤, 코어, 파워 본드가 필요합니다.",
                (70095154, "내 몬스터를 꺼내기 전에 패에서 특수 소환합니다."),
                (23893227, "일반 소환합니다. 필드의 두 장을 파워 본드로 융합합니다."),
                (84058253, "덱에 빛 속성 기계족이 남았다면 묘지로 보내 추가 공격합니다. 엔드 페이즈의 2100 피해에 주의하세요."), new[] { Hand(23893227), Hand(37630732) });

            Suggest("A 보옥수 세 장 전개", "보옥의 연과 어드밴스드 다크 · 필드 마법을 먼저 발동하세요.",
                (9334391, "A 사파이어 페가수스를 찾고 A 루비를 마법과 함정 존에 놓습니다."),
                (71620241, "일반 소환해 A 토파즈 타이거를 마법과 함정 존에 놓습니다."),
                (83575471, "자신을 특수 소환합니다. 이어서 마법과 함정 존의 A 토파즈도 꺼냅니다."), new[] { Hand(12644061), Keep(71620241), Keep(83575471) }, 72843899);
            Suggest("궁극보옥신을 패에 확보", "보옥의 연 1장 · 덱에 페가수스, 레인보우 드래곤 두 종류와 루비가 필요합니다.",
                (9334391, "사파이어 페가수스를 찾고 궁극보옥수 레인보우 드래곤을 마법과 함정 존에 놓습니다."),
                (36795102, "자신을 제외해 루비를 효과 무효로 꺼내고 궁극보옥신 레인보우 드래곤을 찾습니다."),
                (7093411, "일반 소환합니다. 다른 이름의 보옥수가 남아 있다면 놓고 필드와 묘지에 7종을 모으세요."), new[] { Keep(7093411), Keep(36795102), Keep(79856792), Keep(32710364) });
            Suggest("네오템피스트로 돌파", "마이닝과 도트스케이퍼, 디펜서나 백업 세크레터리 · 덱에 나머지 한 장과 가디언 필요 · 사이버스족만 특수 소환",
                (57160136, "도트스케이퍼를 보내고 부족한 쪽을 찾습니다. 도트스케이퍼를 되살립니다."),
                (52698008, "디펜서를 일반 소환해 둘로 링크 소환합니다. 디펜서로 가디언을 불러냅니다."),
                (64211118, "둘로 프로텍트코드 토커를 소환합니다. 되살린 가디언과 패에서 특수 소환한 세크레터리를 더해 링크 5로 잇습니다."),
                new[] { Hand(18789533), Hand(63528891), Keep(20455229), Keep(86605184) }, 58036229);
            Suggest("코드 토커와 카운터 함정", "레이디 디버거 1장 · 덱에 마이크로 코더와 사이바넷 컨플릭트가 필요합니다.",
                (16188701, "일반 소환해 마이크로 코더를 찾습니다."),
                (2347477, "패에서 디버거와 함께 링크 소재로 사용합니다."),
                (45462149, "인버트를 소환합니다. 코더로 컨플릭트를 찾아 세트하고 코드 토커를 지키세요."), new[] { Keep(2347477), Keep(7403341) });
            Suggest("디코드 토커로 연결", "디버거와 백업 세크레터리 · 덱에 마이크로 코더와 사이바넷 컨플릭트가 필요합니다.",
                (16188701, "일반 소환해 마이크로 코더를 찾습니다."),
                (63528891, "필드에 사이버스족이 있으므로 패에서 특수 소환합니다."),
                (1861629, "필드의 두 장과 패의 코더로 링크 소환합니다. 코더로 컨플릭트를 찾습니다."), new[] { Hand(63528891), Keep(2347477), Keep(7403341) });
            Suggest("이그니스터 필드 확보", "아치치 1장 · 엑스트라 몬스터 존과 메인 몬스터 존을 비워 두세요.",
                (15808381, "일반 소환해 피카리를 패에 넣습니다."),
                (74567889, "아치치로 엑스트라 몬스터 존에 링크 소환하고 Ai랜드를 찾습니다."),
                (59054773, "발동 후 빈 메인 몬스터 존에 패의 피카리를 특수 소환합니다."), new[] { Keep(16020923), Keep(59054773) });
            Suggest("마린세스의 링크 확장", "블루탱 1장 · 덱에 씨호스가 필요하며 이후 물 속성만 특수 소환합니다.",
                (91953000, "일반 소환해 덱에서 씨호스를 묘지로 보냅니다."),
                (43735670, "블루탱으로 엑스트라 몬스터 존에 링크 소환해 씨호스를 회수합니다."),
                (36492575, "패에서 블루슬러그의 링크 앞에 특수 소환합니다."), new[] { Keep(36492575) });
            Suggest("푸른 눈의 파괴 효과 준비", "선율과 버릴 패 1장 · 덱에 백룡과 아백룡이 필요합니다.",
                (48800175, "패 1장을 버리고 백룡과 아백룡을 찾습니다."),
                (89631139, "백룡을 패에 남겨 아백룡의 소환 조건으로 공개합니다."),
                (38517737, "특수 소환합니다. 몬스터를 파괴하면 이 턴에는 아백룡으로 공격할 수 없습니다."), new[] { Keep(89631139), Keep(38517737) });
            Suggest("흑의 마도진으로 제외", "로드와 매지션즈 소울즈 · 덱에 마도진과 블랙 매지션이 필요합니다.",
                (7084129, "일반 소환해 흑의 마도진을 찾습니다."),
                (47222536, "마도진을 먼저 발동합니다. 덱에 블랙 매지션을 남겨 두세요."),
                (97631303, "덱의 블랙 매지션을 묘지로 보냅니다. 소울즈를 보내 그 몬스터를 되살리면 마도진이 반응합니다."), new[] { Hand(97631303), Keep(47222536), Keep(46986414) });
        }

        // Recipe frequency is evidence for a pairing only. Never turn it into an ordered combo.
        private void FindPairings()
        {
            var pairs = new List<(uint A, uint B, int Shared)>();
            foreach (uint a in _cards.Keys.OrderBy(key => key))
            {
                if (CardDatabase.Get(_cards[a]).IsExtra) continue;
                foreach (var pair in DeckPartners.Find(a, omitCommonSource: true))
                {
                    if (pair.Value < 2 || !_cards.TryGetValue(pair.Key, out uint partner)) continue;
                    if (a >= pair.Key && !CardDatabase.Get(partner).IsExtra) continue;
                    pairs.Add((a, pair.Key, pair.Value));
                }
            }

            var used = new HashSet<uint>();
            foreach (var pair in pairs.OrderByDescending(p => p.Shared).ThenBy(p => p.A).ThenBy(p => p.B))
            {
                if (used.Contains(pair.A) || used.Contains(pair.B)) continue;
                used.Add(pair.A);
                used.Add(pair.B);
                Routes.Add(new Route
                {
                    Title = "함께 쓰는 카드", IsPairing = true,
                    Requirement = $"기본 덱 {pair.Shared}종에 함께 포함된 두 카드입니다. 효과와 소재 조건을 확인하세요.",
                    Steps = new[] { (_cards[pair.A], "메인 덱"), (_cards[pair.B],
                        CardDatabase.Get(_cards[pair.B]).IsExtra ? "엑스트라 덱" : "메인 덱") }
                });
                if (Routes.Count == 3) break;
            }
        }
    }
}
