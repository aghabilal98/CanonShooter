using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CannonCity
{
    /// <summary>
    /// Frame pacing and render quality for web builds.
    /// Phones and tablets get a light tier from the start (no MSAA, HDR or depth texture, one hard shadow cascade,
    /// shorter view distance) but keep FXAA and a light LDR bloom at full render scale: without them every edge is
    /// jagged and glowing plates and trails look flat. During flights the frame rate is sampled and, while it
    /// stays under <see cref="SlowFps"/>, quality steps down one notch at a time: bloom, MSAA, FXAA, render scale, then shadows.
    /// </summary>
    public static class RushPerformance
    {
        public const float SlowFps = 48f;
        public const float MinRenderScale = 0.65f;
        private const float SampleWindow = 2f;

        /// <summary>Raised when the adaptive tier switches bloom; whoever owns the post-processing volume applies it.</summary>
        public static event System.Action<bool> BloomChanged;

        public static bool LowTier { get; private set; }
        public static bool BloomEnabled { get; private set; } = true;
        public static bool ShadowsEnabled { get; private set; } = true;
        public static float RenderScale { get; private set; } = 1f;

        private static bool _adaptive = true;
        private static bool _msaaEnabled = true;
        private static bool _fxaaEnabled = true;
        private static Camera _camera;
        private static float _smoothDt = 1f / 60f;
        private static float _sampleTime;
        private static int _sampleFrames;
        private static Light _sun;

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
            LowTier = forceLowTier || RushScreenLayout.IsTouchPrimary;
            // The Editor's frame rate says little about a browser's, so it only adapts when simulating a phone
            _adaptive = !Application.isEditor || forceLowTier;
            BloomEnabled = true;
            _msaaEnabled = !LowTier;
            // FXAA on top of 4x MSAA only blurred an already smooth image and cost a full-screen pass
            _fxaaEnabled = !_msaaEnabled;
            ShadowsEnabled = true;
            RenderScale = 1f;
            ResetSampling();
            ApplyPipelineAsset();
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

        /// <summary>Call once per flight frame with the real frame time.</summary>
        public static void TickAdaptive(float unscaledDt)
        {
            // Skip hitches from tab switches and ad overlays; they say nothing about rendering cost
            if (!_adaptive || unscaledDt > 0.25f) return;
            _sampleTime += unscaledDt;
            _sampleFrames++;
            if (_sampleTime < SampleWindow) return;

            float fps = _sampleFrames / _sampleTime;
            ResetSampling();
            if (fps < SlowFps) StepDown();
        }

        private static void StepDown()
        {
            if (BloomEnabled)
            {
                BloomEnabled = false;
                BloomChanged?.Invoke(false);
            }
            else if (_msaaEnabled && CanEditPipelineAsset)
            {
                // The cheap FXAA pass takes over the edges
                _msaaEnabled = false;
                _fxaaEnabled = true;
                ApplyPipelineAsset();
                ApplyCamera(_camera);
            }
            else if (_fxaaEnabled && !_msaaEnabled && RenderScale >= 1f)
            {
                _fxaaEnabled = false;
                ApplyCamera(_camera);
            }
            else if (RenderScale > MinRenderScale + 0.01f && CanEditPipelineAsset)
            {
                RenderScale = Mathf.Max(MinRenderScale, RenderScale - 0.1f);
                ApplyPipelineAsset();
            }
            else if (ShadowsEnabled)
            {
                ShadowsEnabled = false;
                ApplySun(_sun);
            }
        }

        private static void ApplyPipelineAsset()
        {
            if (!CanEditPipelineAsset || !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
            urp.renderScale = RenderScale;
            urp.msaaSampleCount = _msaaEnabled ? 4 : 1;
            // The street ahead keeps its shadows; far down it they were costing a second cascade of 100+ people
            urp.shadowDistance = LowTier ? 60f : 95f;
            urp.shadowCascadeCount = LowTier ? 1 : 2;
            if (LowTier)
            {
                urp.supportsHDR = false;
                urp.supportsCameraDepthTexture = false; // only soft particles read it
                urp.mainLightShadowmapResolution = 1024;
            }
        }

        public static void ApplySun(Light sun)
        {
            _sun = sun;
            if (sun == null) return;
            sun.shadows = !ShadowsEnabled ? LightShadows.None : (LowTier ? LightShadows.Hard : LightShadows.Soft);
        }

        public static void ApplyCamera(Camera cam)
        {
            if (cam == null) return;
            _camera = cam;
            cam.allowHDR = !LowTier;
            cam.allowMSAA = !LowTier;
            UniversalAdditionalCameraData camData = cam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderPostProcessing = true;
                camData.antialiasing = _fxaaEnabled ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
                camData.antialiasingQuality = LowTier ? AntialiasingQuality.Low : AntialiasingQuality.Medium;
            }
        }
    }
}
