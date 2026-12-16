using UnityEngine;
using UnityEngine.UI;

namespace YGOPortable.UI
{
    internal static class DuelUiChrome
    {
        private static readonly Color32 Ink = new(13, 21, 30, 248);
        private static readonly Color32 Glass = new(31, 48, 60, 244);
        private static readonly Color32 Edge = new(71, 103, 116, 255);
        private static Sprite _backdrop, _panel, _header, _control, _focus, _primary, _primaryFocus,
            _down, _primaryDown, _disabled, _confirm, _confirmFocus, _confirmDown, _confirmDisabled;

        internal static Sprite Backdrop => _backdrop ??= DrawBackdrop();
        internal static Sprite Panel => _panel ??= DrawPlate("Menu panel", new Color32(21, 38, 58, 251), Ink, Edge);
        internal static Sprite Header => _header ??= DrawPlate("Menu header", new Color32(34, 63, 86, 255), Glass, Edge);
        internal static Sprite Control => _control ??= Key("Command", 0x1c334c, 0x122437, 0x45627e);
        internal static Sprite Focus => _focus ??= Key("Focused command", 0x21536b, 0x12364c, 0x69e5e4, marked: true);
        internal static Sprite Primary => _primary ??= Key("Primary command", 0x694a25, 0x39291d, 0xf7bd5d, marked: true);
        private static Sprite PrimaryFocus => _primaryFocus ??= Key("Focused primary", 0x88632e, 0x493219, 0xffdf91, marked: true);
        private static Sprite Disabled => _disabled ??= Key("Unavailable", 0x192637, 0x131e2b, 0x2b4053);
        private static Sprite Down => _down ??= Key("Held", 0x092235, 0x105069, 0x72f4ff, pressed: true);
        private static Sprite PrimaryDown => _primaryDown ??= Key("Held primary", 0x342416, 0x67401a, 0xffce67, pressed: true);

        internal static void ApplyControl(Selectable control, Image image, bool primary = false)
        {
            SetStates(control, image, primary ? Primary : Control, primary ? PrimaryFocus : Focus,
                primary ? PrimaryDown : Down, Disabled);
        }

        // These controls already draw a focus frame in the same mesh as their pressed surface.
        internal static void AnimateMenuButton(Button button)
        {
            var label = button.GetComponentInChildren<Text>(true);
            MenuButtonMotion.Attach(button, label.rectTransform, label.color, underline: false, surface: button.image);
            button.GetComponent<MenuButtonMotion>().HandlesFocusFrame = true;
        }

        internal static void ApplyConfirm(Button button)
        {
            _confirm ??= Key("Save", 0x72fbe1, 0x2cdbbe, 0xbafff5);
            _confirmFocus ??= Key("Focused save", 0xc3fff8, 0x51f4dc, 0xffffff);
            _confirmDown ??= Key("Held save", 0x29b6ac, 0x6aead5, 0x9ffff4, pressed: true);
            // Dark text needs its own disabled surface.
            _confirmDisabled ??= Key("Unavailable save", 0x8298a5, 0x6d8797, 0x96aebb);
            SetStates(button, button.image, _confirm, _confirmFocus, _confirmDown, _confirmDisabled);
        }

        private static void SetStates(Selectable control, Image image, Sprite idle, Sprite focus, Sprite held, Sprite disabled)
        {
            image.type = Image.Type.Sliced;
            image.sprite = idle;
            control.transition = Selectable.Transition.SpriteSwap;
            control.spriteState = new SpriteState
            {
                highlightedSprite = focus, selectedSprite = focus, pressedSprite = held, disabledSprite = disabled
            };
        }

        // Shared nine-slices. Preserve the clipped tips and the short top bevel at every aspect ratio.
        private static Sprite Key(string name, int top, int bottom, int rim, bool marked = false, bool pressed = false)
        {
            const int w = 64, h = 48;
            Color Tint(int value) => new Color32((byte)(value >> 16), (byte)(value >> 8), (byte)value, 255);
            Color light = Tint(top), dark = Tint(bottom), line = Tint(rim);
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int right = w - 1 - x, up = h - 1 - y;
                int horizontal = Mathf.Min(x, right), vertical = Mathf.Min(y, up);
                int tip = Mathf.Min(x + up, right + y) - 8;
                int distance = Mathf.Min(Mathf.Min(horizontal, vertical), tip);
                if (distance < 0) continue;
                var fill = Color.Lerp(dark, light, y / (h - 1f));
                if (distance == 0) fill = line;
                else if (distance == 1) fill = Color.Lerp(fill, pressed ? Color.black : line, pressed ? .55f : .14f);
                if (marked && x <= 3 && y > 3 && tip > 2) fill = line;
                if (pressed && (distance == 2 || distance == 3)) fill = Color.Lerp(fill, Color.black, .22f);
                pixels[y * w + x] = fill;
            }
            return CreateSprite(name, w, h, pixels, new Vector4(13, 12, 13, 12));
        }

        internal static Sprite DrawPlate(string name, Color top, Color bottom, Color edge)
        {
            const int size = 40;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                Color fill = Color.Lerp(bottom, top, y / (size - 1f));
                for (int x = 0; x < size; x++)
                {
                    int nearestX = Mathf.Min(x, size - 1 - x);
                    int nearestY = Mathf.Min(y, size - 1 - y);
                    int corner = nearestX + nearestY;
                    if (corner < 3) continue;
                    pixels[y * size + x] = nearestX == 0 || nearestY == 0 || corner == 3 ? edge : fill;
                }
            }
            return CreateSprite(name, size, size, pixels, Vector4.one * 5f);
        }

        private static Sprite DrawBackdrop()
        {
            const int width = 384, height = 216;
            var pixels = new Color32[width * height];
            var ink = new Color32(9, 14, 23, 255);
            var light = new Color32(45, 66, 78, 255);
            var plum = new Color32(45, 36, 58, 255);
            for (int y = 0; y < height; y++)
            {
                float v = y / (height - 1f);
                for (int x = 0; x < width; x++)
                {
                    float u = x / (width - 1f);
                    float glow = Mathf.Clamp01(1f - new Vector2((u - .32f) * 1.86f, (v - .97f) * 1.55f).sqrMagnitude);
                    float reflection = Mathf.Clamp01(1f - Mathf.Abs(u + v * .76f - .91f) * 2.4f);
                    Color color = Color.Lerp(ink, light, glow * glow * .69f);
                    pixels[y * width + x] = Color.Lerp(color, plum, reflection * reflection * .24f);
                }
            }
            return CreateSprite("Duel menu backdrop", width, height, pixels);
        }

        internal static Sprite CreateSprite(string name, int width, int height, Color32[] pixels, Vector4 border = default)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * .5f, 100f, 0,
                SpriteMeshType.FullRect, border);
        }
    }
}
