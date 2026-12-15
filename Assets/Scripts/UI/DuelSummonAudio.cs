using System;
using System.Collections.Generic;
using UnityEngine;

namespace YGOPortable.UI
{
    public static partial class DuelAudio
    {
        private static readonly Dictionary<(DuelEffectKind, bool), AudioClip> SummonSounds = new();

        internal static AudioClip GetSummonCharge(DuelEffectKind kind) => SummonSound(kind, true);
        internal static AudioClip GetSummonImpactClip(DuelEffectKind kind) => SummonSound(kind, false);
        internal static void PlaySummonImpact(AudioClip clip) => Play(clip);

        // Fixed seed, swept partials and damped resonators. A skipped charge has its own source.
        private static AudioClip SummonSound(DuelEffectKind kind, bool charge)
        {
            if (!SummonStage.Supports(kind)) return null;
            var id = (kind, charge);
            if (SummonSounds.TryGetValue(id, out var cached) && cached != null) return cached;
            const int rate = 24000;
            const double tau = Math.PI * 2;
            double root = kind switch
            {
                DuelEffectKind.Fusion => 146.83, DuelEffectKind.Synchro => 246.94,
                DuelEffectKind.Xyz => 110, DuelEffectKind.Link => 196,
                DuelEffectKind.Ritual => 164.81, _ => 220
            };
            int count = (int)(rate * (charge ? SummonStage.ChargeSeconds + .12f : .76f));
            var pcm = new float[count];
            uint seed = 731u + (uint)kind;
            double noise = 0, phase = 0;
            for (int i = 0; i < count; i++)
            {
                double t = i / (double)rate, u = i / (double)count;
                seed = unchecked(seed * 1664525u + 1013904223u);
                noise = noise * .79 + .21 * (seed / 2147483648.0 - 1);
                double sample;
                if (charge)
                {
                    double pitch = .53 + 2.1 * u * u;
                    if (kind == DuelEffectKind.Link) pitch = .5 + Math.Floor(8 * u) / 4;
                    if (kind == DuelEffectKind.Pendulum) pitch += .13 * Math.Sin(2 * tau * u);
                    phase += tau * root * pitch / rate;
                    double swell = Math.Sin(Math.PI * u * u);
                    double bell = Math.Sin(phase * 2) + .46 * Math.Sin(phase * 3.005);
                    sample = swell * (.16 * Math.Sin(phase) + .10 * bell + .43 * noise);
                }
                else
                {
                    phase += tau * (48 + 124 * Math.Exp(-34 * t)) / rate;
                    double chime = Math.Sin(t * tau * root * 2) + .58 * Math.Sin(t * tau * root * 3.01);
                    sample = .49 * Math.Sin(phase) * Math.Exp(-8 * t) + .64 * noise * Math.Exp(-19 * t)
                        + .17 * chime * Math.Exp(-5.7 * t);
                }
                pcm[i] = (float)(sample * Math.Min(1, t * 300) * Math.Min(1, (1 - u) * 15));
            }
            var clip = AudioClip.Create(kind + (charge ? " Rise" : " Resolve"), count, 1, rate, false);
            clip.SetData(pcm, 0);
            SummonSounds[id] = clip;
            return clip;
        }
    }
}
