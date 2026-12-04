using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>Guns (hitscan with lag compensation), fists, grenades, blasts, damage and knockouts.</summary>
    public sealed partial class MatchSim
    {
        private const float GrenadeGravity = 20f;
        private readonly List<int> _hitOrder = new List<int>(16);
        private readonly List<float> _hitDist = new List<float>(16);

        private void StepCombat(Fighter f, FighterInput input)
        {
            // Throw on the tick the player lets go (the client sends Throw once)
            if (f.Pressed(InputButtons.Throw) && f.grenades > 0 && !f.Reloading)
            {
                Throw(f, input.Target);
                return;
            }
            if (!input.Has(InputButtons.Fire) || Time < f.nextFireTime) return;

            GunKind kind = f.ActiveGun;
            GunStats gun = cfg.Gun(kind);
            if (gun == null)
            {
                float period = 1f / Mathf.Max(0.1f, cfg.punchesPerSecond);
                f.nextFireTime = Time + period;
                Punch(f, Phase != MatchPhase.Lobby);
                return;
            }
            if (f.Reloading || f.motion.Has(MotionFlags.Sprinting)) return;
            ref GunSlot slot = ref f.guns[f.activeSlot];
            if (slot.mag <= 0)
            {
                StartReload(f);
                return;
            }
            if (f.Healing) CancelHeal(f);
            // Holding the trigger keeps the gun's exact rate between ticks
            float shotPeriod = 1f / Mathf.Max(0.1f, gun.shotsPerSecond);
            f.nextFireTime = Time - f.nextFireTime < dt ? f.nextFireTime + shotPeriod : Time + shotPeriod;
            slot.mag--;
            f.protectedUntil = 0f;
            FireGun(f, gun);
        }

        private void FireGun(Fighter f, GunStats gun)
        {
            bool crouched = f.Crouched;
            Vector3 dir = FighterInput.YawToDirection(f.yaw);
            Vector3 muzzle = f.motion.position + Vector3.up * Fighter.ChestHeight(crouched) + dir * 0.55f;
            float speed01 = Mathf.Clamp01(new Vector2(f.motion.velocity.x, f.motion.velocity.z).magnitude / cfg.runSpeed);
            float spread = gun.spread + gun.moveSpread * speed01;
            if (crouched || f.input.Has(InputButtons.Aim)) spread *= cfg.steadySpread;
            float maxDist = gun.range * Mathf.Max(1f, cfg.bulletReach);
            int rewind = RewindTicks(f);
            // Flying bullets aim their height once, at whoever stands on the aim line (GDD: height is aimed for you)
            float slope = gun.bulletSpeed > 0f ? AimSlope(f, muzzle, dir, maxDist) : 0f;

            for (int p = 0; p < gun.pellets; p++)
            {
                // Triangular spread: most shots near the middle
                float yaw = f.yaw + (Rng.Value + Rng.Value - 1f) * spread;
                Vector3 d = FighterInput.YawToDirection(yaw);
                if (gun.bulletSpeed > 0f) SpawnBullet(f, gun, muzzle, d, slope, maxDist);
                else Shoot(f, gun, muzzle, d, maxDist, rewind);
            }
        }

        /// <summary>A bullet in flight, stepped every tick by <see cref="StepBullets"/> (authority only: clients draw theirs from the Shot events).</summary>
        public struct Bullet
        {
            public Fighter owner;
            public GunStats gun;
            public Vector3 position, direction;
            public float speed, travelled, wallDistance;
        }

        public readonly List<Bullet> Bullets = new List<Bullet>(128);

        /// <summary>
        /// Rise or fall per metre towards the first fighter on the aim line whose chest the muzzle can see, so bullets
        /// reach someone on a crate or a roof; 0 (flat) when nobody is there.
        /// </summary>
        private float AimSlope(Fighter shooter, Vector3 muzzle, Vector3 dir, float maxDist)
        {
            float best = maxDist, slope = 0f;
            foreach (Fighter t in Fighters)
            {
                if (t == shooter || !t.Damageable) continue;
                Vector3 rel = t.motion.position - muzzle;
                float along = rel.x * dir.x + rel.z * dir.z;
                if (along < 0.5f || along > best) continue;
                if (Mathf.Abs(rel.x * dir.z - rel.z * dir.x) > cfg.fighterRadius * 1.6f) continue;
                Vector3 chest = t.motion.position + Vector3.up * Fighter.ChestHeight(t.Crouched);
                if (!map.collision.LineClear(muzzle, chest, SolidFlags.Shots)) continue;
                best = along;
                float dy = chest.y - muzzle.y;
                slope = Mathf.Abs(dy) > 0.35f ? Mathf.Clamp(dy / along, -1.5f, 1.5f) : 0f;
            }
            return slope;
        }

        private void SpawnBullet(Fighter f, GunStats gun, Vector3 muzzle, Vector3 flatDir, float slope, float maxDist)
        {
            Vector3 d = (flatDir + Vector3.up * slope).normalized;
            float wall = map.collision.Raycast(muzzle, d, maxDist, SolidFlags.Shots, out RayHit hit) ? hit.distance : maxDist;
            Bullets.Add(new Bullet { owner = f, gun = gun, position = muzzle, direction = d, speed = gun.bulletSpeed, wallDistance = wall });
            Emit(new SimEvent
            {
                kind = SimEventKind.Shot, a = f.id, pos = muzzle, pos2 = muzzle + d * wall, item = (byte)gun.kind, flags = 2,
                value = Mathf.RoundToInt(gun.bulletSpeed * 10f)
            });
        }

        /// <summary>
        /// Moves every bullet one tick: the first fighter whose body the step crosses takes the hit (a hit near the
        /// middle of the body is a head shot) and a shove along the bullet; otherwise it stops at its wall.
        /// </summary>
        private void StepBullets()
        {
            float r = cfg.fighterRadius;
            for (int i = Bullets.Count - 1; i >= 0; i--)
            {
                Bullet b = Bullets[i];
                float step = Mathf.Min(b.speed * dt, b.wallDistance - b.travelled);
                Vector2 h = new Vector2(b.direction.x, b.direction.z);
                float h2 = Mathf.Max(1e-6f, h.sqrMagnitude);
                Fighter hitF = null;
                float hitAt = float.MaxValue, hitPerp = 0f;
                foreach (Fighter t in Fighters)
                {
                    if (t == b.owner || !t.Damageable) continue;
                    Vector2 c = new Vector2(t.motion.position.x - b.position.x, t.motion.position.z - b.position.z);
                    float s = Mathf.Clamp((c.x * h.x + c.y * h.y) / h2, 0f, step);
                    Vector2 closest = h * s - c;
                    float d2 = closest.sqrMagnitude;
                    if (d2 > r * r) continue;
                    float enter = Mathf.Max(0f, s - Mathf.Sqrt(r * r - d2) / Mathf.Sqrt(h2));
                    float y = b.position.y + b.direction.y * enter - t.motion.position.y;
                    if (y < -0.1f || y > Fighter.BodyHeight(t.Crouched) + 0.1f || enter >= hitAt) continue;
                    hitAt = enter;
                    hitF = t;
                    hitPerp = Mathf.Sqrt(d2);
                }
                if (hitF != null)
                {
                    Vector3 at = b.position + b.direction * hitAt;
                    float dist = b.travelled + hitAt;
                    GunStats gun = b.gun;
                    bool head = hitPerp < r * 0.3f;
                    float falloff = dist <= gun.range ? 1f : Mathf.Lerp(1f, 0.5f, (dist - gun.range) / gun.range);
                    Damage(hitF, b.owner, gun.damage * falloff * (head ? gun.headMultiplier : 1f), gun.kind, at, (byte)(head ? 1 : 0), false);
                    hitF.pendingKnock += new Vector3(b.direction.x, 0f, b.direction.z).normalized * gun.knockback;
                    Bullets.RemoveAt(i);
                    continue;
                }
                b.position += b.direction * step;
                b.travelled += step;
                if (b.travelled >= b.wallDistance - 1e-3f) Bullets.RemoveAt(i);
                else Bullets[i] = b;
            }
        }

        /// <summary>
        /// This tick's knockback: a shove, or past flingKnockback a launch (Smash style): no control until the feet
        /// are back on the ground, no stun after it (blasts still stun).
        /// </summary>
        private void ApplyKnockback(Fighter f)
        {
            Vector3 k = f.pendingKnock;
            f.pendingKnock = Vector3.zero;
            if (f.mode != FighterMode.Ground || k.sqrMagnitude < 1e-4f) return;
            float mag = k.magnitude;
            if (mag >= cfg.flingKnockback)
            {
                f.motion.velocity = k + Vector3.up * (2.5f + mag * 0.35f);
                f.motion.Set(MotionFlags.Grounded, false);
                f.motion.Set(MotionFlags.Flung, true);
                if (f.Healing) CancelHeal(f);
            }
            else f.motion.velocity += k;
        }

        /// <summary>Ticks to rewind the others by for this shooter (what they saw, at most lagCompensationMs).</summary>
        private int RewindTicks(Fighter shooter)
        {
            if (shooter.isBot) return 0;
            int behind = (ushort)((ushort)Tick - shooter.input.viewTick);
            int max = Mathf.Min(Fighter.HistoryLength - 1, Mathf.RoundToInt(cfg.lagCompensationMs / 1000f * tickRate));
            return Mathf.Clamp(behind, 0, max);
        }

        private Vector3 PositionAt(Fighter f, int rewind, out bool crouched)
        {
            if (rewind <= 0)
            {
                crouched = f.Crouched;
                return f.motion.position;
            }
            int slot = (int)((Tick - (uint)rewind) % Fighter.HistoryLength);
            crouched = f.historyCrouched[slot];
            return f.history[slot];
        }

        /// <summary>
        /// One hitscan ray. The aim line is flat (GDD: height is aimed for you): the first fighter it crosses whose chest
        /// the muzzle can see takes the hit; otherwise it ends at the first wall at muzzle height.
        /// </summary>
        private void Shoot(Fighter shooter, GunStats gun, Vector3 muzzle, Vector3 dir, float maxDist, int rewind)
        {
            float radius = cfg.fighterRadius;
            _hitOrder.Clear();
            _hitDist.Clear();
            for (int i = 0; i < Fighters.Count; i++)
            {
                Fighter t = Fighters[i];
                if (t == shooter || !t.Damageable) continue;
                Vector3 tp = PositionAt(t, rewind, out _);
                Vector3 rel = tp - muzzle;
                float along = rel.x * dir.x + rel.z * dir.z;
                if (along < 0f || along > maxDist + radius) continue;
                float perp = Mathf.Abs(rel.x * dir.z - rel.z * dir.x);
                if (perp > radius) continue;
                int at = 0;
                while (at < _hitDist.Count && _hitDist[at] < along) at++;
                _hitOrder.Insert(at, i);
                _hitDist.Insert(at, along);
            }

            map.collision.Raycast(muzzle, dir, maxDist, SolidFlags.Shots, out RayHit wall);
            Vector3 end = muzzle + dir * wall.distance;
            byte flags = 0;
            for (int k = 0; k < _hitOrder.Count; k++)
            {
                Fighter t = Fighters[_hitOrder[k]];
                Vector3 tp = PositionAt(t, rewind, out bool tc);
                Vector3 chest = tp + Vector3.up * Fighter.ChestHeight(tc);
                Vector3 toChest = chest - muzzle;
                float dist = toChest.magnitude;
                if (dist > maxDist) break;
                if (map.collision.Raycast(muzzle, toChest, dist, SolidFlags.Shots, out RayHit block))
                {
                    // Blocked on the way to this one: the bullet stops at the cover if that is nearer than the wall
                    if (block.distance < wall.distance) end = block.point;
                    break;
                }
                float perp = Mathf.Abs((tp.x - muzzle.x) * dir.z - (tp.z - muzzle.z) * dir.x);
                bool head = perp < radius * 0.3f;
                float falloff = dist <= gun.range ? 1f : Mathf.Lerp(1f, 0.5f, (dist - gun.range) / gun.range);
                float damage = gun.damage * falloff * (head ? gun.headMultiplier : 1f);
                end = chest;
                flags = 1;
                Damage(t, shooter, damage, gun.kind, chest, (byte)(head ? 1 : 0), false);
                break;
            }
            Emit(new SimEvent { kind = SimEventKind.Shot, a = shooter.id, pos = muzzle, pos2 = end, item = (byte)gun.kind, flags = flags });
        }

        /// <summary>Fists: a short swing in front. On the deck it only shoves (no damage there, GDD).</summary>
        private void Punch(Fighter f, bool hurts)
        {
            Vector3 dir = FighterInput.YawToDirection(f.yaw);
            Fighter best = null;
            float bestD = cfg.punchRange + cfg.fighterRadius;
            foreach (Fighter t in Fighters)
            {
                if (t == f || (t.mode != FighterMode.Ground && t.mode != FighterMode.Deck)) continue;
                Vector3 rel = t.motion.position - f.motion.position;
                if (Mathf.Abs(rel.y) > 1.2f) continue;
                rel.y = 0f;
                float d = rel.magnitude;
                if (d > bestD || (d > 0.01f && Vector3.Dot(rel / d, dir) < 0.5f)) continue;
                best = t;
                bestD = d;
            }
            Vector3 at = f.motion.position + dir * 0.8f + Vector3.up * 1.2f;
            Emit(new SimEvent { kind = SimEventKind.Punch, a = f.id, b = best != null ? best.id : NetId.None, pos = at });
            if (best == null) return;
            // A shove either way, so deck brawls are fun
            if (!best.motion.Has(MotionFlags.Flung))
            {
                best.motion.velocity += dir * 5f + Vector3.up * 2.5f;
                best.motion.Set(MotionFlags.Grounded, false);
                best.motion.Set(MotionFlags.Flung, true);
            }
            if (hurts) Damage(best, f, cfg.punchDamage, GunKind.None, at, 0, false);
        }

        private void Throw(Fighter f, Vector3 target)
        {
            if (f.Healing) CancelHeal(f);
            f.grenades--;
            f.protectedUntil = 0f;
            Vector3 start = f.motion.position + Vector3.up * 1.6f;
            Vector3 flat = target - f.motion.position;
            flat.y = 0f;
            if (flat.magnitude > cfg.throwRange) flat = flat.normalized * cfg.throwRange;
            Vector3 aim = f.motion.position + flat;
            aim.y = map.collision.GroundHeight(aim.x, aim.z, 0.2f, f.motion.position.y + 6f);
            float time = 0.45f + flat.magnitude / cfg.throwRange * 0.65f;
            Vector3 v = (aim - start) / time;
            v.y = (aim.y - start.y + 0.5f * GrenadeGravity * time * time) / time;
            Projectile p = new Projectile
            {
                id = NewId(),
                kind = ProjectileKind.Grenade,
                owner = f.id,
                position = start,
                velocity = v,
                explodeAt = Time + cfg.grenadeFuse
            };
            Projectiles.Add(p);
            Emit(new SimEvent { kind = SimEventKind.Thrown, a = f.id, b = p.id, pos = start, pos2 = aim });
        }

        private void StepProjectiles()
        {
            for (int i = Projectiles.Count - 1; i >= 0; i--)
            {
                Projectile p = Projectiles[i];
                if (Time >= p.explodeAt)
                {
                    Projectiles.RemoveAt(i);
                    Explode(p.position, cfg.grenadeRadius, cfg.grenadeDamage, FighterById(p.owner));
                    continue;
                }
                p.velocity.y -= GrenadeGravity * dt;
                Vector3 move = p.velocity * dt;
                float len = move.magnitude;
                if (len > 1e-5f && map.collision.Raycast(p.position, move, len + 0.1f, SolidFlags.Shots, out RayHit hit))
                {
                    // Bounce off walls and tops, losing most of the speed
                    p.position = hit.point + hit.normal * 0.12f;
                    p.velocity = Vector3.Reflect(p.velocity, hit.normal) * 0.45f;
                    continue;
                }
                p.position += move;
                float ground = map.collision.GroundHeight(p.position.x, p.position.z, 0.05f, p.position.y + 0.3f);
                if (p.position.y < ground + 0.1f)
                {
                    p.position.y = ground + 0.1f;
                    if (p.velocity.y < 0f) p.velocity.y = -p.velocity.y * 0.35f;
                    p.velocity.x *= 0.6f;
                    p.velocity.z *= 0.6f;
                    if (Mathf.Abs(p.velocity.y) < 0.6f) p.velocity.y = 0f;
                }
            }
        }

        /// <summary>A blast: damage falls off from the centre, blocked by cover; survivors are flung (GDD).</summary>
        public void Explode(Vector3 center, float radius, float maxDamage, Fighter owner)
        {
            Emit(new SimEvent { kind = SimEventKind.Explosion, a = owner != null ? owner.id : NetId.None, pos = center, value = Mathf.RoundToInt(radius * 10f) });
            Vector3 from = center + Vector3.up * 0.4f;
            foreach (Fighter t in Fighters)
            {
                if (!t.Damageable) continue;
                Vector3 chest = t.motion.position + Vector3.up * Fighter.ChestHeight(t.Crouched);
                float d = Vector3.Distance(from, chest);
                if (d > radius) continue;
                if (!map.collision.LineClear(from, chest, SolidFlags.Shots)) continue;
                float k = 1f - d / radius;
                Damage(t, owner, maxDamage * k, GunKind.None, chest, 4, false);
                if (!t.Alive) continue;
                Vector3 away = t.motion.position - center;
                away.y = 0f;
                away = away.sqrMagnitude > 0.01f ? away.normalized : FighterInput.YawToDirection(Rng.Range(0f, 360f));
                t.motion.velocity = away * (cfg.blastFling * k + 2f) + Vector3.up * (cfg.blastFling * 0.6f * k + 3f);
                t.motion.Set(MotionFlags.Grounded, false);
                t.motion.Set(MotionFlags.Flung, true);
                t.blasted = true;
                if (t.Healing) CancelHeal(t);
            }
        }

        /// <summary>
        /// The share of their damage bots deal to players (owner, 2026-12-02: less, rising a little over the match):
        /// from botDamageToPlayers.x at the launch to .y after botDamageRampSeconds.
        /// </summary>
        public float BotDamageToPlayers =>
            Mathf.Lerp(cfg.botDamageToPlayers.x, cfg.botDamageToPlayers.y, Mathf.Clamp01(SinceLaunch / Mathf.Max(1f, cfg.botDamageRampSeconds)));

        /// <summary>Applies damage (armour first unless <paramref name="ignoreArmour"/>); knocks out at 0 health.</summary>
        public void Damage(Fighter victim, Fighter attacker, float amount, GunKind gun, Vector3 at, byte flags, bool ignoreArmour)
        {
            // No damage on the deck, and none after the final whistle (the scores are in)
            if (!victim.Damageable || amount <= 0f || Phase == MatchPhase.Lobby || Phase == MatchPhase.Ended) return;
            if (Time < victim.protectedUntil && (flags & 8) == 0) return;
            if (attacker != null && attacker.isBot && !victim.isBot) amount *= BotDamageToPlayers;
            float rest = amount;
            if (!ignoreArmour && victim.armour > 0f)
            {
                float soak = Mathf.Min(victim.armour, rest);
                victim.armour -= soak;
                rest -= soak;
                flags |= 2;
            }
            victim.health = Mathf.Max(0f, victim.health - rest);
            victim.emote = 0;
            // Training: the practice enemy stays up on 1 health until the player has switched guns (MatchSim.Tutorial.cs)
            if (IsDummy(victim) && !TutorialSwitched) victim.health = Mathf.Max(1f, victim.health);
            if (attacker != null && attacker != victim) attacker.damageDealt += amount;
            Emit(new SimEvent
            {
                kind = SimEventKind.Hit, a = attacker != null ? attacker.id : NetId.None, b = victim.id,
                value = Mathf.CeilToInt(amount), pos = at, flags = flags, item = (byte)gun
            });
            if (victim.Healing) CancelHeal(victim);
            if (victim.health <= 0f) KnockOut(victim, attacker, gun);
        }

        private void KnockOut(Fighter victim, Fighter attacker, GunKind gun)
        {
            victim.mode = FighterMode.Out;
            victim.knockedOutBy = attacker != null ? attacker.id : NetId.None;
            if (Brawl)
            {
                // Back in a few seconds: no placement until the clock runs out
                victim.deaths++;
                victim.placement = 0;
                victim.respawnAt = Time + cfg.respawnSeconds;
            }
            else
            {
                victim.placement = AliveCount;
                AliveCount--;
            }
            victim.pendingKnock = Vector3.zero;
            victim.emote = 0;
            if (attacker != null && attacker != victim) attacker.knockouts++;
            victim.reloadEnd = 0f;
            victim.healEnd = 0f;
            Emit(new SimEvent { kind = SimEventKind.Knockout, a = victim.knockedOutBy, b = victim.id, item = (byte)gun, value = victim.placement, pos = victim.motion.position });
            DropEverything(victim);
        }
    }
}
