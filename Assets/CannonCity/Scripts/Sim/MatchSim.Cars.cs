using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Breakable cars (session 19, owner: "instead of making cars driveables, lets just make them destroyable"): every
    /// parked car and truck takes damage from the bullets that stop at it and from blasts, smokes, catches fire, and
    /// blows up (by itself a few seconds after it caught fire, or at once at 0 health), hurting and flinging whoever is
    /// near and setting off the cars beside it. The wreck stays as cover: its solid never changes, so movement,
    /// prediction, the bots' paths and sight lines are the same before and after. Only the stage changes travel (Car
    /// events); health stays on the authority.
    /// </summary>
    public sealed partial class MatchSim
    {
        public sealed class CarState
        {
            /// <summary>The car's prop and its solid in the map.</summary>
            public int prop, solid;
            public Vector3 min, max;
            public float health, maxHealth;
            public CarStage stage;
            /// <summary>When it blows up (0: not set off yet).</summary>
            public float blowAt;
            /// <summary>Who damaged it last: credited with what its blast knocks out.</summary>
            public Fighter lastHit;

            public Vector3 Center => (min + max) * 0.5f;
        }

        /// <summary>The breakable cars, in <see cref="MapLayout.CarProps"/> order (empty when cars do not break).</summary>
        public readonly List<CarState> Cars = new List<CarState>();
        private readonly Dictionary<int, int> _carOfSolid = new Dictionary<int, int>();

        /// <summary>The crates and barriers (session 19), in <see cref="MapLayout.BreakableProps"/> order: health left, and broken.</summary>
        private float[] _propHealth;
        private bool[] _propBroken;
        private readonly Dictionary<int, int> _breakOfSolid = new Dictionary<int, int>();

        /// <summary>Whether breakable <paramref name="b"/> is broken this match.</summary>
        public bool Broken(int b) => _propBroken != null && b >= 0 && b < _propBroken.Length && _propBroken[b];

        private void SetUpBreakables()
        {
            map.collision.ResetOff();
            _breakOfSolid.Clear();
            List<int> props = map.BreakableProps;
            _propHealth = new float[props.Count];
            _propBroken = new bool[props.Count];
            if (!cfg.propsBreak) return;
            for (int i = 0; i < props.Count; i++)
            {
                _breakOfSolid[map.PropSolid(props[i])] = i;
                _propHealth[i] = map.props[props[i]].kind == PropKind.Barrier ? cfg.barrierHealth : cfg.crateHealth;
            }
        }

        private void DamageProp(int b, float amount, Fighter by)
        {
            if (_propBroken[b] || amount <= 0f || Phase == MatchPhase.Lobby || Phase == MatchPhase.Ended) return;
            _propHealth[b] -= amount;
            if (_propHealth[b] <= 0f) BreakProp(b, by);
        }

        /// <summary>
        /// A crate or barrier gone: its solid off for everyone, whatever was stacked on it broken with it, and the
        /// pickups lying on it dropped to what is underneath.
        /// </summary>
        private void BreakProp(int b, Fighter by)
        {
            if (_propBroken[b]) return;
            _propBroken[b] = true;
            int prop = map.BreakableProps[b];
            int solid = map.PropSolid(prop);
            Solid box = map.collision[solid];
            map.collision.SetOff(solid, true);
            Emit(new SimEvent
            {
                kind = SimEventKind.Broke, a = by != null ? by.id : NetId.None, pos = (box.min + box.max) * 0.5f, value = b,
                item = (byte)map.props[prop].kind
            });
            List<int> props = map.BreakableProps;
            for (int o = 0; o < props.Count; o++)
            {
                if (_propBroken[o]) continue;
                Solid up = map.collision[map.PropSolid(props[o])];
                if (up.min.y < box.max.y - 0.05f || up.min.y > box.max.y + 0.05f) continue;
                if (up.max.x <= box.min.x || up.min.x >= box.max.x || up.max.z <= box.min.z || up.min.z >= box.max.z) continue;
                BreakProp(o, by);
            }
            List<Pickup> fall = null;
            foreach (Pickup p in Pickups.Values)
            {
                if (p.position.y < box.max.y - 0.2f || p.position.x < box.min.x - 0.1f || p.position.x > box.max.x + 0.1f ||
                    p.position.z < box.min.z - 0.1f || p.position.z > box.max.z + 0.1f) continue;
                (fall ?? (fall = new List<Pickup>())).Add(p);
            }
            if (fall == null) return;
            foreach (Pickup p in fall)
            {
                RemovePickup(p.id, NetId.None);
                Pickup down = p;
                down.id = NewId();
                down.position.y = map.collision.GroundHeight(p.position.x, p.position.z, 0.2f, p.position.y);
                AddPickup(down);
            }
        }

        private void SetUpCars()
        {
            Cars.Clear();
            _carOfSolid.Clear();
            if (!cfg.carsBreak) return;
            List<int> props = map.CarProps;
            for (int i = 0; i < props.Count; i++)
            {
                int s = map.PropSolid(props[i]);
                Solid box = map.collision[s];
                Vector3 size = box.max - box.min;
                float hp = cfg.carHealth * (Mathf.Max(size.x, size.z) > 6f ? cfg.truckHealthScale : 1f);
                _carOfSolid[s] = i;
                Cars.Add(new CarState { prop = props[i], solid = s, min = box.min, max = box.max, health = hp, maxHealth = hp });
            }
        }

        /// <summary>The car whose solid this is, or -1.</summary>
        public int CarOfSolid(int solid) => solid >= 0 && _carOfSolid.TryGetValue(solid, out int c) ? c : -1;

        /// <summary>A shot that stopped at solid <paramref name="solid"/>: a car, crate or barrier there takes its damage.</summary>
        private void ShotSolid(int solid, float damage, Fighter by)
        {
            int c = CarOfSolid(solid);
            if (c >= 0) DamageCar(c, damage, by);
            else if (solid >= 0 && _breakOfSolid.TryGetValue(solid, out int b)) DamageProp(b, damage, by);
        }

        private void DamageCar(int c, float amount, Fighter by)
        {
            CarState car = Cars[c];
            // Nothing breaks on the deck or after the whistle, like fighters
            if (car.stage == CarStage.Wreck || amount <= 0f || Phase == MatchPhase.Lobby || Phase == MatchPhase.Ended) return;
            if (by != null) car.lastHit = by;
            car.health -= amount;
            float share = car.health / Mathf.Max(1f, car.maxHealth);
            CarStage stage = share <= cfg.carBurnShare ? CarStage.Burning : share <= cfg.carSmokeShare ? CarStage.Smoking : CarStage.Whole;
            if (stage == CarStage.Burning && car.blowAt <= 0f) car.blowAt = Time + Mathf.Max(0.1f, cfg.carBurnSeconds);
            // Finished off: up in a moment (a short random wait, so a row of cars goes off one after another)
            if (car.health <= 0f) car.blowAt = Mathf.Min(car.blowAt, Time + Rng.Range(cfg.carChainDelay.x, Mathf.Max(cfg.carChainDelay.x, cfg.carChainDelay.y)));
            if (stage > car.stage) SetCarStage(c, stage);
        }

        private void SetCarStage(int c, CarStage stage)
        {
            CarState car = Cars[c];
            car.stage = stage;
            Emit(new SimEvent
            {
                kind = SimEventKind.Car, a = car.lastHit != null ? car.lastHit.id : NetId.None, pos = car.Center,
                value = c, item = (byte)stage
            });
        }

        /// <summary>Burning cars whose time is up blow up (their blasts may set off the next ones, a tick or two later).</summary>
        private void StepCars()
        {
            for (int c = 0; c < Cars.Count; c++)
            {
                CarState car = Cars[c];
                if (car.stage == CarStage.Wreck || car.blowAt <= 0f || Time < car.blowAt) continue;
                car.blowAt = 0f;
                car.health = 0f;
                SetCarStage(c, CarStage.Wreck);
                Vector3 at = car.Center;
                at.y = car.min.y + (car.max.y - car.min.y) * 0.6f;
                Explode(at, cfg.carBlastRadius, cfg.carBlastDamage, car.lastHit, GunKind.None, car.solid);
            }
        }

        /// <summary>
        /// A blast's share for the cars round it: falling off from the middle to the nearest point of each car, blocked
        /// by anything else in between (<paramref name="own"/>: the car that blew up, which shields nothing).
        /// </summary>
        private void BlastCars(Vector3 from, float radius, float maxDamage, Fighter owner, int own)
        {
            for (int c = 0; c < Cars.Count; c++)
            {
                CarState car = Cars[c];
                if (car.stage == CarStage.Wreck || car.solid == own) continue;
                Vector3 near = new Vector3(Mathf.Clamp(from.x, car.min.x, car.max.x), Mathf.Clamp(from.y, car.min.y, car.max.y), Mathf.Clamp(from.z, car.min.z, car.max.z));
                Vector3 to = near - from;
                float d = to.magnitude;
                if (d > radius) continue;
                if (d > 0.05f && map.collision.Raycast(from, to, d + 0.05f, SolidFlags.Shots, out RayHit hit) && hit.solid != car.solid && hit.solid != own &&
                    hit.distance < d - 0.05f) continue;
                DamageCar(c, maxDamage * (1f - d / radius) * cfg.blastsOnCars, owner);
            }
            // Crates and barriers in reach go too (session 19), nearest point first, as for cars
            if (_propBroken == null || !cfg.propsBreak) return;
            List<int> props = map.BreakableProps;
            for (int b = 0; b < props.Count; b++)
            {
                if (_propBroken[b]) continue;
                int s = map.PropSolid(props[b]);
                Solid box = map.collision[s];
                Vector3 near = new Vector3(Mathf.Clamp(from.x, box.min.x, box.max.x), Mathf.Clamp(from.y, box.min.y, box.max.y), Mathf.Clamp(from.z, box.min.z, box.max.z));
                Vector3 to = near - from;
                float d = to.magnitude;
                if (d > radius) continue;
                if (d > 0.05f && map.collision.Raycast(from, to, d + 0.05f, SolidFlags.Shots, out RayHit hit) && hit.solid != s && hit.solid != own &&
                    hit.distance < d - 0.05f) continue;
                DamageProp(b, maxDamage * (1f - d / radius) * cfg.blastsOnCars, owner);
            }
        }
    }
}
