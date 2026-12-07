using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// The player's coins (session 11: the first piece of the GDD's meta, so a rewarded video can be tested on Poki):
    /// paid at the end of each match by <see cref="MatchRunner"/>, kept on this device, shown on the home screen and the
    /// end card, which offers to double the match's pay with a rewarded video. The locker spends them (M4, Profile).
    /// </summary>
    public static class Coins
    {
        private const string Key = "CannonCity_Coins";
        private static int _total = -1;

        public static int Total
        {
            get
            {
                if (_total < 0) _total = Mathf.Max(0, PlayerPrefs.GetInt(Key, 0));
                return _total;
            }
        }

        public static void Add(int amount)
        {
            if (amount <= 0) return;
            _total = Total + amount;
            PlayerPrefs.SetInt(Key, _total);
            PlayerPrefs.Save();
        }

        /// <summary>Spends coins (M4: the locker); false, and nothing spent, when there are not enough.</summary>
        public static bool Spend(int amount)
        {
            if (amount < 0 || Total < amount) return false;
            _total = Total - amount;
            PlayerPrefs.SetInt(Key, _total);
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>A match's pay: for playing it, per knockout, and for finishing first or in the top five.</summary>
        public static int Pay(int knockouts, int placement, CannonSettings cfg) =>
            cfg.coinsPerMatch + Mathf.Max(0, knockouts) * cfg.coinsPerKnockout +
            (placement == 1 ? cfg.coinsWin : placement > 0 && placement <= 5 ? cfg.coinsTopFive : 0);
    }
}
