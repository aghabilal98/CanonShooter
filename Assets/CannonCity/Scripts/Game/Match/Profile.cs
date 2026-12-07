using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CannonCity
{
    /// <summary>What one match gave the own fighter, gathered by <see cref="MatchRunner"/> from the events (M4).</summary>
    public struct MatchStats
    {
        public int knockouts, damage, placement, pickups, explosiveKnockouts, headShotKnockouts, carsWrecked;
        public bool won;
        public float boardMetres;
    }

    /// <summary>What <see cref="Profile.Finish"/> paid for a match: XP, levels gained and their coins, missions done.</summary>
    public sealed class MatchReward
    {
        public int xp, levelBefore, levelAfter, levelCoins, missionCoins;
        public readonly List<string> missionsDone = new List<string>();
    }

    /// <summary>
    /// The player's progress (M4, the GDD's meta), kept on this device beside <see cref="Coins"/>: XP and the level it
    /// makes, the daily missions (a set from the settings' pool picked by the UTC date, their progress, paid in coins
    /// and XP as each is done), and the locker's outfits (owned, bought with coins once their level is reached, and the
    /// one worn). Only presentation reads it in a match (the own fighter's colours); online, outfits will need to
    /// travel in the hello (M2).
    /// </summary>
    public static class Profile
    {
        private const string XpKey = "CannonCity_XP", OwnedKey = "CannonCity_Outfits", WornKey = "CannonCity_Worn";
        private const string DayKey = "CannonCity_MissionDay", MissionsKey = "CannonCity_Missions";

        public sealed class Mission
        {
            public int index;
            public int progress;
            public bool done;
            public MissionStats Stats => CannonSettings.Current.missions != null && index >= 0 && index < CannonSettings.Current.missions.Length
                ? CannonSettings.Current.missions[index] : null;
            public string Title => Stats != null ? string.Format(Stats.title, Stats.target) : "";
        }

        private static int _xp = -1;
        private static int _day = -1;
        private static readonly List<Mission> _missions = new List<Mission>();

        // ---------------------------------------------------------------- XP and levels

        public static int Xp
        {
            get
            {
                if (_xp < 0) _xp = Mathf.Max(0, PlayerPrefs.GetInt(XpKey, 0));
                return _xp;
            }
        }

        /// <summary>XP from level <paramref name="level"/> to the next.</summary>
        public static int XpToNext(int level)
        {
            CannonSettings cfg = CannonSettings.Current;
            return Mathf.RoundToInt(cfg.levelXp * Mathf.Pow(cfg.levelXpGrowth, Mathf.Max(0, level - 1)));
        }

        /// <summary>The level <paramref name="xp"/> reaches, and how far into it.</summary>
        public static int LevelOf(int xp, out int into, out int need)
        {
            int max = CannonSettings.Current.maxLevel, level = 1;
            into = xp;
            need = XpToNext(1);
            while (level < max && into >= need)
            {
                into -= need;
                level++;
                need = XpToNext(level);
            }
            return level;
        }

        public static int Level => LevelOf(Xp, out _, out _);

        /// <summary>How far through the current level (0..1), for the home screen's bar.</summary>
        public static float LevelProgress
        {
            get
            {
                int level = LevelOf(Xp, out int into, out int need);
                return level >= CannonSettings.Current.maxLevel ? 1f : Mathf.Clamp01((float)into / Mathf.Max(1, need));
            }
        }

        private static void AddXp(int amount)
        {
            if (amount <= 0) return;
            _xp = Xp + amount;
            PlayerPrefs.SetInt(XpKey, _xp);
        }

        /// <summary>XP a match pays: for playing, per knockout, a win or top-five place, and the damage dealt.</summary>
        public static int MatchXp(in MatchStats s, CannonSettings cfg) =>
            cfg.xpPerMatch + Mathf.Max(0, s.knockouts) * cfg.xpPerKnockout + (s.won ? cfg.xpWin : s.placement > 0 && s.placement <= 5 ? cfg.xpTopFive : 0) +
            Mathf.RoundToInt(Mathf.Max(0, s.damage) * cfg.xpPerDamage);

        // ---------------------------------------------------------------- daily missions

        /// <summary>Today's missions (UTC), picked from the pool by the date, with their progress.</summary>
        public static IReadOnlyList<Mission> Missions
        {
            get
            {
                LoadMissions();
                return _missions;
            }
        }

        private static int Today => (int)(DateTime.UtcNow.Date - new DateTime(2026, 1, 1)).TotalDays;

        private static void LoadMissions()
        {
            int today = Today;
            if (_day == today && _missions.Count > 0) return;
            _day = today;
            _missions.Clear();
            MissionStats[] pool = CannonSettings.Current.missions;
            if (pool == null || pool.Length == 0) return;
            bool stored = PlayerPrefs.GetInt(DayKey, -1) == today;
            if (stored)
            {
                foreach (string part in PlayerPrefs.GetString(MissionsKey, "").Split(','))
                {
                    string[] f = part.Split(':');
                    if (f.Length == 3 && int.TryParse(f[0], out int i) && int.TryParse(f[1], out int p) && i >= 0 && i < pool.Length)
                        _missions.Add(new Mission { index = i, progress = p, done = f[2] == "1" });
                }
            }
            if (_missions.Count > 0) return;
            // A new day: a fresh set, the same on every visit today
            System.Random rng = new System.Random(today * 7919 + 17);
            List<int> order = new List<int>();
            for (int i = 0; i < pool.Length; i++) order.Add(i);
            int n = Mathf.Min(CannonSettings.Current.dailyMissions, pool.Length);
            for (int k = 0; k < n; k++)
            {
                int pick = rng.Next(order.Count);
                _missions.Add(new Mission { index = order[pick] });
                order.RemoveAt(pick);
            }
            SaveMissions();
        }

        private static void SaveMissions()
        {
            StringBuilder sb = new StringBuilder();
            foreach (Mission m in _missions)
            {
                if (sb.Length > 0) sb.Append(',');
                sb.Append(m.index).Append(':').Append(m.progress).Append(':').Append(m.done ? '1' : '0');
            }
            PlayerPrefs.SetInt(DayKey, _day);
            PlayerPrefs.SetString(MissionsKey, sb.ToString());
        }

        private static int Count(MissionKind kind, in MatchStats s)
        {
            switch (kind)
            {
                case MissionKind.Knockouts: return s.knockouts;
                case MissionKind.Wins: return s.won ? 1 : 0;
                case MissionKind.TopFive: return s.won || (s.placement > 0 && s.placement <= 5) ? 1 : 0;
                case MissionKind.Matches: return 1;
                case MissionKind.Damage: return s.damage;
                case MissionKind.Pickups: return s.pickups;
                case MissionKind.ExplosiveKnockouts: return s.explosiveKnockouts;
                case MissionKind.HeadShotKnockouts: return s.headShotKnockouts;
                case MissionKind.CarsWrecked: return s.carsWrecked;
                case MissionKind.BoardMetres: return Mathf.FloorToInt(s.boardMetres);
                default: return 0;
            }
        }

        // ---------------------------------------------------------------- a finished match

        /// <summary>
        /// Pays a finished match into the profile: its XP, coins for each level gained, and each daily mission's progress
        /// (a mission done pays its coins and XP at once). Coins for the match itself stay with <see cref="Coins.Pay"/>.
        /// </summary>
        public static MatchReward Finish(in MatchStats stats)
        {
            CannonSettings cfg = CannonSettings.Current;
            MatchReward r = new MatchReward { levelBefore = Level };
            r.xp = MatchXp(stats, cfg);
            foreach (Mission m in Missions)
            {
                MissionStats ms = m.Stats;
                if (m.done || ms == null) continue;
                m.progress = Mathf.Min(ms.target, m.progress + Count(ms.kind, stats));
                if (m.progress < ms.target) continue;
                m.done = true;
                r.missionsDone.Add(m.Title);
                r.missionCoins += ms.coins;
                r.xp += ms.xp;
            }
            SaveMissions();
            AddXp(r.xp);
            r.levelAfter = Level;
            for (int l = r.levelBefore + 1; l <= r.levelAfter; l++) r.levelCoins += cfg.coinsPerLevel * Mathf.Max(1, l / 10 + 1);
            Coins.Add(r.levelCoins + r.missionCoins);
            PlayerPrefs.Save();
            return r;
        }

        // ---------------------------------------------------------------- the locker

        private static int OwnedMask => PlayerPrefs.GetInt(OwnedKey, 1) | 1;

        public static bool Owns(int outfit) => outfit == 0 || (outfit > 0 && outfit < 31 && (OwnedMask & (1 << outfit)) != 0);

        /// <summary>The outfit worn (0: Kadeo's own colours).</summary>
        public static int Worn
        {
            get
            {
                int w = PlayerPrefs.GetInt(WornKey, 0);
                OutfitStats[] all = CannonSettings.Current.outfits;
                return all != null && w > 0 && w < all.Length && Owns(w) ? w : 0;
            }
        }

        /// <summary>Wears an owned outfit; false when it is not owned.</summary>
        public static bool Wear(int outfit)
        {
            if (!Owns(outfit)) return false;
            PlayerPrefs.SetInt(WornKey, outfit);
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>Why an outfit cannot be bought now ("" when it can): its level, or the coins.</summary>
        public static string CannotBuy(int outfit)
        {
            OutfitStats[] all = CannonSettings.Current.outfits;
            if (all == null || outfit <= 0 || outfit >= all.Length || outfit >= 31) return "NOT FOR SALE";
            if (Owns(outfit)) return "OWNED";
            if (Level < all[outfit].level) return "LEVEL " + all[outfit].level;
            if (Coins.Total < all[outfit].price) return "NEED " + all[outfit].price;
            return "";
        }

        /// <summary>Buys an outfit with coins (and wears it); false when <see cref="CannotBuy"/> says why not.</summary>
        public static bool Buy(int outfit)
        {
            if (CannotBuy(outfit).Length > 0) return false;
            if (!Coins.Spend(CannonSettings.Current.outfits[outfit].price)) return false;
            PlayerPrefs.SetInt(OwnedKey, OwnedMask | (1 << outfit));
            Wear(outfit);
            return true;
        }

        /// <summary>The worn outfit as a fighter look for Kadeo's regions, or false for his own colours.</summary>
        public static bool WornLook(out Outfits.Look look)
        {
            look = default;
            int w = Worn;
            OutfitStats[] all = CannonSettings.Current.outfits;
            if (w <= 0 || all == null || w >= all.Length) return false;
            OutfitStats o = all[w];
            look.top = look.sleeve = o.top;
            look.pants = look.shin = o.pants;
            look.skin = look.hands = o.skin;
            look.hair = o.hair;
            return true;
        }
    }
}
