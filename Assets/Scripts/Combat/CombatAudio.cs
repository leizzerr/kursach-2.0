using System;
using System.Collections.Generic;
using UnityEngine;

namespace EvaVr.Combat
{
    /// <summary>Temporary synthesized effects; no downloads or external audio assets required.</summary>
    public class CombatAudio : MonoBehaviour
    {
        public enum Cue { Start, Step, Swing, KnifeHit, Warning, Attack, Block, Damage, Victory, Defeat, CoreHit, HatchLatch, HatchDrive, SpearCharge, SpearBreak, PoleClash, UltimateDischarge }
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.45f;
        private static CombatAudio _instance;
        private AudioSource _effects, _alerts, _result, _steps;
        private readonly Dictionary<Cue, AudioClip> _clips = new Dictionary<Cue, AudioClip>();
        private readonly Dictionary<Cue, float> _nextPlay = new Dictionary<Cue, float>();
        private const int SampleRate = 44100;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        private void Awake()
        {
            _instance = this;
            _effects = Source();
            _steps = Source();
            _alerts = Source();
            _result = Source();
            foreach (Cue cue in Enum.GetValues(typeof(Cue))) _clips.Add(cue, Synthesize(cue));
        }

        private AudioSource Source()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f; // Cockpit feedback, audible regardless of head direction.
            source.volume = masterVolume;
            return source;
        }

        public static void Play(Cue cue)
        {
            if (_instance == null) return;
            _instance.PlayInternal(cue);
        }

        public static void PlayFootstep(float running)
        {
            if (_instance == null) return;
            var audio = _instance;
            if (audio._nextPlay.TryGetValue(Cue.Step, out float next) && Time.unscaledTime < next) return;
            audio._nextPlay[Cue.Step] = Time.unscaledTime + 0.15f;
            running = Mathf.Clamp01(running);
            audio._steps.pitch = Mathf.Lerp(0.95f, 1.06f, running);
            audio._steps.PlayOneShot(audio._clips[Cue.Step], Mathf.Lerp(0.8f, 0.98f, running));
        }

        private void PlayInternal(Cue cue)
        {
            if (_nextPlay.TryGetValue(cue, out float next) && Time.unscaledTime < next) return;
            _nextPlay[cue] = Time.unscaledTime + (cue == Cue.Step ? 0.15f : 0.06f);
            if (cue == Cue.Victory || cue == Cue.Defeat)
            {
                _alerts.Stop();
                _effects.Stop();
                _steps.Stop();
                _result.Stop();
                _result.PlayOneShot(_clips[cue], 0.75f);
            }
            else if (cue == Cue.Warning)
            {
                _alerts.Stop();
                _alerts.PlayOneShot(_clips[cue], 0.5f);
            }
            else
            {
                float volume = cue == Cue.Step ? 0.8f : cue == Cue.Swing ? 0.45f : 0.7f;
                _effects.PlayOneShot(_clips[cue], volume);
            }
        }

        private static double Tone(double frequency, double time) => Math.Sin(2.0 * Math.PI * frequency * time);
        private static double Envelope(double t, double duration, double decay)
        {
            double attack = Math.Min(1.0, t / 0.008);
            double release = Math.Min(1.0, Math.Max(0.0, (duration - t) / 0.035));
            return attack * release * Math.Exp(-decay * t);
        }

        private static AudioClip Synthesize(Cue cue)
        {
            double duration = cue == Cue.Victory || cue == Cue.Defeat ? 1.5
                : cue == Cue.Warning ? 0.95 : cue == Cue.Start ? 0.8
                : cue == Cue.HatchDrive ? 1.34 : cue == Cue.HatchLatch ? .24
                : cue == Cue.SpearCharge ? .88 : cue == Cue.UltimateDischarge ? .83 : cue == Cue.SpearBreak ? .68
                : cue == Cue.Step ? 0.8 : cue == Cue.Swing ? 0.28 : 0.5;
            var samples = new float[(int)(duration * SampleRate)];
            var noise = new System.Random(197 + (int)cue);
            double filteredNoise = 0.0;
            double[] melody = cue == Cue.Defeat ? new[] { 294.0, 247.0, 196.0, 147.0 }
                : cue == Cue.Start ? new[] { 196.0, 247.0, 294.0, 392.0 }
                : new[] { 262.0, 330.0, 392.0, 523.0 };

            for (int i = 0; i < samples.Length; i++)
            {
                double t = i / (double)SampleRate;
                double n = noise.NextDouble() * 2.0 - 1.0;
                filteredNoise += 0.08 * (n - filteredNoise);
                double value;
                switch (cue)
                {
                    case Cue.Step:
                        double thump = (0.65 * Tone(42, t) + 0.32 * Tone(82, t)
                            + 0.24 * filteredNoise) * Envelope(t, duration, 6);
                        double metal = (0.11 * Tone(179, t) + 0.08 * Tone(311, t)) * Envelope(t, duration, 11);
                        double settleTime = Math.Max(0, t - 0.12);
                        double settle = t > 0.12 ? 0.19 * filteredNoise * Envelope(settleTime, duration - 0.12, 5) : 0;
                        value = thump + metal + settle;
                        break;
                    case Cue.Swing:
                        value = (n * 0.6 + Tone(170 - 160 * t, t) * 0.12) * Math.Pow(Math.Sin(Math.PI * t / duration), 2);
                        break;
                    case Cue.KnifeHit:
                        value = (0.28 * Tone(780, t) + 0.25 * Tone(1237, t) + n * 0.35 + 0.4 * Tone(75, t)) * Envelope(t, duration, 14);
                        break;
                    case Cue.CoreHit:
                        value = (0.36 * Tone(96, t) + 0.30 * Tone(440, t) + 0.18 * Tone(881, t)
                            + 0.25 * filteredNoise) * Envelope(t, duration, 7);
                        break;
                    case Cue.Warning:
                        double pulse = t % 0.3;
                        value = pulse < 0.14 ? 0.55 * Tone(740, t) * Envelope(pulse, 0.14, 3) : 0;
                        break;
                    case Cue.Attack:
                        value = (0.55 * Tone(90 - 40 * t, t) + 0.5 * filteredNoise) * Envelope(t, duration, 9);
                        break;
                    case Cue.HatchLatch:
                        value = (0.42 * Tone(105, t) + 0.22 * Tone(460, t) + .26 * n)
                            * Envelope(t, duration, 19);
                        break;
                    case Cue.HatchDrive:
                        double travel = Math.Sin(Math.PI * t / duration);
                        double phase = 68 * t + 14 * t * t;
                        value = (.24 * Tone(1, phase) + .15 * Tone(2, phase)
                            + .34 * filteredNoise) * travel;
                        break;
                    case Cue.SpearCharge:
                        double climb = t / duration;
                        double chargePhase = 64 * t + 92 * t * t + 208 * t * t * t;
                        double build = Math.Pow(climb, .65) * Math.Min(1, (duration - t) / .045);
                        value = (.40 * Tone(1, chargePhase) + .16 * Tone(2, chargePhase)
                            + .10 * Tone(3.02, chargePhase) + .27 * filteredNoise) * build;
                        break;
                    case Cue.UltimateDischarge:
                        double bassPhase = 34 * t + 5.2 * (1 - Math.Exp(-13 * t));
                        value = (.91 * Tone(1, bassPhase) + .32 * Tone(2, bassPhase) + .27 * filteredNoise)
                            * Envelope(t, duration, 5.5)
                            + (.39 * n + .23 * Tone(416, t) + .16 * Tone(948, t)) * Envelope(t, duration, 18);
                        break;
                    case Cue.SpearBreak:
                        double lowPhase = 36 * t + 11 * (1 - Math.Exp(-7 * t));
                        double impact = (.76 * Tone(1, lowPhase) + .22 * Tone(2, lowPhase)
                            + .32 * filteredNoise) * Envelope(t, duration, 7.3);
                        double crack = (.48 * n + .19 * Tone(890, t) + .15 * Tone(1357, t))
                            * Envelope(t, duration, 18);
                        value = impact + crack;
                        break;
                    case Cue.PoleClash:
                        double clang = .26 * Tone(448, t) + .23 * Tone(719, t) + .16 * Tone(1171, t);
                        double scrape = (n - filteredNoise) * .28 * Math.Pow(Math.Sin(Math.PI * t / duration), 3);
                        value = (clang + .46 * Tone(64, t)) * Envelope(t, duration, 6) + scrape;
                        break;
                    case Cue.Block:
                        value = (0.42 * Tone(330, t) + 0.27 * Tone(660, t) + 0.15 * Tone(990, t)) * Envelope(t, duration, 5);
                        break;
                    case Cue.Damage:
                        double low = 46 * t + 3.9 * (1 - Math.Exp(-12 * t));
                        value = (.74 * Tone(1, low) + .36 * filteredNoise) * Envelope(t, duration, 7)
                            + (.22 * Tone(327, t) + .19 * Tone(714, t) + n * .26) * Envelope(t, duration, 14);
                        break;
                    default:
                        // Short ascending startup/win motifs and a descending loss motif.
                        double noteLength = duration / 4.0;
                        int note = Math.Min(3, (int)(t / noteLength));
                        double noteTime = t - note * noteLength;
                        value = (0.45 * Tone(melody[note], t) + 0.12 * Tone(melody[note] * 2, t))
                            * Envelope(noteTime, noteLength, 2);
                        break;
                }
                samples[i] = (float)Math.Tanh(value * 0.8); // Smooth peak limiting, no clipping.
            }
            var clip = AudioClip.Create("IronSeraph_" + cue, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            foreach (var clip in _clips.Values) if (clip != null) Destroy(clip);
        }
    }
}
