using UnityEngine;
using UnityEngine.UI;

namespace YGOPortable.UI
{
    internal sealed class SummonBanner : RawImage
    {
        internal Color Light;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            Vector2 P(float x, float y) => new Vector2(rect.xMin + x, rect.yMin + y);
            void Strip(float left, float right, float bottom, float top, float slope, Color a, Color b)
            {
                int i = mesh.currentVertCount;
                mesh.AddVert(P(left, bottom), a, Vector2.zero);
                mesh.AddVert(P(left + slope, top), a, Vector2.zero);
                mesh.AddVert(P(right + slope, top), b, Vector2.zero);
                mesh.AddVert(P(right, bottom), b, Vector2.zero);
                mesh.AddTriangle(i, i + 1, i + 2);
                mesh.AddTriangle(i, i + 2, i + 3);
            }

            float w = rect.width, h = rect.height;
            float k = h * .21f;
            Color ink = new Color(.014f, .023f, .051f, .97f);
            Color edge = Color.Lerp(ink, Light, .32f);
            Color glint = Color.Lerp(Light, Color.white, .53f);
            Strip(0f, w-k, 0f, h, k, edge, ink);
            Strip(5f, w-k-2f, 1f, h-1f, k, Color.Lerp(ink, Light, .09f), ink);
            Strip(0f, 4f, 0f, h, k, glint, Light);
            Strip(k, w*.52f, h-2f, h, 0f, glint, edge);
            Strip(w*.52f, w, h-2f, h, 0f, edge, Light);
            Strip(0f, w-k, 0f, 1.5f, 0f, Light, edge);
            Strip(w*.55f, w*.55f+1.5f, 7f, h-7f, k*.78f, edge, glint);
            Strip(w-k-4f, w-k, 0f, h, k, Light, glint);
        }
    }
}
