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
    internal static class DeckLayoutCheck
    {
        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use an isolated batch session.");
            string root = Environment.GetEnvironmentVariable("YGO_DECK_SHOTS") ??
                Path.Combine(Directory.GetCurrentDirectory(), "qa", "screenshots", "deck-editor");
            Directory.CreateDirectory(root);
            string assets = Application.streamingAssetsPath;
            CardDatabase.Load(assets);
            CardArtLoader.Initialize(assets, Path.Combine(root, "profiles", Guid.NewGuid().ToString("N")));
            CheckIllustrations();
            DeckRepository.Load(assets, Path.Combine(root, "profiles", Guid.NewGuid().ToString("N")), seedDefaultDecks: false);
            CollectionProgress.Load(Path.Combine(root, "profiles", Guid.NewGuid().ToString("N")));
            if (!CollectionProgress.TryChooseStarter(CollectionProgress.Starters.First(x => x.Name.Contains("상검")).Id,
                out _, out string error)) throw new InvalidOperationException(error);
            CollectionProgress.AllDeckCardsAvailable = true;
            var events = new GameObject("Deck input", typeof(EventSystem)).GetComponent<EventSystem>();
            if (EventSystem.current == null)
                typeof(EventSystem).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(events, null);
            void Add(int id, string name) =>
                DeckRepository.ClonePresetToUserDeck(DeckRepository.PresetDecks.First(x => x.id == id), name);
            Add(50162, "레드 데몬즈");
            Add(51199, "엘리멘틀 히어로");
            Add(51812, "코드 토커");
            Add(50013, "블랙 로즈 드래곤");
            Add(50359, "스타더스트 싱크론");
            DeckRepository.ClonePresetToUserDeck(OpponentDeckLevels.GetFreeDuelDecks(143)
                .First(recipe => recipe.id == 51431), "파이어월 · 프리 듀얼");
            DeckRepository.ClonePresetToUserDeck(OpponentDeckLevels.GetFreeDuelDecks(16)
                .First(recipe => recipe.id == 50160), "레조네이터 · 프리 듀얼");
            try
            {
                Capture(root, false, 1600, 900);
                Capture(root, true, 1950, 900);
                Capture(root, true, 1766, 815);
                Capture(root, false, 1280, 720);
                Capture(root, true, 1200, 900);
                DeckRepository.Load(assets, Path.Combine(root, "profiles", Guid.NewGuid().ToString("N")), seedDefaultDecks: false);
                Capture(root, false, 1600, 900);
            }
            finally { Object.DestroyImmediate(events.gameObject); }
            Debug.Log("[DECK LAYOUT] Rendered the picker and editor.");
        }

        private static void CheckIllustrations()
        {
            int tokens = 0, cards = 0;
            var sprites = new System.Collections.Generic.HashSet<Sprite>();
            var tokenArt = new System.Collections.Generic.HashSet<Sprite>();
            foreach (var info in CardDatabase.AllCards)
            {
                if (CardArtLoader.HasIndexedArtwork(info.code)) continue;
                var art = CardArtLoader.GetArtSprite(info.code);
                bool token = (info.type & YgoConstants.TYPE_TOKEN) != 0;
                if (art == null || art == CardArtLoader.GetFallbackArt() || art != LocalCardIllustrations.Get(info.code) ||
                    token != LocalCardIllustrations.IsToken(art) || art.rect.width > art.texture.width / 3f)
                    throw new InvalidOperationException($"Missing or invalid local illustration for {info.code} ({info.name}).");
                if (token)
                {
                    tokens++;
                    if (info.code is not (9995767 or 10000110 or 10000120) &&
                        (LocalCardIllustrations.IsSharedToken(art) || !tokenArt.Add(art)))
                        throw new InvalidOperationException($"Token {info.code} did not receive an individual illustration.");
                }
                else { cards++; sprites.Add(art); }
            }
            if (CardArtLoader.GetArtSprite(0) != CardArtLoader.GetCardBackSprite() ||
                CardArtLoader.GetArtSprite(uint.MaxValue) != CardArtLoader.GetFallbackArt())
                throw new InvalidOperationException("A hidden or unknown card was assigned a local illustration.");
            Debug.Log($"[DECK LAYOUT] Local art for {cards} IDs ({sprites.Count} distinct images) and {tokens} token IDs ({tokenArt.Count} individual token illustrations).");
        }

        private static void Capture(string root, bool mobile, int width, int height)
        {
            var canvas = new GameObject("Review", typeof(Canvas), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            var camera = new GameObject("Deck camera", typeof(Camera)).GetComponent<Camera>();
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
                canvas.gameObject.layer = 31;
                var editor = new DeckEditorUI(null, canvas.transform, mobile);
                if (width == 1766)
                {
                    editor.Root.GetComponentInChildren<MobileSafeArea>(true).Reflow(new Rect(110, 41, 1546, 774),
                        new Vector2Int(width, height));
                    Canvas.ForceUpdateCanvases();
                }
                editor.Open();
                bool empty = DeckRepository.UserDecks.Count == 0;
                Draw(empty ? "no-decks" : "library");
                if (empty)
                {
                    editor.OpenFeaturedDeck();
                    Draw("new-deck");
                    editor.Close();
                    return;
                }
                editor.OpenFeaturedDeck();
                typeof(DeckEditorUI).GetMethod("InspectCard", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(editor, new object[] { 9753964u });
                Draw("editor");
                var advice = editor.Root.GetComponentsInChildren<Button>(true)
                    .Single(button => button.name == "Readiness");
                advice.onClick.Invoke();
                Draw("advice-pair");
                var window = editor.Root.GetComponentsInChildren<RectTransform>(true)
                    .Single(node => node.name == "DeckAdvice").Find("Window");
                window.Find("Close/Button").GetComponent<Button>().onClick.Invoke();
                if (mobile && width >= 1750)
                {
                    const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                    void Call(string method, params object[] values) =>
                        typeof(DeckEditorUI).GetMethod(method, flags).Invoke(editor, values);
                    T Member<T>(string name) => (T)typeof(DeckEditorUI).GetField(name, flags).GetValue(editor);
                    if (width == 1766)
                    {
                        Call("OpenExpandedDeckCard", 46985799u);
                        Call("UpdateExpandedDeckCard", .4f);
                        Draw("local-rose");
                        Member<Button>("_expandedDeckClose").onClick.Invoke();
                    }
                    var details = Member<RectTransform>("_expandedDeckPanel");
                    var slots = Member<RectTransform>("_extraDeckSlotGrid");
                    var tile = slots.GetComponentsInChildren<CardDragTrigger>().First(trigger =>
                        trigger.CardCodeGetter?.Invoke() == 70902743u || trigger.CardCodeGetter?.Invoke() == 9753964u);
                    var touch = new PointerEventData(EventSystem.current) { pointerId = 0 };
                    tile.OnPointerDown(touch);
                    tile.OnPointerUp(touch);
                    tile.OnPointerClick(touch);
                    Call("UpdateExpandedDeckCard", .4f);
                    Draw("phone-card");
                    details.Find("Related/Button").GetComponent<Button>().onClick.Invoke();
                    Draw("phone-related");
                    var tabs = Member<RectTransform>("_relationBar");
                    var pool = Member<System.Collections.Generic.List<(RectTransform rt, CompositeCardView card, Text count, CardDragTrigger trigger)>>("_trunkPool");
                    void TapResult(int i)
                    {
                        var tap = pool[i].trigger;
                        tap.OnPointerDown(touch);
                        tap.OnPointerUp(touch);
                        tap.OnPointerClick(touch);
                        Call("UpdateExpandedDeckCard", .4f);
                    }
                    TapResult(1);
                    Draw("phone-reason");
                    var swipe = details.Find("Artwork/Swipe").GetComponent<DeckCardSwipe>();
                    var pointer = new PointerEventData(EventSystem.current)
                        { pointerId = 0, pressPosition = new Vector2(550f, 350f), position = new Vector2(250f, 352f) };
                    swipe.OnEndDrag(pointer);
                    if (Member<uint>("_expandedDeckCode") != pool[2].card.CurrentCode)
                        throw new InvalidOperationException("Swiping did not advance the selected result.");
                    Draw("phone-next");
                    Member<Button>("_expandedDeckClose").onClick.Invoke();
                    tabs.Find("Partners/Button").GetComponent<Button>().onClick.Invoke();
                    Member<Button>("_quickEditButton").onClick.Invoke();
                    TapResult(0);
                    Draw("phone-partners");
                    foreach (uint code in new uint[] { 46986414, 89631139, 70902743, 44508094, 56733747, 9674034, 41721210, 74665150, 213326, 2347477, 63060238 })
                    {
                        var clock = System.Diagnostics.Stopwatch.StartNew();
                        Call("FilterRelatedCards", code);
                        var found = Member<System.Collections.Generic.List<CardInfo>>("_trunkResults");
                        Debug.Log($"[RELATED SAMPLE] {CardDatabase.GetName(code)} {found.Count} ({clock.ElapsedMilliseconds}ms) " +
                            string.Join(", ", found.Take(10).Select(c => c.name)));
                    }
                    if (width == 1766)
                    {
                        var samples = Member<System.Collections.Generic.List<CardInfo>>("_trunkResults");
                        samples.Clear();
                        samples.AddRange(CardDatabase.AllCards.Where(c => !CardArtLoader.HasIndexedArtwork(c.code))
                            .OrderBy(c => (c.type & YgoConstants.TYPE_TOKEN) != 0));
                        Call("ResizeTrunkGrid", true);
                        Draw("local-grid");
                        var token = samples.FirstOrDefault(c => c.code == 58371672);
                        samples.RemoveAll(c => (c.type & YgoConstants.TYPE_TOKEN) == 0);
                        samples.Sort((a, b) => a.code.CompareTo(b.code));
                        Call("ResizeTrunkGrid", true);
                        Draw("individual-tokens");
                        if (token != null)
                        {
                            Call("OpenExpandedDeckCard", token.code);
                            Call("UpdateExpandedDeckCard", .4f);
                            Draw("local-token");
                        }
                    }
                }
                editor.Close();
                TestDeckEditing.OpenSavedDeck(editor, DeckRepository.UserDecks.FindIndex(d => d.name == "레조네이터 · 프리 듀얼"));
                advice.onClick.Invoke();
                Draw("advice");
                if (width == 1766)
                {
                    var next = window.Find("Next/Button").GetComponent<Button>();
                    if (!next.gameObject.activeInHierarchy)
                        throw new InvalidOperationException("Missing second Resonator route.");
                    next.onClick.Invoke();
                    Draw("advice-next");
                    window.Find("Close/Button").GetComponent<Button>().onClick.Invoke();
                    var edited = (UserDeck)typeof(DeckEditorUI).GetField("_workingDeck",
                        BindingFlags.Instance | BindingFlags.NonPublic).GetValue(editor);
                    var full = edited.extra;
                    edited.extra = full.Where(code => code != 66141736).ToList();
                    var side = edited.side;
                    edited.side = new System.Collections.Generic.List<uint> { 66141736 };
                    advice.onClick.Invoke();
                    Draw("advice-missing");
                    var inspect = window.Find("Opening/Inspect/Button").GetComponent<Button>();
                    if (!inspect.gameObject.activeInHierarchy) throw new InvalidOperationException("Missing advice card.");
                    inspect.onClick.Invoke();
                    typeof(DeckEditorUI).GetMethod("UpdateExpandedDeckCard", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(editor, new object[] { .4f });
                    Draw("advice-inspect");
                    ((Button)typeof(DeckEditorUI).GetField("_expandedDeckClose", BindingFlags.Instance | BindingFlags.NonPublic)
                        .GetValue(editor)).onClick.Invoke();
                    edited.extra = full;
                    edited.side = side;
                }
                window.Find("Close/Button").GetComponent<Button>().onClick.Invoke();
                editor.Close();

                TestDeckEditing.OpenSavedDeck(editor, DeckRepository.UserDecks.FindIndex(d => d.name == "파이어월 · 프리 듀얼"));
                advice.onClick.Invoke();
                if (!window.Find("Combo/Text").GetComponent<Text>().text.Contains("네오템피스트"))
                    throw new InvalidOperationException("Missing Firewall route in the saved deck.");
                Draw("advice-firewall");
                window.Find("Close/Button").GetComponent<Button>().onClick.Invoke();
                editor.Close();

                void Draw(string name)
                {
                    foreach (var child in canvas.GetComponentsInChildren<Transform>(true))
                        child.gameObject.layer = 31;
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    pixels.Apply();
                    File.WriteAllBytes(Path.Combine(root, name + "-" + width + ".png"), pixels.EncodeToPNG());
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
