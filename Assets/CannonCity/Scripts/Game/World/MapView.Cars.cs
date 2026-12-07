using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Breakable cars as the player sees them (session 19): grey smoke from a damaged car, fire and black smoke from a
    /// burning one, and once it blows up its model swapped for a burnt copy (MapDresser.Wreck) that hops in the blast
    /// and settles low and askew, burning on for a while. Driven by the Car events alone; the rules keep the health.
    /// </summary>
    public sealed partial class MapView
    {
        private MapDresser _dresser;
        private CarStage[] _carStage;
        private float[] _carSince;
        private GameObject[] _wrecks;
        private Vector3[] _wreckPos;
        private Quaternion[] _wreckRot;
        private readonly List<int> _carsShown = new List<int>();
        private Transform _wreckRoot;
        private float _nextCarFx;

        /// <summary>Crates and barriers drawn as boxes of their own (no art for them yet), by prop index.</summary>
        private readonly Dictionary<int, GameObject> _breakBoxes = new Dictionary<int, GameObject>();
        private Transform _breakRoot;
        private bool[] _broken;

        private void ClearBreakableBoxes()
        {
            foreach (GameObject g in _breakBoxes.Values)
                if (g != null) GreyboxKit.Kill(g);
            _breakBoxes.Clear();
        }

        private void BreakableBox(int prop)
        {
            if (_breakRoot == null)
            {
                _breakRoot = new GameObject("Breakables").transform;
                _breakRoot.SetParent(transform, false);
            }
            Prop p = _layout.props[prop];
            Color c = p.kind == PropKind.Barrier ? new Color(0.95f, 0.42f, 0.25f) : new Color(0.78f, 0.56f, 0.32f);
            _breakBoxes[prop] = GreyboxKit.Box(_breakRoot, p.kind.ToString(), (p.min + p.max) * 0.5f, p.max - p.min, Quaternion.identity, GreyboxKit.Toon(c));
        }

        /// <summary>A crate or barrier's drawing on or off (its art, or its box).</summary>
        private void ShowBreakable(int prop, bool on)
        {
            GameObject g = null;
            if (_dresser != null && _dresser.Breakables.TryGetValue(prop, out GameObject art)) g = art;
            else if (_breakBoxes.TryGetValue(prop, out GameObject box)) g = box;
            if (g != null && g.activeSelf != on) g.SetActive(on);
        }

        /// <summary>A Broke event: breakable <paramref name="b"/> (in <see cref="MapLayout.BreakableProps"/> order) is gone, in a burst of splinters.</summary>
        public void Break(int b, Vector3 at)
        {
            List<int> props = _layout.BreakableProps;
            if (b < 0 || b >= props.Count) return;
            if (_broken == null || _broken.Length != props.Count) _broken = new bool[props.Count];
            if (_broken[b]) return;
            _broken[b] = true;
            ShowBreakable(props[b], false);
            if (!CartoonFx.Available) return;
            Prop p = _layout.props[props[b]];
            Color c = p.kind == PropKind.Barrier ? new Color(0.95f, 0.42f, 0.25f) : new Color(0.72f, 0.5f, 0.28f);
            CartoonFx.Burst(at, Vector3.up, 1.4f, new Color(1f, 0.9f, 0.6f), 0.25f);
            for (int k = 0; k < 6; k++)
                CartoonFx.Puff(at + Random.insideUnitSphere * 0.5f, Random.Range(0.25f, 0.45f), Random.insideUnitSphere * 3.5f + Vector3.up * 2.5f, 0.6f, c);
            CartoonFx.Puff(at, 1.1f, Vector3.up * 0.8f, 0.8f, new Color(0.85f, 0.82f, 0.76f));
        }

        /// <summary>The broken ones back after the city is dressed mid-match, gone again (they were boxes until now).</summary>
        private void RedrawBroken()
        {
            if (_broken == null) return;
            List<int> props = _layout.BreakableProps;
            for (int b = 0; b < _broken.Length && b < props.Count; b++)
                if (_broken[b]) ShowBreakable(props[b], false);
        }

        /// <summary>How long a wreck burns, then smoulders (s).</summary>
        private const float WreckFire = 9f, WreckSmoke = 30f, Hop = 0.75f;

        private void EnsureCars()
        {
            int n = _layout.CarProps.Count;
            if (_carStage != null && _carStage.Length == n) return;
            _carStage = new CarStage[n];
            _carSince = new float[n];
            _wrecks = new GameObject[n];
            _wreckPos = new Vector3[n];
            _wreckRot = new Quaternion[n];
        }

        /// <summary>A new match: every car whole again.</summary>
        public void ResetCars()
        {
            EnsureCars();
            for (int i = 0; i < _carStage.Length; i++)
            {
                if (_wrecks[i] != null) GreyboxKit.Kill(_wrecks[i]);
                _wrecks[i] = null;
                if (_carStage[i] == CarStage.Wreck) ShowCar(i, true);
                _carStage[i] = CarStage.Whole;
            }
            _carsShown.Clear();
            // Every crate and barrier back
            if (_broken != null)
            {
                List<int> props = _layout.BreakableProps;
                for (int b = 0; b < _broken.Length && b < props.Count; b++)
                    if (_broken[b]) ShowBreakable(props[b], true);
                System.Array.Clear(_broken, 0, _broken.Length);
            }
        }

        /// <summary>A Car event: car <paramref name="car"/> (in <see cref="MapLayout.CarProps"/> order) reached <paramref name="stage"/>.</summary>
        public void SetCarStage(int car, CarStage stage)
        {
            EnsureCars();
            if (car < 0 || car >= _carStage.Length || stage <= _carStage[car]) return;
            _carStage[car] = stage;
            _carSince[car] = Time.time;
            if (!_carsShown.Contains(car)) _carsShown.Add(car);
            if (stage == CarStage.Wreck) MakeWreck(car);
        }

        /// <summary>The stage the view has for a car (the HUD and the probe read it).</summary>
        public CarStage StageOf(int car) => _carStage != null && car >= 0 && car < _carStage.Length ? _carStage[car] : CarStage.Whole;

        private void MakeWreck(int car)
        {
            int prop = _layout.CarProps[car];
            Prop p = _layout.props[prop];
            if (_wrecks[car] != null) GreyboxKit.Kill(_wrecks[car]);
            if (_wreckRoot == null)
            {
                _wreckRoot = new GameObject("Wrecks").transform;
                _wreckRoot.SetParent(transform, false);
            }
            ShowCar(car, false);
            GameObject w = _dresser != null ? _dresser.Wreck(prop, p, _wreckRoot) : null;
            float sink = CannonSettings.Current.wreckSink;
            if (w == null)
            {
                // No art for it (the blockout): a scorched box over the stand-in, as big as the car
                Vector3 size = p.max - p.min;
                w = GreyboxKit.Box(_wreckRoot, "Wreck", (p.min + p.max) * 0.5f, new Vector3(size.x + 0.06f, size.y + 0.02f, size.z + 0.06f),
                    Quaternion.identity, GreyboxKit.Toon(new Color(0.17f, 0.15f, 0.14f)));
                sink = 0f;
            }
            // Low on burst tyres and a little askew, by the car's own numbers
            float a = (car * 37 % 11 - 5) * 0.8f, b = (car * 53 % 9 - 4) * 0.9f;
            _wreckPos[car] = w.transform.position + Vector3.down * sink;
            _wreckRot[car] = Quaternion.Euler(a, 0f, b) * w.transform.rotation;
            w.transform.SetPositionAndRotation(_wreckPos[car], _wreckRot[car]);
            _wrecks[car] = w;
        }

        /// <summary>After the city is dressed mid-match: the wrecks so far become burnt models of their cars.</summary>
        private void RedrawWrecks()
        {
            RedrawBroken();
            if (_carStage == null) return;
            for (int i = 0; i < _carStage.Length; i++)
                if (_carStage[i] == CarStage.Wreck) MakeWreck(i);
        }

        /// <summary>The car's dressed model on or off (stand-ins in the blockout's mesh stay: the wreck's box covers them).</summary>
        private void ShowCar(int car, bool on)
        {
            if (_dresser == null || !_dresser.Cars.TryGetValue(_layout.CarProps[car], out MapDresser.CarArt art) || art.holder == null) return;
            if (art.holder.activeSelf != on) art.holder.SetActive(on);
        }

        /// <summary>Every frame: the blast's hop, and smoke and fire over the broken cars near the camera.</summary>
        public void AnimateCars(Vector3 focus)
        {
            if (_carStage == null || _carsShown.Count == 0) return;
            float now = Time.time;
            bool emit = now >= _nextCarFx && CartoonFx.Available;
            if (emit) _nextCarFx = now + 0.12f;
            int burning = 0;
            for (int k = _carsShown.Count - 1; k >= 0; k--)
            {
                int c = _carsShown[k];
                CarStage stage = _carStage[c];
                float age = now - _carSince[c];
                if (stage == CarStage.Wreck && _wrecks[c] != null && age < Hop)
                {
                    // Thrown up by its own blast, a turn in the air, down hard
                    float t = age / Hop;
                    Transform w = _wrecks[c].transform;
                    w.SetPositionAndRotation(_wreckPos[c] + Vector3.up * (1.5f * 4f * t * (1f - t)),
                        Quaternion.Euler(Mathf.Sin(t * Mathf.PI) * 14f, Mathf.Sin(t * Mathf.PI) * 18f, 0f) * _wreckRot[c]);
                    if (t > 0.97f) w.SetPositionAndRotation(_wreckPos[c], _wreckRot[c]);
                }
                if (stage == CarStage.Wreck && age > WreckFire + WreckSmoke)
                {
                    if (_wrecks[c] != null) _wrecks[c].transform.SetPositionAndRotation(_wreckPos[c], _wreckRot[c]);
                    _carsShown.RemoveAt(k);
                    continue;
                }
                if (!emit) continue;
                Prop p = _layout.props[_layout.CarProps[c]];
                Vector3 top = new Vector3((p.min.x + p.max.x) * 0.5f, p.max.y, (p.min.z + p.max.z) * 0.5f);
                if ((top - focus).sqrMagnitude > 75f * 75f) continue;
                bool fire = stage == CarStage.Burning || stage == CarStage.Wreck && age < WreckFire;
                if (fire && burning++ < 6)
                {
                    Vector3 at = top + new Vector3(Random.Range(-0.6f, 0.6f), -0.2f, Random.Range(-0.6f, 0.6f));
                    CartoonFx.Burst(at, Vector3.up, Random.Range(0.7f, 1.2f), Color.Lerp(new Color(1f, 0.55f, 0.1f), new Color(1f, 0.85f, 0.25f), Random.value), 0.35f);
                    if (Random.value < 0.45f)
                        CartoonFx.Puff(top + Vector3.up * 0.8f, Random.Range(0.8f, 1.3f), new Vector3(Random.Range(-0.3f, 0.3f), 2.2f, Random.Range(-0.3f, 0.3f)), 1.6f,
                            new Color(0.16f, 0.15f, 0.16f));
                }
                else if (Random.value < (stage == CarStage.Smoking ? 0.3f : 0.12f))
                    CartoonFx.Puff(top + Vector3.up * 0.2f, Random.Range(0.5f, 0.85f), new Vector3(Random.Range(-0.2f, 0.2f), 1.4f, Random.Range(-0.2f, 0.2f)), 1.4f,
                        stage == CarStage.Smoking ? new Color(0.72f, 0.72f, 0.74f) : new Color(0.35f, 0.34f, 0.35f));
            }
        }
    }
}
