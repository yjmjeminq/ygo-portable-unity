using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YGOPortable.Core;
using YGOPortable.UI;
using Object = UnityEngine.Object;

namespace YGOPortable.Editor
{
    // Render the shipping menu hierarchy and exercise controls without loading player data.
    internal static class MenuStyleCheck
    {
        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Batch sessions only.");
            string folder = Environment.GetEnvironmentVariable("YGO_MENU_SHOTS") ??
                Path.Combine(Directory.GetCurrentDirectory(), "qa", "screenshots", "menu-controls");
            string save = Path.Combine(folder, "profile", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(save);
            CardDatabase.Load(Application.streamingAssetsPath);
            DeckRepository.Load(Application.streamingAssetsPath, save, false);
            CardArtLoader.Initialize(Application.streamingAssetsPath, save);
            CollectionProgress.Load(save);
            var starter = CollectionProgress.Starters.First(x => x.Name.Contains("상검"));
            if (!CollectionProgress.TryChooseStarter(starter.Id, out _, out string error))
                throw new InvalidOperationException(error);
            CollectionProgress.AllDeckCardsAvailable = true;
            var events = new GameObject("Review events", typeof(EventSystem)).GetComponent<EventSystem>();
            if (EventSystem.current == null)
                typeof(EventSystem).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(events, null);
            try
            {
                Capture(folder, 1600, 900, false);
                Capture(folder, 1766, 815, true);
                Capture(folder, 1200, 900, false);
                Capture(folder, 1280, 720, false);
            }
            finally
            {
                Object.DestroyImmediate(events.gameObject);
                CardArtLoader.Shutdown();
            }
            Debug.Log("[MENU STYLE] Four layouts rendered.");
        }

        private static void Capture(string folder, int width, int height, bool inset)
        {
            var canvas = new GameObject("Menu review", typeof(Canvas), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            var camera = new GameObject("Menu camera", typeof(Camera)).GetComponent<Camera>();
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                camera.enabled = false;
                camera.targetTexture = target;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << 31;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.scaleFactor = Mathf.Sqrt(width * height / (1600f * 900f));
                var safe = inset ? new Rect(110, 41, 1546, 774) : new Rect(0, 0, width, height);
                var app = canvas.gameObject.AddComponent<GameAppController>();
                var menu = new TitleAndMenuUI(app, canvas.transform, inset);
                menu.MenuRoot.SetActive(false);
                menu.TitleRoot.SetActive(true);
                if (width == 1600)
                {
                    var glyphs = new System.Collections.Generic.SortedSet<char>("가힣×◀▶★∀－ϝϜ");
                    foreach (var card in CardDatabase.AllCards)
                    {
                        glyphs.UnionWith(CardDatabase.GetName(card.code));
                        if (!string.IsNullOrEmpty(card.desc)) glyphs.UnionWith(card.desc);
                    }
                    glyphs.RemoveWhere(c => char.IsWhiteSpace(c) || char.IsControl(c));
                    string characters = new string(glyphs.ToArray());
                    foreach (var weight in new[] { "Medium", "SemiBold" })
                    {
                        var font = Resources.Load<Font>("StoryFonts/Pretendard-" + weight);
                        font.RequestCharactersInTexture(characters, 20, FontStyle.Normal);
                        string missing = new string(glyphs.Where(c =>
                            !font.GetCharacterInfo(c, out _, 20, FontStyle.Normal)).ToArray());
                        if (missing.Length != 0)
                            throw new InvalidOperationException($"{weight} missing glyphs [{missing}].");
                        Debug.Log($"[MENU STYLE] {weight} {glyphs.Count} glyphs across {CardDatabase.AllCards.Count} cards passed.");
                    }
                }
                Draw("title");
                menu.TitleRoot.SetActive(false);
                menu.MenuRoot.SetActive(true);
                menu.FocusMainMenu(AppScreen.Title);
                Draw("menu");
                var holder = menu.MenuRoot.transform.Find(inset ? "MobileSafeArea/Menu" : "Menu");
                var deck = holder.Find("DeckEditor/Button").GetComponent<Button>();
                var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                var motion = deck.GetComponent<MenuButtonMotion>();
                var text = deck.GetComponentInChildren<Text>().rectTransform;
                var surface = deck.GetComponent<ButtonSurfaceMotion>();
                ExecuteEvents.Execute(deck.gameObject, pointer, ExecuteEvents.pointerDownHandler);
                motion.Advance(.08f);
                Draw("pressed");
                if (text.localScale != Vector3.one || surface.Scale >= 1f)
                    throw new InvalidOperationException("Press must shrink the surface alone.");
                if (deck.image.overrideSprite != deck.spriteState.pressedSprite ||
                    deck.image.overrideSprite == deck.image.sprite)
                    throw new InvalidOperationException("Deck press is not distinct.");
                ExecuteEvents.Execute(deck.gameObject, pointer, ExecuteEvents.pointerUpHandler);
                motion.Advance(.2f);
                Draw("focused");
                if (text.localScale != Vector3.one || surface.Scale <= 1f)
                    throw new InvalidOperationException("Focus must enlarge the surface alone.");
                if (deck.image.overrideSprite != deck.spriteState.selectedSprite ||
                    deck.image.overrideSprite == deck.spriteState.pressedSprite)
                    throw new InvalidOperationException("Deck focus is indistinguishable from a press.");
                var settings = holder.Find("Settings/Button").GetComponent<Button>();
                settings.onClick.Invoke();
                Draw("settings");
                var close = menu.SettingsRoot.transform.Find("SettingsWin/Close/BtnClose").GetComponent<Button>();
                if (!close.GetComponent<MenuButtonMotion>().HandlesFocusFrame ||
                    close.image.overrideSprite != close.spriteState.selectedSprite)
                    throw new InvalidOperationException("Settings focus did not follow the close button.");
                var mute = menu.SettingsRoot.transform.Find("SettingsWin/SfxRow/BtnMute/B").GetComponent<Button>();
                var volume = menu.SettingsRoot.transform.Find("SettingsWin/SfxRow/Value/L").GetComponent<Text>();
                float original = DuelAudio.SfxVolume;
                DuelAudio.SfxVolume = .43f;
                mute.onClick.Invoke();
                if (DuelAudio.SfxVolume != 0 || volume.text != "음소거")
                    throw new InvalidOperationException("Mute did not update.");
                mute.onClick.Invoke();
                if (DuelAudio.SfxVolume != .43f || volume.text != "43%")
                    throw new InvalidOperationException("Unmute did not restore volume.");
                DuelAudio.SfxVolume = original;
                menu.CloseSettings();
                if (EventSystem.current.currentSelectedGameObject != settings.gameObject)
                    throw new InvalidOperationException("Settings lost focus.");
                menu.MenuRoot.SetActive(false);
                var ui = new OpponentSelectUI(canvas.transform, () => { }, (_, _, _, _) => { }, inset);
                ui.Open();
                if (ui.CancelSearch()) throw new InvalidOperationException("Inactive search swallowed Esc.");
                ui.SearchInput.ProcessEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.Escape });
                ui.SearchInput.onEndEdit.Invoke(ui.SearchInput.text);
                if (ui.SearchInput.isFocused || !ui.CancelSearch())
                    throw new InvalidOperationException("Search cancellation also closed the opponent list.");
                Draw("opponents");
                ui.Root.transform.Find("OpponentBrowser/CharGridPanel/GridArea/CharSlot_0_0")
                    .GetComponent<Button>().onClick.Invoke();
                Draw("setup");
                var start = ui.Root.transform.Find("DuelSetup/StartDuelBtn/B").GetComponent<Button>();
                if (!start.IsInteractable()) throw new InvalidOperationException("Cannot enter match.");
                start.onClick.Invoke();
                Draw("toss");
                var toss = ui.TurnOrderRoot.transform.Find(inset ? "MobileSafeArea/TurnOrder" : "TurnOrder");
                toss.Find("Cancel/B").GetComponent<Button>().onClick.Invoke();
                if (!ui.IsDeckSetupOpen || ui.TurnOrderRoot.activeSelf || !start.IsInteractable())
                    throw new InvalidOperationException("Cancel did not restore setup.");

                void Draw(string name)
                {
                    foreach (var node in canvas.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 31;
                    if (inset)
                        foreach (var part in canvas.GetComponentsInChildren<MobileSafeArea>())
                            part.Reflow(safe, new Vector2Int(width, height));
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    var corners = new Vector3[4];
                    float minHeight = float.MaxValue;
                    string smallest = "";
                    foreach (var button in canvas.GetComponentsInChildren<Button>())
                    {
                        if (!button.IsInteractable() || button.GetComponentInParent<ScrollRect>() != null) continue;
                        button.GetComponent<RectTransform>().GetWorldCorners(corners);
                        var min = camera.WorldToScreenPoint(corners[0]);
                        var max = camera.WorldToScreenPoint(corners[2]);
                        if (min.x < safe.xMin - 1 || min.y < safe.yMin - 1 ||
                            max.x > safe.xMax + 1 || max.y > safe.yMax + 1)
                            throw new InvalidOperationException($"{name}/{button.transform.parent.name} exceeds safe area.");
                        if (max.y - min.y < minHeight)
                        {
                            minHeight = max.y - min.y;
                            smallest = button.transform.parent.name;
                        }
                    }
                    if (inset && minHeight < 85f)
                        throw new InvalidOperationException($"{name}/{smallest} is too small at {minHeight:F1}px.");
                    Debug.Log($"[MENU STYLE] {name}@{width} minHeight={minHeight:F1}px {smallest}");
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    pixels.Apply();
                    File.WriteAllBytes(Path.Combine(folder, name + "-" + width + ".png"), pixels.EncodeToPNG());
                }
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(pixels);
                Object.DestroyImmediate(canvas.gameObject);
                Object.DestroyImmediate(camera.gameObject);
            }
        }
    }
}
