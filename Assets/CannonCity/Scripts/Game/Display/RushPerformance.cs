using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CannonCity
{
    /// <summary>One rung of the render-quality ladder: everything the pipeline, the camera and the sun need.</summary>
    public struct RenderTier
    {
        public string name;
        /// <summary>The Quality level (its pipeline asset): "PC" supports soft shadows, "Mobile" does not.</summary>
        public string quality;
        /// <summary>MSAA samples (1 off).</summary>
        public int msaa;
        /// <summary>FXAA, when MSAA is off.</summary>
        public bool fxaa;
        public bool hdr;
        public float renderScale;
        /// <summary>Sun shadow map size (texels a side); 0 no shadows.</summary>
        public int shadowMap;
        public bool softShadows;
        public bool bloom;
    }

    /// <summary>
    /// Frame pacing and render quality for web builds, as a ladder of whole states (<see cref="RenderTier"/>).
    /// Desktop starts at the top: the "PC" quality level, MSAA (<see cref="CannonSettings.msaa"/>), soft shadows on
    /// a big map, HDR bloom. Phones and tablets start on the light rung: the "Mobile" level, FXAA, hard shadows, LDR
    /// bloom. While the frame rate stays under <see cref="CannonSettings.adaptiveFps"/>.x for two sample windows the
    /// game steps one rung down (bloom, then MSAA 4 to 2, a smaller shadow map, FXAA instead of MSAA, render scale);
    /// while it stays over .y it steps back up, and a rung that failed waits longer each time before it is tried again.
    /// No rung drops anti-aliasing altogether or the render scale under <see cref="CannonSettings.minRenderScale"/>
    /// (session 10: the old ladder only went down, and ended at 0.65 with no anti-aliasing and no shadows, which is
    /// the "pixelated" far view the owner saw on the web).
    /// </summary>
    public static class RushPerformance
    {
        private const float SampleWindow = 2f;
        /// <summary>Seconds after start before the frame rate counts (shader warm-up, the first scene's loading).</summary>
        private const float Grace = 6f;

        /// <summary>Raised when the adaptive tier switches bloom; whoever owns the post-processing volume applies it.</summary>
        public static event System.Action<bool> BloomChanged;

        public static bool LowTier { get; private set; }
        public static bool BloomEnabled => _tier.bloom;
        public static bool ShadowsEnabled => _tier.shadowMap > 0;
        public static float RenderScale => _tier.renderScale;
        /// <summary>The rung in use (0 the top) and how many there are; for the dev line.</summary>
        public static int Rung { get; private set; }
        public static int Rungs => _ladder.Count;
        public static RenderTier Tier => _tier;

        private static readonly List<RenderTier> _ladder = new List<RenderTier>();
        private static readonly List<float> _blockedUntil = new List<float>();
        private static readonly List<float> _blockSeconds = new List<float>();
        private static RenderTier _tier;
        private static bool _adaptive = true;
        private static Camera _camera;
        private static float _smoothDt = 1f / 60f;
        private static float _sampleTime;
        private static int _sampleFrames;
        private static int _slowWindows, _fastWindows;
        private static float _clock;
        private static Light _sun;
        private static float _shadowReach;

        /// <summary>The pipeline asset is a project file in the Editor: runtime writes there would be saved to disk.</summary>
        private static bool CanEditPipelineAsset => !Application.isEditor;

        public static void Initialize(bool forceLowTier)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // Any target frame rate makes Unity drive WebGL frames from setTimeout instead of requestAnimationFrame,
            // which paces frames unevenly against the display: smooth motion turns into judder
            Application.targetFrameRate = -1;
#else
            Application.targetFrameRate = 60;
#endif
            CannonSettings cfg = CannonSettings.Current;
            string url = Application.absoluteURL ?? "";
            LowTier = forceLowTier || RushScreenLayout.IsTouchPrimary || url.Contains("quality=low");
            BuildLadder(LowTier, cfg, _ladder);
            _blockedUntil.Clear();
            _blockSeconds.Clear();
            for (int i = 0; i < _ladder.Count; i++)
            {
                _blockedUntil.Add(0f);
                _blockSeconds.Add(60f);
            }
            // ?rung=N pins a rung (testing; the browser pane runs pages at a few frames a second). The Editor's frame
            // rate says little about a browser's, so it only adapts when simulating a phone
            int pin = UrlInt(url, "rung=");
            _adaptive = cfg.adaptiveQuality && pin < 0 && (!Application.isEditor || forceLowTier);
            Rung = Mathf.Clamp(pin < 0 ? 0 : pin, 0, _ladder.Count - 1);
            _tier = _ladder[Rung];
            _clock = 0f;
            ResetSampling();
            // The desktop rungs want the "PC" level: its pipeline asset supports soft shadows (the "Mobile" one, the
            // WebGL default, does not, and its soft shadows rendered hard)
            if (CanEditPipelineAsset) SetQuality(_tier.quality);
            ApplyPipelineAsset();
        }

        private static int UrlInt(string url, string key)
        {
            int q = url.IndexOf(key, System.StringComparison.OrdinalIgnoreCase);
            if (q < 0) return -1;
            int end = q + key.Length, value = 0, digits = 0;
            while (end < url.Length && char.IsDigit(url[end]) && digits < 3)
            {
                value = value * 10 + (url[end] - '0');
                end++;
                digits++;
            }
            return digits > 0 ? value : -1;
        }

        /// <summary>
        /// The rungs from the top down. Desktop: supersampling (when <see cref="CannonSettings.renderScale"/> is over
        /// 1), bloom, MSAA 4 to 2, the shadow map halved, FXAA instead of MSAA, render scale in steps down to the
        /// floor, hard shadows. Phones: bloom, the shadow map halved, render scale down to the floor, no shadows.
        /// </summary>
        public static void BuildLadder(bool lowTier, CannonSettings cfg, List<RenderTier> ladder)
        {
            ladder.Clear();
            RenderTier t;
            if (!lowTier)
            {
                int msaa = cfg.msaa >= 4 ? 4 : cfg.msaa >= 2 ? 2 : 1;
                t = new RenderTier
                {
                    name = "desktop", quality = "PC", msaa = msaa, fxaa = msaa <= 1, hdr = true,
                    renderScale = Mathf.Clamp(cfg.renderScale, 1f, 2f), shadowMap = Mathf.Max(256, cfg.shadowMapSize.x),
                    softShadows = cfg.softShadows, bloom = true,
                };
                ladder.Add(t);
                if (t.renderScale > 1f) { t.renderScale = 1f; Add(ladder, ref t, "scale 1"); }
                t.bloom = false; Add(ladder, ref t, "no bloom");
                if (t.msaa > 2) { t.msaa = 2; Add(ladder, ref t, "MSAA 2"); }
                if (t.shadowMap > 2048) { t.shadowMap = 2048; Add(ladder, ref t, "shadows 2048"); }
                if (t.msaa > 1) { t.msaa = 1; t.fxaa = true; Add(ladder, ref t, "FXAA"); }
                Scales(ladder, ref t, cfg.minRenderScale.x);
                if (t.softShadows) { t.softShadows = false; Add(ladder, ref t, "hard shadows"); }
            }
            else
            {
                t = new RenderTier
                {
                    name = "phone", quality = "Mobile", msaa = 1, fxaa = true, hdr = false, renderScale = 1f,
                    shadowMap = Mathf.Max(256, cfg.shadowMapSize.y), softShadows = false, bloom = true,
                };
                ladder.Add(t);
                t.bloom = false; Add(ladder, ref t, "no bloom");
                if (t.shadowMap > 1024) { t.shadowMap = 1024; Add(ladder, ref t, "shadows 1024"); }
                Scales(ladder, ref t, cfg.minRenderScale.y);
                t.shadowMap = 0; Add(ladder, ref t, "no shadows");
            }
        }

        private static void Add(List<RenderTier> ladder, ref RenderTier t, string name)
        {
            t.name = name;
            ladder.Add(t);
        }

        private static void Scales(List<RenderTier> ladder, ref RenderTier t, float floor)
        {
            floor = Mathf.Clamp(floor, 0.5f, 1f);
            float s = t.renderScale;
            while (s - 0.1f > floor + 0.01f)
            {
                s -= 0.1f;
                t.renderScale = s;
                Add(ladder, ref t, "scale " + s.ToString("0.00"));
            }
            if (t.renderScale > floor + 0.01f)
            {
                t.renderScale = floor;
                Add(ladder, ref t, "scale " + floor.ToString("0.00"));
            }
        }

        /// <summary>
        /// Raw frame times on mobile browsers jitter by several milliseconds, which reads as stutter when the
        /// camera tracks a fast bullet. Flight and camera step with a lightly smoothed frame time instead.
        /// </summary>
        public static float SmoothDeltaTime(float unscaledDt)
        {
            _smoothDt = Mathf.Lerp(_smoothDt, Mathf.Min(unscaledDt, 0.1f), 0.25f);
            return _smoothDt;
        }

        public static void ResetSampling()
        {
            _sampleTime = 0f;
            _sampleFrames = 0;
        }

        /// <summary>Call once per frame with the real frame time.</summary>
        public static void TickAdaptive(float unscaledDt)
        {
            _clock += Mathf.Min(unscaledDt, 0.25f);
            // Skip hitches from tab switches and ad overlays; they say nothing about rendering cost
            if (!_adaptive || _clock < Grace || unscaledDt > 0.25f) return;
            _sampleTime += unscaledDt;
            _sampleFrames++;
            if (_sampleTime < SampleWindow) return;

            CannonSettings cfg = CannonSettings.Current;
            float fps = _sampleFrames / _sampleTime;
            ResetSampling();
            // Two windows in a row, so one loading hitch does not cost a rung
            _slowWindows = fps < cfg.adaptiveFps.x ? _slowWindows + 1 : 0;
            _fastWindows = fps >= cfg.adaptiveFps.y ? _fastWindows + 1 : 0;
            if (_slowWindows >= 2 && Rung < _ladder.Count - 1)
            {
                // The rung just left failed: wait before trying it again, twice as long each time
                _blockedUntil[Rung] = _clock + _blockSeconds[Rung];
                _blockSeconds[Rung] = Mathf.Min(_blockSeconds[Rung] * 2f, 900f);
                SetRung(Rung + 1);
            }
            else if (_fastWindows >= 2 && Rung > 0 && _clock >= _blockedUntil[Rung - 1])
                SetRung(Rung - 1);
        }

        private static void SetRung(int rung)
        {
            _slowWindows = _fastWindows = 0;
            bool bloom = _tier.bloom;
            Rung = rung;
            _tier = _ladder[rung];
            ApplyPipelineAsset();
            ApplyCamera(_camera);
            ApplySun(_sun);
            if (bloom != _tier.bloom) BloomChanged?.Invoke(_tier.bloom);
        }

        private static void SetQuality(string name)
        {
            string[] names = QualitySettings.names;
            for (int i = 0; i < names.Length; i++)
                if (names[i] == name && QualitySettings.GetQualityLevel() != i)
                {
                    QualitySettings.SetQualityLevel(i, true);
                    return;
                }
        }

        private static void ApplyPipelineAsset()
        {
            if (!CanEditPipelineAsset) return;
            ApplyTier(_tier);
        }

        private static void ApplyTier(RenderTier t)
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
            urp.renderScale = t.renderScale;
            urp.msaaSampleCount = t.msaa;
            // The high camera sees a few dozen metres: one cascade over that is enough, a second one doubled the
            // shadow pass for nothing
            float reach = Mathf.Max(CannonSettings.Current.shadowDistance, _shadowReach);
            urp.shadowDistance = LowTier ? reach * 0.7f : reach;
            urp.shadowCascadeCount = 1;
            // Desktop renders in HDR, so lit pastel walls do not clip to white and only the neon blooms
            urp.supportsHDR = t.hdr;
            urp.supportsCameraDepthTexture = false; // nothing reads it; with MSAA it would cost a depth prepass
            urp.mainLightShadowmapResolution = Mathf.Max(256, t.shadowMap);
        }

        /// <summary>The follow camera's distance from the fighter: the far camera modes need shadows that reach past it.</summary>
        public static void SetShadowReach(float cameraDistance)
        {
            float want = cameraDistance + 25f;
            if (Mathf.Abs(want - _shadowReach) < 1f) return;
            _shadowReach = want;
            ApplyPipelineAsset();
        }

        public static void ApplySun(Light sun)
        {
            _sun = sun;
            if (sun == null) return;
            sun.shadows = _tier.shadowMap <= 0 ? LightShadows.None : _tier.softShadows ? LightShadows.Soft : LightShadows.Hard;
        }

        public static void ApplyCamera(Camera cam)
        {
            if (cam == null) return;
            _camera = cam;
            ApplyCamera(cam, _tier, LowTier);
        }

        private static void ApplyCamera(Camera cam, RenderTier t, bool lowTier)
        {
            cam.allowHDR = t.hdr;
            cam.allowMSAA = t.msaa > 1;
            UniversalAdditionalCameraData camData = cam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderPostProcessing = true;
                camData.antialiasing = t.fxaa ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
                camData.antialiasingQuality = lowTier ? AntialiasingQuality.Low : AntialiasingQuality.Medium;
            }
        }

        /// <summary>
        /// Editor previews (M1Probe): the Quality level, the pipeline asset, the camera and the sun as a web build
        /// sets them for <paramref name="t"/>, shadows reaching <paramref name="shadowReach"/> from the camera. This
        /// does edit the pipeline assets: the caller puts them back.
        /// </summary>
        public static void Preview(RenderTier t, bool lowTier, float shadowReach, Camera cam, Light sun)
        {
            SetQuality(t.quality);
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                ApplyTier(t);
                urp.shadowDistance = shadowReach;
            }
            if (cam != null) ApplyCamera(cam, t, lowTier);
            if (sun != null) sun.shadows = t.shadowMap <= 0 ? LightShadows.None : t.softShadows ? LightShadows.Soft : LightShadows.Hard;
        }
    }
}
