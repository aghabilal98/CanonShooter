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

        private void Awake()
        {
            Instance = this;
            RushPerformance.Initialize(false);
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
        }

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
            cam.backgroundColor = new Color(0.55f, 0.78f, 0.98f);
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
            _sun.color = new Color(1f, 0.96f, 0.88f);
            _sun.shadows = LightShadows.Soft;
            _sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = cfg.ambientSky;
            RenderSettings.ambientEquatorColor = cfg.ambientEquator;
            RenderSettings.ambientGroundColor = cfg.ambientGround;
            RushPerformance.ApplySun(_sun);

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
