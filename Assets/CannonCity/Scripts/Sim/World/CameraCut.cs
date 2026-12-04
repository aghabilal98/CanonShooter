using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// The cutaway (owner, 2026-12-02: "no large buildings should appear between camera and player... small buildings
    /// are fine", then: not squashed, "invisible... or 80% transparent"): a building at least
    /// <see cref="CannonSettings.cutawayMinHeight"/> tall that stands in the way of the camera's view of the fighter, or
    /// of the street within <see cref="CannonSettings.cutawayRadius"/> of them, fades to a ghost
    /// (<see cref="CannonSettings.cutawayOpacity"/>). The view draws it so (MapView.Cutaway, with the camera where it
    /// really is) and fair sight sees through it the same way (<see cref="Fighter.SeesPast"/>, with the standard
    /// view's camera), so a bot shoots a player only from where the player can see it.
    /// </summary>
    public static class CameraCut
    {
        /// <summary>Points the camera must see round a fighter: their chest and two rings at chest height.</summary>
        public const int MaxSamples = 13;

        public static bool Large(in Building b, CannonSettings cfg) => cfg.cutaway && b.max.y - b.min.y >= cfg.cutawayMinHeight;

        /// <summary>
        /// The points round a fighter standing at <paramref name="feet"/> that the camera should see, into
        /// <paramref name="into"/> (at least <see cref="MaxSamples"/> long); points inside a building are left out.
        /// </summary>
        public static int Samples(MapLayout map, Vector3 feet, CannonSettings cfg, Vector3[] into)
        {
            Vector3 chest = feet + Vector3.up * Fighter.ChestHeight(false);
            int n = 0;
            n = Add(map, chest, into, n);
            float r = Mathf.Max(0f, cfg.cutawayRadius);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI * 0.25f;
                n = Add(map, chest + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, into, n);
            }
            for (int k = 0; k < 4; k++)
            {
                float a = (k + 0.5f) * Mathf.PI * 0.5f;
                n = Add(map, chest + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (r * 0.5f), into, n);
            }
            return n;
        }

        private static int Add(MapLayout map, Vector3 p, Vector3[] into, int n)
        {
            foreach (Building b in map.buildings)
                if (p.x > b.min.x && p.x < b.max.x && p.z > b.min.z && p.z < b.max.z && p.y > b.min.y && p.y < b.max.y) return n;
            into[n] = p;
            return n + 1;
        }

        /// <summary>Whether <paramref name="b"/> fades for a camera at <paramref name="eye"/> that must see <paramref name="samples"/>.</summary>
        public static bool Cuts(in Building b, Vector3 eye, Vector3[] samples, int count, CannonSettings cfg)
        {
            if (!Large(b, cfg)) return false;
            for (int i = 0; i < count; i++)
            {
                Vector3 s = samples[i];
                if (b.max.x < Mathf.Min(eye.x, s.x) || b.min.x > Mathf.Max(eye.x, s.x) ||
                    b.max.z < Mathf.Min(eye.z, s.z) || b.min.z > Mathf.Max(eye.z, s.z)) continue;
                Vector3 d = s - eye;
                float len = d.magnitude;
                if (len < 1e-3f) continue;
                if (MapCollision.RayBox(eye, d / len, b.min, b.max, out float t, out _) && t < len) return true;
            }
            return false;
        }

        /// <summary>
        /// The third-person camera's spring arm: from <paramref name="pivot"/> (over the fighter's head) out by
        /// <paramref name="side"/> to the shoulder, then back by <paramref name="back"/> to where the camera would be;
        /// each step stops <paramref name="radius"/> short of anything that blocks sight (the invisible edge walls
        /// aside), so the camera is never inside a wall. Returns where the camera stands.
        /// </summary>
        public static Vector3 Arm(MapCollision map, Vector3 pivot, Vector3 side, Vector3 back, float radius)
        {
            Vector3 shoulder = pivot + Reach(map, pivot, side, radius);
            return shoulder + Reach(map, shoulder, back, radius);
        }

        private static Vector3 Reach(MapCollision map, Vector3 from, Vector3 v, float radius)
        {
            float len = v.magnitude;
            if (map == null || len < 1e-4f) return v;
            if (!map.Raycast(from, v, len + radius, SolidFlags.Sight, out RayHit hit, SolidFlags.Unseen)) return v;
            return v * (Mathf.Clamp(hit.distance - radius, 0f, len) / len);
        }

        /// <summary>
        /// Where the standard view's camera stands for a fighter at <paramref name="feet"/> aiming along
        /// <paramref name="yaw"/>: a fixed camera at the same offset whatever the aim; one that follows the aim (third
        /// person) turned by it and pulled in by the spring arm as the game's camera is, so fair sight looks from where
        /// the player's camera really is.
        /// </summary>
        public static Vector3 RestEye(MapLayout map, Vector3 feet, float yaw, CannonSettings cfg)
        {
            if (!cfg.StandardTurns) return feet + cfg.StandardEye;
            CameraRig rig = cfg.Rig(cfg.view);
            rig.Arm(yaw, rig.pitch, rig.distance, out Vector3 pivot, out Vector3 side, out Vector3 back);
            return Arm(map.collision, feet + pivot, side, back, cfg.lookArmRadius);
        }

        private static readonly Vector3[] _samples = new Vector3[MaxSamples];

        /// <summary>
        /// Whether a camera at <paramref name="eye"/>, following a fighter whose feet are at <paramref name="feet"/>,
        /// sees <paramref name="point"/>: nothing that blocks sight in between, a large building the cutaway fades
        /// counting as seen through.
        /// </summary>
        public static bool Sees(MapLayout map, Vector3 eye, Vector3 feet, Vector3 point, CannonSettings cfg)
        {
            Vector3 d = point - eye;
            float len = d.magnitude;
            if (len < 1e-3f) return true;
            Vector3 dir = d / len;
            // Everything but the buildings first (props, hedges, canopies; the edge walls are not drawn)
            if (map.collision.Raycast(eye, d, len, SolidFlags.Sight, out _, SolidFlags.Building | SolidFlags.Unseen)) return false;
            float x0 = Mathf.Min(eye.x, point.x), x1 = Mathf.Max(eye.x, point.x);
            float z0 = Mathf.Min(eye.z, point.z), z1 = Mathf.Max(eye.z, point.z);
            int samples = -1;
            foreach (Building b in map.buildings)
            {
                if (b.max.x < x0 || b.min.x > x1 || b.max.z < z0 || b.min.z > z1) continue;
                if (!MapCollision.RayBox(eye, dir, b.min, b.max, out float t, out _) || t >= len) continue;
                if (!Large(b, cfg)) return false;
                if (samples < 0) samples = Samples(map, feet, cfg, _samples);
                if (!Cuts(b, eye, _samples, samples, cfg)) return false;
            }
            return true;
        }
    }
}
