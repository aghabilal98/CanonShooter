using UnityEngine;
using UnityEngine.Rendering;

namespace CannonCity
{
    /// <summary>
    /// Scene entry (Main.unity): camera, sun, post-processing, synthesised audio, the portal, the network backend and
    /// the <see cref="MatchRunner"/> that plays matches on Map 1. The HUD (UI assembly) finds this through
    /// <see cref="Instance"/>; nothing here references the UI.
    /// </summary>
    public class CannonGame : MonoBehaviour
    {
        public static CannonGame Instance { get; private set; }

        [Tooltip("Bloom, tonemapping, colour grading and vignette (Rendering/PostFX). Set by Cannon City/Project Setup.")]
        public VolumeProfile postProfile;

        public NetServices Net { get; private set; }
        public IPortal Portal => Portals.Current;
        public Camera MainCamera { get; private set; }
        public MatchRunner Match { get; private set; }

        private Light _sun;
        private Volume _postFx;
        private Material _sky;

        private void Awake()
        {
            Instance = this;
            RushPerformance.Initialize(false);
            // The dressed city downloads while the home screen and the deck run (session 16); the blockout until then
            ArtStream.Begin(this);
            BuildWorld();

            GameObject audioObject = new GameObject("Audio");
            audioObject.transform.SetParent(transform, false);
            audioObject.AddComponent<RushAudio>().Prepare();

            Net = NetBackends.Create(CannonSettings.Current.netBackend);
            GameEvents.Track("session_start", "portal", Portal.Name, "backend", Net != null ? Net.Kind.ToString() : "none",
                "touch", RushScreenLayout.IsTouchPrimary, "portrait", RushScreenLayout.IsPortrait,
                "lobby", CannonSettings.Current.lobbySize);

            Match = new GameObject("Match").AddComponent<MatchRunner>();
            Match.transform.SetParent(transform, false);
            Match.Init(Net, MainCamera);
        }

        private void Start()
        {
            RushAudio.SetMusic(RushMusic.Menu);
        }

        private void Update()
        {
            RushPerformance.TickAdaptive(Time.unscaledDeltaTime);
            ApplyLook();
        }

        private static readonly int CityId = Shader.PropertyToID("_CCCity"), HorizonId = Shader.PropertyToID("_CCSkyHorizon");

        /// <summary>The city shader's neon and haze, and the sky, from the settings (read every frame, so Inspector edits show at once).</summary>
        private void ApplyLook()
        {
            CannonSettings cfg = CannonSettings.Current;
            ApplyHaze(cfg, Match != null && Match.Cam != null ? Match.Cam.FocusDistance : 0f);
            MapDresser.CullDetail(MainCamera, cfg.detailCullDistance);
            if (_sky != null)
            {
                _sky.SetColor("_Top", cfg.skyTop);
                _sky.SetColor("_Horizon", cfg.skyHorizon);
                _sky.SetColor("_Ground", Color.Lerp(cfg.skyHorizon, new Color(0.55f, 0.6f, 0.75f), 0.4f));
                if (_sun != null) _sky.SetVector("_SunDir", -_sun.transform.forward);
            }
            if (_sun != null)
            {
                _sun.intensity = cfg.sunIntensity;
                _sun.color = cfg.sunColor;
                _sun.transform.rotation = Quaternion.Euler(cfg.sunAngles.x, cfg.sunAngles.y, 0f);
            }
        }

        /// <summary>
        /// The city shader's neon, haze and detail fade, and with <see cref="CannonSettings.hazeEverything"/> the same
        /// haze on everything else through Unity's linear fog (the city shader caps it at 70%, so the fog reaches 70%
        /// at the haze's end). The haze starts no nearer than <see cref="CannonSettings.hazeBeyondFocus"/> past what
        /// the camera looks at, <paramref name="focusDistance"/> away (the cannon view looks at a landing spot 300 to
        /// 450 m off: with the haze from 90 m the whole city came out washed out). Static, so the editor's previews
        /// light the scene the same way.
        /// </summary>
        public static void ApplyHaze(CannonSettings cfg, float focusDistance)
        {
            float span = Mathf.Max(1f, cfg.haze.y - cfg.haze.x);
            float start = Mathf.Max(cfg.haze.x, focusDistance + cfg.hazeBeyondFocus), end = start + span;
            Shader.SetGlobalVector(CityId, new Vector4(cfg.neon, start, end, cfg.detailFadePixels));
            Shader.SetGlobalColor(HorizonId, cfg.skyHorizon);
            Shader.SetGlobalFloat(OutlineId, cfg.outlineMinPixels);
            RenderSettings.fog = cfg.hazeEverything;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = cfg.skyHorizon;
            RenderSettings.fogStartDistance = start;
            RenderSettings.fogEndDistance = start + (end - start) / 0.7f;
        }

        private static readonly int OutlineId = Shader.PropertyToID("_CCOutlineMinPixels");

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            RushPerformance.BloomChanged -= SetBloom;
            Net?.Dispose();
            Net = null;
        }

        private void BuildWorld()
        {
            GameObject camObject = new GameObject("Main Camera");
            camObject.tag = "MainCamera";
            Camera cam = camObject.AddComponent<Camera>();
            camObject.AddComponent<AudioListener>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = CannonSettings.Current.skyHorizon;
            // FollowCamera moves the clip planes with the camera's distance (CannonSettings.nearClipShare)
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 600f;
            // The high three-quarter view of the GDD (about 55 degrees down, fixed heading); FollowCamera drives it
            cam.transform.SetPositionAndRotation(new Vector3(0f, 60f, -60f), Quaternion.Euler(55f, 0f, 0f));
            cam.fieldOfView = CannonSettings.Current.cameraFov;
            MainCamera = cam;
            RushPerformance.ApplyCamera(cam);

            CannonSettings cfg = CannonSettings.Current;
            _sun = new GameObject("Sun").AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.intensity = cfg.sunIntensity;
            _sun.color = cfg.sunColor;
            _sun.shadows = LightShadows.Soft;
            _sun.transform.rotation = Quaternion.Euler(cfg.sunAngles.x, cfg.sunAngles.y, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = cfg.ambientSky;
            RenderSettings.ambientEquatorColor = cfg.ambientEquator;
            RenderSettings.ambientGroundColor = cfg.ambientGround;
            RushPerformance.ApplySun(_sun);

            // A gradient sky (seen from the cannon and in flight); the solid colour stays as the fallback
            Shader sky = Shader.Find("CannonCity/Sky");
            if (sky != null)
            {
                _sky = new Material(sky) { name = "Sky" };
                RenderSettings.skybox = _sky;
                cam.clearFlags = CameraClearFlags.Skybox;
            }
            ApplyLook();

            if (postProfile != null)
            {
                GameObject fx = new GameObject("PostFX");
                fx.transform.SetParent(transform, false);
                _postFx = fx.AddComponent<Volume>();
                _postFx.isGlobal = true;
                _postFx.sharedProfile = postProfile;
                RushPerformance.BloomChanged += SetBloom;
                SetBloom(RushPerformance.BloomEnabled);
            }
        }

        private void SetBloom(bool on)
        {
            if (_postFx != null && _postFx.profile.TryGet(out UnityEngine.Rendering.Universal.Bloom bloom)) bloom.active = on;
        }
    }
}
