using System;
using System.Collections.Generic;

namespace CannonCity
{
    /// <summary>
    /// Music: a small offline sequencer and synth. Each track is a list of note events (drums, bass, supersaw pad,
    /// lead, arpeggio, fills and risers) rendered in 512-sample chunks through a mix bus with side-chain pump from the
    /// kick, a ping-pong echo, a small room reverb and a soft limiter. The loop is rendered once plus a tail with no
    /// new notes; the tail (ringing notes, echoes, reverb) is added onto the start, so the loop repeats without a seam.
    /// Both tracks are in A minor, 16 bars with an A and a B section, a drum fill and a riser into the wrap.
    /// </summary>
    public static partial class RushSynth
    {
        /// <summary>Sample rate of a music loop (the calm menu track is written at a lower rate to save memory).</summary>
        public static int MusicRate(RushMusic track) => track == RushMusic.Menu ? 24000 : 32000;

        /// <summary>Starts writing a music loop (interleaved stereo); step it until done, RushAudio spreads it over frames.</summary>
        public static RushSynthJob CreateMusicJob(RushMusic track) => new SongJob(track == RushMusic.Menu ? MenuStyle() : RaceStyle(), track);

        /// <summary>Writes a whole music loop at once (interleaved stereo at <see cref="MusicRate"/>).</summary>
        public static float[] BuildMusic(RushMusic track)
        {
            RushSynthJob job = CreateMusicJob(track);
            job.RunToEnd();
            return job.Samples;
        }

#if RUSH_SYNTH_DEBUG
        /// <summary>Preview tool only: bit mask of instruments to keep (1 &lt;&lt; Inst), -1 for all.</summary>
        public static int DebugSolo = -1;
        /// <summary>Preview tool only: skip the loudness match and limiter; the gain it would have used.</summary>
        public static bool DebugRaw;
        public static float DebugLastGain;
#endif

        private enum Inst : byte { Kick, Snare, Clap, Hat, Crash, Tom, Riser, Bass, Pad, Lead, Arp }

        private struct Ev
        {
            public int Start, Length;
            public Inst Inst;
            public float Note, Vel, Pan, Glide, Aux, Aux2;
        }

        private struct Voice
        {
            public bool On, Attacking;
            public Inst Inst;
            public int Wait, Age, Length;
            public float Vel, PanL, PanR, Freq, Target, Env, Env2, Aux, C1, C2;
            public float P0, P1, P2, P3, P4;
            public float Lp, Hp;
            public Svf F1, F2;
        }

        /// <summary>Sound design and mix settings of one track.</summary>
        private sealed class Style
        {
            public int Rate;
            public float Bpm, Swing, TailSeconds = 3.5f, TargetRms = 0.2f;
            public float KickHigh, KickLow, KickPitchTau, KickHold, KickTau, KickDrive, KickClick, KickLevel;
            public float SnareLevel, SnareTau, SnareReverb, ClapLevel, ClapTau, ClapReverb;
            public float HatLevel, HatCut, HatReverb, ShakerLevel, CrashLevel, CrashTau, TomLevel;
            public float RiserLevel, RiserFrom, RiserTo;
            public float BassLevel, BassCut, BassEnvAmt, BassFilterTau, BassRes, BassSaw, BassSub, BassSustain, BassDecayTau;
            public float[] PadCents, PadPans;
            public float PadLevel, PadAttack, PadRelease, PadCutA, PadCutB, PadLfo, PadRes, PadReverb;
            public bool LeadSoft;
            public float LeadLevel, LeadAttack, LeadRelease, LeadCut, LeadEnvAmt, LeadFilterTau, LeadRes;
            public float LeadVibrato, LeadGlide, LeadDelay, LeadReverb;
            public float ArpLevel, ArpCutLo, ArpCutHi, ArpFilterTau, ArpRes, ArpDecay, ArpDelay, ArpReverb;
            public float DuckDepth, DuckRelease, DelayFeedback, DelayWet, DelayDamp, ReverbRoom, ReverbDamp, ReverbWet;
        }

        /// <summary>Race: 128 BPM, punchy four-on-the-floor, galloping bass, bright supersaw and a saw lead hook.</summary>
        private static Style RaceStyle() => new Style
        {
            Rate = 32000, Bpm = 128f, Swing = 0f, TargetRms = 0.22f,
            KickHigh = 165f, KickLow = 48f, KickPitchTau = 0.028f, KickHold = 0.012f, KickTau = 0.16f, KickDrive = 1.35f,
            KickClick = 0.35f, KickLevel = 0.95f,
            SnareLevel = 0.42f, SnareTau = 0.12f, SnareReverb = 0.3f, ClapLevel = 0.95f, ClapTau = 0.085f, ClapReverb = 0.4f,
            HatLevel = 0.5f, HatCut = 7200f, HatReverb = 0.05f, ShakerLevel = 0.3f, CrashLevel = 0.32f, CrashTau = 0.55f,
            TomLevel = 0.4f, RiserLevel = 0.32f, RiserFrom = 350f, RiserTo = 9500f,
            BassLevel = 0.38f, BassCut = 260f, BassEnvAmt = 7f, BassFilterTau = 0.09f, BassRes = 0.5f, BassSaw = 0.65f,
            BassSub = 0.35f, BassSustain = 0.7f, BassDecayTau = 0.25f,
            PadCents = new[] { -16f, -7f, 0f, 7f, 16f }, PadPans = new[] { -0.85f, 0.45f, 0f, -0.45f, 0.85f },
            PadLevel = 0.3f, PadAttack = 0.05f, PadRelease = 0.15f, PadCutA = 2400f, PadCutB = 3600f, PadLfo = 0.25f,
            PadRes = 0.15f, PadReverb = 0.3f,
            LeadSoft = false, LeadLevel = 0.45f, LeadAttack = 0.006f, LeadRelease = 0.07f, LeadCut = 2600f, LeadEnvAmt = 1.6f,
            LeadFilterTau = 0.18f, LeadRes = 0.25f, LeadVibrato = 0.004f, LeadGlide = 0.018f, LeadDelay = 0.3f, LeadReverb = 0.22f,
            ArpLevel = 0.28f, ArpCutLo = 500f, ArpCutHi = 4500f, ArpFilterTau = 0.06f, ArpRes = 0.35f, ArpDecay = 0.11f,
            ArpDelay = 0.4f, ArpReverb = 0.2f,
            DuckDepth = 0.55f, DuckRelease = 0.11f, DelayFeedback = 0.4f, DelayWet = 0.45f, DelayDamp = 3500f,
            ReverbRoom = 0.82f, ReverbDamp = 0.35f, ReverbWet = 0.55f
        };

        /// <summary>Menu: 100 BPM, laid-back swung groove, warm 7th-chord pads, round bass and a soft vibrato lead.</summary>
        private static Style MenuStyle() => new Style
        {
            Rate = 24000, Bpm = 100f, Swing = 0.16f, TargetRms = 0.22f,
            KickHigh = 130f, KickLow = 45f, KickPitchTau = 0.035f, KickHold = 0.01f, KickTau = 0.2f, KickDrive = 1.2f,
            KickClick = 0.2f, KickLevel = 0.8f,
            SnareLevel = 0.42f, SnareTau = 0.1f, SnareReverb = 0.5f, ClapLevel = 0.75f, ClapTau = 0.13f, ClapReverb = 0.6f,
            HatLevel = 0.24f, HatCut = 6500f, HatReverb = 0.1f, ShakerLevel = 0.2f, CrashLevel = 0.22f, CrashTau = 0.8f,
            TomLevel = 0.4f, RiserLevel = 0.3f, RiserFrom = 300f, RiserTo = 7000f,
            BassLevel = 0.32f, BassCut = 200f, BassEnvAmt = 3.5f, BassFilterTau = 0.2f, BassRes = 0.3f, BassSaw = 0.4f,
            BassSub = 0.5f, BassSustain = 0.8f, BassDecayTau = 0.4f,
            PadCents = new[] { -10f, -3.5f, 3.5f, 10f }, PadPans = new[] { -0.7f, 0.3f, -0.3f, 0.7f },
            PadLevel = 0.17f, PadAttack = 0.35f, PadRelease = 0.25f, PadCutA = 1500f, PadCutB = 1900f, PadLfo = 0.3f,
            PadRes = 0.15f, PadReverb = 0.5f,
            LeadSoft = true, LeadLevel = 0.48f, LeadAttack = 0.03f, LeadRelease = 0.12f, LeadCut = 1900f, LeadEnvAmt = 0.8f,
            LeadFilterTau = 0.25f, LeadRes = 0.15f, LeadVibrato = 0.005f, LeadGlide = 0.04f, LeadDelay = 0.45f, LeadReverb = 0.4f,
            ArpLevel = 0.26f, ArpCutLo = 450f, ArpCutHi = 2600f, ArpFilterTau = 0.1f, ArpRes = 0.25f, ArpDecay = 0.2f,
            ArpDelay = 0.55f, ArpReverb = 0.4f,
            DuckDepth = 0.35f, DuckRelease = 0.2f, DelayFeedback = 0.45f, DelayWet = 0.5f, DelayDamp = 2800f,
            ReverbRoom = 0.86f, ReverbDamp = 0.45f, ReverbWet = 0.6f
        };

        // ---- Harmony: pad voicings, arpeggio tones and lead phrases (MIDI notes) ----

        private static readonly int[] PadAm = { 57, 60, 64 }, PadF = { 57, 60, 65 }, PadC = { 55, 60, 64 }, PadG = { 55, 59, 62 }, PadE = { 56, 59, 64 };
        private static readonly int[] ArpAm = { 69, 72, 76, 81 }, ArpF = { 65, 69, 72, 77 }, ArpC = { 67, 72, 76, 79 }, ArpG = { 67, 71, 74, 79 }, ArpE = { 68, 71, 76, 80 };

        // Race, one chord a bar. A: Am F C G twice. B: F G Am Am F G E E (the E major pulls back into Am at the wrap)
        private static readonly int[] RaceBass = { 45, 41, 48, 43, 45, 41, 48, 43, 41, 43, 45, 45, 41, 43, 40, 40 };
        private static readonly int[][] RacePads = { PadAm, PadF, PadC, PadG, PadAm, PadF, PadC, PadG, PadF, PadG, PadAm, PadAm, PadF, PadG, PadE, PadE };
        private static readonly int[][] RaceArps = { ArpAm, ArpF, ArpC, ArpG, ArpAm, ArpF, ArpC, ArpG, ArpF, ArpG, ArpAm, ArpAm, ArpF, ArpG, ArpE, ArpE };

        // Lead phrases per bar: (step, length in 16ths, note) triples. A = the hook (3+3+2 rhythm), B = the soaring answer.
        private static readonly int[][] RaceLead =
        {
            new[] { 0, 3, 76, 3, 3, 81, 6, 2, 79, 8, 4, 76, 12, 2, 74, 14, 2, 76 },
            new[] { 0, 3, 72, 3, 3, 77, 6, 2, 76, 8, 6, 72 },
            new[] { 0, 3, 76, 3, 3, 79, 6, 2, 81, 8, 4, 79, 12, 2, 76, 14, 2, 79 },
            new[] { 0, 3, 74, 3, 3, 71, 6, 2, 74, 8, 8, 79 },
            new[] { 0, 3, 76, 3, 3, 81, 6, 2, 79, 8, 4, 76, 12, 2, 74, 14, 2, 76 },
            new[] { 0, 3, 72, 3, 3, 77, 6, 2, 76, 8, 6, 72 },
            new[] { 0, 3, 76, 3, 3, 79, 6, 2, 84, 8, 4, 83, 12, 2, 79, 14, 2, 81 },
            new[] { 0, 3, 83, 3, 3, 81, 6, 2, 79, 8, 4, 74 },
            new[] { 0, 6, 81, 6, 2, 79, 8, 4, 77, 12, 4, 76 },
            new[] { 0, 6, 74, 6, 2, 76, 8, 8, 79 },
            new[] { 0, 4, 76, 4, 4, 81, 8, 6, 84, 14, 2, 83 },
            new[] { 0, 12, 81 },
            new[] { 0, 6, 81, 6, 2, 79, 8, 4, 77, 12, 4, 81 },
            new[] { 0, 6, 83, 6, 2, 81, 8, 4, 79, 12, 4, 83 },
            new[] { 0, 6, 80, 6, 2, 83, 8, 8, 76 },
            new[] { 14, 2, 71 }
        };

        // Menu, 7th chords. A: Am7 Fmaj7 Cmaj7 G6, Am7 Fmaj7 Cmaj7 Em7. B: Dm7 Em7 Fmaj7 G6, Dm7 Em7 Fmaj7 E7
        private static readonly int[] MAm7 = { 57, 60, 64, 67 }, MFmaj7 = { 53, 57, 60, 64 }, MCmaj7 = { 55, 59, 60, 64 }, MG6 = { 55, 59, 62, 64 };
        private static readonly int[] MEm7 = { 52, 55, 59, 62 }, MDm7 = { 53, 57, 60, 62 }, ME7 = { 52, 56, 59, 62 };
        private static readonly int[] MArpAm7 = { 69, 72, 76, 79 }, MArpF = { 65, 69, 72, 76 }, MArpC = { 67, 71, 72, 76 }, MArpG = { 67, 71, 74, 76 };
        private static readonly int[] MArpEm = { 64, 67, 71, 74 }, MArpDm = { 62, 65, 69, 72 }, MArpE7 = { 64, 68, 71, 74 };
        private static readonly int[] MenuBass = { 45, 41, 48, 43, 45, 41, 48, 40, 38, 40, 41, 43, 38, 40, 41, 40 };
        private static readonly int[][] MenuPads = { MAm7, MFmaj7, MCmaj7, MG6, MAm7, MFmaj7, MCmaj7, MEm7, MDm7, MEm7, MFmaj7, MG6, MDm7, MEm7, MFmaj7, ME7 };
        private static readonly int[][] MenuArps = { MArpAm7, MArpF, MArpC, MArpG, MArpAm7, MArpF, MArpC, MArpEm, MArpDm, MArpEm, MArpF, MArpG, MArpDm, MArpEm, MArpF, MArpE7 };
        private static readonly int[][] MenuLead =
        {
            new[] { 0, 4, 76, 4, 2, 79, 6, 6, 81, 12, 2, 79, 14, 2, 76 },
            new[] { 0, 6, 76, 6, 2, 74, 8, 8, 72 },
            new[] { 0, 4, 76, 4, 2, 79, 6, 6, 83, 12, 2, 81, 14, 2, 79 },
            new[] { 0, 6, 79, 6, 2, 76, 8, 8, 74 },
            new[] { 0, 4, 76, 4, 2, 79, 6, 6, 81, 12, 2, 84, 14, 2, 83 },
            new[] { 0, 6, 81, 6, 2, 79, 8, 8, 76 },
            new[] { 0, 4, 79, 4, 2, 76, 6, 2, 74, 8, 4, 76, 12, 4, 79 },
            new[] { 0, 12, 76 },
            null, null, null, null,
            new[] { 0, 6, 81, 6, 2, 79, 8, 4, 77, 12, 4, 76 },
            new[] { 0, 6, 79, 6, 2, 76, 8, 4, 74, 12, 4, 71 },
            new[] { 0, 4, 72, 4, 4, 76, 8, 8, 81 },
            new[] { 0, 8, 80, 8, 6, 76 }
        };

        private static readonly int[] Cycle6 = { 0, 1, 2, 3, 2, 1 };
        private static readonly int[] UpDown8 = { 0, 1, 2, 3, 2, 1, 2, 3 };
        private static readonly float[] HatAccent = { 0.55f, 0.3f, 0.75f, 0.35f };
        private static readonly float[] ShakerAccent = { 0.5f, 0.25f, 0.8f, 0.3f };
        // TR-808 style metal: six square waves at clangy, unrelated frequencies
        private static readonly float[] MetalHz = { 205.3f, 304.4f, 369.6f, 522.7f, 540f, 800f };

        private sealed class SongJob : RushSynthJob
        {
            private const int Chunk = 512;
            private const float ClosedHat = 0.035f, OpenHat = 0.2f;

            private readonly Style _s;
            private readonly int _rate, _sixteenth, _bar, _loop, _tail, _total, _tailFade;
            private readonly float _inv;
            private readonly List<Ev> _list = new List<Ev>(2048);
            private Ev[] _events;
            private int _next;
            private int[] _kicks;
            private int _kick;
            private readonly Voice[] _voices = new Voice[64];
            private readonly float[] _aL = new float[Chunk], _aR = new float[Chunk]; // dry, not ducked (drums, lead, fx)
            private readonly float[] _bL = new float[Chunk], _bR = new float[Chunk]; // dry, ducked by the kick (bass, arp)
            private readonly float[] _pL = new float[Chunk], _pR = new float[Chunk]; // pad bus (filtered, ducked)
            private readonly float[] _dly = new float[Chunk], _dlyDuck = new float[Chunk];
            private readonly float[] _rev = new float[Chunk], _revDuck = new float[Chunk];
            private readonly float[] _metal = new float[Chunk], _hatSrc = new float[Chunk], _shakerSrc = new float[Chunk];
            private float _m0, _m1, _m2, _m3, _m4, _m5;
            private Svf _hatFilter, _shakerFilter;
            private float _roomIn, _roomL, _roomR, _roomPrevL, _roomPrevR;
            private float[] _tailBuf;
            private Svf _padFilterL, _padFilterR;
            private float _padCut;
            private PingPong _delay;
            private Reverb _reverb;
            private float _duck, _denormal = 1e-18f;
            private bool _duckRising;
            private uint _rng;
            private int _pos, _stage, _masterPos;
            private double _sumSquares;
            private float _gain;
            private float _leadEnd = -1f, _leadNote;

            // Per-track coefficients, worked out once
            private readonly float _kickPitch, _kickAmp, _snarePitch, _snareBody, _snareNoise, _snareTop, _snareLow;
            private readonly float _clapBurst, _clapTail, _crashAmp, _tomPitch, _tomAmp;
            private readonly float _bassAttack, _bassDecay, _bassRelease, _bassFilter;
            private readonly float _padAttack, _padRelease;
            private readonly float _leadAttack, _leadDecay, _leadRelease, _leadFilter, _leadGlide;
            private readonly float _arpAttack, _arpDecay, _arpRelease, _arpFilter;
            private readonly float _duckAttack, _duckRelease;
            private readonly int _kickHold, _kickClick, _clapGap, _riserFade;
            private readonly float[] _metalInc = new float[6], _padRatio, _padPanL, _padPanR;

            public SongJob(Style style, RushMusic track)
            {
                _s = style;
                _rate = style.Rate;
                _inv = 1f / _rate;
                Name = "RushMusic_" + track;
                Channels = 2;
                SampleRate = _rate;
                _rng = track == RushMusic.Race ? 0x51ED27u : 0x2F6B9Au;

                _sixteenth = (int)Math.Round(_rate * 15.0 / style.Bpm);
                _bar = _sixteenth * 16;
                _loop = _bar * 16;
                _tail = (int)(style.TailSeconds * _rate);
                _tailFade = _rate;
                _total = _loop + _tail;
                Frames = _loop;
                Samples = new float[_loop * 2];
                _tailBuf = new float[_tail * 2];

                _kickPitch = Decay(style.KickPitchTau, _rate);
                _kickAmp = Decay(style.KickTau, _rate);
                _kickHold = (int)(style.KickHold * _rate);
                _kickClick = (int)(0.004f * _rate);
                _snarePitch = Decay(0.012f, _rate);
                _snareBody = Decay(0.05f, _rate);
                _snareNoise = Decay(style.SnareTau, _rate);
                _snareTop = Coef(Math.Min(9000f, _rate * 0.4f), _rate);
                _snareLow = Coef(1100f, _rate);
                _clapGap = (int)(0.0095f * _rate);
                _clapBurst = Decay(0.0035f, _rate);
                _clapTail = Decay(style.ClapTau, _rate);
                _crashAmp = Decay(style.CrashTau, _rate);
                _tomPitch = Decay(0.04f, _rate);
                _tomAmp = Decay(0.17f, _rate);
                _riserFade = (int)(0.04f * _rate);
                for (int i = 0; i < 6; i++) _metalInc[i] = MetalHz[i] * 1.6f * _inv;

                _bassAttack = 1f / (0.003f * _rate);
                _bassDecay = Decay(style.BassDecayTau, _rate);
                _bassRelease = Decay(0.012f, _rate);
                _bassFilter = Decay(style.BassFilterTau / 16f, _rate);
                _padAttack = 1f / (style.PadAttack * _rate);
                _padRelease = Decay(style.PadRelease, _rate);
                _leadAttack = 1f / (style.LeadAttack * _rate);
                _leadDecay = Decay(0.45f, _rate);
                _leadRelease = Decay(style.LeadRelease, _rate);
                _leadFilter = Decay(style.LeadFilterTau / 16f, _rate);
                _leadGlide = 1f - MathF.Exp(-16f / (style.LeadGlide * _rate));
                _arpAttack = 1f / (0.002f * _rate);
                _arpDecay = Decay(style.ArpDecay, _rate);
                _arpRelease = Decay(0.03f, _rate);
                _arpFilter = Decay(style.ArpFilterTau / 16f, _rate);
                _duckAttack = 1f / (0.004f * _rate);
                _duckRelease = Decay(style.DuckRelease, _rate);

                int saws = style.PadCents.Length;
                _padRatio = new float[saws];
                _padPanL = new float[saws];
                _padPanR = new float[saws];
                for (int i = 0; i < saws; i++)
                {
                    _padRatio[i] = MathF.Pow(2f, style.PadCents[i] / 1200f);
                    float angle = (style.PadPans[i] + 1f) * (Pi / 4f);
                    _padPanL[i] = MathF.Cos(angle) * 1.4142f / saws;
                    _padPanR[i] = MathF.Sin(angle) * 1.4142f / saws;
                }

                _delay = new PingPong(_sixteenth * 3, style.DelayFeedback, style.DelayDamp, _rate);
                _reverb = new Reverb(_rate / 2, style.ReverbRoom, style.ReverbDamp); // runs at half rate, see MixBus
                _hatFilter.Set(style.HatCut, 0.2f, _rate);
                _shakerFilter.Set(style.HatCut * 0.75f, 0.2f, _rate);
                _padCut = style.PadCutA;

                if (track == RushMusic.Menu) ArrangeMenu();
                else ArrangeRace();
                _list.Sort((x, y) => x.Start.CompareTo(y.Start));
                _events = _list.ToArray();

                // Kick times for the side-chain, repeated one loop later so the tail pumps like the start it lands on
                List<int> kicks = new List<int>();
                for (int i = 0; i < _events.Length; i++) if (_events[i].Inst == Inst.Kick) kicks.Add(_events[i].Start);
                int count = kicks.Count;
                for (int i = 0; i < count; i++) kicks.Add(kicks[i] + _loop);
                _kicks = kicks.ToArray();
            }

            // =================================================================
            // ARRANGEMENT
            // =================================================================

            private void Add(Inst inst, int bar, float step, float steps, float note, float vel, float pan = 0f, float aux = 0f, float aux2 = 0f, float glide = 0f)
            {
#if RUSH_SYNTH_DEBUG
                if ((DebugSolo & (1 << (int)inst)) == 0) return;
#endif
                float whole = MathF.Floor(step);
                float swing = _s.Swing > 0f && step == whole && ((int)whole & 1) == 1 ? _s.Swing : 0f;
                int start = (int)Math.Round((bar * 16 + step + swing) * _sixteenth);
                if (start < 0 || start >= _loop) return;
                _list.Add(new Ev
                {
                    Start = start, Length = Math.Max(1, (int)(steps * _sixteenth)), Inst = inst,
                    Note = note, Vel = vel, Pan = pan, Aux = aux, Aux2 = aux2, Glide = glide
                });
            }

            /// <summary>One bar of lead: (step, length, note) triples; a note that starts as the last one ends glides into it.</summary>
            private void Melody(int bar, float vel, int[] phrase)
            {
                if (phrase == null) return;
                for (int k = 0; k + 2 < phrase.Length; k += 3)
                {
                    float start = bar * 16 + phrase[k];
                    float note = phrase[k + 2];
                    float glide = MathF.Abs(start - _leadEnd) < 0.01f && MathF.Abs(note - _leadNote) <= 7f ? _leadNote : 0f;
                    Add(Inst.Lead, bar, phrase[k], phrase[k + 1] - 0.15f, note, vel, 0f, glide: glide);
                    _leadEnd = start + phrase[k + 1];
                    _leadNote = note;
                }
            }

            private float Jitter(float amount) => (Rand01(ref _rng) - 0.5f) * amount;

            private void ArrangeRace()
            {
                for (int bar = 0; bar < 16; bar++)
                {
                    bool b = bar >= 8, breath = bar == 11, fillA = bar == 7, last = bar == 15;

                    // Drums: four on the floor, snare + clap on 2 and 4; bar 12 takes a breath, bars 8 and 16 end in fills
                    for (int beat = 0; beat < 4; beat++)
                    {
                        if (breath && beat > 0) continue;
                        if (last && beat == 3) continue;
                        Add(Inst.Kick, bar, beat * 4, 1f, 0f, beat == 0 ? 1f : 0.94f);
                    }
                    Add(Inst.Snare, bar, 4, 1f, 0f, 0.9f);
                    Add(Inst.Clap, bar, 4, 1f, 0f, 0.85f);
                    if (!fillA && !last)
                    {
                        Add(Inst.Snare, bar, 12, 1f, 0f, 0.95f);
                        Add(Inst.Clap, bar, 12, 1f, 0f, 0.9f);
                    }
                    for (int st = 0; st < 16; st++)
                    {
                        bool offbeat = st % 4 == 2;
                        if (bar < 4 || breath)
                        {
                            if (st % 2 == 0) Add(Inst.Hat, bar, st, 1f, 0f, (offbeat ? 0.8f : 0.45f) + Jitter(0.1f), 0.25f, ClosedHat);
                        }
                        else if (b && offbeat) Add(Inst.Hat, bar, st, 1f, 0f, 0.65f + Jitter(0.1f), -0.2f, OpenHat);
                        else if (!(last && st >= 12)) Add(Inst.Hat, bar, st, 1f, 0f, HatAccent[st % 4] + Jitter(0.14f), 0.25f, ClosedHat);
                    }
                    if (fillA)
                    {
                        Add(Inst.Tom, bar, 12, 1f, 57f, 0.8f, 0.3f);
                        Add(Inst.Tom, bar, 13, 1f, 55f, 0.85f, 0.1f);
                        Add(Inst.Tom, bar, 14, 1f, 52f, 0.9f, -0.1f);
                        Add(Inst.Tom, bar, 15, 1f, 48f, 1f, -0.3f);
                        Add(Inst.Snare, bar, 14, 1f, 0f, 0.5f);
                    }
                    if (last)
                    {
                        for (int st = 8; st < 16; st++) Add(Inst.Snare, bar, st, 1f, 0f, 0.35f + 0.08f * (st - 8));
                        Add(Inst.Tom, bar, 14, 1f, 52f, 0.8f, 0.2f);
                        Add(Inst.Tom, bar, 15, 1f, 47f, 0.95f, -0.2f);
                    }
                    if (bar == 0 || bar == 8) Add(Inst.Crash, bar, 0, 1f, 0f, 0.9f);
                    if (bar == 14) Add(Inst.Riser, bar, 0, 32f, 45f, 0.9f);

                    // Bass: galloping 8th + two 16ths in A, rolling 16ths with octave pops in B, one held note in the breath
                    int root = RaceBass[bar];
                    if (!b)
                    {
                        for (int beat = 0; beat < 4; beat++)
                        {
                            Add(Inst.Bass, bar, beat * 4, 1.7f, root, 1f);
                            Add(Inst.Bass, bar, beat * 4 + 2, 0.8f, root, 0.8f);
                            Add(Inst.Bass, bar, beat * 4 + 3, 0.8f, root + 12, 0.85f);
                        }
                    }
                    else if (breath) Add(Inst.Bass, bar, 0, 15f, root, 1f);
                    else
                    {
                        for (int st = 0; st < 16; st++)
                        {
                            if (last && st >= 12) break;
                            Add(Inst.Bass, bar, st, 0.75f, st % 4 == 2 ? root + 12 : root, st % 4 == 0 ? 1f : 0.78f);
                        }
                    }

                    // Supersaw pad, a chord a bar; quieter while the loop builds up
                    int[] chord = RacePads[bar];
                    for (int i = 0; i < chord.Length; i++) Add(Inst.Pad, bar, 0, 15.6f, chord[i], b ? 1f : bar < 4 ? 0.75f : 0.88f);

                    // 16th arpeggio from bar 5, cycling six steps over four tones so it shifts against the bar
                    if (bar >= 4)
                    {
                        int[] tones = RaceArps[bar];
                        for (int st = 0; st < 16; st++)
                        {
                            float vel = (st % 4 == 0 ? 1f : 0.72f) * (b ? 1f : 0.8f);
                            Add(Inst.Arp, bar, st, 0.9f, tones[Cycle6[(bar * 16 + st) % 6]], vel, st % 2 == 0 ? -0.35f : 0.35f);
                        }
                    }

                    Melody(bar, 0.95f, RaceLead[bar]);
                }
            }

            private void ArrangeMenu()
            {
                for (int bar = 0; bar < 16; bar++)
                {
                    bool b = bar >= 8, intro = bar < 4, last = bar == 15;

                    // Drums: laid-back kick on 1 and the "and" of 3, soft snare + clap on 2 and 4, swung shaker
                    Add(Inst.Kick, bar, 0, 1f, 0f, 1f);
                    if (b) Add(Inst.Kick, bar, 7, 1f, 0f, 0.6f);
                    if (!last) Add(Inst.Kick, bar, 10, 1f, 0f, 0.85f);
                    Add(Inst.Snare, bar, 4, 1f, 0f, 0.7f);
                    Add(Inst.Clap, bar, 4, 1f, 0f, 0.75f);
                    if (!last)
                    {
                        Add(Inst.Snare, bar, 12, 1f, 0f, 0.75f);
                        Add(Inst.Clap, bar, 12, 1f, 0f, 0.8f);
                    }
                    for (int st = 0; st < 16; st++)
                    {
                        if (last && st >= 12) break;
                        Add(Inst.Hat, bar, st, 1f, 0f, ShakerAccent[st % 4] + Jitter(0.12f), -0.3f, 0.05f, 0.008f);
                    }
                    if (!intro)
                    {
                        for (int st = 2; st < 16; st += 4)
                        {
                            bool open = b && st == 14;
                            Add(Inst.Hat, bar, st, 1f, 0f, 0.6f + Jitter(0.1f), 0.3f, open ? 0.25f : 0.04f);
                        }
                    }
                    if (last)
                    {
                        Add(Inst.Snare, bar, 12, 1f, 0f, 0.4f);
                        Add(Inst.Snare, bar, 13, 1f, 0f, 0.5f);
                        Add(Inst.Tom, bar, 14, 1f, 55f, 0.75f, 0.25f);
                        Add(Inst.Tom, bar, 15, 1f, 50f, 0.85f, -0.25f);
                        Add(Inst.Riser, bar, 0, 16f, 45f, 0.6f);
                    }
                    if (bar == 0 || bar == 8) Add(Inst.Crash, bar, 0, 1f, 0f, 0.55f);

                    // Bass: long notes through the intro, then a syncopated root / octave / fifth line
                    int root = MenuBass[bar];
                    if (intro) Add(Inst.Bass, bar, 0, 15f, root, 0.9f);
                    else
                    {
                        Add(Inst.Bass, bar, 0, 5.5f, root, 1f);
                        Add(Inst.Bass, bar, 6, 1.5f, root + 12, 0.75f);
                        Add(Inst.Bass, bar, 8, 3.5f, root, 0.9f);
                        Add(Inst.Bass, bar, 12, 1.5f, root + 7, 0.8f);
                        if (!last) Add(Inst.Bass, bar, 14, 1.5f, root + 12, 0.75f);
                    }

                    int[] chord = MenuPads[bar];
                    for (int i = 0; i < chord.Length; i++) Add(Inst.Pad, bar, 0, 16f, chord[i], intro ? 0.85f : 1f);

                    // 8th-note plucks through the echo from bar 5; they carry the tune in bars 9-12
                    if (bar >= 4)
                    {
                        int[] tones = MenuArps[bar];
                        for (int k = 0; k < 8; k++)
                        {
                            float vel = (k % 2 == 0 ? 1f : 0.75f) * (b ? 0.95f : 0.7f);
                            Add(Inst.Arp, bar, k * 2, 1.6f, tones[UpDown8[k]], vel, k % 2 == 0 ? -0.4f : 0.4f);
                        }
                    }

                    Melody(bar, 0.9f, MenuLead[bar]);
                }
            }

            // =================================================================
            // RENDERING
            // =================================================================

            public override bool Step(int frames)
            {
                if (IsDone) return true;
                if (_stage == 0)
                {
                    while (frames > 0 && _pos < _total)
                    {
                        int n = Math.Min(Chunk, _total - _pos);
                        RenderChunk(n);
                        _pos += n;
                        frames -= n;
                    }
                    if (_pos >= _total)
                    {
                        FoldTail();
                        _stage = 1;
                    }
                    return false;
                }

                float[] d = Samples;
                if (_stage == 1)
                {
                    // Loudness of the whole loop, so both tracks sit at the same level
                    int end = Math.Min(_loop * 2, _masterPos + frames * 8);
                    double sum = _sumSquares;
                    for (int i = _masterPos; i < end; i++) sum += d[i] * d[i];
                    _sumSquares = sum;
                    _masterPos = end;
                    if (end >= _loop * 2)
                    {
                        float rms = (float)Math.Sqrt(_sumSquares / (_loop * 2));
                        _gain = _s.TargetRms / Math.Max(rms, 1e-6f);
                        _stage = 2;
                        _masterPos = 0;
#if RUSH_SYNTH_DEBUG
                        DebugLastGain = _gain;
                        if (DebugRaw) _masterPos = _loop * 2;
#endif
                    }
                    return false;
                }

                int stop = Math.Min(_loop * 2, _masterPos + frames * 8);
                float gain = _gain;
                for (int i = _masterPos; i < stop; i++) d[i] = Knee(d[i] * gain) * 0.97f;
                _masterPos = stop;
                if (stop < _loop * 2) return false;

                // Done: let the working memory go
                _tailBuf = null;
                _events = null;
                _delay = null;
                _reverb = null;
                IsDone = true;
                return true;
            }

            private void FoldTail()
            {
                float[] d = Samples;
                int fadeStart = _tail - _tailFade;
                for (int j = 0; j < _tail; j++)
                {
                    float w = j < fadeStart ? 1f : 0.5f + 0.5f * MathF.Cos(Pi * (j - fadeStart) / _tailFade);
                    d[2 * j] += _tailBuf[2 * j] * w;
                    d[2 * j + 1] += _tailBuf[2 * j + 1] * w;
                }
            }

            private void RenderChunk(int n)
            {
                Array.Clear(_aL, 0, n); Array.Clear(_aR, 0, n);
                Array.Clear(_bL, 0, n); Array.Clear(_bR, 0, n);
                Array.Clear(_pL, 0, n); Array.Clear(_pR, 0, n);
                Array.Clear(_dly, 0, n); Array.Clear(_dlyDuck, 0, n);
                Array.Clear(_rev, 0, n); Array.Clear(_revDuck, 0, n);

                int end = _pos + n;
                while (_next < _events.Length && _events[_next].Start < end)
                {
                    Trigger(in _events[_next], _events[_next].Start - _pos);
                    _next++;
                }

                bool metal = false, hats = false, shakers = false;
                for (int k = 0; k < _voices.Length; k++)
                {
                    if (!_voices[k].On) continue;
                    if (_voices[k].Inst == Inst.Crash) metal = true;
                    else if (_voices[k].Inst == Inst.Hat)
                    {
                        if (_voices[k].Aux > 0f) shakers = true;
                        else hats = metal = true;
                    }
                }
                if (metal || shakers) DrumSources(n, metal, hats, shakers);

                for (int k = 0; k < _voices.Length; k++)
                {
                    if (!_voices[k].On) continue;
                    ref Voice v = ref _voices[k];
                    int i = v.Wait;
                    v.Wait = 0;
                    switch (v.Inst)
                    {
                        case Inst.Kick: Kick(ref v, i, n); break;
                        case Inst.Snare: Snare(ref v, i, n); break;
                        case Inst.Clap: Clap(ref v, i, n); break;
                        case Inst.Hat: Hat(ref v, i, n); break;
                        case Inst.Crash: Crash(ref v, i, n); break;
                        case Inst.Tom: Tom(ref v, i, n); break;
                        case Inst.Riser: Riser(ref v, i, n); break;
                        case Inst.Bass: Bass(ref v, i, n); break;
                        case Inst.Pad: Pad(ref v, i, n); break;
                        case Inst.Lead: Lead(ref v, i, n); break;
                        default: Arp(ref v, i, n); break;
                    }
                }

                MixBus(n);
            }

            private void Trigger(in Ev e, int offset)
            {
                int slot = -1;
                for (int k = 0; k < _voices.Length; k++)
                {
                    if (!_voices[k].On) { slot = k; break; }
                }
                if (slot < 0) return;

                ref Voice v = ref _voices[slot];
                v = default;
                v.On = true;
                v.Inst = e.Inst;
                v.Wait = offset;
                v.Length = e.Length;
                v.Vel = e.Vel;
                float angle = (e.Pan + 1f) * (Pi / 4f);
                v.PanL = MathF.Cos(angle) * 1.4142f;
                v.PanR = MathF.Sin(angle) * 1.4142f;
                v.Env = 1f;
                v.Env2 = 1f;
                switch (e.Inst)
                {
                    case Inst.Snare:
                        v.Aux = 1f;
                        break;
                    case Inst.Clap:
                        v.F1.Set(1250f, 0.35f, _rate);
                        break;
                    case Inst.Hat:
                        bool shaker = e.Aux2 > 0f;
                        v.C1 = Decay(e.Aux, _rate);
                        v.C2 = shaker ? 1f / (e.Aux2 * _rate) : 1f;
                        v.Aux = shaker ? 1f : 0f;
                        v.Attacking = shaker;
                        v.Env = shaker ? 0f : 1f;
                        v.Vel *= shaker ? _s.ShakerLevel / _s.HatLevel : 1f;
                        break;
                    case Inst.Crash:
                        v.F1.Set(4200f, 0.1f, _rate);
                        v.F2.Set(4200f, 0.1f, _rate);
                        break;
                    case Inst.Tom:
                    case Inst.Bass:
                    case Inst.Arp:
                        v.Freq = Midi(e.Note);
                        v.Attacking = e.Inst != Inst.Tom;
                        if (v.Attacking) v.Env = 0f;
                        v.P1 = e.Inst == Inst.Arp ? Rand01(ref _rng) : 0f;
                        break;
                    case Inst.Riser:
                        v.Freq = Midi(e.Note);
                        v.Aux = Rand01(ref _rng); // auto-pan phase
                        v.F2.Set(2200f, 0.2f, _rate);
                        break;
                    case Inst.Pad:
                        v.Freq = Midi(e.Note);
                        v.Attacking = true;
                        v.Env = 0f;
                        v.P0 = Rand01(ref _rng); v.P1 = Rand01(ref _rng); v.P2 = Rand01(ref _rng);
                        v.P3 = Rand01(ref _rng); v.P4 = Rand01(ref _rng);
                        break;
                    case Inst.Lead:
                        v.Target = Midi(e.Note);
                        v.Freq = e.Glide > 0f ? Midi(e.Glide) : v.Target;
                        v.Attacking = true;
                        v.Env = e.Glide > 0f ? 0.6f : 0f; // a tied note starts part-way up
                        v.P0 = Rand01(ref _rng); v.P1 = Rand01(ref _rng); v.P2 = Rand01(ref _rng);
                        break;
                }
            }

            /// <summary>Attack ramp, fall to the sustain level, release after the gate. False once the voice is silent.</summary>
            private static bool Envelope(ref Voice v, float attack, float decay, float sustain, float release)
            {
                if (v.Age < v.Length)
                {
                    if (v.Attacking)
                    {
                        v.Env += attack;
                        if (v.Env >= 1f) { v.Env = 1f; v.Attacking = false; }
                    }
                    else v.Env = sustain + (v.Env - sustain) * decay;
                    return true;
                }
                v.Env *= release;
                return v.Env > 1e-3f; // -60 dB: inaudible under the mix, and long tails would pile up voices
            }

            private void Kick(ref Voice v, int i, int n)
            {
                Style s = _s;
                float level = s.KickLevel * v.Vel;
                for (; i < n; i++)
                {
                    float hz = s.KickLow + (s.KickHigh - s.KickLow) * v.Env2;
                    v.Env2 *= _kickPitch;
                    v.P0 += hz * _inv;
                    if (v.P0 >= 1f) v.P0 -= 1f;
                    float x = SoftClip(Sin01(v.P0) * s.KickDrive) * v.Env;
                    if (v.Age < _kickClick)
                    {
                        // a 4 ms click of bright noise on top of the thump
                        float nz = NextNoise(ref _rng);
                        v.Lp += 0.35f * (nz - v.Lp);
                        float k = 1f - (float)v.Age / _kickClick;
                        x += (nz - v.Lp) * k * k * s.KickClick;
                    }
                    if (v.Age >= _kickHold)
                    {
                        v.Env *= _kickAmp;
                        if (v.Env < 3e-4f) { v.On = false; return; }
                    }
                    x *= level;
                    _aL[i] += x;
                    _aR[i] += x;
                    v.Age++;
                }
            }

            private void Snare(ref Voice v, int i, int n)
            {
                float level = _s.SnareLevel * v.Vel, send = _s.SnareReverb;
                for (; i < n; i++)
                {
                    float pitch = 1f + 0.6f * v.Aux; // the drum body drops in pitch as it is struck
                    v.Aux *= _snarePitch;
                    v.P0 += 185f * pitch * _inv;
                    if (v.P0 >= 1f) v.P0 -= 1f;
                    v.P1 += 330f * pitch * _inv;
                    if (v.P1 >= 1f) v.P1 -= 1f;
                    float body = (Sin01(v.P0) * 0.65f + Sin01(v.P1) * 0.35f) * v.Env;
                    float nz = NextNoise(ref _rng);
                    v.Lp += _snareTop * (nz - v.Lp);
                    v.Hp += _snareLow * (v.Lp - v.Hp);
                    float x = (body * 0.8f + (v.Lp - v.Hp) * 1.3f * v.Env2) * level;
                    _aL[i] += x;
                    _aR[i] += x;
                    _rev[i] += x * send;
                    v.Env *= _snareBody;
                    v.Env2 *= _snareNoise;
                    v.Age++;
                    if (v.Env2 < 3e-4f) { v.On = false; return; }
                }
            }

            private void Clap(ref Voice v, int i, int n)
            {
                float level = _s.ClapLevel * v.Vel * 2f, send = _s.ClapReverb;
                int gap = _clapGap;
                for (; i < n; i++)
                {
                    int a = v.Age;
                    if (a == gap || a == 2 * gap) v.Env = 1f;  // three quick hand hits...
                    else if (a == 3 * gap) v.Env = 0.8f;       // ...then the room
                    v.Env *= a < 3 * gap ? _clapBurst : _clapTail;
                    float x = v.F1.Band(NextNoise(ref _rng)) * v.Env * level;
                    _aL[i] += x;
                    _aR[i] += x;
                    _rev[i] += x * send;
                    v.Age++;
                    if (a > 3 * gap && v.Env < 3e-4f) { v.On = false; return; }
                }
            }

            /// <summary>
            /// Shared drum-machine sources for this chunk, like the one 808 metal circuit feeding every hat: six free-running
            /// square waves at clangy frequencies, and the hat / shaker noise high-passed once for all voices.
            /// </summary>
            private void DrumSources(int n, bool metal, bool hats, bool shakers)
            {
                float[] inc = _metalInc;
                for (int i = 0; i < n; i++)
                {
                    float m = 0f;
                    if (metal)
                    {
                        _m0 += inc[0]; if (_m0 >= 1f) _m0 -= 1f; m += _m0 < 0.5f ? 1f : -1f;
                        _m1 += inc[1]; if (_m1 >= 1f) _m1 -= 1f; m += _m1 < 0.5f ? 1f : -1f;
                        _m2 += inc[2]; if (_m2 >= 1f) _m2 -= 1f; m += _m2 < 0.5f ? 1f : -1f;
                        _m3 += inc[3]; if (_m3 >= 1f) _m3 -= 1f; m += _m3 < 0.5f ? 1f : -1f;
                        _m4 += inc[4]; if (_m4 >= 1f) _m4 -= 1f; m += _m4 < 0.5f ? 1f : -1f;
                        _m5 += inc[5]; if (_m5 >= 1f) _m5 -= 1f; m += _m5 < 0.5f ? 1f : -1f;
                        m *= 0.18f;
                    }
                    _metal[i] = m;
                    if (hats) _hatSrc[i] = _hatFilter.High(0.55f * m + 0.45f * NextNoise(ref _rng));
                    if (shakers) _shakerSrc[i] = _shakerFilter.High(NextNoise(ref _rng));
                }
            }

            private void Hat(ref Voice v, int i, int n)
            {
                float level = _s.HatLevel * v.Vel * 1.6f, send = _s.HatReverb * level;
                float gl = level * v.PanL, gr = level * v.PanR;
                float[] src = v.Aux > 0f ? _shakerSrc : _hatSrc;
                for (; i < n; i++)
                {
                    if (v.Attacking)
                    {
                        v.Env += v.C2;
                        if (v.Env >= 1f) { v.Env = 1f; v.Attacking = false; }
                    }
                    else
                    {
                        v.Env *= v.C1;
                        if (v.Env < 1e-3f) { v.On = false; return; }
                    }
                    float y = src[i] * v.Env;
                    _aL[i] += y * gl;
                    _aR[i] += y * gr;
                    _rev[i] += y * send;
                    v.Age++;
                }
            }

            private void Crash(ref Voice v, int i, int n)
            {
                float level = _s.CrashLevel * v.Vel;
                for (; i < n; i++)
                {
                    float m = _metal[i] * 0.5f;
                    float l = v.F1.High(m + NextNoise(ref _rng));
                    float r = v.F2.High(m + NextNoise(ref _rng));
                    float a = v.Age < 32 ? v.Age / 32f : 1f;
                    float g = v.Env * level * a;
                    _aL[i] += l * g;
                    _aR[i] += r * g;
                    _rev[i] += (l + r) * g * 0.15f;
                    v.Env *= _crashAmp;
                    v.Age++;
                    if (v.Env < 1e-3f) { v.On = false; return; }
                }
            }

            private void Tom(ref Voice v, int i, int n)
            {
                float level = _s.TomLevel * v.Vel;
                int thump = (int)(0.005f * _rate);
                for (; i < n; i++)
                {
                    v.P0 += v.Freq * (1f + 0.45f * v.Env2) * _inv;
                    if (v.P0 >= 1f) v.P0 -= 1f;
                    v.Env2 *= _tomPitch;
                    float x = Sin01(v.P0) * v.Env;
                    if (v.Age < thump) x += NextNoise(ref _rng) * 0.3f * (1f - (float)v.Age / thump);
                    x *= level;
                    _aL[i] += x * v.PanL;
                    _aR[i] += x * v.PanR;
                    _rev[i] += x * 0.25f;
                    v.Env *= _tomAmp;
                    v.Age++;
                    if (v.Env < 3e-4f) { v.On = false; return; }
                }
            }

            private void Riser(ref Voice v, int i, int n)
            {
                Style s = _s;
                float level = s.RiserLevel * v.Vel;
                for (; i < n; i++)
                {
                    float t = (float)v.Age / v.Length;
                    if ((v.Age & 15) == 0)
                    {
                        v.F1.Set(s.RiserFrom * MathF.Pow(s.RiserTo / s.RiserFrom, t), 0.55f, _rate);
                        v.Target = v.Freq * MathF.Pow(4f, t); // the tone climbs two octaves
                        float pan = 0.7f * Sin01(v.Aux + v.Age * _inv * 0.4f - MathF.Floor(v.Aux + v.Age * _inv * 0.4f));
                        float angle = (pan + 1f) * (Pi / 4f);
                        v.PanL = MathF.Cos(angle) * 1.4142f;
                        v.PanR = MathF.Sin(angle) * 1.4142f;
                    }
                    float dt = v.Target * _inv;
                    float tone = v.F2.Low(NextSaw(ref v.P0, dt));
                    float x = (v.F1.Band(NextNoise(ref _rng)) * 1.4f + tone * 0.25f) * t * t * level;
                    int left = v.Length - v.Age;
                    if (left < _riserFade) x *= (float)left / _riserFade;
                    _aL[i] += x * v.PanL;
                    _aR[i] += x * v.PanR;
                    _rev[i] += x * 0.45f;
                    if (++v.Age >= v.Length) { v.On = false; return; }
                }
            }

            private void Bass(ref Voice v, int i, int n)
            {
                Style s = _s;
                float level = s.BassLevel * v.Vel, saw = s.BassSaw, sub = s.BassSub;
                float dt = v.Freq * _inv;
                for (; i < n; i++)
                {
                    if ((v.Age & 15) == 0)
                    {
                        float cut = s.BassCut * (1f + s.BassEnvAmt * v.Env2 * v.Vel);
                        v.Env2 *= _bassFilter;
                        v.F1.Set(cut, 0f, _rate);
                        v.F2.Set(cut, s.BassRes, _rate);
                    }
                    v.P0 += dt;
                    if (v.P0 >= 1f) v.P0 -= 1f;
                    v.P1 += dt * 0.5f;
                    if (v.P1 >= 1f) v.P1 -= 1f;
                    float osc = BlepSaw(v.P0, dt) * saw + BlepPulse(v.P0, dt, 0.5f) * (1f - saw);
                    float y = v.F2.Low(v.F1.Low(osc)) + Sin01(v.P1) * sub;
                    if (!Envelope(ref v, _bassAttack, _bassDecay, s.BassSustain, _bassRelease)) { v.On = false; return; }
                    y *= v.Env * level;
                    _bL[i] += y;
                    _bR[i] += y;
                    v.Age++;
                }
            }

            private void Pad(ref Voice v, int i, int n)
            {
                float level = _s.PadLevel * v.Vel, baseDt = v.Freq * _inv;
                float[] ratio = _padRatio, pl = _padPanL, pr = _padPanR;
                bool five = ratio.Length > 4;
                for (; i < n; i++)
                {
                    float x, l, r;
                    x = NextSaw(ref v.P0, baseDt * ratio[0]); l = x * pl[0]; r = x * pr[0];
                    x = NextSaw(ref v.P1, baseDt * ratio[1]); l += x * pl[1]; r += x * pr[1];
                    x = NextSaw(ref v.P2, baseDt * ratio[2]); l += x * pl[2]; r += x * pr[2];
                    x = NextSaw(ref v.P3, baseDt * ratio[3]); l += x * pl[3]; r += x * pr[3];
                    if (five) { x = NextSaw(ref v.P4, baseDt * ratio[4]); l += x * pl[4]; r += x * pr[4]; }
                    if (!Envelope(ref v, _padAttack, 1f, 1f, _padRelease)) { v.On = false; return; }
                    float g = v.Env * level;
                    _pL[i] += l * g;
                    _pR[i] += r * g;
                    v.Age++;
                }
            }

            private void Lead(ref Voice v, int i, int n)
            {
                Style s = _s;
                float level = s.LeadLevel * v.Vel;
                int vibratoDelay = (int)(0.15f * _rate), vibratoRamp = (int)(0.35f * _rate);
                for (; i < n; i++)
                {
                    if ((v.Age & 15) == 0)
                    {
                        v.Freq += (v.Target - v.Freq) * _leadGlide;
                        float depth = (float)(v.Age - vibratoDelay) / vibratoRamp;
                        v.Aux = (depth < 0f ? 0f : depth > 1f ? 1f : depth) * s.LeadVibrato;
                        float cut = s.LeadCut * (1f + s.LeadEnvAmt * v.Env2);
                        v.Env2 *= _leadFilter;
                        v.F1.Set(cut, 0.1f, _rate);
                        v.F2.Set(cut, s.LeadRes, _rate);
                    }
                    v.P3 += 5.5f * _inv;
                    if (v.P3 >= 1f) v.P3 -= 1f;
                    float dt = v.Freq * (1f + v.Aux * Sin01(v.P3)) * _inv;
                    float osc;
                    if (s.LeadSoft)
                    {
                        // round and breathy: sine body, a thin pulse for edge and a quiet detuned saw
                        v.P0 += dt;
                        if (v.P0 >= 1f) v.P0 -= 1f;
                        osc = Sin01(v.P0) * 0.75f + BlepPulse(v.P0, dt, 0.3f) * 0.25f + NextSaw(ref v.P1, dt * 1.004f) * 0.15f;
                    }
                    else
                    {
                        // two detuned saws plus a square an octave down
                        v.P2 += dt * 0.5f;
                        if (v.P2 >= 1f) v.P2 -= 1f;
                        osc = NextSaw(ref v.P0, dt * 1.0035f) * 0.5f + NextSaw(ref v.P1, dt * 0.9965f) * 0.5f
                            + BlepPulse(v.P2, dt * 0.5f, 0.5f) * 0.3f;
                    }
                    float y = v.F2.Low(v.F1.Low(osc));
                    if (!Envelope(ref v, _leadAttack, _leadDecay, 0.78f, _leadRelease)) { v.On = false; return; }
                    y *= v.Env * level;
                    _aL[i] += y;
                    _aR[i] += y;
                    _dly[i] += y * s.LeadDelay;
                    _rev[i] += y * s.LeadReverb;
                    v.Age++;
                }
            }

            private void Arp(ref Voice v, int i, int n)
            {
                Style s = _s;
                float level = s.ArpLevel * v.Vel, dt = v.Freq * _inv;
                for (; i < n; i++)
                {
                    if ((v.Age & 15) == 0)
                    {
                        v.F1.Set(s.ArpCutLo + s.ArpCutHi * v.Env2 * v.Vel, s.ArpRes, _rate);
                        v.Env2 *= _arpFilter;
                    }
                    v.P0 += dt;
                    if (v.P0 >= 1f) v.P0 -= 1f;
                    float y = v.F1.Low(BlepPulse(v.P0, dt, 0.3f) * 0.7f + NextSaw(ref v.P1, dt * 1.004f) * 0.4f);
                    if (!Envelope(ref v, _arpAttack, _arpDecay, 0f, _arpRelease)) { v.On = false; return; }
                    y *= v.Env * level;
                    _bL[i] += y * v.PanL;
                    _bR[i] += y * v.PanR;
                    _dlyDuck[i] += y * s.ArpDelay;
                    _revDuck[i] += y * s.ArpReverb;
                    v.Age++;
                }
            }

            /// <summary>Side-chain pump, pad filter, echo and room, then out (or into the tail that wraps to the start).</summary>
            private void MixBus(int n)
            {
                Style s = _s;
                int lfoPeriod = _bar * 4;
                for (int i = 0; i < n; i++)
                {
                    int f = _pos + i;
                    if (_kick < _kicks.Length && f >= _kicks[_kick])
                    {
                        _duckRising = true;
                        _kick++;
                    }
                    if (_duckRising)
                    {
                        _duck += _duckAttack;
                        if (_duck >= 1f) { _duck = 1f; _duckRising = false; }
                    }
                    else _duck *= _duckRelease;
                    float g = 1f - s.DuckDepth * _duck;

                    if ((f & 31) == 0)
                    {
                        // Pad brightness: opens up in the B section and breathes over four bars
                        int at = f % _loop;
                        float target = (at >= _bar * 8 ? s.PadCutB : s.PadCutA) * (1f + s.PadLfo * Sin01((float)(at % lfoPeriod) / lfoPeriod));
                        _padCut += (target - _padCut) * 0.02f;
                        _padFilterL.Set(_padCut, s.PadRes, _rate);
                        _padFilterR.Set(_padCut, s.PadRes, _rate);
                    }
                    _denormal = -_denormal;
                    float pl = _padFilterL.Low(_pL[i] + _denormal);
                    float pr = _padFilterR.Low(_pR[i] + _denormal);

                    float l = _aL[i] + g * (_bL[i] + pl);
                    float r = _aR[i] + g * (_bR[i] + pr);
                    _delay.Process(_dly[i] + g * _dlyDuck[i], out float el, out float er);
                    // The room runs at half rate (it is the costliest part, and a reverb tail needs no top octave):
                    // it takes the average of two samples and is interpolated back up
                    _roomIn += _rev[i] + g * (_revDuck[i] + (pl + pr) * s.PadReverb) + (el + er) * 0.15f;
                    float wl, wr;
                    if ((f & 1) == 1)
                    {
                        _roomPrevL = _roomL;
                        _roomPrevR = _roomR;
                        _reverb.Process(_roomIn * 0.5f, out _roomL, out _roomR);
                        _roomIn = 0f;
                        wl = _roomL;
                        wr = _roomR;
                    }
                    else
                    {
                        wl = 0.5f * (_roomPrevL + _roomL);
                        wr = 0.5f * (_roomPrevR + _roomR);
                    }
                    l += el * s.DelayWet + wl * s.ReverbWet;
                    r += er * s.DelayWet + wr * s.ReverbWet;

                    if (f < _loop)
                    {
                        Samples[2 * f] = l;
                        Samples[2 * f + 1] = r;
                    }
                    else
                    {
                        int j = f - _loop;
                        _tailBuf[2 * j] = l;
                        _tailBuf[2 * j + 1] = r;
                    }
                }
            }
        }
    }
}
