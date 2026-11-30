using System;

namespace CannonCity
{
    /// <summary>
    /// Sound effects (mono, <see cref="SampleRate"/>) and the engine drone, each layered from a few building blocks:
    /// pitch-dropping thumps, swept filtered noise, FM bells, detuned plucks, metallic partials and crackle.
    /// </summary>
    public static partial class RushSynth
    {
        private enum Wave { Sine, Saw, Square, Pulse }
        private enum Band { Low, Band, High }

        public static float[] BuildSfx(RushSfx id)
        {
            _seed = 0xC0FFEEu + (uint)id * 7919u;
            switch (id)
            {
                case RushSfx.UiClick: return UiClick();
                case RushSfx.CountdownBeep: return CountdownBeep();
                case RushSfx.CountdownGo: return CountdownGo();
                case RushSfx.LobbyJoin: return LobbyJoin();
                case RushSfx.Pickup: return BoosterChime();
                case RushSfx.WeaponPickup: return LockAndLoad();
                case RushSfx.Coin: return Coin();
                case RushSfx.WeaponFire: return MissileLaunch();
                case RushSfx.MissileWarning: return MissileWarning();
                case RushSfx.Dodge: return Dodge();
                case RushSfx.Explosion: return Explosion(false);
                case RushSfx.BigExplosion: return Explosion(true);
                case RushSfx.Hit: return Hit();
                case RushSfx.NearMiss: return NearMiss();
                case RushSfx.Boost: return Boost();
                case RushSfx.Roll: return Roll();
                case RushSfx.GatePass: return GatePass();
                case RushSfx.Win: return Win();
                case RushSfx.LockBeep: return LockBeep();
                case RushSfx.LockWarble: return LockWarble();
                default: return Lose();
            }
        }

        // =====================================================================
        // EFFECTS
        // =====================================================================

        /// <summary>Tactile click: a bright tick, a short pitched "tock" and a little low body.</summary>
        private static float[] UiClick()
        {
            float[] b = Buffer(0.09f);
            NoiseBurst(b, 0f, 0.012f, 4000f, 4000f, 0.01f, Band.High, 0f, 0.55f, 0f, 0.0012f);
            Tone(b, 0f, 0.05f, 2600f, 1500f, Wave.Sine, 0.6f, 0.0005f, 0.012f, 9000f);
            Thump(b, 0f, 380f, 190f, 0.01f, 0.02f, 0.45f);
            return Finish(b, 0.6f);
        }

        /// <summary>Clean synth beep (two detuned squares and a sine octave) with a short echo.</summary>
        private static float[] CountdownBeep()
        {
            float[] b = Buffer(0.42f);
            float hz = Midi(81);
            Tone(b, 0f, 0.16f, hz, hz, Wave.Square, 0.3f, 0.002f, 0.12f, 5000f);
            Tone(b, 0f, 0.16f, hz * 1.0046f, hz * 1.0046f, Wave.Square, 0.3f, 0.002f, 0.12f, 5000f);
            Tone(b, 0f, 0.16f, hz * 2f, hz * 2f, Wave.Sine, 0.2f, 0.002f, 0.08f, 9000f);
            Echo(b, 0.11f, 0.28f);
            return Finish(b, 0.5f);
        }

        /// <summary>GO: a big bright A major supersaw stab with a thump and a rush of air.</summary>
        private static float[] CountdownGo()
        {
            float[] b = Buffer(0.95f);
            float[] chord = { 69, 81, 85, 88 };
            for (int i = 0; i < chord.Length; i++) Pluck(b, 0f, 0.7f, Midi(chord[i]), 0.22f, 3, 7500f, 1800f, 0.25f, 0.003f, 0.35f);
            Thump(b, 0f, 150f, 50f, 0.03f, 0.12f, 0.7f, 1.3f);
            NoiseBurst(b, 0f, 0.35f, 800f, 6000f, 0.3f, Band.Band, 0.3f, 0.3f, 0.01f, 0.12f);
            return Finish(Space(b, 0.3f, 0.8f, 0.4f, 0.5f), 0.6f);
        }

        /// <summary>Soft rising "pop" for each pilot joining the lobby.</summary>
        private static float[] LobbyJoin()
        {
            float[] b = Buffer(0.15f);
            Tone(b, 0f, 0.1f, 1050f, 1400f, Wave.Sine, 0.6f, 0.002f, 0.04f, 9000f);
            Tone(b, 0f, 0.1f, 2100f, 2800f, Wave.Square, 0.08f, 0.002f, 0.025f, 6000f);
            return Finish(b, 0.42f);
        }

        /// <summary>Booster pickup: a quick rising run of glassy FM bells with a sparkle on top.</summary>
        private static float[] BoosterChime()
        {
            float[] b = Buffer(0.85f);
            float[] notes = { 88, 92, 95, 100 };
            for (int i = 0; i < notes.Length; i++) Bell(b, i * 0.045f, Midi(notes[i]), 0.45f, 0.3f, 2.2f);
            NoiseBurst(b, 0.02f, 0.5f, 7000f, 10000f, 0.5f, Band.High, 0.2f, 0.12f, 0.05f, 0.18f);
            return Finish(Space(b, 0.35f, 0.82f, 0.3f, 0.6f), 0.58f);
        }

        /// <summary>Weapon pickup: two metal clacks (bolt back, bolt home) then a short charge-up and a ready blip.</summary>
        private static float[] LockAndLoad()
        {
            float[] b = Buffer(0.55f);
            // Bolt back: bright clack and ping
            NoiseBurst(b, 0f, 0.05f, 2600f, 2600f, 0.05f, Band.Band, 0.6f, 0.9f, 0f, 0.006f);
            Partials(b, 0f, 0.22f, 0.03f, 3100f, 4650f, 6200f);
            Thump(b, 0f, 420f, 210f, 0.01f, 0.015f, 0.35f);
            // Slide
            NoiseBurst(b, 0.025f, 0.07f, 1400f, 3800f, 0.07f, Band.Band, 0.45f, 0.22f, 0.03f, 0.03f);
            // Bolt home: heavier and lower
            NoiseBurst(b, 0.11f, 0.06f, 1600f, 1600f, 0.06f, Band.Band, 0.55f, 1f, 0f, 0.009f);
            Thump(b, 0.11f, 190f, 85f, 0.015f, 0.045f, 0.8f, 1.3f);
            Partials(b, 0.11f, 0.2f, 0.05f, 2250f, 3380f, 5070f);
            // Charge-up and ready blip
            Tone(b, 0.16f, 0.17f, 330f, 990f, Wave.Square, 0.16f, 0.01f, 1f, 3000f);
            Tone(b, 0.345f, 0.09f, Midi(88), Midi(88), Wave.Sine, 0.32f, 0.002f, 0.06f, 9000f);
            Tone(b, 0.345f, 0.09f, Midi(100), Midi(100), Wave.Pulse, 0.07f, 0.002f, 0.04f, 7000f);
            return Finish(b, 0.7f);
        }

        /// <summary>Two-note chiptune coin with a sparkle an octave up.</summary>
        private static float[] Coin()
        {
            float[] b = Buffer(0.3f);
            float lo = Midi(83), hi = Midi(88);
            Tone(b, 0f, 0.055f, lo, lo, Wave.Pulse, 0.3f, 0.001f, 1f, 7000f);
            Tone(b, 0f, 0.055f, lo * 2f, lo * 2f, Wave.Sine, 0.12f, 0.001f, 1f, 9000f);
            Tone(b, 0.055f, 0.2f, hi, hi, Wave.Pulse, 0.3f, 0.001f, 0.09f, 7000f);
            Tone(b, 0.055f, 0.2f, hi * 2f, hi * 2f, Wave.Sine, 0.15f, 0.001f, 0.07f, 9000f);
            return Finish(b, 0.42f);
        }

        /// <summary>Missile launch: ignition pop and thump, a rocket hiss that falls away, a doppler tone and sparks.</summary>
        private static float[] MissileLaunch()
        {
            float[] b = Buffer(0.8f);
            Thump(b, 0f, 150f, 55f, 0.025f, 0.08f, 0.9f, 1.4f);
            NoiseBurst(b, 0f, 0.05f, 5000f, 5000f, 0.05f, Band.Low, 0.1f, 0.7f, 0f, 0.012f);
            NoiseBurst(b, 0.005f, 0.75f, 3600f, 850f, 0.6f, Band.Band, 0.3f, 0.85f, 0.012f, 0.28f);
            NoiseBurst(b, 0f, 0.6f, 320f, 200f, 0.6f, Band.Low, 0.2f, 0.55f, 0.01f, 0.22f);
            Tone(b, 0.01f, 0.5f, 640f, 170f, Wave.Saw, 0.18f, 0.005f, 0.25f, 2200f);
            Crackle(b, 0.02f, 0.6f, 500f, 0.2f, 0.3f, 2800f);
            return Finish(b, 0.7f, 1.2f);
        }

        /// <summary>Lock-on alarm: two sharp beeps, each with a small upward chirp.</summary>
        private static float[] MissileWarning()
        {
            float[] b = Buffer(0.3f);
            for (int k = 0; k < 2; k++)
            {
                float at = k * 0.13f;
                Tone(b, at, 0.075f, 1700f, 1800f, Wave.Pulse, 0.35f, 0.002f, 1f, 7000f);
                Tone(b, at, 0.075f, 3400f, 3600f, Wave.Sine, 0.12f, 0.002f, 1f, 9000f);
            }
            return Finish(b, 0.45f);
        }

        /// <summary>
        /// Radar lock beep: a short square tone with its sine body and octave, chirping up a little so it reads as an
        /// electronic warning over the music. RushAudio repeats it faster (and a touch higher) as the missile closes; the
        /// buffer leaves a gap after the tone so the closing fade never touches it.
        /// </summary>
        private static float[] LockBeep()
        {
            float[] b = Buffer(0.11f);
            Tone(b, 0f, 0.058f, 1250f, 1300f, Wave.Square, 0.26f, 0.0015f, 0.3f, 6000f);
            Tone(b, 0f, 0.058f, 1250f, 1300f, Wave.Sine, 0.3f, 0.0015f, 0.3f, 9000f);
            Tone(b, 0f, 0.058f, 2500f, 2600f, Wave.Sine, 0.12f, 0.0015f, 0.15f, 9000f);
            return Finish(b, 0.55f);
        }

        /// <summary>
        /// "Roll now" alarm loop (0.5 s): a fast two-tone warble, 1760 and 1320 Hz (a fourth apart) for 50 ms each, square
        /// over sine with the octave. Every tone makes whole cycles in its 50 ms; the pitch glides about a millisecond
        /// between them (a one-pole glide keeps the cycle count of a period exact). The loop is written twice and only
        /// the second pass is kept, so the glide and the filter have settled and it repeats without a seam. No fades.
        /// </summary>
        private static float[] LockWarble()
        {
            const int Tones = 10;                          // five hi-lo pairs
            const float High = 1760f, Low = 1320f;         // multiples of 20 Hz: whole cycles in 1/20 s
            int seg = SampleRate / 20, n = seg * Tones;
            float[] o = new float[n];
            Svf lp = default;
            lp.Set(5000f, 0.1f, SampleRate);
            float hz = High, glide = Coef(180f, SampleRate);
            double phase = 0.0; // double, so a period adds up to exactly whole cycles
            for (int i = 0; i < 2 * n; i++)
            {
                hz += ((i / seg) % 2 == 0 ? High - hz : Low - hz) * glide;
                float dt = hz / SampleRate;
                phase += dt;
                if (phase >= 1.0) phase -= 1.0;
                float p = (float)phase, p2 = p + p;
                if (p2 >= 1f) p2 -= 1f;
                float x = lp.Low(BlepPulse(p, dt, 0.5f)) * 0.3f + Sin01(p) * 0.5f + Sin01(p2) * 0.12f;
                if (i >= n) o[i - n] = x;
            }
            float max = 1e-6f;
            for (int i = 0; i < n; i++) max = Math.Max(max, Math.Abs(o[i]));
            float g = 0.45f / max;
            for (int i = 0; i < n; i++) o[i] *= g;
            return o;
        }

        /// <summary>Missile dodged: an upward swoosh and the missile whistling past.</summary>
        private static float[] Dodge()
        {
            float[] b = Buffer(0.6f);
            Whoosh(b, 0f, 0.45f, 500f, 5200f, 2600f, 0.3f, 0.5f, 0.7f);
            Tone(b, 0.03f, 0.42f, 1500f, 480f, Wave.Sine, 0.18f, 0.02f, 0.18f, 6000f);
            return Finish(b, 0.6f);
        }

        /// <summary>Layered explosion: crack, low boom, a noise body that darkens, rumble and a crackling tail.</summary>
        private static float[] Explosion(bool big)
        {
            float[] b = Buffer(big ? 2.7f : 1.5f);
            NoiseBurst(b, 0f, 0.03f, 9000f, 9000f, 0.03f, Band.Low, 0f, 1f, 0f, 0.004f);
            if (big)
            {
                Thump(b, 0f, 105f, 38f, 0.07f, 0.45f, 1f, 1.5f);
                Thump(b, 0.13f, 85f, 32f, 0.09f, 0.6f, 0.85f, 1.5f);
                NoiseBurst(b, 0f, 2.6f, 6000f, 180f, 0.9f, Band.Low, 0.15f, 1f, 0.002f, 0.8f);
                NoiseBurst(b, 0f, 2.6f, 140f, 110f, 2f, Band.Low, 0.1f, 0.85f, 0.01f, 1.1f);
                NoiseBurst(b, 0.13f, 0.6f, 900f, 700f, 0.5f, Band.Band, 0.3f, 0.5f, 0.002f, 0.18f);
                Crackle(b, 0.08f, 2.5f, 1100f, 0.8f, 0.6f, 2200f);
            }
            else
            {
                Thump(b, 0f, 115f, 42f, 0.06f, 0.32f, 1f, 1.5f);
                NoiseBurst(b, 0f, 1.45f, 5200f, 240f, 0.6f, Band.Low, 0.15f, 1f, 0.002f, 0.42f);
                NoiseBurst(b, 0f, 1.45f, 150f, 120f, 1.4f, Band.Low, 0.1f, 0.7f, 0.01f, 0.6f);
                Crackle(b, 0.05f, 1.35f, 900f, 0.45f, 0.55f, 2400f);
            }
            return Finish(b, big ? 0.95f : 0.85f, big ? 1.4f : 1.25f);
        }

        /// <summary>Impact: a dull thud, a metallic clang and a short crunch.</summary>
        private static float[] Hit()
        {
            float[] b = Buffer(0.4f);
            Thump(b, 0f, 175f, 62f, 0.02f, 0.07f, 1f, 1.4f);
            Partials(b, 0f, 0.28f, 0.11f, 840f, 1310f, 2150f, 3330f);
            NoiseBurst(b, 0f, 0.12f, 1600f, 1600f, 0.12f, Band.Band, 0.35f, 0.9f, 0f, 0.028f);
            NoiseBurst(b, 0f, 0.02f, 7000f, 7000f, 0.02f, Band.High, 0f, 0.4f, 0f, 0.004f);
            return Finish(b, 0.75f, 1.2f);
        }

        /// <summary>Near miss: air tearing past (resonant noise up then down) over a low pass-by drone.</summary>
        private static float[] NearMiss()
        {
            float[] b = Buffer(0.5f);
            Whoosh(b, 0f, 0.46f, 800f, 6500f, 1100f, 0.16f, 0.55f, 0.85f);
            Tone(b, 0f, 0.4f, 240f, 95f, Wave.Saw, 0.14f, 0.1f, 0.15f, 900f);
            return Finish(b, 0.68f);
        }

        /// <summary>Afterburner: ignition thump, a widening rush of air, a rising detuned growl and sparks.</summary>
        private static float[] Boost()
        {
            float[] b = Buffer(1.1f);
            Thump(b, 0f, 95f, 45f, 0.05f, 0.12f, 0.75f, 1.3f);
            NoiseBurst(b, 0f, 1.05f, 300f, 7000f, 0.35f, Band.Low, 0.45f, 0.9f, 0.015f, 0.42f);
            Tone(b, 0f, 0.65f, 80f, 240f, Wave.Saw, 0.14f, 0.02f, 0.45f, 1800f);
            Tone(b, 0f, 0.65f, 80f * 1.012f, 240f * 1.012f, Wave.Saw, 0.14f, 0.02f, 0.45f, 1800f);
            Tone(b, 0f, 0.65f, 80f * 0.988f, 240f * 0.988f, Wave.Saw, 0.14f, 0.02f, 0.45f, 1800f);
            Crackle(b, 0.05f, 0.8f, 350f, 0.35f, 0.25f, 3000f);
            return Finish(b, 0.62f, 1.2f);
        }

        /// <summary>Barrel roll: two quick swishes as the wings turn through the air.</summary>
        private static float[] Roll()
        {
            float[] b = Buffer(0.45f);
            Whoosh(b, 0f, 0.24f, 700f, 3600f, 1500f, 0.12f, 0.4f, 0.6f);
            Whoosh(b, 0.17f, 0.26f, 650f, 3200f, 1300f, 0.12f, 0.4f, 0.5f);
            return Finish(b, 0.6f);
        }

        /// <summary>Checkpoint: a bright rising A major run of plucks and bells with a lift of air.</summary>
        private static float[] GatePass()
        {
            float[] b = Buffer(0.95f);
            float[] notes = { 81, 85, 88, 93 };
            for (int i = 0; i < notes.Length; i++)
            {
                float at = i * 0.05f;
                Pluck(b, at, 0.4f, Midi(notes[i]), 0.2f, 2, 6500f, 2000f, 0.2f, 0.002f, 0.3f);
                Bell(b, at, Midi(notes[i] + 12), 0.14f, 0.35f, 1.5f);
            }
            Whoosh(b, 0f, 0.3f, 1500f, 7000f, 5000f, 0.25f, 0.3f, 0.15f);
            return Finish(Space(b, 0.3f, 0.8f, 0.35f, 0.5f), 0.62f);
        }

        /// <summary>Win fanfare: a rising A major call into a held chord with bells, a thump and a cymbal.</summary>
        private static float[] Win()
        {
            float[] b = Buffer(1.6f);
            float[] call = { 76, 81, 85 };
            for (int i = 0; i < call.Length; i++) Pluck(b, i * 0.11f, 0.1f, Midi(call[i]), 0.26f, 3, 5000f, 2200f, 0.5f, 0.012f, 0.6f);
            Pluck(b, 0.33f, 1f, Midi(88), 0.26f, 3, 5000f, 2200f, 0.5f, 0.012f, 0.7f);
            float[] chord = { 69, 76, 81, 85 };
            for (int i = 0; i < chord.Length; i++) Pluck(b, 0.33f, 0.9f, Midi(chord[i]), 0.15f, 3, 4000f, 1600f, 0.6f, 0.01f, 0.7f);
            Bell(b, 0.36f, Midi(93), 0.18f, 0.4f, 1.8f);
            Bell(b, 0.42f, Midi(100), 0.16f, 0.4f, 1.8f);
            Bell(b, 0.48f, Midi(105), 0.12f, 0.4f, 1.8f);
            Thump(b, 0.33f, 140f, 48f, 0.03f, 0.15f, 0.55f, 1.3f);
            NoiseBurst(b, 0.33f, 1.2f, 6000f, 6000f, 1.2f, Band.High, 0.1f, 0.25f, 0.002f, 0.35f);
            return Finish(Space(b, 0.3f, 0.82f, 0.35f, 0.8f), 0.7f, 1.3f);
        }

        /// <summary>Lose: a falling "wah-wah" phrase whose last note sags.</summary>
        private static float[] Lose()
        {
            float[] b = Buffer(1.5f);
            SadNote(b, 0f, 0.21f, Midi(76), Midi(76), 0.5f);
            SadNote(b, 0.23f, 0.21f, Midi(72), Midi(72), 0.5f);
            SadNote(b, 0.46f, 0.21f, Midi(69), Midi(69), 0.5f);
            SadNote(b, 0.69f, 0.7f, Midi(68), Midi(66), 0.55f);
            return Finish(Space(b, 0.25f, 0.8f, 0.45f, 0.6f), 0.36f);
        }

        // =====================================================================
        // ENGINE
        // =====================================================================

        /// <summary>
        /// Two-second jet engine drone (mono, <see cref="SampleRate"/>): a low harmonic rumble, a turbine whine with a
        /// slow warble, filtered roar and hiss, all with whole cycles in the loop. The filters' tails are added back
        /// onto the start, so it loops without a seam. RushAudio pitches it with the jet's speed.
        /// </summary>
        public static float[] BuildEngineLoop()
        {
            _seed = 0x1234567u;
            const float Seconds = 2f;
            int n = (int)(Seconds * SampleRate);
            int total = n + (int)(0.3f * SampleRate);
            float[] o = new float[n];
            Svf tone = default, roar = default, hiss = default;
            tone.Set(700f, 0.2f, SampleRate);
            roar.Set(420f, 0.1f, SampleRate);
            hiss.Set(2800f, 0.2f, SampleRate);
            const float F0 = 85f; // every frequency below makes whole cycles in two seconds
            float dt0 = F0 / SampleRate;
            for (int i = 0; i < total; i++)
            {
                bool source = i < n; // after the loop only the filters ring on (they wrap onto the start)
                double t = (double)i / SampleRate;
                float rumble = 0f, whine = 0f, nz = 0f, nz2 = 0f;
                if (source)
                {
                    float p = Frac(F0 * t);
                    rumble = BlepSaw(p, dt0) * 0.7f + BlepPulse(Frac(2.0 * F0 * t), dt0 * 2f, 0.5f) * 0.2f;
                    double warble = 0.6 * Math.Sin(TwoPi * 1.5 * t); // phase wobble in cycles, period 2/3 s
                    whine = Sin01(Frac(1445.0 * t + warble)) + 0.5f * Sin01(Frac(2167.5 * t + 1.5 * warble));
                    nz = Noise();
                    nz2 = Noise();
                }
                float throb = 1f + 0.06f * Sin01(Frac(8.5 * t));
                float surge = 1f + 0.1f * Sin01(Frac(1.0 * t)) + 0.05f * Sin01(Frac(2.5 * t));
                float x = tone.Low(rumble) * 0.55f * throb + whine * 0.07f + (roar.Low(nz) * 1.4f + hiss.Band(nz2) * 0.3f) * surge;
                o[i % n] += x;
            }
            double sum = 0;
            for (int i = 0; i < n; i++) sum += o[i] * o[i];
            float g = 0.28f / (float)Math.Sqrt(sum / n + 1e-12);
            for (int i = 0; i < n; i++) o[i] = Knee(o[i] * g);
            return o;
        }

        private static float Frac(double x) => (float)(x - Math.Floor(x));

        // =====================================================================
        // BUILDING BLOCKS (all add into a buffer at SampleRate)
        // =====================================================================

        private static float[] Buffer(float seconds) => new float[(int)(seconds * SampleRate)];

        private static float Decay(float seconds) => Decay(seconds, SampleRate);

        /// <summary>Sine whose pitch falls from hi to lo: kicks, booms, impacts. Drive above 1 adds saturation.</summary>
        private static void Thump(float[] buf, float at, float hi, float lo, float pitchTau, float ampTau, float amp, float drive = 1f)
        {
            int start = (int)(at * SampleRate);
            float pe = 1f, env = 1f, phase = 0f, pc = Decay(pitchTau), ac = Decay(ampTau);
            for (int i = start; i < buf.Length; i++)
            {
                float hz = lo + (hi - lo) * pe;
                pe *= pc;
                phase += hz / SampleRate;
                if (phase >= 1f) phase -= 1f;
                float s = Sin01(phase);
                if (drive > 1f) s = SoftClip(s * drive);
                buf[i] += s * env * amp;
                env *= ac;
                if (env < 1e-4f) break;
            }
        }

        /// <summary>
        /// Oscillator note gliding exponentially from one pitch to another over its length, through a fixed low-pass.
        /// Attack ramp, exponential decay, short release at the end.
        /// </summary>
        private static void Tone(float[] buf, float at, float seconds, float fromHz, float toHz, Wave wave, float amp,
            float attack, float decayTau, float cutoff)
        {
            int start = (int)(at * SampleRate), len = Math.Max(1, (int)(seconds * SampleRate)), rel = (int)(0.008f * SampleRate);
            int atk = Math.Max(1, (int)(attack * SampleRate));
            Svf f = default;
            f.Set(cutoff, 0.1f, SampleRate);
            float hz = fromHz, step = MathF.Pow(toHz / fromHz, 1f / len), phase = 0f, env = 1f, ec = Decay(decayTau);
            for (int i = 0; i < len + rel && start + i < buf.Length; i++)
            {
                float dt = hz / SampleRate;
                phase += dt;
                if (phase >= 1f) phase -= 1f;
                float s;
                switch (wave)
                {
                    case Wave.Saw: s = BlepSaw(phase, dt); break;
                    case Wave.Square: s = BlepPulse(phase, dt, 0.5f); break;
                    case Wave.Pulse: s = BlepPulse(phase, dt, 0.25f) * 0.9f; break;
                    default: s = Sin01(phase); break;
                }
                float a = i < atk ? (float)i / atk : 1f;
                if (i >= len) a *= 1f - (float)(i - len) / rel;
                else hz *= step;
                buf[start + i] += f.Low(s) * env * a * amp;
                env *= ec;
            }
        }

        /// <summary>Noise through a filter whose cutoff glides exponentially over sweepSeconds, then holds.</summary>
        private static void NoiseBurst(float[] buf, float at, float seconds, float fromHz, float toHz, float sweepSeconds,
            Band mode, float res, float amp, float attack, float decayTau)
        {
            int start = (int)(at * SampleRate), len = (int)(seconds * SampleRate), sweep = Math.Max(1, (int)(sweepSeconds * SampleRate));
            int atk = (int)(attack * SampleRate), fade = (int)(0.01f * SampleRate);
            Svf f = default;
            float cut = fromHz, step = MathF.Pow(toHz / fromHz, 1f / sweep), env = 1f, ec = Decay(decayTau);
            for (int i = 0; i < len && start + i < buf.Length; i++)
            {
                if ((i & 15) == 0) f.Set(cut, res, SampleRate);
                if (i < sweep) cut *= step;
                float x = Noise();
                float y = mode == Band.Low ? f.Low(x) : mode == Band.Band ? f.Band(x) : f.High(x);
                float a = atk > 0 && i < atk ? (float)i / atk : 1f;
                if (len - i < fade) a *= (float)(len - i) / fade;
                buf[start + i] += y * env * a * amp;
                env *= ec;
                if (env < 1e-4f) break;
            }
        }

        /// <summary>Resonant noise swoosh: cutoff rises to a peak and falls again while the level swells and fades.</summary>
        private static void Whoosh(float[] buf, float at, float seconds, float lowHz, float peakHz, float endHz, float peakTime, float res, float amp)
        {
            int start = (int)(at * SampleRate), len = (int)(seconds * SampleRate), peak = Math.Max(1, (int)(peakTime * SampleRate));
            Svf f = default;
            for (int i = 0; i < len && start + i < buf.Length; i++)
            {
                float env;
                if ((i & 15) == 0)
                {
                    float cut = i < peak
                        ? lowHz * MathF.Pow(peakHz / lowHz, (float)i / peak)
                        : peakHz * MathF.Pow(endHz / peakHz, (float)(i - peak) / Math.Max(1, len - peak));
                    f.Set(cut, res, SampleRate);
                }
                if (i < peak)
                {
                    float u = (float)i / peak;
                    env = u * u;
                }
                else
                {
                    float u = 1f - (float)(i - peak) / Math.Max(1, len - peak);
                    env = u * u;
                }
                buf[start + i] += f.Band(Noise()) * env * amp * 1.5f;
            }
        }

        /// <summary>Glassy bell: two-operator FM (modulator at 3.5x) whose brightness fades faster than the tone.</summary>
        private static void Bell(float[] buf, float at, float hz, float amp, float decay, float brightness)
        {
            int start = (int)(at * SampleRate), atk = (int)(0.002f * SampleRate);
            float pc = 0f, pm = 0f, dc = hz / SampleRate, dm = hz * 3.5f / SampleRate;
            float env = 1f, ec = Decay(decay), index = brightness, ic = Decay(decay * 0.35f);
            for (int i = start; i < buf.Length; i++)
            {
                pm += dm;
                if (pm >= 1f) pm -= 1f;
                pc += dc;
                if (pc >= 1f) pc -= 1f;
                float p = pc + index * 0.159f * Sin01(pm);
                p -= MathF.Floor(p);
                float a = i - start < atk ? (float)(i - start) / atk : 1f;
                buf[i] += Sin01(p) * env * amp * a;
                env *= ec;
                index *= ic;
                if (env < 1e-4f) break;
            }
        }

        /// <summary>Plucked synth note: detuned band-limited saws through a low-pass that closes from cutHi to cutLo.</summary>
        private static void Pluck(float[] buf, float at, float seconds, float hz, float amp, int saws, float cutHi, float cutLo,
            float filterTau, float attack, float decayTau)
        {
            int start = (int)(at * SampleRate), len = (int)(seconds * SampleRate), rel = (int)(0.06f * SampleRate);
            int atk = Math.Max(1, (int)(attack * SampleRate));
            Svf f = default;
            float p0 = 0.1f, p1 = 0.47f, p2 = 0.83f, fe = 1f, fc = Decay(filterTau / 16f), env = 1f, ec = Decay(decayTau);
            float d0 = hz / SampleRate, d1 = d0 * 1.006f, d2 = d0 * 0.994f, g = amp / saws;
            for (int i = 0; i < len + rel && start + i < buf.Length; i++)
            {
                if ((i & 15) == 0)
                {
                    f.Set(cutLo + (cutHi - cutLo) * fe, 0.2f, SampleRate);
                    fe *= fc;
                }
                float s = NextSaw(ref p0, d0);
                if (saws > 1) s += NextSaw(ref p1, d1);
                if (saws > 2) s += NextSaw(ref p2, d2);
                float a = i < atk ? (float)i / atk : 1f;
                if (i >= len) a *= 1f - (float)(i - len) / rel;
                buf[start + i] += f.Low(s) * env * a * g;
                env *= ec;
            }
        }

        /// <summary>Metallic ring: unrelated sine partials, the higher ones dying sooner.</summary>
        private static void Partials(float[] buf, float at, float amp, float tau, params float[] hz)
        {
            int start = (int)(at * SampleRate);
            for (int k = 0; k < hz.Length; k++)
            {
                float phase = 0f, dt = hz[k] / SampleRate, env = amp / hz.Length * 2f, ec = Decay(tau * (1f - 0.15f * k));
                for (int i = start; i < buf.Length; i++)
                {
                    phase += dt;
                    if (phase >= 1f) phase -= 1f;
                    buf[i] += Sin01(phase) * env;
                    env *= ec;
                    if (env < 1e-5f) break;
                }
            }
        }

        /// <summary>Crackle: random sparks (density per second, thinning out) rung through a band-pass.</summary>
        private static void Crackle(float[] buf, float at, float seconds, float density, float densityTau, float amp, float centreHz)
        {
            int start = (int)(at * SampleRate), len = (int)(seconds * SampleRate);
            Svf f = default;
            f.Set(centreHz, 0.5f, SampleRate);
            float chance = density / SampleRate, dc = Decay(densityTau), spark = 0f, sc = Decay(0.0015f);
            for (int i = 0; i < len && start + i < buf.Length; i++)
            {
                if (Rand01(ref _seed) < chance) spark = Noise() >= 0f ? 1f : -1f;
                spark *= sc;
                if (spark < 1e-9f && spark > -1e-9f) spark = (i & 1) == 0 ? 1e-18f : -1e-18f; // no denormals
                buf[start + i] += f.Band(spark * (0.4f + 0.6f * Rand01(ref _seed))) * amp * 3f;
                chance *= dc;
            }
        }

        /// <summary>Sad trombone-ish note: pulse and saw through a low-pass that opens and closes (wah), pitch may sag.</summary>
        private static void SadNote(float[] buf, float at, float seconds, float fromHz, float toHz, float amp)
        {
            int start = (int)(at * SampleRate), len = (int)(seconds * SampleRate), rel = (int)(0.05f * SampleRate);
            int atk = (int)(0.02f * SampleRate);
            Svf f = default;
            float hz = fromHz, step = MathF.Pow(toHz / fromHz, 1f / len), p0 = 0f, p1 = 0.3f;
            for (int i = 0; i < len + rel && start + i < buf.Length; i++)
            {
                if ((i & 15) == 0)
                {
                    float wah = MathF.Sin(Pi * Math.Min(1f, (float)i / len));
                    f.Set(500f + 1700f * wah, 0.35f, SampleRate);
                }
                float dt = hz / SampleRate;
                p0 += dt;
                if (p0 >= 1f) p0 -= 1f;
                float s = BlepPulse(p0, dt, 0.4f) * 0.6f + NextSaw(ref p1, dt * 1.004f) * 0.4f;
                float a = i < atk ? (float)i / atk : 1f;
                if (i >= len) a *= 1f - (float)(i - len) / rel;
                else hz *= step;
                buf[start + i] += f.Low(s) * a * amp;
            }
        }

        /// <summary>Feedback echo in place (the buffer needs room for the repeats).</summary>
        private static void Echo(float[] buf, float seconds, float feedback)
        {
            int d = (int)(seconds * SampleRate);
            for (int i = d; i < buf.Length; i++) buf[i] += buf[i - d] * feedback;
        }

        /// <summary>Adds a small room: returns a longer buffer with the reverb tail.</summary>
        private static float[] Space(float[] dry, float wet, float room, float damp, float tailSeconds)
        {
            Reverb r = new Reverb(SampleRate, room, damp);
            float[] o = new float[dry.Length + (int)(tailSeconds * SampleRate)];
            int fade = Math.Min(dry.Length, (int)(0.05f * SampleRate));
            for (int i = 0; i < fade; i++) dry[dry.Length - 1 - i] *= (float)i / fade; // notes still ringing end softly
            for (int i = 0; i < o.Length; i++)
            {
                float x = i < dry.Length ? dry[i] : 0f;
                r.Process(x, out float l, out float rr);
                o[i] = x + (l + rr) * 0.5f * wet;
            }
            return o;
        }

        /// <summary>Optional drive into the soft limiter, then scale to the peak; short fades so it never clicks.</summary>
        private static float[] Finish(float[] buf, float peak, float drive = 1f)
        {
            float max = 1e-6f;
            for (int i = 0; i < buf.Length; i++) max = Math.Max(max, Math.Abs(buf[i]));
            float g = drive / max;
            max = 1e-6f;
            for (int i = 0; i < buf.Length; i++)
            {
                buf[i] = Knee(buf[i] * g);
                max = Math.Max(max, Math.Abs(buf[i]));
            }
            g = peak / max;
            int fadeIn = Math.Min(buf.Length, 16), fadeOut = Math.Min(buf.Length, (int)(0.04f * SampleRate));
            for (int i = 0; i < buf.Length; i++) buf[i] *= g;
            for (int i = 0; i < fadeIn; i++) buf[i] *= (float)i / fadeIn;
            for (int i = 0; i < fadeOut; i++) buf[buf.Length - 1 - i] *= (float)i / fadeOut;
            return buf;
        }
    }
}
