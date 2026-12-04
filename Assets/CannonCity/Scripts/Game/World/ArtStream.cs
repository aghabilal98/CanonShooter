using System.Collections;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace CannonCity
{
    /// <summary>
    /// The dressed city after the first download (session 16, "Load in pieces"): the city kit (Streamed/CityKit, with
    /// the Blender city props and the art pack's effects it references) is an Addressables bundle in the web build's
    /// StreamingAssets folder, next to the build. It is asked for as soon as the game runs, so it downloads during the
    /// home screen and the cannon deck; phones and tablets (the light quality tier) ask for the lighter kit
    /// (<see cref="CannonSettings.phoneArt"/>). Until it lands <see cref="CityKit.Current"/> is null and the map is the
    /// box blockout; the runner then dresses it at the next quiet moment (MatchRunner.DressWhenQuiet). A failed load
    /// leaves the blockout.
    /// </summary>
    public static class ArtStream
    {
        /// <summary>Addresses of the two kits (the editor's StreamSetup gives them these).</summary>
        public const string CityKey = "CityKit", LiteCityKey = "CityKitLite";

        /// <summary>What this device streams (None until <see cref="Begin"/>, or when it streams nothing).</summary>
        public static ArtTier Tier { get; private set; } = ArtTier.None;

        /// <summary>Seconds from asking to landing (0 until it lands).</summary>
        public static float Seconds { get; private set; }

        public static bool Failed { get; private set; }

        /// <summary>The download's share done (0 to 1; 1 once landed).</summary>
        public static float Progress => CityKit.Current != null ? 1f : _handle.IsValid() ? _handle.GetDownloadStatus().Percent : 0f;

        private static bool _begun;
        private static AsyncOperationHandle<CityKit> _handle;

        /// <summary>Asks for this device's kit, once (<paramref name="host"/> runs the download's coroutine).</summary>
        public static void Begin(MonoBehaviour host)
        {
            if (_begun || host == null) return;
            _begun = true;
            CannonSettings cfg = CannonSettings.Current;
            Tier = cfg.Art(RushPerformance.LowTier);
            if (Tier == ArtTier.None)
            {
                Debug.Log("[ArtStream] Nothing streamed: the city stays the blockout");
                return;
            }
            host.StartCoroutine(Load(Tier == ArtTier.Lite ? LiteCityKey : CityKey, cfg.ArtDelay));
        }

        private static IEnumerator Load(string key, float delay)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            float start = Time.realtimeSinceStartup;
            _handle = Addressables.LoadAssetAsync<CityKit>(key);
            yield return _handle;
            if (_handle.Status == AsyncOperationStatus.Succeeded && _handle.Result != null)
            {
                Seconds = Time.realtimeSinceStartup - start;
                CityKit.Arrive(_handle.Result);
                Debug.Log($"[ArtStream] {key} ({Tier}) landed in {Seconds:0.0} s: {_handle.Result.buildings.Count} buildings, " +
                          $"{_handle.Result.tallBuildings.Count} towers, {_handle.Result.props.Count} Blender props");
                GameEvents.Track("art_streamed", "tier", Tier.ToString(), "seconds", Mathf.Round(Seconds * 10f) / 10f);
                yield break;
            }
            // In the editor before the Addressables groups are set up (Cannon City/Set Up Streaming): straight from the project
            if (Application.isEditor && CityKit.EditorLoad != null && CityKit.EditorLoad() != null)
            {
                Debug.LogWarning($"[ArtStream] {key} is not addressable yet: the editor loads the kit from the project");
                CityKit.Arrive(CityKit.EditorLoad());
                yield break;
            }
            Failed = true;
            Debug.LogWarning($"[ArtStream] {key} did not load ({_handle.OperationException?.Message}): the city stays the blockout");
            GameEvents.Track("art_failed", "tier", Tier.ToString());
        }
    }
}
