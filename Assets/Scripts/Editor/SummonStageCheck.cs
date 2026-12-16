using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using YGOPortable.Core;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using YGOPortable.UI;
using Object = UnityEngine.Object;

namespace YGOPortable.Editor
{
    // Render the same UI pass used in matches at fixed phases, without advancing a duel.
    internal static class SummonStageCheck
    {
        private static readonly DuelEffectKind[] Methods =
        {
            DuelEffectKind.Fusion, DuelEffectKind.Synchro, DuelEffectKind.Xyz,
            DuelEffectKind.Link, DuelEffectKind.Ritual, DuelEffectKind.Pendulum
        };

        public static void Run()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Run from Edit Mode.");
            string root = Environment.GetEnvironmentVariable("YGO_SUMMON_SHOTS") ??
                Path.Combine(Directory.GetCurrentDirectory(), "qa", "screenshots", "summon-stages");
            bool sequence = Environment.GetEnvironmentVariable("YGO_SUMMON_SEQUENCE") == "1";
            string frames = Path.Combine(Directory.GetCurrentDirectory(), "qa", "recordings", "summon-stages");
            Directory.CreateDirectory(root);
            if (sequence) Directory.CreateDirectory(frames);
            var shader = Resources.Load<Shader>("SummonGate");
            if (shader == null || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("SummonGate requires a working graphics device and shader.");

            var canvas = new GameObject("Summon test", typeof(Canvas)).GetComponent<Canvas>();
            var camera = new GameObject("Summon camera", typeof(Camera)).GetComponent<Camera>();
            bool phone = Environment.GetEnvironmentVariable("YGO_SUMMON_PHONE") == "1";
            int width = phone ? 1766 : sequence ? 1280 : 960, height = phone ? 815 : sequence ? 720 : 540;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.018f,.022f,.044f);
                camera.cullingMask = 1 << 31;
                camera.enabled = false;
                canvas.gameObject.layer = 31;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                int frameIndex = 0;
                foreach (var kind in Methods)
                {
                    var stage = SummonStage.Create((RectTransform)canvas.transform, kind,
                        kind == DuelEffectKind.Synchro ? 3 : 2, 0x85, interactive: true);
                    if (stage == null) throw new InvalidOperationException("Missing summon stage for " + kind);
                    stage.gameObject.layer = 31;
                    void Draw(float phase)
                    {
                        stage.Pose(phase);
                        Canvas.ForceUpdateCanvases();
                        camera.Render();
                        RenderTexture.active = target;
                        pixels.ReadPixels(new Rect(0,0,width,height),0,0,false);
                        pixels.Apply(false);
                    }

                    Draw(0f);
                    byte[] start = pixels.EncodeToPNG();
                    Draw(.46f);
                    byte[] middle = pixels.EncodeToPNG();
                    File.WriteAllBytes(Path.Combine(root, kind + ".png"), middle);
                    Draw(.64f);
                    byte[] burst = pixels.EncodeToPNG();
                    Draw(1f);
                    if (!start.SequenceEqual(pixels.EncodeToPNG()) || start.SequenceEqual(middle) ||
                        middle.SequenceEqual(burst) || ShaderUtil.ShaderHasError(shader))
                        throw new InvalidOperationException("Incorrect fade or frozen shader for " + kind);
                    Draw(.46f);
                    if (!middle.SequenceEqual(pixels.EncodeToPNG()))
                        throw new InvalidOperationException("Gate depends on elapsed wall time for " + kind);
                    if (sequence)
                    {
                        for (int j = 0; j < 63; ++j)
                        {
                            float time = j / 30f;
                            float t = time < SummonStage.ChargeSeconds
                                ? SummonStage.Burst * time / SummonStage.ChargeSeconds
                                : Mathf.Lerp(SummonStage.Burst, 1, (time - SummonStage.ChargeSeconds) / 1.06f);
                            Draw(t);
                            File.WriteAllBytes(Path.Combine(frames, $"{frameIndex++:D4}.jpg"), pixels.EncodeToJPG(96));
                        }
                        SaveAudio(kind, frames);
                    }
                    var click = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                    stage.OnPointerDown(click);
                    if (!stage.Skipped) throw new InvalidOperationException("Cannot skip " + kind);
                    Object.DestroyImmediate(stage.gameObject);
                    Debug.Log($"[SUMMON] {kind} fade, motion, repeatability and skip passed.");
                }
                VerifyLandings(canvas, kind =>
                {
                    foreach (var node in canvas.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 31;
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0,0,width,height),0,0,false);
                    pixels.Apply(false);
                    File.WriteAllBytes(Path.Combine(root, kind + ".png"), pixels.EncodeToPNG());
                });
                if (SummonStage.Supports(DuelEffectKind.Summon) || SummonStage.Supports(DuelEffectKind.Token))
                    throw new InvalidOperationException("An ordinary summon opens the cinematic.");
                Debug.Log($"[SUMMON] All {Methods.Length} stages passed, {frameIndex} frames, {SystemInfo.graphicsDeviceType}.");
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(pixels);
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(canvas.gameObject);
            }
        }

        private static void VerifyLandings(Canvas canvas, Action<string> capture)
        {
            CardDatabase.Load(Application.streamingAssetsPath);
            CardArtLoader.Initialize(Application.streamingAssetsPath);
            var animator = CardAnimationManager.Ensure(canvas);
            var queue = (Queue<IEnumerator>)typeof(CardAnimationManager).GetField("_steps",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(animator);
            uint[] cards = { 23995346, 73580471, 84013237, 86066372, 39618799, 5148778 };
            var start = new CardPose(new Vector2(-348, -142), new Vector2(64, 95));
            var end = new CardPose(new Vector2(105, -78), new Vector2(76, 111));
            var tap = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            for (int i = 0; i < Methods.Length; i++)
            {
                var motion = Methods[i] == DuelEffectKind.Pendulum ? CardMotion.PendulumSummon : CardMotion.ExtraDeckSummon;
                int departed = 0, landed = 0;
                animator.QueueMove(new CardFlight(cards[i], start, end, true, false), motion, () => landed++,
                    onDepart: () => departed++);
                var step = queue.Dequeue();
                if (!step.MoveNext() || step.Current is not IEnumerator reveal ||
                    !reveal.MoveNext() || reveal.Current is not IEnumerator enter)
                    throw new InvalidOperationException("No reveal for " + Methods[i]);
                var gate = animator.GetComponentInChildren<SummonStage>();
                if (gate == null || gate.Method != Methods[i] || departed != 1 || landed != 0)
                    throw new InvalidOperationException("Wrong arrival or early handoff for " + Methods[i]);
                var sample = TestCardPresentation.SampleAnimation(enter);
                animator.Paused = true;
                sample(.4f);
                float frozen = gate.Progress;
                gate.OnPointerDown(tap);
                if (!enter.MoveNext() || gate.Skipped)
                    throw new InvalidOperationException("Paused gate advanced or accepted a tap.");
                sample(.4f);
                if (gate.Progress != frozen) throw new InvalidOperationException("Non-repeatable paused gate.");
                animator.Paused = false;
                sample(.9f);
                gate.OnPointerDown(tap);
                if (enter.MoveNext()) throw new InvalidOperationException("Skipped charge did not end.");
                while (reveal.MoveNext())
                    if (reveal.Current is not IEnumerator rest || rest.MoveNext())
                        throw new InvalidOperationException("Skipped stage continued animating.");
                if (step.MoveNext() || departed != 1 || landed != 1 || queue.Count != 0 ||
                    animator.GetComponentInChildren<SummonStage>() != null ||
                    animator.GetComponentInChildren<SummonBanner>() != null)
                    throw new InvalidOperationException("Skipped arrival did not release once for " + Methods[i]);
                animator.Clear();

                // Independently sample the fully revealed name, rating and attack/defense strip.
                animator.QueueMove(new CardFlight(cards[i], start, end, true, false), motion, () => landed++);
                var full = queue.Dequeue();
                if (!full.MoveNext() || full.Current is not IEnumerator display || !display.MoveNext())
                    throw new InvalidOperationException("Card preview did not begin.");
                TestCardPresentation.SampleAnimation((IEnumerator)display.Current)(1f);
                if (!display.MoveNext()) throw new InvalidOperationException("Missing hold.");
                TestCardPresentation.SampleAnimation((IEnumerator)display.Current)(.84f);
                capture(Methods[i] + "-card");
                if (!display.MoveNext()) throw new InvalidOperationException("Missing landing.");
                TestCardPresentation.SampleAnimation((IEnumerator)display.Current)(1f);
                if (display.MoveNext() || full.MoveNext() || landed != 2 || animator.IsPresenting)
                    throw new InvalidOperationException("Unskipped stage failed to hand off.");
                animator.Clear();
            }
            Debug.Log("[SUMMON] Six real card IDs, pause, tap, single arrival and cleanup passed.");
            VerifyModes(animator, queue, start, end);
            VerifyDuelistSignatures(animator, queue, start, end, capture);
        }

        private static void VerifyDuelistSignatures(CardAnimationManager animator, Queue<IEnumerator> queue, CardPose start,
            CardPose end, Action<string> capture)
        {
            var pilots = new (int Id, uint Ace)[]
            {
                (35, 44508094), (16, 9753964), (1, 73580471), (10, 33236860), (19, 38904695),
                (3200, 46263076), (3, 97836203), (32, 45037489), (119, 56733747), (107, 78316184),
                (109, 60461804), (111, 30086349), (120, 79407975), (136, 78371393), (137, 10443957),
                (143, 1861629), (181, 5524387)
            };
            var lines = new HashSet<string>();
            var marks = new HashSet<DuelistSignature.Mark>();
            int arrivals = 0;
            var roster = JsonUtility.FromJson<OpponentsDbWrapper>(File.ReadAllText(
                Path.Combine(Application.streamingAssetsPath, "opponents_db.json")));
            foreach (var (id, ace) in pilots)
            {
                var pilot = roster.characters.First(c => c.id == id);
                var deck = new PresetDeckInfo { charId = id, sigCard = ace };
                byte seat = (byte)(id % 2);
                var cue = DuelistSignature.Bind(pilot, deck, seat);
                var live = new LiveCardState { code = ace, controller = seat, position = YgoConstants.POS_FACEUP_ATTACK,
                    type = CardDatabase.Get(ace).type, attack = CardDatabase.Get(ace).atk, defense = CardDatabase.Get(ace).def,
                    baseAttack = CardDatabase.Get(ace).atk, baseDefense = CardDatabase.Get(ace).def,
                    level = CardDatabase.Get(ace).level, attribute = CardDatabase.Get(ace).attr };
                var flight = new CardFlight(ace, start, end, true, false);
                if (!cue.Matches(flight, live) || !lines.Add(cue.Line) ||
                    cue.Matches(new CardFlight(ace, start, end, false, true), live) ||
                    DuelistSignature.Bind(pilot, deck, 1 - seat).Matches(flight, live) ||
                    DuelistSignature.Bind(pilot, new PresetDeckInfo { charId = id + 1, sigCard = ace }, seat).Matches(flight, live))
                    throw new InvalidOperationException("Invalid duelist, face, seat or duplicate line " + id);
                marks.Add(cue.Shape);
                live.position = YgoConstants.POS_FACEDOWN_DEFENSE;
                if (cue.Matches(flight, live)) throw new InvalidOperationException("Hidden identity leak.");
                live.position = YgoConstants.POS_FACEUP_ATTACK;
                var readout = new CardMoveReadoutSnapshot(ace, null, () => (start.Size, end.Size, true, true))
                    { DestinationCard = live };
                animator.OpponentSignature = cue;
                animator.SummonMode = SummonPlayback.First;
                var motion = CardDatabase.Get(ace).IsExtra ? CardMotion.ExtraDeckSummon : CardMotion.SpecialSummon;
                animator.QueueMove(flight, motion, () => arrivals++, readout);
                var step = queue.Dequeue();
                if (!step.MoveNext() || step.Current is not IEnumerator reveal || !reveal.MoveNext())
                    throw new InvalidOperationException("Missing signature for " + id);
                var accent = animator.GetComponentInChildren<DuelistEntrance>();
                if (accent == null || accent.Character != id || accent.raycastTarget ||
                    accent.GetComponentsInChildren<UnityEngine.UI.Graphic>().Any(g => g.raycastTarget))
                    throw new InvalidOperationException("Wrong pilot or blocking the skip gesture " + id);
                var rise = TestCardPresentation.SampleAnimation((IEnumerator)reveal.Current);
                rise(.42f);
                if (id is 16 or 120 or 143) capture($"pilot-{id}-approach");
                if (id is 16 or 35 or 120 or 143 or 1)
                {
                    rise(.92f);
                    capture($"pilot-{id}-burst");
                }
                rise(1f);
                if (!reveal.MoveNext()) throw new InvalidOperationException("Missing hold for " + id);
                var hold = TestCardPresentation.SampleAnimation((IEnumerator)reveal.Current);
                hold(.87f);
                capture($"pilot-{id}");
                if (accent.MeshVertices < 120 || accent.MeshVertices > 1024 || accent.canvasRenderer.cull)
                    throw new InvalidOperationException($"Missing or excessive signature geometry {id} ({accent.MeshVertices} vertices).");
                hold(1f);
                if (!reveal.MoveNext()) throw new InvalidOperationException("Missing handoff for " + id);
                var land = TestCardPresentation.SampleAnimation((IEnumerator)reveal.Current);
                land(.62f);
                if (id is 16 or 120 or 143) capture($"pilot-{id}-return");
                land(1f);
                if (reveal.MoveNext() || step.MoveNext() || animator.GetComponentInChildren<DuelistEntrance>() != null)
                    throw new InvalidOperationException("Signature outlived the reveal " + id);

                // A repeated summon uses the existing quick path, including when the mode changes.
                foreach (var mode in new[] { SummonPlayback.First, SummonPlayback.Brief })
                {
                    animator.SummonMode = mode;
                    animator.QueueMove(flight, motion, () => arrivals++, readout);
                    void Finish(IEnumerator action)
                    {
                        if (action.GetType().GetField("apply", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) != null)
                        {
                            TestCardPresentation.SampleAnimation(action)(1);
                            return;
                        }
                        while (action.MoveNext())
                        {
                            if (animator.GetComponentInChildren<DuelistEntrance>() != null)
                                throw new InvalidOperationException("Brief playback started a signature.");
                            if (action.Current is IEnumerator inner) Finish(inner);
                        }
                    }
                    Finish(queue.Dequeue());
                }
                animator.Clear();
                if (animator.OpponentSignature.Character != 0) throw new InvalidOperationException("Profile leaked across matches.");
            }
            animator.SummonMode = SummonPlayback.Full;
            if (arrivals != 3 * pilots.Length || marks.Count != 10) throw new InvalidOperationException("Missed signature or arrival.");
            Debug.Log($"[SUMMON] {pilots.Length} pilot cues, {marks.Count} motifs, {arrivals} single arrivals, hidden, brief and replay passed.");
        }

        private static void VerifyModes(CardAnimationManager animator, Queue<IEnumerator> queue, CardPose start, CardPose end)
        {
            bool gate = false, banner = false, portal = false;
            int departed = 0, landed = 0, materials = 0;
            void Play(IEnumerator step)
            {
                // Sample each timed segment, including the material step before the summon.
                if (step.GetType().GetField("apply", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) != null)
                {
                    var apply = TestCardPresentation.SampleAnimation(step);
                    apply(.6f);
                    gate |= animator.GetComponentInChildren<SummonStage>() != null;
                    banner |= animator.GetComponentInChildren<SummonBanner>() != null;
                    portal |= animator.transform.Find("SummonMaterialShade") != null;
                    apply(1f);
                    return;
                }
                while (step.MoveNext())
                {
                    if (step.Current is not IEnumerator nested)
                        throw new InvalidOperationException("Unexpected playback segment " + step.GetType());
                    Play(nested);
                }
            }

            void Verify(bool full, bool hidden = false, bool material = false, float angle = 0f, params uint[] codes)
            {
                gate = banner = portal = false;
                departed = landed = materials = 0;
                if (material)
                    animator.QueueMaterialDeparture(new object(), new SummonMaterialFlight(
                        new CardFlight(20721928, start, end, false, false), null, null, () => materials++),
                        YgoConstants.REASON_FUSION, () => { });
                for (int i = 0; i < codes.Length; i++)
                {
                    var to = new CardPose(end.Position + Vector2.right * i * 90f, end.Size, angle);
                    animator.StageFieldArrival(new CardFlight(codes[i], start, to, true, hidden),
                        codes.Length == 1 ? CardMotion.ExtraDeckSummon : CardMotion.PendulumSummon,
                        0, YgoConstants.LOCATION_MZONE, (uint)i, null, () => departed++, () => landed++, () => { });
                }
                animator.CompleteFieldArrivals();
                while (queue.Count != 0) Play(queue.Dequeue());
                if (departed != codes.Length || landed != codes.Length || materials != (material ? 1 : 0) ||
                    gate != full || banner != (codes.Length == 1 && !hidden) || portal != (material && full) ||
                    animator.GetComponentInChildren<SummonStage>() != null ||
                    animator.GetComponentInChildren<SummonBanner>() != null || animator.IsPresenting)
                    throw new InvalidOperationException($"Playback {animator.SummonMode} failed for {string.Join(",", codes)} " +
                        $"(gate={gate}, banner={banner}, portal={portal}, landed={landed}, materials={materials}).");
            }

            const uint fusion = 23995346, scale = 5148778, second = 15146890, third = 51531505;
            animator.SummonMode = SummonPlayback.First;
            Verify(false, true, false, 0f, fusion);
            Verify(true, false, true, -90f, fusion);
            Verify(false, false, true, 0f, fusion);
            Verify(true, false, true, 180f, fusion);
            Verify(false, false, true, 90f, fusion);
            Verify(true, false, false, 0f, scale, second);
            Verify(false, false, false, 0f, second, scale);
            Verify(true, false, false, 0f, second, third);
            Verify(false, false, false, 0f, third, third);
            animator.Clear();
            Verify(true, false, true, 0f, fusion);
            animator.SummonMode = SummonPlayback.Full;
            Verify(true, false, true, 0f, fusion);
            animator.SummonMode = SummonPlayback.Brief;
            animator.Clear();
            Verify(false, false, true, 0f, fusion);
            Verify(false, false, false, 0f, scale, second);
            animator.Clear();
            animator.SummonMode = SummonPlayback.Full;
            Debug.Log("[SUMMON] Playback modes, hidden card, repeats, sides, rematch, mixed groups and material handoffs passed.");
        }

        private static void SaveAudio(DuelEffectKind method, string directory)
        {
            var charge = DuelAudio.GetSummonCharge(method);
            var hit = DuelAudio.GetSummonImpactClip(method);
            var mix = new float[charge.frequency * 21 / 10];
            void Add(AudioClip clip, int offset)
            {
                var buffer = new float[clip.samples];
                if (!clip.GetData(buffer, 0)) throw new InvalidDataException(clip.name);
                for (int i=0; i<buffer.Length && offset+i<mix.Length; i++) mix[offset+i] += buffer[i];
            }
            Add(charge, 0);
            Add(hit, (int)(charge.frequency * SummonStage.ChargeSeconds));
            using var pcm = new BinaryWriter(File.Create(Path.Combine(directory, method + ".pcm")));
            foreach (float value in mix) pcm.Write((short)(Mathf.Clamp(value, -1, 1) * 29000));
        }
    }
}
