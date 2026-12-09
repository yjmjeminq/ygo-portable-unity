using System.Collections.Generic;
using UnityEngine;

namespace YGOPortable.UI
{
    public static partial class DuelAudio
    {
        private static readonly Dictionary<DuelEffectKind, AudioClip> SummonImpactClips = new();

        internal static AudioClip GetSummonImpactClip(DuelEffectKind kind)
        {
            if (!DuelEffectGraphic.HasSummonSignature(kind)) return null;
            if (SummonImpactClips.TryGetValue(kind, out var clip)) return clip;
            clip = DuelVisualAssets.LoadSound(kind.ToString());
            if (clip != null) SummonImpactClips.Add(kind, clip);
            return clip ?? _clipSpecialSummon;
        }

        internal static void PlaySummonImpact(AudioClip clip) => Play(clip);
    }
}
