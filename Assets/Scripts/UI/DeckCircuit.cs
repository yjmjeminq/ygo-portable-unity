using UnityEngine;
using UnityEngine.UI;

namespace YGOPortable.UI
{
    // Drawn once per layout change. No extra textures, per-frame updates or hit targets.
    [ExecuteAlways, RequireComponent(typeof(CanvasRenderer))]
    internal sealed class DeckCircuit : MaskableGraphic
    {
        internal static void Add(RectTransform area)
        {
            var circuit = area.gameObject.AddComponent<DeckCircuit>();
            circuit.raycastTarget = false;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            var origin = rect.center;
            float radius = Mathf.Min(rect.width, rect.height) * .49f;
            if (radius <= 0f) return;
            Vector2 Ray(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
            void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint, Color32 end)
            {
                int i = mesh.currentVertCount;
                mesh.AddVert(a, tint, Vector2.zero);
                mesh.AddVert(b, tint, Vector2.zero);
                mesh.AddVert(c, end, Vector2.zero);
                mesh.AddVert(d, end, Vector2.zero);
                mesh.AddTriangle(i, i + 1, i + 2);
                mesh.AddTriangle(i, i + 2, i + 3);
            }
            void Line(Vector2 a, Vector2 b, float width, Color32 ink)
            {
                var normal = Vector2.Perpendicular(b - a).normalized * (width * .5f);
                Quad(a - normal, a + normal, b + normal, b - normal, ink, ink);
            }
            var mint = new Color32(82, 239, 222, 158);
            var blue = new Color32(95, 199, 255, 61);
            var glow = new Color32(15, 162, 216, 142);
            var clear = new Color32(20, 111, 186, 0);
            for (int i = 0; i < 120; i++)
            {
                var a = Ray(i * 3);
                var b = Ray((i + 1) * 3);
                var span = new Vector2(rect.width, rect.height) * .5f;
                Quad(origin, origin, origin + b * span, origin + a * span, glow, clear);
                Line(origin + a * (.79f * radius), origin + b * (.79f * radius), 1f, blue);
                if (i % 30 < 25) Line(origin + a * (.91f * radius), origin + b * (.91f * radius), 2f,
                    i % 30 < 4 ? mint : blue);
                bool major = i % 10 == 0;
                Line(origin + a * (.94f * radius), origin + a * ((major ? 1f : .96f) * radius), 1f, major ? mint : blue);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                var step = Vector2.right * side;
                var edge = origin + step * rect.width * .49f;
                for (int i = -2; i <= 2; i++)
                {
                    var delta = Vector2.up * (radius * i * .13f);
                    var corner = origin + step * (radius * (1.14f - Mathf.Abs(i) * .04f)) + delta;
                    Line(edge + delta, corner, 1f, blue);
                    Line(corner, corner - step * radius * .14f + Vector2.up * radius * .14f, 1f, blue);
                }
                for (int i = 0; i < 3; i++)
                {
                    var x = edge - step * (radius * .05f * (i + 1));
                    Line(x - Vector2.up * 5f, x + Vector2.up * 5f - step * 5f, 4f, mint);
                }
            }
        }
    }
}
