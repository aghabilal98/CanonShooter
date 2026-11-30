using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// The high three-quarter camera (GDD "Camera"): about 55 degrees down from behind and above, a fixed heading on
    /// the street grid, the fighter a little below the centre with the view leading towards the aim. It pulls back
    /// in portrait so the narrow screen still shows the street, rises for the cannon aim and the flight, and cuts a
    /// see-through hole in buildings that stand between it and the fighter (the toon shader's _CCSeeThrough).
    /// </summary>
    public sealed class FollowCamera : MonoBehaviour
    {
        public enum Mode { Follow, Cannon, Flight, Spectate }

        private static readonly int SeeThroughId = Shader.PropertyToID("_CCSeeThrough");

        public Camera Cam { get; private set; }
        public Vector3 Focus => _focus;

        private Vector3 _focus, _lead;
        private float _distance, _pitch;
        private bool _snap = true;
        private float _shake;
        private Vector3 _seeThroughTarget;
        private bool _seeThrough;

        public static FollowCamera Attach(Camera cam)
        {
            FollowCamera f = cam.gameObject.AddComponent<FollowCamera>();
            f.Cam = cam;
            return f;
        }

        /// <summary>Jump straight to the next target instead of gliding (a new match).</summary>
        public void Snap() => _snap = true;

        public void Shake(float amount) => _shake = Mathf.Max(_shake, amount);

        /// <summary>
        /// Moves towards <paramref name="target"/> with <paramref name="lead"/> added (metres, on the ground).
        /// <paramref name="seeThrough"/> is the chest of the fighter to keep visible (null: no hole).
        /// </summary>
        public void Track(Vector3 target, Vector3 lead, Mode mode, Vector3? seeThrough, float dt)
        {
            CannonSettings cfg = CannonSettings.Current;
            bool portrait = RushScreenLayout.IsPortrait;
            float dist = portrait ? cfg.portraitDistance : cfg.cameraDistance;
            float fov = portrait ? cfg.portraitFov : cfg.cameraFov;
            float pitch = cfg.cameraPitch;
            switch (mode)
            {
                case Mode.Cannon:
                    dist *= 5.5f;
                    pitch = Mathf.Min(70f, pitch + 10f);
                    break;
                case Mode.Flight:
                    dist *= 2.2f;
                    break;
                case Mode.Spectate:
                    dist *= 1.15f;
                    break;
            }
            // The fighter sits a little below the centre: the view looks a little ahead (north, up the screen)
            Vector3 aimAhead = lead + new Vector3(0f, 0f, mode == Mode.Follow ? 1.2f : 0f);
            float k = _snap ? 1f : 1f - Mathf.Exp(-dt * (mode == Mode.Cannon ? 6f : 9f));
            _focus = Vector3.Lerp(_focus, target, _snap ? 1f : 1f - Mathf.Exp(-dt * 14f));
            _lead = Vector3.Lerp(_lead, aimAhead, k * 0.6f + (_snap ? 0.4f : 0f));
            _distance = _snap ? dist : Mathf.Lerp(_distance, dist, 1f - Mathf.Exp(-dt * 3f));
            _pitch = _snap ? pitch : Mathf.Lerp(_pitch, pitch, 1f - Mathf.Exp(-dt * 3f));
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, fov, _snap ? 1f : 1f - Mathf.Exp(-dt * 4f));
            _snap = false;
            _seeThrough = seeThrough.HasValue;
            if (_seeThrough) _seeThroughTarget = seeThrough.Value;
        }

        private void LateUpdate()
        {
            Quaternion rot = Quaternion.Euler(_pitch, 0f, 0f);
            Vector3 pos = _focus + _lead - rot * Vector3.forward * _distance;
            if (_shake > 0.001f)
            {
                pos += new Vector3(Mathf.PerlinNoise(Time.time * 31f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.time * 29f) - 0.5f, 0f) * _shake;
                _shake = Mathf.MoveTowards(_shake, 0f, Time.unscaledDeltaTime * 2.5f);
            }
            transform.SetPositionAndRotation(pos, rot);

            if (_seeThrough)
            {
                Vector3 v = Cam.worldToCameraMatrix.MultiplyPoint(_seeThroughTarget);
                float z = Mathf.Max(0.1f, -v.z);
                Shader.SetGlobalVector(SeeThroughId, new Vector4(v.x / z, v.y / z, z, CannonSettings.Current.seeThroughRadius / z));
            }
            else Shader.SetGlobalVector(SeeThroughId, Vector4.zero);
        }

        /// <summary>Where a screen point meets the horizontal plane at <paramref name="height"/>.</summary>
        public bool ScreenToGround(Vector2 screen, float height, out Vector3 point)
        {
            Ray ray = Cam.ScreenPointToRay(screen);
            point = default;
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
            float t = (height - ray.origin.y) / ray.direction.y;
            if (t <= 0f) return false;
            point = ray.origin + ray.direction * t;
            return true;
        }

        /// <summary>Metres on the ground per screen pixel at the focus (for relative aiming with a drag).</summary>
        public float MetresPerPixel
        {
            get
            {
                float h = 2f * _distance * Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                return h / Mathf.Max(1f, Screen.height);
            }
        }
    }
}
