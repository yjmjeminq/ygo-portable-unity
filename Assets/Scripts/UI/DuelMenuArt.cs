using UnityEngine;
using UnityEngine.UI;

namespace YGOPortable.UI
{
    // Geometry only. One UI mesh, built when its rectangle changes, with no input or per-frame callbacks.
    [ExecuteAlways, RequireComponent(typeof(CanvasRenderer))]
    internal sealed class DuelMenuArt : MaskableGraphic
    {
        internal enum Motif { Orbit, Cards, Duel, Deck, Settings, Back, Next }
        private Motif _motif;
        private Vector2 _center, _right, _up;
        private float _pixel;

        internal static DuelMenuArt Add(RectTransform holder, Motif motif, Color tint)
        {
            var art = holder.gameObject.AddComponent < DuelMenuArt>();
            art.raycastTarget = false;
            art._motif = motif;
            art.color = tint;
            art.SetVerticesDirty();
            return art;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r = GetPixelAdjustedRect();
            float side = Mathf.Min(r.width, r.height);
            if (side <= 0f) return;
            if (_motif is Motif.Cards or Motif.Orbit)
            {
                Frame(r.center, side / 800f, 0f);
                Orbit(mesh);
                if (_motif == Motif.Cards)
                {
                    Frame(r.center + side * new Vector2(-.168f, .055f), side / 965f, 23f);
                    Card(mesh, false);
                    Frame(r.center + side * new Vector2(.17f, .013f), side / 945f, -25f);
                    Card(mesh, false);
                    Frame(r.center + side * new Vector2(-.018f, -.016f), side / 790f, -5f);
                    Card(mesh, true);
                }
                return;
            }

            Frame(r.center, side / 40f, 0f);
            Color32 ink = color;
            switch (_motif)
            {
                case Motif.Duel:
                    Stroke(mesh, new(-10, -10), new(-16, -8), 2, ink);
                    Stroke(mesh, new(-16, -8), new(-9, 14), 2, ink);
                    Stroke(mesh, new(-9, 14), new(-2, 12), 2, ink);
                    Quad(mesh, new(-6, -13), new(-6, 10), new(11, 10), new(11, -13), ink, true);
                    Diamond(mesh, new(2.5f, -1), 4, 6, ink);
                    break;
                case Motif.Deck:
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 6 - i * 6;
                        Stroke(mesh, new(-16, y), new(0, y - 7), 2.3f, ink);
                        Stroke(mesh, new(0, y - 7), new(16, y), 2.3f, ink);
                    }
                    Stroke(mesh, new(-16, 6), new(0, 13), 2.3f, ink);
                    Stroke(mesh, new(0, 13), new(16, 6), 2.3f, ink);
                    break;
                case Motif.Settings:
                    for (int i = -1; i <= 1; i++)
                    {
                        float y = i * 10, x = i == 0 ? 6 : -6;
                        Stroke(mesh, new(-15, y), new(15, y), 2, ink);
                        Rect(mesh, x - 3f, y - 3f, x + 3f, y + 3f, ink, ink);
                    }
                    break;
                case Motif.Back:
                    Stroke(mesh, new(-14, 2), new(7, 2), 2.4f, ink);
                    Stroke(mesh, new(-5, 11), new(-14, 2), 2.4f, ink);
                    Stroke(mesh, new(-14, 2), new(-5, -7), 2.4f, ink);
                    Stroke(mesh, new(7, 2), new(13, -4), 2.4f, ink);
                    Stroke(mesh, new(13, -4), new(13, -11), 2.4f, ink);
                    break;
                case Motif.Next:
                    Stroke(mesh, new(-6, 12), new(6, 0), 3.3f, ink);
                    Stroke(mesh, new(6, 0), new(-6, -12), 3.3f, ink);
                    break;
            }
        }

        private void Frame(Vector2 center, float scale, float degrees)
        {
            _center = center;
            _pixel = 1f / Mathf.Max(.001f, scale * canvas.scaleFactor);
            _right = Polar(scale, degrees);
            _up = new(-_right.y, _right.x);
        }

        private static Vector2 Polar(float radius, float degrees) =>
            new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad)) * radius;

        private void Vertex(VertexHelper mesh, Vector2 p, Color32 tint) =>
            mesh.AddVert(_center + _right * p.x + _up * p.y, tint, Vector2.zero);

        private void Quad(VertexHelper m, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 ink, bool border = false)
        {
            if (border)
            {
                Stroke(m, a, b, 2, ink);
                Stroke(m, b, c, 2, ink);
                Stroke(m, c, d, 2, ink);
                Stroke(m, d, a, 2, ink);
                return;
            }
            int n = m.currentVertCount;
            Vertex(m, a, ink); Vertex(m, b, ink); Vertex(m, c, ink); Vertex(m, d, ink);
            m.AddTriangle(n, n + 1, n + 2);
            m.AddTriangle(n + 2, n + 3, n);
        }

        private void Rect(VertexHelper m, float x, float y, float right, float top, Color32 bottom, Color32 upper)
        {
            int n = m.currentVertCount;
            Vertex(m, new(x, y), bottom);
            Vertex(m, new(x, top), upper);
            Vertex(m, new(right, top), upper);
            Vertex(m, new(right, y), bottom);
            m.AddTriangle(n, n + 1, n + 2);
            m.AddTriangle(n + 2, n + 3, n);

            // Fade the rotated card edges over one screen pixel, including on non-MSAA canvases.
            bottom.a = upper.a = 0;
            Vertex(m, new(x - _pixel, y - _pixel), bottom);
            Vertex(m, new(x - _pixel, top + _pixel), upper);
            Vertex(m, new(right + _pixel, top + _pixel), upper);
            Vertex(m, new(right + _pixel, y - _pixel), bottom);
            for (int i = 0; i < 4; ++i)
            {
                int a = n + i, b = n + (i + 1) % 4;
                m.AddTriangle(a, a + 4, b);
                m.AddTriangle(b, a + 4, b + 4);
            }
        }

        private void Stroke(VertexHelper m, Vector2 a, Vector2 b, float width, Color32 tint)
        {
            var normal = Vector2.Perpendicular((b - a).normalized);
            float radius = Mathf.Max(0f, (width - _pixel) * .5f);
            var inner = normal * radius;
            var outer = normal * (radius + _pixel);
            if (width < _pixel) tint.a = (byte)(tint.a * width / _pixel);
            Color32 clear = tint;
            clear.a = 0;
            int n = m.currentVertCount;
            Vertex(m, a - outer, clear);
            Vertex(m, b - outer, clear);
            Vertex(m, a - inner, tint);
            Vertex(m, b - inner, tint);
            Vertex(m, a + inner, tint);
            Vertex(m, b + inner, tint);
            Vertex(m, a + outer, clear);
            Vertex(m, b + outer, clear);
            for (int i = n; i < n + 6; i += 2)
            {
                m.AddTriangle(i, i + 2, i + 1);
                m.AddTriangle(i + 1, i + 2, i + 3);
            }
        }

        private void Diamond(VertexHelper m, Vector2 p, float x, float y, Color32 tint, bool border = false) =>
            Quad(m, p + new Vector2(-x, 0), p + new Vector2(0, y), p + new Vector2(x, 0), p - new Vector2(0, y), tint, border);

        private void Arc(VertexHelper m, float radius, float start, float end, float weight, Color32 tint)
        {
            int segments = Mathf.CeilToInt((end - start) / 4f);
            var a = Polar(radius, start);
            for (int j = 1; j <= segments; j++)
            {
                var b = Polar(radius, Mathf.Lerp(start, end, (float)j / segments));
                Stroke(m, a, b, weight, tint);
                a = b;
            }
        }

        private void Glow(VertexHelper m, float radius, Color32 tint)
        {
            int n = m.currentVertCount;
            Vertex(m, Vector2.zero, tint);
            tint.a = 0;
            for (int j = 0; j <= 64; j++)
            {
                Vertex(m, Polar(radius, j * 360f / 64f), tint);
                if (j > 0) m.AddTriangle(n, n + j, n + j + 1);
            }
        }

        private void Orbit(VertexHelper m)
        {
            Glow(m, 510, new(24, 148, 192, 136));
            Color32 edge = new(82, 207, 223, 93);
            Arc(m, 348, 0, 360, 1.2f, edge);
            Arc(m, 282, 0, 360, 1f, edge);
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30;
                Arc(m, 326, a + 3, a + 24, 3, new(78, 215, 239, (byte)(i % 3 == 0 ? 139 : 58)));
                Diamond(m, Polar(348, a), i % 3 == 0 ? 5 : 3, i % 3 == 0 ? 8 : 4, new(170, 247, 255, 177));
            }
            for (int i = 0; i < 120; i++)
            {
                float a = i * 3;
                Stroke(m, Polar(299, a), Polar(i % 5 == 0 ? 315 : 305, a), 1.6f, edge);
                Vector2 p = Polar(345 + (i * 131 % 106), i * 137.5f);
                Diamond(m, p, i % 4 == 0 ? 2 : 1, i % 4 == 0 ? 4 : 1, new(115, 230, 244, (byte)(38 + i % 7 * 18)));
            }
        }

        private void Card(VertexHelper m, bool front)
        {
            Color32 bright = front ? new(255, 221, 148, 255) : new(93, 196, 218, 255);
            Color32 shade = front ? new(158, 108, 47, 255) : new(44, 102, 136, 255);
            Color32 deep = new(4, 14, 33, 255), ink = new(12, 37, 66, 255);
            Color32 line = front ? new(246, 191, 114, 110) : new(98, 212, 231, 100);
            Rect(m, -177, -251, 177, 237, new(0, 4, 12, 98), new(0, 4, 12, 40));
            Rect(m, -168, -239, 168, 239, shade, bright);
            Rect(m, -165, -236, 165, 236, deep, ink);
            Rect(m, -155, -226, 155, 226, bright, shade);
            Rect(m, -153, -224, 153, 224, deep, new(11, 45, 72, 255));
            Glow(m, 150, new(31, 150, 174, 110));
            Diamond(m, Vector2.zero, 144, 208, line, true);
            Diamond(m, Vector2.zero, 135, 193, line, true);
            for (int j = 0; j < 4; j++)
            {
                float x = j < 2 ? -1 : 1, y = j % 2 == 0 ? -1 : 1;
                Stroke(m, new(x * 147, y * 127), new(x * 147, y * 216), 2, bright);
                Stroke(m, new(x * 147, y * 216), new(x * 60, y * 216), 2, bright);
                Stroke(m, new(x * 147, y * 130), new(x * 65, y * 216), 2, shade);
                Stroke(m, new(x * 147, y * 80), new(x * 24, y * 216), 1.5f, line);
                Diamond(m, new(x * 127, y * 191), 8, 14, bright);
                Diamond(m, new(x * 127, y * 191), 4, 8, ink);
            }
            Arc(m, 108, 0, 360, 2, line);
            Arc(m, 81, 0, 360, 1.7f, bright);
            for (int i = 0; i < 48; i++)
            {
                float a = 7.5f * i;
                Stroke(m, Polar(89, a), Polar(i % 3 == 0 ? 104 : 96, a), 2f, line);
            }
            for (int i = 0; i < 8; i++)
            {
                float a = 45f * i;
                Vector2 tip = Polar(i % 2 != 0 ? 76 : i % 4 == 0 ? 117 : 175, a);
                Vector2 basePoint = Polar(28, a);
                Vector2 upper = Polar(45, a + 22.5f), lower = Polar(45, a - 22.5f);
                int n = m.currentVertCount;
                Vertex(m, basePoint, bright);
                Vertex(m, upper, bright);
                Vertex(m, tip, bright);
                Vertex(m, basePoint, shade);
                Vertex(m, tip, shade);
                Vertex(m, lower, shade);
                m.AddTriangle(n, n + 1, n + 2);
                m.AddTriangle(n + 3, n + 4, n + 5);
                Stroke(m, upper, tip, _pixel, bright);
                Stroke(m, lower, tip, _pixel, shade);
            }
            Diamond(m, Vector2.zero, 34, 48, deep);
            Diamond(m, Vector2.zero, 24, 36, bright, true);
            Diamond(m, Vector2.zero, 14, 25, new(148, 253, 252, 255));
        }
    }
}
