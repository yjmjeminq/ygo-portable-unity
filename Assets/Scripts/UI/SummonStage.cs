using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace YGOPortable.UI
{
    // One full-canvas pass. No camera, movie, external texture or wall clock.
    internal sealed class SummonStage : RawImage, IPointerDownHandler
    {
        internal const float ChargeSeconds = 1.03f;
        internal const float Burst = .64f;
        private static readonly int Phase = Shader.PropertyToID("_Phase");
        private static readonly int View = Shader.PropertyToID("_View");
        private Material _surface;
        private AudioSource _charge;
        private bool _paused;

        internal DuelEffectKind Method { get; private set; }
        internal float Progress { get; private set; }
        internal bool Skipped { get; private set; }

        internal static bool Supports(DuelEffectKind kind) =>
            DuelEffectGraphic.HasSummonSignature(kind) || kind is DuelEffectKind.Ritual or DuelEffectKind.Pendulum;

        internal static SummonStage Create(RectTransform parent, DuelEffectKind kind, int units, uint markers, bool interactive)
        {
            if (!Supports(kind) || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            var shader = Resources.Load<Shader>("SummonGate");
            // Leave the material mesh, card and caption intact on devices with no usable shader.
            if (shader == null || !shader.isSupported) return null;
            var root = DuelUiKit.FillRect("SummonStage", parent);
            var stage = root.gameObject.AddComponent<SummonStage>();
            stage.Method = kind;
            stage.texture = Texture2D.whiteTexture;
            stage.raycastTarget = interactive;
            stage.maskable = false;
            if (interactive) root.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            stage._surface = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            stage.material = stage._surface;
            stage._surface.SetFloat("_Method", kind switch
            {
                DuelEffectKind.Fusion => 0, DuelEffectKind.Synchro => 1,
                DuelEffectKind.Xyz => 2, DuelEffectKind.Link => 3,
                DuelEffectKind.Ritual => 4, _ => 5
            });
            stage._surface.SetFloat("_Units", Mathf.Clamp(units, 0, 16));
            stage._surface.SetFloat("_Markers", markers & 0x1efu);
            stage.Pose(0f);
            if (Application.isPlaying && DuelAudio.SfxVolume > .01f)
            {
                stage._charge = root.gameObject.AddComponent<AudioSource>();
                stage._charge.playOnAwake = false;
                stage._charge.clip = DuelAudio.GetSummonCharge(kind);
                stage._charge.volume = Mathf.Clamp01(DuelAudio.SfxVolume);
                stage._charge.pitch = DuelFieldUI.PlaybackRate;
                stage._charge.Play();
            }
            return stage;
        }

        internal void Pose(float progress, bool paused = false)
        {
            Progress = Mathf.Clamp01(progress);
            if (_charge != null && _paused != paused)
            {
                if (paused) _charge.Pause();
                else _charge.UnPause();
            }
            _paused = paused;
            var rect = rectTransform.rect;
            _surface.SetFloat(Phase, Progress);
            _surface.SetVector(View, new Vector4(rect.width / Mathf.Max(1f, rect.height), .535f, .545f, 0f));
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!_paused && eventData.button == PointerEventData.InputButton.Left) Skipped = true;
        }

        protected override void OnDestroy()
        {
            if (_surface != null)
            {
                if (Application.isPlaying) Destroy(_surface);
                else DestroyImmediate(_surface);
            }
            base.OnDestroy();
        }
    }
}
