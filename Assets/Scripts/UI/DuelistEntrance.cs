using UnityEngine;
using UnityEngine.UI;
using YGOPortable.Core;

namespace YGOPortable.UI
{
    // A signature belongs to the pilot of this particular deck. A copy of the same
    // card on the other side or a card from another character never activates it.
    internal readonly struct DuelistSignature
    {
        internal enum Mark { Comet, Crown, Rose, Wing, Eclipse, Prism, Circuit, Wave, Gear, Sun }
        internal readonly string Name, Line;
        internal readonly Color Accent;
        internal readonly Mark Shape;
        internal readonly int Character;
        private readonly int _seat;
        private readonly uint _ace;

        private DuelistSignature(OpponentCharacter duelist, PresetDeckInfo deck, int seat, Mark shape, uint rgb, string line)
        {
            Character = duelist.id;
            Name = duelist.name;
            Line = line;
            Shape = shape;
            Accent = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            _seat = seat;
            _ace = CardDatabase.GetDeckPrintingKey(deck.sigCard);
        }

        internal static DuelistSignature Bind(OpponentCharacter duelist, PresetDeckInfo deck, int seat)
        {
            if (duelist == null || deck == null || deck.sigCard == 0 || duelist.id != deck.charId ||
                string.IsNullOrWhiteSpace(duelist.name) || seat is not (0 or 1)) return default;
            DuelistSignature Cue(Mark mark, uint color, string line) => new(duelist, deck, seat, mark, color, line);
            return duelist.id switch
            {
                35 => Cue(Mark.Comet, 0x73eaff, "모두의 힘을 잇는다!"),
                16 => Cue(Mark.Crown, 0xff6249, "정면으로 받아 봐라!"),
                1 => Cue(Mark.Rose, 0xff729e, "가시 끝에 피어라!"),
                10 => Cue(Mark.Wing, 0xe9b959, "틈이 보였어. 날아올라!"),
                19 => Cue(Mark.Eclipse, 0xa08cff, "빈손에서 시작하지."),
                3200 => Cue(Mark.Eclipse, 0xe56aff, "어둠이 길을 연다."),
                3 => Cue(Mark.Gear, 0x64edd4, "계산 완료. 한계 돌파!"),
                32 => Cue(Mark.Rose, 0xffd377, "이 꽃은 꺾이지 않아."),
                119 => Cue(Mark.Sun, 0xffaf40, "지금이야, 함께 가자!"),
                107 => Cue(Mark.Wing, 0xb2deff, "빈틈없이 끝내겠어."),
                109 => Cue(Mark.Eclipse, 0xff9178, "이 결말은 내가 정해."),
                111 => Cue(Mark.Comet, 0xf47558, "불꽃을 깨워라!"),
                120 => Cue(Mark.Prism, 0x72eacf, "일곱 빛을 하나로!"),
                136 => Cue(Mark.Eclipse, 0xcf86ff, "네 힘도 내게 돌아와."),
                137 => Cue(Mark.Gear, 0xbadfff, "최대 출력으로 간다."),
                143 => Cue(Mark.Circuit, 0x54f4ff, "회로 전개. 길을 열어!"),
                181 => Cue(Mark.Wave, 0x6faeff, "흐름을 바꿀 시간이야."),
                _ => default
            };
        }

        internal bool Matches(CardFlight flight, LiveCardState live) =>
            _ace != 0 && !flight.EndsFaceDown && flight.Code != 0 && live is { IsFaceUp: true } &&
            live.controller == _seat && live.code == flight.Code && CardDatabase.GetDeckPrintingKey(flight.Code) == _ace &&
            CardDatabase.Get(flight.Code) is { IsMonster: true } info && (info.type & YgoConstants.TYPE_TOKEN) == 0;
    }

    // Drawn in the existing summon timeline. No independent update, video, materials or input target.
    internal sealed class DuelistEntrance : RawImage
    {
        private const float Tau = 2 * Mathf.PI;
        private DuelistSignature _signature;
        private CanvasGroup _fade;
        private float _phase = -1;
        private bool _portrait;
        private RectTransform _copy;
        internal int Character => _signature.Character;
        internal float Progress => _phase;
#if UNITY_EDITOR
        internal int MeshVertices { get; private set; }
#endif

        internal static DuelistEntrance Create(Transform parent, DuelistSignature signature, bool portrait = false)
        {
            var canvas = DuelUiKit.FillRect("DuelistEntrance", parent);
            var entrance = canvas.gameObject.AddComponent<DuelistEntrance>();
            entrance.texture = Texture2D.whiteTexture;
            entrance.raycastTarget = false;
            entrance._signature = signature;
            entrance._portrait = portrait;
            entrance._fade = canvas.gameObject.AddComponent<CanvasGroup>();
            entrance._fade.blocksRaycasts = false;
            entrance._fade.interactable = false;
            var title = DuelUiKit.CreateRect("Legend", canvas, new Vector2(.151f, .713f), new Vector2(.383f, .839f),
                Vector2.zero, Vector2.zero);
            entrance._copy = title;
            void Label(string id, string text, float min, float max, Color color, int size)
            {
                var holder = DuelUiKit.CreateRect(id, title, new Vector2(0, min), new Vector2(1, max), Vector2.zero, Vector2.zero);
                DuelUiKit.AddFittedText(holder, "Text", text, size, 12, TextAnchor.MiddleLeft, color, FontStyle.Bold);
            }
            Label("Pilot", signature.Name, .56f, .99f, signature.Accent, 24);
            Label("Call", signature.Line, .045f, .58f, Color.white, 34);
            entrance.Pose(0);
            return entrance;
        }

        internal void Pose(float phase)
        {
            if (Mathf.Approximately(_phase, phase)) return;
            _phase = Mathf.Clamp01(phase);
            float enter = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .19f, phase));
            float leave = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.79f, .99f, phase));
            _fade.alpha = enter * (1 - leave);
            _copy.anchoredPosition = new Vector2((-1 + enter + leave) * rectTransform.rect.width * .027f, 0);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_phase <= 0 || _phase >= 1 || _fade == null) return;
            Rect rect = rectTransform.rect;
            float w = rect.width, h = rect.height;
            if (w < 1 || h < 1) return;
            Vector2 P(float x, float y) => rect.min + new Vector2(x * w, y * h);
            Vector2 center = P(.111f, .775f);
            float u = Mathf.Min(w * .032f, h * .063f);
            float sweep = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .34f, _phase));
            float angle = (_signature.Character % 7) * .61f + _phase * 1.45f;
            var accent = _signature.Accent;
            Color shine = Color.Lerp(accent, Color.white, .68f);
            Color shade = new Color(.012f, .025f, .051f, .95f);

            void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color top, Color bottom)
            {
                int n = vh.currentVertCount;
                vh.AddVert(a, top, Vector2.zero);
                vh.AddVert(b, top, Vector2.zero);
                vh.AddVert(c, bottom, Vector2.zero);
                vh.AddVert(d, bottom, Vector2.zero);
                vh.AddTriangle(n, n+1, n+2);
                vh.AddTriangle(n+2, n+3, n);
            }
            void Line(Vector2 a, Vector2 b, float width, Color color)
            {
                Vector2 v = b - a;
                Vector2 side = new Vector2(-v.y, v.x).normalized * (u * width * .5f);
                Quad(a - side, a + side, b + side, b - side, color, color);
            }
            Vector2 Ray(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            void Arc(float radius, float start, float length, Color tint, float weight)
            {
                int count = Mathf.CeilToInt(28 * Mathf.Abs(length) / Tau);
                Vector2 from = center + Ray(start) * (radius * u);
                for (int i = 1; i <= count; i++)
                {
                    Vector2 to = center + Ray(start + length * i / count) * (radius * u);
                    Line(from, to, weight, tint);
                    from = to;
                }
            }

            // Keep the burst behind the caption and out of portrait cut-ins.
            if (!_portrait) Burst();
            Quad(P(.058f, .855f), P(.418f, .855f), P(.388f, .693f), P(.058f, .693f), shade, new Color(.02f, .046f, .08f, .87f));
            Line(P(.058f, .855f), P(.058f + sweep * .36f, .855f), .039f, accent);
            Line(P(.058f, .694f), P(.388f, .694f), .024f, accent * new Color(1, 1, 1, .56f));
            Line(P(.388f, .694f), P(.418f, .855f), .052f, accent);
            for (int i = 0; i < 3; i++)
            {
                float shift = i * .0065f;
                Line(P(.058f + shift, .72f), P(.071f + shift, .829f), .052f,
                    accent * new Color(1, 1, 1, .88f - i * .23f));
            }
            Arc(.92f, angle, sweep * 4.1f, accent, .036f);
            Arc(.84f, -angle, sweep * 2.32f, shine, .055f);
            DrawMark();

            void Burst()
            {
                float flight = Mathf.InverseLerp(.27f, .88f, _phase);
                float energy = Mathf.Sin(flight * Mathf.PI);
                if (energy <= .01f) return;
                Vector2 origin = P(.535f, .545f);
                float reach = Mathf.Min(h * .37f, w * .19f);
                int count = _signature.Shape == DuelistSignature.Mark.Prism ? 7 : 6;
                for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < count; i++)
                {
                    float f = i / (float)(count - 1);
                    float theta = Mathf.Lerp(-.43f, .55f, f);
                    float drift = Mathf.Sin((i + 1) * 5.6f + flight * 3.3f + side);
                    Vector2 direction = new Vector2(Mathf.Cos(theta) * side, Mathf.Sin(theta));
                    float distance = .49f + .54f * (1 - Mathf.Pow(1 - flight, 3)) + .12f * drift;
                    Vector2 pos = origin + direction * (reach * distance);
                    float extent = u * (.18f + .12f * Mathf.Abs(drift)) * energy;
                    Color tint = accent;
                    tint.a = energy;
                    Vector2 tangent = new Vector2(-direction.y, direction.x);
                    Vector2 head = direction * extent, edge = tangent * (extent * .32f);
                    switch (_signature.Shape)
                    {
                        case DuelistSignature.Mark.Prism:
                            tint = Color.HSVToRGB(i / 7f, .68f, 1f);
                            head = Vector2.up * (extent * 1.45f);
                            edge = Vector2.right * (extent * .65f);
                            break;
                        case DuelistSignature.Mark.Rose:
                            head = Ray(flight * -5f + i) * (extent * 1.4f);
                            edge = new Vector2(-head.y, head.x) * .49f;
                            pos.y += drift * u * .56f;
                            break;
                        case DuelistSignature.Mark.Crown:
                            head = new Vector2(.26f * side, 1) * (extent * 2.4f);
                            edge = Vector2.right * (extent * .50f);
                            pos.y += (flight - .54f) * 1.4f * u;
                            break;
                        case DuelistSignature.Mark.Gear:
                        case DuelistSignature.Mark.Circuit:
                            var elbow = pos - Vector2.right * (side * u * .76f);
                            Line(elbow, pos, .037f, tint);
                            Line(elbow, elbow - new Vector2(side, Mathf.Sign(theta)) * extent * 1.3f, .037f, tint);
                            head = Vector2.up * extent * .45f;
                            edge = Vector2.right * extent * .45f;
                            break;
                        case DuelistSignature.Mark.Wave:
                            pos.y += u * Mathf.Sin(f * Tau + flight * 7) * .47f;
                            head = new Vector2(side, drift * .42f) * (extent * 2.8f);
                            break;
                        case DuelistSignature.Mark.Wing:
                            head = new Vector2(side, .56f) * (extent * 2.3f);
                            pos.x += side * extent * (1 - f);
                            break;
                        case DuelistSignature.Mark.Eclipse:
                            head = tangent * extent * 2.1f;
                            edge = direction * extent * .53f;
                            pos += tangent * ((flight - .5f) * reach * .65f);
                            break;
                        case DuelistSignature.Mark.Sun:
                            head *= 2.8f;
                            break;
                        default:
                            Line(pos - tangent * extent, pos + tangent * extent, .038f * energy, shine);
                            head *= 2.15f;
                            break;
                    }
                    var glow = new Color(tint.r, tint.g, tint.b, .06f * energy);
                    Quad(pos - edge * 1.8f, pos + head * 1.4f, pos + edge * 1.8f, pos - head * 1.4f, glow, glow);
                    Quad(pos - edge, pos + head, pos + edge, pos - head, tint, new Color(1, 1, 1, .31f * energy));
                }
            }
            // A short trail on the opposite edge keeps the centre clear for the artwork and stats.
            float trail = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.08f, .82f, _phase));
            for (int i = 0; i < 9; i++)
            {
                float f = Mathf.Repeat(trail + i * .117f, 1);
                float x = .836f + .112f * f;
                float y = .105f + .39f * f * f;
                float size = (.031f + .014f * (i % 3)) * Mathf.Sin(Mathf.PI * f);
                var pos = P(x, y);
                Color tint = i % 3 == 1 ? shine : accent;
                tint.a = .76f * Mathf.Sin(Mathf.PI * f);
                Vector2 head = Ray(1.14f + .32f * f) * (size * u);
                Vector2 tail = new Vector2(-head.y, head.x);
                Quad(pos - tail, pos + head * 2, pos + tail, pos - head * 8, tint, new Color(tint.r, tint.g, tint.b, 0));
            }

#if UNITY_EDITOR
            MeshVertices = vh.currentVertCount;
#endif
            void DrawMark()
            {
                float r = u * (.56f + .11f * Mathf.Sin(_phase * Mathf.PI));
                float spin = _phase * .65f;
                switch (_signature.Shape)
                {
                    case DuelistSignature.Mark.Circuit:
                        for (int i = 0; i < 4; i++)
                        {
                            Vector2 a = Ray(i * Tau / 4) * r;
                            Vector2 b = new Vector2(-a.y, a.x);
                            Line(center - a * .32f, center + b * .32f, .080f, shine);
                            Line(center + a * .32f, center + a * .69f, .09f, accent);
                            Line(center + a * .69f, center + a * .92f + b * .26f, .07f, accent);
                            Line(center + a * .87f + b * .26f, center + a + b * .26f, .14f, shine);
                        }
                        break;
                    case DuelistSignature.Mark.Gear:
                        Arc(.38f, 0, Tau, shine, .082f);
                        for (int i = 0; i < 10; i++)
                        {
                            var d = Ray(i * Tau / 10 + angle);
                            Line(center + d * r * .72f, center + d * r, .14f, accent);
                        }
                        Arc(.16f, -angle, Tau * .76f, accent, .07f);
                        break;
                    case DuelistSignature.Mark.Wave:
                        for (int j = -1; j <= 1; j++)
                        {
                            Vector2 prev = default;
                            for (int i = 0; i <= 14; i++)
                            {
                                float x = i / 7f - 1f;
                                Vector2 point = center + r * new Vector2(x, j * .42f + .18f * Mathf.Sin(x * 4.2f - angle * 3));
                                if (i > 0) Line(prev, point, .072f, j == 1 ? shine : accent);
                                prev = point;
                            }
                        }
                        break;
                    case DuelistSignature.Mark.Eclipse:
                        Arc(.52f, .78f + spin, 4.63f, accent, .19f);
                        Arc(.37f, 1.06f + spin, 4.04f, shine, .056f);
                        Line(center - new Vector2(.87f, .31f) * r, center + new Vector2(.87f, .31f) * r, .072f, shine);
                        break;
                    case DuelistSignature.Mark.Crown:
                        Vector2 basePoint = center + Vector2.down * r * .54f;
                        for (int i = -1; i <= 1; i++)
                        {
                            var tip = center + new Vector2(i * .83f, i == 0 ? .96f : .47f) * r;
                            var side = Vector2.right * (.21f * r);
                            var foot = basePoint + Vector2.right * (i * .38f * r);
                            Quad(foot - side, tip, foot + side, foot, i == 0 ? shine : accent, accent * .58f);
                        }
                        Line(basePoint - Vector2.right * .59f * r, basePoint + Vector2.right * .59f * r, .1f, shine);
                        break;
                    case DuelistSignature.Mark.Wing:
                        for (int i = 0; i < 5; i++)
                        {
                            Vector2 foot = center + new Vector2(-.7f + i * .23f, -.47f - i * .046f) * r;
                            Vector2 tip = center + new Vector2(.33f + .15f * i, 1.05f - .23f * i) * r;
                            Quad(foot, tip, tip + Vector2.left * r * .12f, foot + Vector2.left * r * .18f, shine, accent);
                        }
                        break;
                    case DuelistSignature.Mark.Comet:
                        for (int i = 0; i < 4; i++)
                        {
                            Vector2 a = Ray(i * Tau / 4 + spin) * r;
                            Vector2 b = new Vector2(-a.y, a.x) * .21f;
                            Quad(center, center - b, center + a, center + b, shine, accent);
                        }
                        Arc(.60f, .13f - 2 * angle, 2.14f, shine, .048f);
                        break;
                    default:
                        int points = _signature.Shape == DuelistSignature.Mark.Prism ? 7 :
                            _signature.Shape == DuelistSignature.Mark.Sun ? 12 : 6;
                        for (int i = 0; i < points; i++)
                        {
                            float phi = Tau * i / points + spin;
                            Vector2 axis = Ray(phi) * r;
                            Vector2 cross = new Vector2(-axis.y, axis.x) * (points == 6 ? .32f : .19f);
                            var tint = points == 7 ? Color.HSVToRGB(i / 7f, .65f, 1f) : accent;
                            Quad(center + axis * .2f, center + axis * .58f - cross, center + axis, center + axis * .58f + cross, shine, tint);
                        }
                        break;
                }
            }
        }
    }
}
