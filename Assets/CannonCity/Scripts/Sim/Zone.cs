using UnityEngine;

namespace CannonCity
{
    /// <summary>Where the gas stands at one moment.</summary>
    public struct ZoneState
    {
        /// <summary>False before the first circle shows.</summary>
        public bool shown;
        /// <summary>The safe circle now (it moves and shrinks while closing).</summary>
        public Vector2 center;
        public float radius;
        /// <summary>Where it is heading (the same as now once the last circle has closed).</summary>
        public Vector2 nextCenter;
        public float nextRadius;
        /// <summary>The phase being waited for or closing, 1..5; 6 when everything has closed.</summary>
        public int phase;
        public bool closing;
        /// <summary>Seconds until it starts closing, or until it has closed while closing.</summary>
        public float secondsLeft;
        public float damagePerSecond;

        public bool Outside(Vector3 p)
        {
            if (!shown) return false;
            float dx = p.x - center.x, dz = p.z - center.y;
            return dx * dx + dz * dz > radius * radius;
        }
    }

    /// <summary>
    /// The knockout-gas zone (GDD "The zone"): a safe circle that closes in five phases. Every circle comes from the
    /// match seed and every time from the match clock, so clients work it out themselves (the authority sends only
    /// the seed). Times are seconds on the GDD's match clock, where 0:00 is the start of a 15 s cannon deck.
    /// </summary>
    public sealed class Zone
    {
        private readonly Vector2[] _centers;
        private readonly float[] _radii;
        private readonly float[] _closeStart;
        private readonly float[] _closeEnd;
        private readonly float[] _dps;
        private readonly float _shownAt;
        private readonly int _phases;

        public int Phases => _phases;

        public Zone(ulong seed, CannonSettings cfg)
        {
            ZonePhase[] phases = cfg.zonePhases ?? new ZonePhase[0];
            _phases = phases.Length;
            _centers = new Vector2[_phases + 1];
            _radii = new float[_phases + 1];
            _closeStart = new float[_phases];
            _closeEnd = new float[_phases];
            _dps = new float[_phases];
            _shownAt = cfg.zoneShownAt;

            MatchRandom rng = new MatchRandom(seed ^ 0x5A0E5A0E5A0E5A0EUL);
            _centers[0] = new Vector2(0f, 10f);
            _radii[0] = cfg.zoneStartRadius;
            float t = 0f;
            for (int k = 0; k < _phases; k++)
            {
                ZonePhase ph = phases[k];
                _radii[k + 1] = Mathf.Max(0f, ph.radius);
                // The next circle lies inside this one, on land (GDD)
                float room = Mathf.Max(0f, _radii[k] - _radii[k + 1]);
                float a = rng.Range(0f, Mathf.PI * 2f), d = Mathf.Sqrt(rng.Value) * room * 0.85f;
                Vector2 c = _centers[k] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                _centers[k + 1] = MapLayout.ClampToLand(c, Mathf.Max(20f, _radii[k + 1] * 0.5f));
                t += ph.wait;
                _closeStart[k] = t;
                t += ph.close;
                _closeEnd[k] = t;
                _dps[k] = ph.damagePerSecond;
            }
        }

        /// <summary>Seconds on the match clock when the last circle has fully closed.</summary>
        public float EndTime => _phases > 0 ? _closeEnd[_phases - 1] : 0f;

        public ZoneState Evaluate(float t)
        {
            ZoneState s = new ZoneState { shown = t >= _shownAt && _phases > 0 };
            if (_phases == 0)
            {
                s.radius = s.nextRadius = 1e5f;
                return s;
            }
            for (int k = 0; k < _phases; k++)
            {
                if (t < _closeStart[k])
                {
                    s.phase = k + 1;
                    s.center = _centers[k];
                    s.radius = _radii[k];
                    s.nextCenter = _centers[k + 1];
                    s.nextRadius = _radii[k + 1];
                    s.secondsLeft = _closeStart[k] - t;
                    s.damagePerSecond = _dps[Mathf.Max(0, k - 1)];
                    if (k == 0) s.damagePerSecond = _dps[0];
                    return s;
                }
                if (t < _closeEnd[k])
                {
                    float u = Mathf.InverseLerp(_closeStart[k], _closeEnd[k], t);
                    s.phase = k + 1;
                    s.closing = true;
                    s.center = Vector2.Lerp(_centers[k], _centers[k + 1], u);
                    s.radius = Mathf.Lerp(_radii[k], _radii[k + 1], u);
                    s.nextCenter = _centers[k + 1];
                    s.nextRadius = _radii[k + 1];
                    s.secondsLeft = _closeEnd[k] - t;
                    s.damagePerSecond = _dps[k];
                    return s;
                }
            }
            s.phase = _phases + 1;
            s.center = s.nextCenter = _centers[_phases];
            s.radius = s.nextRadius = _radii[_phases];
            s.damagePerSecond = _dps[_phases - 1];
            return s;
        }
    }
}
