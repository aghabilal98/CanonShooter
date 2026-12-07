using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// What lies on the ground at the start of a match (GDD "Where loot comes from"): every loot spot rolls 0 to 2
    /// items from the match seed, better at named places. Pure function of the map and the seed, so a client makes
    /// the same pickups with the same ids and only changes travel as events.
    /// </summary>
    public static class LootSystem
    {
        /// <summary>Ids of the pickups made at the start; everything made later counts up from DynamicIdStart.</summary>
        public const uint InitialIdStart = 1000;
        public const uint DynamicIdStart = 100000;

        private struct Entry
        {
            public ItemType type;
            public float weight, weightPlace;
        }

        // Weights at an ordinary spot and at a named place
        private static readonly Entry[] Table =
        {
            new Entry { type = ItemType.Revolver, weight = 10f, weightPlace = 8f },
            new Entry { type = ItemType.Uzi, weight = 8f, weightPlace = 9f },
            new Entry { type = ItemType.Shotgun, weight = 7f, weightPlace = 9f },
            new Entry { type = ItemType.AK47, weight = 3f, weightPlace = 8f },
            // M3 (session 18): weights fall with rarity
            new Entry { type = ItemType.Tech9, weight = 8f, weightPlace = 7f },
            new Entry { type = ItemType.DesertEagle, weight = 4f, weightPlace = 6f },
            new Entry { type = ItemType.DoubleBarrel, weight = 4f, weightPlace = 6f },
            new Entry { type = ItemType.M16, weight = 3f, weightPlace = 7f },
            new Entry { type = ItemType.Dragunov, weight = 1f, weightPlace = 3f },
            new Entry { type = ItemType.Minigun, weight = 1f, weightPlace = 3f },
            new Entry { type = ItemType.M79, weight = 1f, weightPlace = 3f },
            // Session 19: the bazooka, the rarest, and three more throwables
            new Entry { type = ItemType.Bazooka, weight = 0.5f, weightPlace = 2f },
            new Entry { type = ItemType.Impulse, weight = 2.5f, weightPlace = 4f },
            new Entry { type = ItemType.FireBomb, weight = 3f, weightPlace = 4f },
            new Entry { type = ItemType.Flash, weight = 3f, weightPlace = 4f },
            new Entry { type = ItemType.AmmoLight, weight = 13f, weightPlace = 10f },
            new Entry { type = ItemType.AmmoHeavy, weight = 7f, weightPlace = 9f },
            new Entry { type = ItemType.AmmoShells, weight = 7f, weightPlace = 7f },
            new Entry { type = ItemType.AmmoExplosive, weight = 1.5f, weightPlace = 3f },
            new Entry { type = ItemType.Grenade, weight = 8f, weightPlace = 9f },
            new Entry { type = ItemType.Smoke, weight = 4f, weightPlace = 5f },
            new Entry { type = ItemType.Sticky, weight = 2f, weightPlace = 4f },
            new Entry { type = ItemType.Bandage, weight = 10f, weightPlace = 8f },
            new Entry { type = ItemType.Medkit, weight = 2f, weightPlace = 4f },
            new Entry { type = ItemType.VestLight, weight = 5f, weightPlace = 6f },
            new Entry { type = ItemType.VestMedium, weight = 1.5f, weightPlace = 4f },
        };

        public static List<Pickup> SpawnInitial(MapLayout map, ulong seed, CannonSettings cfg)
        {
            List<Pickup> result = new List<Pickup>(map.lootSpots.Count * 2);
            MatchRandom rng = new MatchRandom(seed ^ 0x1007B0071007B007UL);
            uint id = InitialIdStart;
            Vector3 odds = cfg.spotItemOdds;
            float total = Mathf.Max(0.0001f, odds.x + odds.y + odds.z);
            for (int s = 0; s < map.lootSpots.Count; s++)
            {
                LootSpot spot = map.lootSpots[s];
                float roll = rng.Value * total;
                int count = roll < odds.x ? 0 : roll < odds.x + odds.y ? 1 : 2;
                if (spot.tier > 0 && rng.Chance(0.6f)) count++;
                if (spot.tier > 1 && rng.Chance(0.5f)) count++;
                for (int k = 0; k < count; k++)
                {
                    ItemType type = Roll(ref rng, spot.tier > 0);
                    float a = rng.Range(0f, Mathf.PI * 2f), d = k == 0 ? 0f : 0.9f;
                    Vector3 p = spot.position + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                    result.Add(Make(new NetId(id++), type, p, cfg, ref rng, true));
                }
            }
            return result;
        }

        private static ItemType Roll(ref MatchRandom rng, bool place)
        {
            float sum = 0f;
            for (int i = 0; i < Table.Length; i++) sum += place ? Table[i].weightPlace : Table[i].weight;
            float r = rng.Value * sum;
            for (int i = 0; i < Table.Length; i++)
            {
                r -= place ? Table[i].weightPlace : Table[i].weight;
                if (r <= 0f) return Table[i].type;
            }
            return Table[Table.Length - 1].type;
        }

        /// <summary>A pickup with the usual amount for its kind (a full magazine for a gun).</summary>
        public static Pickup Make(NetId id, ItemType type, Vector3 position, CannonSettings cfg, ref MatchRandom rng, bool fresh)
        {
            int amount = 1;
            if (Items.IsGun(type))
            {
                GunStats g = cfg.Gun(Items.Gun(type));
                amount = g != null ? g.magazine : 1;
            }
            else
                switch (type)
                {
                    case ItemType.AmmoLight: amount = 30; break;
                    case ItemType.AmmoHeavy: amount = 30; break;
                    case ItemType.AmmoShells: amount = 8; break;
                    case ItemType.AmmoExplosive: amount = 4; break;
                    case ItemType.Grenade: amount = rng.Range(1, 3); break;
                    case ItemType.Smoke: amount = rng.Range(1, 3); break;
                    case ItemType.Sticky: amount = 1; break;
                    case ItemType.Impulse:
                    case ItemType.FireBomb:
                    case ItemType.Flash: amount = rng.Range(1, 3); break;
                    case ItemType.Bandage: amount = rng.Range(2, 4); break;
                }
            return new Pickup { id = id, type = type, amount = amount, position = position, fresh = fresh };
        }
    }
}
