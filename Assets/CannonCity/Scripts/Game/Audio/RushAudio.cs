using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Plays the synthesised music and sound effects: two music sources cross-fading between the menu and race loops,
    /// a small pool of one-shot sources, an engine drone whose pitch follows the player's speed and the missile-lock
    /// alarm (<see cref="SetMissileAlarm"/>). Volumes come from <see cref="CannonSettings"/>; the mute switch is
    /// remembered in PlayerPrefs. Portal ads pause all audio through AudioListener.pause (PlatformManager), which this
    /// leaves alone. In a WebGL build the page's audio is suspended while the page is hidden (RushAudioFocus.jslib).
    /// Everything is written by <see cref="RushSynth"/> in the background, a few milliseconds per frame (WebGL has one
    /// thread), so loading never freezes: the menu loop first, then the effects needed soonest, the engine, the race
    /// loop and the remaining effects. A loop asked for before it is written starts as soon as it is ready; an effect
    /// asked for early is written on the spot (they are short).
    /// </summary>
    public class RushAudio : MonoBehaviour
    {
        private const string MutedPref = "CannonCity_Muted";
        private const int SfxVoices = 10;
        private const double BuildBudgetMs = 4.0;      // synthesis time per frame in the background
        private const double UrgentBudgetMs = 10.0;    // while a wanted music loop is still being written
        private const int SliceFrames = 1024;

        // Missile alarm
        private const float AlarmTimeout = 0.25f;      // unscaled seconds without a SetMissileAlarm call before it goes quiet
        private const float BeepRateCalm = 2.5f;       // lock beeps per second as the lock starts (urgency 0)
        private const float BeepRateUrgent = 9f;       // ... and just before the dodge window (urgency 1)
        private const float BeepPitchRise = 0.12f;     // the beep is this much higher at urgency 1
        private const float AlarmToneGain = 0.85f;     // the warble is continuous, so a little under the beeps
        private const float AlarmFadeSpeed = 16f;      // warble fade in/out per second (about 60 ms)
        private const float AlarmFrozenScale = 0.75f;  // quieter while a lesson freezes the game
        private const float AlarmMusicDuck = 0.3f;     // music dip under the warble

        private enum Work { Music, Engine, Sfx }

        public static RushAudio Instance { get; private set; }

        [Header("Missile alarm")]
        [Tooltip("Loudness of the missile-lock alarm (lock beeps and the roll-now warble), multiplied by the effects volume.")]
        [Range(0f, 1f)] public float missileAlarmVolume = 0.75f;

        private AudioSource[] _music;
        private readonly float[] _musicFade = new float[2]; // each music source's cross-fade level (before the duck)
        private int _musicFront;
        private RushMusic _musicTrack = RushMusic.None;
        private bool _musicWaiting;
        private readonly Dictionary<RushMusic, AudioClip> _musicClips = new Dictionary<RushMusic, AudioClip>();
        private readonly Dictionary<RushMusic, RushSynthJob> _musicJobs = new Dictionary<RushMusic, RushSynthJob>();
        private readonly Queue<(Work kind, int id)> _todo = new Queue<(Work, int)>();
        private readonly Stopwatch _clock = new Stopwatch();
        private AudioSource[] _sfx;
        private int _nextVoice;
        private readonly Dictionary<RushSfx, AudioClip> _sfxClips = new Dictionary<RushSfx, AudioClip>();
        private readonly Dictionary<RushSfx, float> _lastPlayed = new Dictionary<RushSfx, float>();
        private AudioSource _engine;
        private float _engineVolume;
        private float _enginePitch = 1f;
        private float _engineTargetVolume;
        private float _engineTargetPitch = 1f;
        private AudioSource _alarmBeep;
        private AudioSource _alarmTone;
        private float _alarmUrgency;
        private bool _alarmWindow;
        private float _alarmCalledAt = -10f;           // Time.unscaledTime of the last SetMissileAlarm
        private bool _alarmBeeping;
        private float _alarmBeepPhase;                 // 0..1 towards the next beep
        private float _alarmToneLevel;                 // 0..1 fade of the warble loop
        private bool _alarmTonePlaying;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void RushJS_InstallAudioFocus();
#endif

        public static bool Muted
        {
            get => PlayerPrefs.GetInt(MutedPref, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(MutedPref, value ? 1 : 0);
                PlayerPrefs.Save();
                AudioListener.volume = value ? 0f : 1f;
            }
        }

        /// <summary>True once both music loops, the engine and every effect have been written.</summary>
        public static bool IsFullyBuilt => Instance != null && Instance._todo.Count == 0 && Instance._musicJobs.Count == 0;

        private void Awake()
        {
            Instance = this;
            AudioListener.volume = Muted ? 0f : 1f;

            _music = new AudioSource[2];
            for (int i = 0; i < 2; i++) _music[i] = CreateSource("Music" + i, true);
            _sfx = new AudioSource[SfxVoices];
            for (int i = 0; i < SfxVoices; i++) _sfx[i] = CreateSource("Sfx" + i, false);
            _engine = CreateSource("Engine", true);
            _engine.volume = 0f;
            // The alarm has its own voices, so explosions never cut it off and it never steals an effect's voice
            _alarmBeep = CreateSource("AlarmBeep", false);
            _alarmTone = CreateSource("AlarmTone", true);

#if UNITY_WEBGL && !UNITY_EDITOR
            // Browsers keep WebAudio playing on the lock screen and in background tabs while the game itself stops;
            // this suspends the page's audio while it is hidden (installs once, safe to call again)
            RushJS_InstallAudioFocus();
#endif
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private AudioSource CreateSource(string name, bool loop)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            return source;
        }

        /// <summary>
        /// Queues everything to be written in the background, most urgent first: the menu loop (playing in the hangar),
        /// the click and countdown sounds, the engine, the race loop, then the rest of the effects (the missile alarm's
        /// beep and warble among them).
        /// </summary>
        public void Prepare()
        {
            _todo.Clear();
            _todo.Enqueue((Work.Music, (int)RushMusic.Menu));
            _todo.Enqueue((Work.Sfx, (int)RushSfx.UiClick));
            _todo.Enqueue((Work.Sfx, (int)RushSfx.CountdownBeep));
            _todo.Enqueue((Work.Sfx, (int)RushSfx.CountdownGo));
            _todo.Enqueue((Work.Sfx, (int)RushSfx.LobbyJoin));
            _todo.Enqueue((Work.Engine, 0));
            _todo.Enqueue((Work.Music, (int)RushMusic.Race));
            foreach (RushSfx id in System.Enum.GetValues(typeof(RushSfx))) _todo.Enqueue((Work.Sfx, (int)id));
        }

        private static AudioClip ToClip(string name, float[] samples, int channels, int rate)
        {
            // The length comes from the sample count we wrote, never from the clip
            AudioClip clip = AudioClip.Create(name, samples.Length / channels, channels, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private AudioClip GetSfx(RushSfx id)
        {
            if (!_sfxClips.TryGetValue(id, out AudioClip clip) || clip == null)
            {
                clip = ToClip("RushSfx_" + id, RushSynth.BuildSfx(id), 1, RushSynth.SampleRate);
                _sfxClips[id] = clip;
            }
            return clip;
        }

        private void BuildEngine()
        {
            if (_engine.clip != null) return;
            _engine.clip = ToClip("RushEngine", RushSynth.BuildEngineLoop(), 1, RushSynth.SampleRate);
            _engine.Play();
        }

        // =====================================================================
        // BACKGROUND SYNTHESIS
        // =====================================================================

        private void BuildInBackground()
        {
            bool urgent = _musicTrack != RushMusic.None && !_musicClips.ContainsKey(_musicTrack);
            if (!urgent && _todo.Count == 0 && _musicJobs.Count == 0) return;
            double budget = urgent ? UrgentBudgetMs : BuildBudgetMs;
            _clock.Restart();
            while (_clock.Elapsed.TotalMilliseconds < budget)
            {
                // A loop that is wanted right now goes before anything else
                if (_musicTrack != RushMusic.None && !_musicClips.ContainsKey(_musicTrack))
                {
                    StepMusic(_musicTrack);
                    continue;
                }
                if (_todo.Count == 0)
                {
                    // Anything started out of order (a loop asked for early, then left) is finished last
                    if (_musicJobs.Count == 0) return;
                    RushMusic leftover = RushMusic.None;
                    foreach (RushMusic track in _musicJobs.Keys)
                    {
                        leftover = track;
                        break;
                    }
                    StepMusic(leftover);
                    continue;
                }
                (Work kind, int id) = _todo.Peek();
                switch (kind)
                {
                    case Work.Music:
                        if (_musicClips.ContainsKey((RushMusic)id)) _todo.Dequeue();
                        else StepMusic((RushMusic)id);
                        break;
                    case Work.Engine:
                        _todo.Dequeue();
                        BuildEngine();
                        break;
                    default:
                        _todo.Dequeue();
                        GetSfx((RushSfx)id);
                        break;
                }
            }
        }

        private void StepMusic(RushMusic track)
        {
            if (!_musicJobs.TryGetValue(track, out RushSynthJob job))
            {
                job = RushSynth.CreateMusicJob(track);
                _musicJobs[track] = job;
            }
            if (!job.Step(SliceFrames)) return;
            _musicClips[track] = ToClip(job.Name, job.Samples, job.Channels, job.SampleRate);
            _musicJobs.Remove(track);
            if (_musicWaiting && _musicTrack == track) StartFrontMusic();
        }

        // =====================================================================
        // PLAYBACK
        // =====================================================================

        private void StartFrontMusic()
        {
            if (!_musicClips.TryGetValue(_musicTrack, out AudioClip clip) || clip == null) return;
            AudioSource front = _music[_musicFront];
            front.clip = clip;
            front.volume = 0f;
            _musicFade[_musicFront] = 0f;
            front.time = 0f;
            front.Play();
            _musicWaiting = false;
        }

        /// <summary>Cross-fades to a music loop (None fades out). A loop still being written starts once it is ready.</summary>
        public static void SetMusic(RushMusic track)
        {
            RushAudio a = Instance;
            if (a == null || track == a._musicTrack) return;
            a._musicTrack = track;
            a._musicWaiting = false;
            if (track == RushMusic.None) return;
            a._musicFront = 1 - a._musicFront;
            AudioSource front = a._music[a._musicFront];
            front.Stop();
            front.volume = 0f;
            a._musicFade[a._musicFront] = 0f;
            a._musicWaiting = true;
            a.StartFrontMusic();
        }

        /// <summary>
        /// One-shot effect. <paramref name="minInterval"/> drops repeats closer together than that (coins in a trail).
        /// </summary>
        public static void Play(RushSfx id, float volume = 1f, float pitch = 1f, float minInterval = 0.03f)
        {
            RushAudio a = Instance;
            if (a == null || volume <= 0.001f) return;
            float now = Time.unscaledTime;
            if (a._lastPlayed.TryGetValue(id, out float last) && now - last < minInterval) return;
            a._lastPlayed[id] = now;

            AudioSource voice = a._sfx[a._nextVoice];
            a._nextVoice = (a._nextVoice + 1) % SfxVoices;
            voice.Stop();
            voice.clip = a.GetSfx(id);
            voice.pitch = pitch;
            voice.volume = Mathf.Clamp01(volume * CannonSettings.Current.sfxVolume);
            voice.Play();
        }

        /// <summary>The player's engine: off in menus, louder and higher with speed and boost.</summary>
        public static void SetEngine(bool on, float speed01, bool boosting)
        {
            RushAudio a = Instance;
            if (a == null) return;
            if (on && a._engine.clip == null) a.BuildEngine();
            a._engineTargetVolume = on ? (0.55f + 0.45f * speed01 + (boosting ? 0.35f : 0f)) * CannonSettings.Current.engineVolume : 0f;
            a._engineTargetPitch = 0.75f + 0.5f * speed01 + (boosting ? 0.25f : 0f);
        }

        /// <summary>
        /// Cockpit missile-lock alarm; call it every frame while racing.
        /// <paramref name="urgency"/> &lt;= 0: no missile locked on, the alarm stops at once (no new beep; one already
        /// sounding finishes within 70 ms, the warble fades in about 60 ms). Above 0 (clamped to 1): a missile is locked
        /// on and closing, 1 = about to enter the dodge range; pass a small value such as 0.01 rather than 0 for a far
        /// lock. Lock beeps repeat from 2.5 to 9 a second and rise a little in pitch with urgency.
        /// <paramref name="rollWindow"/>: the nearest missile is inside the dodge range (a barrel roll shakes it off);
        /// the beeps give way to a continuous two-tone warble and the music dips a little. It implies a lock, whatever
        /// the urgency. Runs on unscaled time, so it keeps going (a little quieter) while a lesson freezes the game, and
        /// falls silent on its own when the calls stop for a quarter of a second (race over, scene change). Silent while
        /// muted or while an ad has paused the audio.
        /// </summary>
        public static void SetMissileAlarm(float urgency, bool rollWindow)
        {
            RushAudio a = Instance;
            if (a == null) return;
            a._alarmUrgency = urgency > 0f ? Mathf.Min(urgency, 1f) : 0f; // NaN counts as no lock
            a._alarmWindow = rollWindow;
            a._alarmCalledAt = Time.unscaledTime;
        }

        private void Update()
        {
            BuildInBackground();

            float dt = Time.unscaledDeltaTime;
            CannonSettings settings = CannonSettings.Current;
            bool frozen = Time.timeScale < 0.05f;
            TickAlarm(dt, settings, frozen);

            // Music dips while the game is frozen or paused (lessons, pause menu), and a little under the roll-now warble
            float musicLevel = settings.musicVolume * (frozen ? 0.45f : 1f);
            float duck = 1f - AlarmMusicDuck * _alarmToneLevel;
            for (int i = 0; i < 2; i++)
            {
                bool front = i == _musicFront && _musicTrack != RushMusic.None && !_musicWaiting;
                AudioSource source = _music[i];
                _musicFade[i] = Mathf.MoveTowards(_musicFade[i], front ? musicLevel : 0f, dt * (front ? 0.6f : 0.9f));
                source.volume = _musicFade[i] * duck;
                if (!front && source.isPlaying && _musicFade[i] <= 0.001f) source.Stop();
            }

            // The engine falls silent while the game is frozen or paused
            _engineVolume = Mathf.MoveTowards(_engineVolume, frozen ? 0f : _engineTargetVolume, dt * 1.5f);
            _enginePitch = Mathf.Lerp(_enginePitch, _engineTargetPitch, 1f - Mathf.Exp(-dt * 4f));
            _engine.volume = _engineVolume;
            _engine.pitch = _enginePitch;
        }

        /// <summary>
        /// Missile alarm, on unscaled time: lock beeps that speed up as the missile closes, then the warble loop while a
        /// roll would shake it off. Beeps are counted with a phase, so a changing urgency bends the rhythm smoothly and
        /// the first beep of a new lock sounds at once.
        /// </summary>
        private void TickAlarm(float dt, CannonSettings settings, bool frozen)
        {
            // Muted sets AudioListener.volume to 0; ads set AudioListener.pause (sources started now would wait for it)
            bool audible = !AudioListener.pause && AudioListener.volume > 0.001f;
            bool fresh = Time.unscaledTime - _alarmCalledAt <= AlarmTimeout;
            bool locked = audible && fresh && (_alarmUrgency > 0f || _alarmWindow);
            bool window = locked && _alarmWindow;
            float level = missileAlarmVolume * settings.sfxVolume * (frozen ? AlarmFrozenScale : 1f);

            // Roll-now warble: a short fade both ways, so it never clicks. Our own flag rather than isPlaying, which
            // can read false while the listener is paused and would leave a restarted loop waiting for the ad to end.
            _alarmToneLevel = Mathf.MoveTowards(_alarmToneLevel, window ? 1f : 0f, dt * AlarmFadeSpeed);
            if (window && !_alarmTonePlaying)
            {
                _alarmTone.clip = GetSfx(RushSfx.LockWarble);
                _alarmTone.time = 0f;
                _alarmTone.volume = 0f;
                _alarmTone.Play();
                _alarmTonePlaying = true;
            }
            if (_alarmTonePlaying)
            {
                _alarmTone.volume = Mathf.Clamp01(_alarmToneLevel * level * AlarmToneGain);
                if (_alarmToneLevel <= 0f && !window)
                {
                    _alarmTone.Stop();
                    _alarmTonePlaying = false;
                }
            }

            // Lock beeps, only outside the window
            if (!locked || window)
            {
                _alarmBeeping = false;
                return;
            }
            float u = _alarmUrgency;
            if (!_alarmBeeping)
            {
                _alarmBeeping = true;
                _alarmBeepPhase = 1f;
            }
            else
            {
                _alarmBeepPhase += dt * BeepRateCalm * Mathf.Pow(BeepRateUrgent / BeepRateCalm, u);
            }
            if (_alarmBeepPhase < 1f) return;
            _alarmBeepPhase = Mathf.Repeat(_alarmBeepPhase, 1f); // after a hitch: one beep, not a burst
            _alarmBeep.Stop();
            _alarmBeep.clip = GetSfx(RushSfx.LockBeep);
            _alarmBeep.pitch = 1f + BeepPitchRise * u;
            _alarmBeep.volume = Mathf.Clamp01(level * Mathf.Lerp(0.75f, 1f, u));
            _alarmBeep.Play();
        }
    }
}
