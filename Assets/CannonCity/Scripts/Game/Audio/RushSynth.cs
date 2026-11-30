using System;

namespace CannonCity
{
    public enum RushMusic { None, Menu, Race }

    public enum RushSfx
    {
        UiClick, CountdownBeep, CountdownGo, LobbyJoin,
        Pickup, Coin, WeaponFire, MissileWarning, Dodge,
        Explosion, BigExplosion, Hit, NearMiss, Boost, Roll,
        GatePass, Win, Lose,
        WeaponPickup,
        // The missile-lock alarm (RushAudio.SetMissileAlarm) plays these itself; LockWarble is a seamless loop
        LockBeep, LockWarble
    }

    /// <summary>
    /// Writes the game's audio in code: two stereo synthwave loops (RushSynth.Music.cs), the sound effects and the
    /// engine drone (RushSynth.Sfx.cs). Nothing ships as an audio file, so there is no licence to clear and nothing
    /// to download. This class is plain C# with no UnityEngine types, so the same code can render WAV previews
    /// outside Unity; RushAudio turns the samples into clips. Oscillators are band-limited (PolyBLEP) and the filters
    /// are state-variable filters that stay stable while their cutoff moves.
    /// </summary>
    public static partial class RushSynth
    {
        /// <summary>Sample rate of the sound effects and the engine loop.</summary>
        public const int SampleRate = 32000;

        private const float Pi = 3.14159265f;
        private const float TwoPi = 6.28318531f;

        private static uint _seed = 0x9E3779B9u;

        /// <summary>White noise in -1..1 for the effects (reseeded per effect, so every build sounds the same).</summary>
        private static float Noise() => NextNoise(ref _seed);

        private static float NextNoise(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state & 0xFFFFFF) * (2f / 16777215f) - 1f;
        }

        /// <summary>Random value in 0..1 (never 1).</summary>
        private static float Rand01(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state & 0xFFFFFF) * (1f / 16777216f);
        }

        private static float Midi(float note) => 440f * MathF.Pow(2f, (note - 69f) / 12f);

        /// <summary>Per-sample multiplier of an exponential decay with the given time constant.</summary>
        private static float Decay(float seconds, int rate) => MathF.Exp(-1f / (MathF.Max(seconds, 1e-5f) * rate));

        /// <summary>One-pole low-pass coefficient for a cutoff in Hz.</summary>
        private static float Coef(float hz, int rate) => 1f - MathF.Exp(-TwoPi * hz / rate);

        /// <summary>Fast sine of a phase given in cycles (0..1), within about 0.1% of Math.Sin.</summary>
        private static float Sin01(float p)
        {
            float x = 2f * p - 1f; // sin(2 pi p) = -sin(pi x)
            float y = 4f * x * (1f - (x < 0f ? -x : x));
            y += 0.225f * (y * (y < 0f ? -y : y) - y);
            return -y;
        }

        /// <summary>Band-limited rising saw (PolyBLEP) for a phase in 0..1 and a phase step of dt.</summary>
        private static float BlepSaw(float t, float dt)
        {
            float v = 2f * t - 1f;
            if (t < dt)
            {
                t /= dt;
                v -= t + t - t * t - 1f;
            }
            else if (t > 1f - dt)
            {
                t = (t - 1f) / dt;
                v -= t * t + t + t + 1f;
            }
            return v;
        }

        /// <summary>Band-limited pulse made of two saws; width 0.5 is a square. Zero mean for any width.</summary>
        private static float BlepPulse(float t, float dt, float width)
        {
            float t2 = t + width;
            if (t2 >= 1f) t2 -= 1f;
            return BlepSaw(t, dt) - BlepSaw(t2, dt);
        }

        /// <summary>Advances a phase and returns the band-limited saw there.</summary>
        private static float NextSaw(ref float phase, float dt)
        {
            phase += dt;
            if (phase >= 1f) phase -= 1f;
            return BlepSaw(phase, dt);
        }

        /// <summary>Cubic saturation: linear near zero, reaches exactly 1 at 1.5 and stays there.</summary>
        private static float SoftClip(float x)
        {
            if (x > 1.5f) return 1f;
            if (x < -1.5f) return -1f;
            return x - 0.148148148f * x * x * x;
        }

        /// <summary>Master limiter curve: untouched below 0.6, then a smooth knee that never passes 1.</summary>
        private static float Knee(float x)
        {
            const float T = 0.6f;
            float a = x < 0f ? -x : x;
            if (a <= T) return x;
            float z = (a - T) / (1f - T);
            float y = T + (1f - T) * z / (1f + z);
            return x < 0f ? -y : y;
        }

        /// <summary>
        /// Topology-preserving state-variable filter (Simper): low, band and high outputs that stay stable and smooth
        /// while the cutoff is modulated. Mutable struct: keep it in a field or array element, never copy it.
        /// </summary>
        private struct Svf
        {
            private float _ic1, _ic2, _a1, _a2, _a3, _k;

            /// <summary>Cutoff in Hz, resonance 0 (none) .. 0.95 (sharp peak).</summary>
            public void Set(float cutoff, float resonance, int rate)
            {
                float hz = cutoff < 20f ? 20f : cutoff;
                float max = rate * 0.42f;
                if (hz > max) hz = max;
                float x = Pi * hz / rate;
                float x2 = x * x;
                float g = x * (15f - x2) / (15f - 6f * x2); // tan(x), Pade approximation
                _k = 2f - 2f * resonance;
                _a1 = 1f / (1f + g * (g + _k));
                _a2 = g * _a1;
                _a3 = g * _a2;
            }

            public float Low(float v0)
            {
                float v3 = v0 - _ic2;
                float v1 = _a1 * _ic1 + _a2 * v3;
                float v2 = _ic2 + _a2 * _ic1 + _a3 * v3;
                _ic1 = 2f * v1 - _ic1;
                _ic2 = 2f * v2 - _ic2;
                return v2;
            }

            public float Band(float v0)
            {
                float v3 = v0 - _ic2;
                float v1 = _a1 * _ic1 + _a2 * v3;
                float v2 = _ic2 + _a2 * _ic1 + _a3 * v3;
                _ic1 = 2f * v1 - _ic1;
                _ic2 = 2f * v2 - _ic2;
                return v1;
            }

            public float High(float v0)
            {
                float v3 = v0 - _ic2;
                float v1 = _a1 * _ic1 + _a2 * v3;
                float v2 = _ic2 + _a2 * _ic1 + _a3 * v3;
                _ic1 = 2f * v1 - _ic1;
                _ic2 = 2f * v2 - _ic2;
                return v0 - _k * v1 - v2;
            }
        }

        /// <summary>Small Freeverb-style room: six damped combs and two all-passes per side, mono in, stereo out.</summary>
        private sealed class Reverb
        {
            private static readonly int[] CombTuning = { 1116, 1188, 1277, 1356, 1422, 1491 };
            private static readonly int[] AllpassTuning = { 556, 441 };
            private const int StereoSpread = 23;
            private const float InputGain = 0.2f; // about unity loudness for a wet level of 1

            private readonly float[][] _comb = new float[12][];
            private readonly int[] _combPos = new int[12];
            private readonly float[] _combStore = new float[12];
            private readonly float[][] _allpass = new float[4][];
            private readonly int[] _allpassPos = new int[4];
            private readonly float _feedback, _damp;
            private float _denormal = 1e-18f; // a tiny flipping offset keeps the decaying tail out of slow denormal floats

            /// <param name="room">Comb feedback, 0.7 (small) .. 0.9 (hall).</param>
            /// <param name="damp">High-frequency damping, 0 (bright) .. 0.6 (dark).</param>
            public Reverb(int rate, float room, float damp)
            {
                float scale = rate / 44100f;
                for (int i = 0; i < 12; i++)
                    _comb[i] = new float[Math.Max(16, (int)((CombTuning[i % 6] + (i >= 6 ? StereoSpread : 0)) * scale))];
                for (int i = 0; i < 4; i++)
                    _allpass[i] = new float[Math.Max(8, (int)((AllpassTuning[i % 2] + (i >= 2 ? StereoSpread : 0)) * scale))];
                _feedback = room;
                _damp = damp;
            }

            public void Process(float input, out float left, out float right)
            {
                _denormal = -_denormal;
                float x = input * InputGain + _denormal, l = 0f, r = 0f;
                for (int i = 0; i < 12; i++)
                {
                    float[] buf = _comb[i];
                    int p = _combPos[i];
                    float y = buf[p];
                    float store = y + (_combStore[i] - y) * _damp;
                    _combStore[i] = store;
                    buf[p] = x + store * _feedback;
                    _combPos[i] = ++p == buf.Length ? 0 : p;
                    if (i < 6) l += y;
                    else r += y;
                }
                for (int i = 0; i < 4; i++)
                {
                    float[] buf = _allpass[i];
                    int p = _allpassPos[i];
                    float b = buf[p];
                    float v = i < 2 ? l : r;
                    buf[p] = v + b * 0.5f;
                    _allpassPos[i] = ++p == buf.Length ? 0 : p;
                    if (i < 2) l = b - v;
                    else r = b - v;
                }
                left = l;
                right = r;
            }
        }

        /// <summary>Ping-pong echo: input enters on the left and bounces between sides, darker on every pass.</summary>
        private sealed class PingPong
        {
            private readonly float[] _left, _right;
            private readonly float _hop, _lowCoef, _highCoef;
            private int _pos;
            private float _low, _high, _denormal = 1e-18f;

            public PingPong(int frames, float feedback, float dampHz, int rate)
            {
                _left = new float[Math.Max(1, frames)];
                _right = new float[Math.Max(1, frames)];
                _hop = MathF.Sqrt(feedback);
                _lowCoef = Coef(dampHz, rate);
                _highCoef = Coef(280f, rate);
            }

            public void Process(float input, out float left, out float right)
            {
                float ol = _left[_pos], or = _right[_pos];
                _denormal = -_denormal;
                input += _denormal;
                _high += _highCoef * (input - _high); // keep the echoes out of the bass
                float x = input - _high + or * _hop;
                _low += _lowCoef * (x - _low);
                _left[_pos] = _low;
                _right[_pos] = ol * _hop;
                if (++_pos == _left.Length) _pos = 0;
                left = ol;
                right = or;
            }
        }
    }

    /// <summary>
    /// Audio that is written a slice at a time (<see cref="Step"/>), so a long music loop can be spread over many
    /// frames instead of freezing one. <see cref="Samples"/> holds interleaved samples once <see cref="IsDone"/>.
    /// </summary>
    public abstract class RushSynthJob
    {
        public string Name { get; protected set; }
        public int Channels { get; protected set; }
        public int SampleRate { get; protected set; }
        /// <summary>Length in sample frames, known before any rendering (no need to ask the clip for it).</summary>
        public int Frames { get; protected set; }
        public float[] Samples { get; protected set; }
        public bool IsDone { get; protected set; }

        /// <summary>Does about <paramref name="frames"/> sample frames of work; returns true once finished.</summary>
        public abstract bool Step(int frames);

        public void RunToEnd()
        {
            while (!Step(1 << 16)) { }
        }
    }
}
