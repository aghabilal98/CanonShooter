using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>Weapon slots, reloads, heals, armour and pickups (GDD "Weapons, throwables and items").</summary>
    public sealed partial class MatchSim
    {
        private readonly List<uint> _nearby = new List<uint>(8);

        private void StepItems(Fighter f, FighterInput input)
        {
            // Switching guns cancels a reload
            int want = Mathf.Clamp(input.slot, 0, Fighter.Slots - 1);
            if (want != f.activeSlot)
            {
                f.activeSlot = want;
                NoteSwitch(f);
                f.reloadEnd = 0f;
                f.nextFireTime = Mathf.Max(f.nextFireTime, Time + 0.25f);
            }

            if (f.Reloading && Time >= f.reloadEnd) FinishReload(f);
            if (f.Pressed(InputButtons.Reload)) StartReload(f);

            if (f.Healing && Time >= f.healEnd) FinishHeal(f);
            if (f.Pressed(InputButtons.Heal) && !f.Healing) StartHeal(f);

            AutoPickups(f, f.Pressed(InputButtons.Use));
        }

        public void StartReload(Fighter f)
        {
            GunStats gun = cfg.Gun(f.ActiveGun);
            if (gun == null || f.Reloading) return;
            ref GunSlot slot = ref f.guns[f.activeSlot];
            if (slot.mag >= gun.magazine || f.ammo[(int)gun.ammo] <= 0) return;
            if (f.Healing) CancelHeal(f);
            f.reloadStart = Time;
            f.reloadEnd = Time + gun.reloadSeconds;
            Emit(new SimEvent { kind = SimEventKind.Reload, a = f.id, item = (byte)gun.kind });
        }

        private void FinishReload(Fighter f)
        {
            f.reloadEnd = 0f;
            GunStats gun = cfg.Gun(f.ActiveGun);
            if (gun == null) return;
            ref GunSlot slot = ref f.guns[f.activeSlot];
            int take = Mathf.Min(gun.magazine - slot.mag, f.ammo[(int)gun.ammo]);
            slot.mag += take;
            f.ammo[(int)gun.ammo] -= take;
        }

        private void StartHeal(Fighter f)
        {
            // A medkit when badly hurt, bandages otherwise (they only heal up to 75)
            int kind = 0;
            if (f.medkits > 0 && (f.health < cfg.maxHealth * 0.5f || (f.bandages == 0 && f.health < cfg.maxHealth))) kind = 2;
            else if (f.bandages > 0 && f.health < cfg.bandageCap) kind = 1;
            else if (f.medkits > 0 && f.health < cfg.maxHealth) kind = 2;
            if (kind == 0) return;
            f.reloadEnd = 0f;
            f.healKind = kind;
            f.healStart = Time;
            f.healEnd = Time + (kind == 2 ? cfg.medkitSeconds : cfg.bandageSeconds);
        }

        private void FinishHeal(Fighter f)
        {
            if (f.healKind == 2 && f.medkits > 0)
            {
                f.medkits--;
                f.health = cfg.maxHealth;
            }
            else if (f.healKind == 1 && f.bandages > 0)
            {
                f.bandages--;
                f.health = Mathf.Max(f.health, Mathf.Min(cfg.bandageCap, f.health + cfg.bandageHeal));
            }
            Emit(new SimEvent { kind = SimEventKind.Healed, a = f.id, value = f.healKind });
            f.healEnd = 0f;
            f.healKind = 0;
        }

        public void CancelHeal(Fighter f)
        {
            f.healEnd = 0f;
            f.healKind = 0;
        }

        /// <summary>
        /// Ammo, heals, throwables and armour are picked up by walking over them; a gun goes into an empty slot by
        /// itself, but swapping a gun in hand needs Use, so nobody swaps by accident (GDD). A throwable of another
        /// kind than the one carried is the same: Use swaps the stacks (M3).
        /// </summary>
        private void AutoPickups(Fighter f, bool use)
        {
            Vector3 p = f.motion.position;
            float r2 = cfg.pickupRange * cfg.pickupRange;
            _nearby.Clear();
            uint nearestGun = 0;
            float nearestGunD = float.MaxValue;
            foreach (KeyValuePair<uint, Pickup> kv in Pickups)
            {
                Pickup k = kv.Value;
                float dx = k.position.x - p.x, dz = k.position.z - p.z, dy = k.position.y - p.y;
                float d2 = dx * dx + dz * dz;
                if (d2 > r2 || Mathf.Abs(dy) > 1.5f) continue;
                if (Items.IsGun(k.type))
                {
                    if (d2 < nearestGunD) { nearestGunD = d2; nearestGun = kv.Key; }
                }
                else _nearby.Add(kv.Key);
            }
            uint otherThrowable = 0;
            for (int i = 0; i < _nearby.Count; i++)
            {
                Pickup k = Pickups[_nearby[i]];
                if (Items.IsThrowable(k.type) && f.throwables > 0 && Items.Throwable(k.type) != f.throwableKind) otherThrowable = k.id.Value;
                else TryTake(f, k);
            }
            if (nearestGun == 0)
            {
                if (use && otherThrowable != 0) TakeThrowable(f, Pickups[otherThrowable]);
                return;
            }
            Pickup gunPickup = Pickups[nearestGun];
            if (f.FreeSlot() >= 0) TakeGun(f, gunPickup, f.FreeSlot());
            else if (use && f.ActiveGun != Items.Gun(gunPickup.type)) TakeGun(f, gunPickup, f.activeSlot);
        }

        /// <summary>The gun nearest a fighter within reach, for the HUD's context button (PICK UP AK-47).</summary>
        public static bool NearestGun(Dictionary<uint, Pickup> pickups, Vector3 p, float range, out Pickup best)
        {
            best = default;
            float bestD = range * range;
            bool found = false;
            foreach (Pickup k in pickups.Values)
            {
                if (!Items.IsGun(k.type) || Mathf.Abs(k.position.y - p.y) > 1.5f) continue;
                float dx = k.position.x - p.x, dz = k.position.z - p.z, d2 = dx * dx + dz * dz;
                if (d2 > bestD) continue;
                bestD = d2;
                best = k;
                found = true;
            }
            return found;
        }

        private void TryTake(Fighter f, Pickup k)
        {
            switch (k.type)
            {
                case ItemType.AmmoLight: f.ammo[(int)AmmoKind.Light] += k.amount; break;
                case ItemType.AmmoHeavy: f.ammo[(int)AmmoKind.Heavy] += k.amount; break;
                case ItemType.AmmoShells: f.ammo[(int)AmmoKind.Shells] += k.amount; break;
                case ItemType.AmmoExplosive: f.ammo[(int)AmmoKind.Explosive] += k.amount; break;
                case ItemType.Grenade:
                case ItemType.Smoke:
                case ItemType.Sticky:
                case ItemType.Impulse:
                case ItemType.FireBomb:
                case ItemType.Flash:
                {
                    ThrowableKind kind = Items.Throwable(k.type);
                    if (f.throwables > 0 && kind != f.throwableKind) return;
                    ThrowableStats th = cfg.Throwable(kind);
                    int room = (th != null ? th.maxCarry : 6) - f.throwables;
                    if (room <= 0) return;
                    int take = Mathf.Min(room, k.amount);
                    f.throwableKind = kind;
                    f.throwables += take;
                    if (take < k.amount)
                    {
                        k.amount -= take;
                        Pickups[k.id.Value] = k;
                        return;
                    }
                    break;
                }
                case ItemType.Bandage: f.bandages += k.amount; break;
                case ItemType.Medkit: f.medkits += k.amount; break;
                case ItemType.VestLight:
                case ItemType.VestMedium:
                {
                    float give = k.type == ItemType.VestLight ? cfg.lightVest : cfg.mediumVest;
                    if (f.armour >= Mathf.Min(cfg.maxArmour, give)) return;
                    f.armour = Mathf.Min(cfg.maxArmour, Mathf.Max(f.armour, give));
                    Emit(new SimEvent { kind = SimEventKind.Healed, a = f.id, value = 3 });
                    break;
                }
                default: return;
            }
            RemovePickup(k.id, f.id);
        }

        private void TakeGun(Fighter f, Pickup k, int slotIndex)
        {
            ref GunSlot slot = ref f.guns[slotIndex];
            if (slot.kind != GunKind.None) DropGun(f, slotIndex, f.motion.position + FighterInput.YawToDirection(f.yaw + 150f) * 0.8f);
            slot.kind = Items.Gun(k.type);
            slot.mag = k.amount;
            GunStats gun = cfg.Gun(slot.kind);
            if (k.fresh && gun != null) f.ammo[(int)gun.ammo] += gun.magazine;
            if (slotIndex == f.activeSlot) f.reloadEnd = 0f;
            RemovePickup(k.id, f.id);
        }

        /// <summary>Use over a throwable of another kind: the carried stack goes down behind, the new one is taken.</summary>
        private void TakeThrowable(Fighter f, Pickup k)
        {
            if (f.throwables > 0)
                AddPickup(new Pickup { id = NewId(), type = Items.FromThrowable(f.throwableKind), amount = f.throwables, position = f.motion.position + FighterInput.YawToDirection(f.yaw + 150f) * 0.8f });
            f.throwables = 0;
            TryTake(f, k);
        }

        private void DropGun(Fighter f, int slotIndex, Vector3 at)
        {
            GunSlot slot = f.guns[slotIndex];
            if (slot.kind == GunKind.None) return;
            AddPickup(new Pickup { id = NewId(), type = Items.FromGun(slot.kind), amount = slot.mag, position = at });
            f.guns[slotIndex] = default;
        }

        /// <summary>A knocked-out fighter bursts open like a piñata: everything they carried, in a ring (GDD).</summary>
        private void DropEverything(Fighter f)
        {
            int n = 0;
            Vector3 c = f.motion.position;
            c.y = map.collision.GroundHeight(c.x, c.z, 0.3f, c.y + 0.5f);
            Vector3 Next()
            {
                float a = n * 2.39996f + Rng.Range(-0.2f, 0.2f);
                float d = 0.9f + 0.35f * n;
                n++;
                Vector3 p = c + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                p.y = map.collision.GroundHeight(p.x, p.z, 0.2f, c.y + 0.5f);
                return p;
            }
            for (int s = 0; s < Fighter.Slots; s++) DropGun(f, s, Next());
            for (int a = 0; a < f.ammo.Length; a++)
                if (f.ammo[a] > 0)
                {
                    AddPickup(new Pickup { id = NewId(), type = Items.AmmoItem((AmmoKind)a), amount = f.ammo[a], position = Next() });
                    f.ammo[a] = 0;
                }
            if (f.throwables > 0) AddPickup(new Pickup { id = NewId(), type = Items.FromThrowable(f.throwableKind), amount = f.throwables, position = Next() });
            if (f.bandages > 0) AddPickup(new Pickup { id = NewId(), type = ItemType.Bandage, amount = f.bandages, position = Next() });
            if (f.medkits > 0) AddPickup(new Pickup { id = NewId(), type = ItemType.Medkit, amount = f.medkits, position = Next() });
            f.throwables = f.bandages = f.medkits = 0;
        }

        public void AddPickup(Pickup p)
        {
            Pickups[p.id.Value] = p;
            Emit(new SimEvent { kind = SimEventKind.PickupAdded, a = p.id, item = (byte)p.type, value = p.amount, pos = p.position });
        }

        public void RemovePickup(NetId id, NetId by)
        {
            if (!Pickups.Remove(id.Value)) return;
            Emit(new SimEvent { kind = SimEventKind.PickupRemoved, a = id, b = by });
        }
    }
}
