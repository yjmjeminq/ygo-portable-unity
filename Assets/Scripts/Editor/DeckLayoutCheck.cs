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
            CardArtLoader.Initialize(assets);
            DeckRepository.Load(assets, Path.Combine(root, "profiles", Guid.NewGuid().ToString("N")), seedDefaultDecks: false);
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
            try
            {
                Capture(root, false, 1600, 900);
                Capture(root, true, 1950, 900);
                Capture(root, false, 1280, 720);
                Capture(root, true, 1200, 900);
                DeckRepository.Load(assets, Path.Combine(root, "profiles", Guid.NewGuid().ToString("N")), seedDefaultDecks: false);
                Capture(root, false, 1600, 900);
            }
            finally { Object.DestroyImmediate(events.gameObject); }
            Debug.Log("[DECK LAYOUT] Rendered the picker and editor.");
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
