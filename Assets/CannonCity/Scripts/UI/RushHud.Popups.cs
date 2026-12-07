using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CannonCity
{
    /// <summary>
    /// Session 18 (owner: "proper UI and text, like fortnite popups and texts etc so game looks polished"): the match's
    /// moments as small animated popups in the game's own words, kept off the middle of the screen (owner: popups
    /// covered the enemies): a knockout card on the right under the minimap (the victim, the gun, your total, a
    /// streak), pickup toasts low on the left coloured by rarity, a slim announcement ribbon on the left under the kill feed (the
    /// launch, the brawl clock, taking and losing the lead), pills behind the kill feed, and a small splash at the top
    /// for the end (the crown and shine for a win, your place otherwise) before the results card. Everything reads the client's state and the runner; nothing here changes the match.
    /// </summary>
    public partial class RushHud
    {
        private const float StreakWindow = 5f;

        private RectTransform _popRoot;
        private int _popMatch = -1;

        // Knockout card
        private RectTransform _koCard;
        private CanvasGroup _koGroup;
        private TextMeshProUGUI _koHead, _koName, _koInfo;
        private float _koAt = -99f;
        private int _koSeen, _streak;
        private float _streakAt = -99f;

        // Pickup toasts
        private sealed class Toast
        {
            public RectTransform root;
            public CanvasGroup group;
            public Image bar;
            public TextMeshProUGUI text;
            public float at = -99f;
        }

        private const int ToastCount = 4;
        private const float ToastSeconds = 2.6f;
        private readonly Toast[] _toasts = new Toast[ToastCount];
        private PrivateState _lastMine;
        private bool _haveLastMine;
        private float _lastArmour;

        // Announcement ribbon
        private RectTransform _ribbon;
        private CanvasGroup _ribbonGroup;
        private Image _ribbonBack;
        private TextMeshProUGUI _ribbonText, _ribbonSub;
        private readonly Queue<(string text, string sub, Color colour)> _announce = new Queue<(string, string, Color)>();
        private float _ribbonAt = -99f;
        private const float RibbonSeconds = 2.3f;
        private int _lastClockSecond = -1;
        private bool _wasLeader;
        private FighterMode _lastMode = FighterMode.Out, _ribbonMode = FighterMode.Out;
        private int _launches, _koThisMatch;

        // Kill feed pills, and the pill behind the deck and cannon instructions
        private readonly Image[] _feedPills = new Image[5];
        private Image _subPill;

        // End splash
        private RectTransform _splash;
        private CanvasGroup _splashGroup;
        private Image _splashShine, _splashCrown, _splashArt;
        private TextMeshProUGUI _splashBig, _splashSub;

        private void BuildPopups(RectTransform root)
        {
            _popRoot = CreateStretch("Popups", root);
            UiKit kit = UiKit.Current;

            // Kill feed pills, behind each line
            for (int i = 0; i < _feed.Length; i++)
            {
                _feedPills[i] = CreatePanel("Pill" + i, _feedRoot, new Vector2(0f, 1f), new Vector2(0f, -16f - i * 30f), new Vector2(100f, 26f), RushUi.Glass, true);
                _feedPills[i].rectTransform.pivot = new Vector2(0f, 0.5f);
                _feedPills[i].rectTransform.SetAsFirstSibling();
                _feedPills[i].gameObject.SetActive(false);
            }

            _subPill = CreatePanel("SubPill", _matchRoot, new Vector2(0f, 1f), Vector2.zero, new Vector2(100f, 40f), new Color(0.04f, 0.06f, 0.13f, 0.72f));
            _subPill.rectTransform.pivot = new Vector2(0f, 1f);
            _subPill.rectTransform.SetSiblingIndex(_subBanner.rectTransform.GetSiblingIndex());

            // Owner (session 18): nothing may cover the middle of the screen, where the fights are. The knockout card
            // sits on the right under the minimap, the toasts low on the left, the ribbon and the end splash at the top.

            // Knockout card: right edge, under the minimap
            _koCard = CreateRect("Knockout", _popRoot, new Vector2(1f, 1f), new Vector2(-176f, -262f), new Vector2(320f, 62f));
            _koGroup = _koCard.gameObject.AddComponent<CanvasGroup>();
            _koGroup.blocksRaycasts = false;
            CreatePanel("Back", _koCard, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320f, 62f), new Color(0.05f, 0.06f, 0.12f, 0.8f), true);
            CreatePanel("Edge", _koCard, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(7f, 42f), RushUi.Red, true);
            _koHead = CreateText("Head", _koCard, "KNOCKED OUT", RushUi.Caption * 0.75f, RushUi.Red, TextAlignmentOptions.Left, new Vector2(0.5f, 0.5f), new Vector2(14f, 16f), new Vector2(270f, 20f), true);
            _koName = CreateText("Name", _koCard, "", RushUi.Caption, RushUi.Text, TextAlignmentOptions.Left, new Vector2(0.5f, 0.5f), new Vector2(14f, -2f), new Vector2(270f, 26f), true);
            _koName.textWrappingMode = TextWrappingModes.NoWrap;
            _koName.overflowMode = TextOverflowModes.Ellipsis;
            _koInfo = CreateText("Info", _koCard, "", RushUi.Caption * 0.7f, RushUi.Gold, TextAlignmentOptions.Left, new Vector2(0.5f, 0.5f), new Vector2(14f, -20f), new Vector2(270f, 18f), true);
            _koCard.gameObject.SetActive(false);

            // Pickup toasts: low on the left, the newest at the bottom
            for (int i = 0; i < ToastCount; i++)
            {
                Toast t = new Toast();
                t.root = CreateRect("Toast" + i, _popRoot, new Vector2(0f, 0f), ToastPos(i, 1f), new Vector2(250f, 32f));
                t.group = t.root.gameObject.AddComponent<CanvasGroup>();
                t.group.blocksRaycasts = false;
                CreatePanel("Back", t.root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(250f, 32f), new Color(0.05f, 0.07f, 0.14f, 0.75f), true);
                t.bar = CreatePanel("Rarity", t.root, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(6f, 20f), Color.white, true);
                t.text = CreateText("Text", t.root, "", RushUi.Caption * 0.8f, RushUi.Text, TextAlignmentOptions.Left, new Vector2(0.5f, 0.5f), new Vector2(10f, 0f), new Vector2(220f, 30f), true);
                t.text.textWrappingMode = TextWrappingModes.NoWrap;
                t.root.gameObject.SetActive(false);
                _toasts[i] = t;
            }

            // Announcement ribbon: a slim band on the left, under the kill feed (LayoutMatchHud places it)
            _ribbon = CreateRect("Ribbon", _popRoot, new Vector2(0f, 1f), new Vector2(20f, -268f), new Vector2(440f, 40f));
            _ribbon.pivot = new Vector2(0f, 0.5f);
            _ribbonGroup = _ribbon.gameObject.AddComponent<CanvasGroup>();
            _ribbonGroup.blocksRaycasts = false;
            _ribbonBack = CreatePanel("Back", _ribbon, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(300f, 36f), RushUi.Violet, true);
            _ribbonBack.rectTransform.pivot = new Vector2(0f, 0.5f);
            _ribbonText = CreateText("Text", _ribbon, "", RushUi.Caption, RushUi.Text, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(18f, 1f), new Vector2(420f, 34f), true);
            _ribbonText.rectTransform.pivot = new Vector2(0f, 0.5f);
            _ribbonText.textWrappingMode = TextWrappingModes.NoWrap;
            _ribbonSub = CreateText("Sub", _ribbon, "", RushUi.Caption * 0.7f, RushUi.Muted, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(18f, -28f), new Vector2(420f, 20f), true);
            _ribbonSub.rectTransform.pivot = new Vector2(0f, 0.5f);
            _ribbon.gameObject.SetActive(false);

            // End splash: at the top, for the few seconds before the results card
            _splash = CreateRect("Splash", _popRoot, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(460f, 170f));
            _splashGroup = _splash.gameObject.AddComponent<CanvasGroup>();
            _splashGroup.blocksRaycasts = false;
            _splashShine = CreateKitImage("Shine", _splash, kit != null ? kit.radialShine : null, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(240f, 240f));
            _splashShine.color = new Color(1f, 0.85f, 0.35f, 0.4f);
            _splashCrown = CreateKitImage("Crown", _splash, kit != null ? kit.crown : null, new Vector2(0.5f, 0.5f), new Vector2(0f, 62f), new Vector2(64f, 52f));
            _splashArt = CreateKitImage("Art", _splash, kit != null ? kit.win : null, new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(240f, 74f));
            _splashBig = CreateText("Big", _splash, "", RushUi.Heading * 1.3f, RushUi.Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(440f, 70f), true);
            _splashSub = CreateText("Sub", _splash, "", RushUi.Caption * 0.85f, RushUi.Text, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, -46f), new Vector2(440f, 26f), true);
            _splash.gameObject.SetActive(false);
        }

        private static Vector2 ToastPos(int i, float slide) => new Vector2(150f - (1f - slide) * 60f, 190f + i * 36f);

        private void UpdatePopups(MatchRunner runner, MatchClient c, SnapFighter me, PrivateState mine)
        {
            if (_popRoot == null) return;
            if (_popMatch != c.MatchNumber)
            {
                // A new match: nothing carried over
                _popMatch = c.MatchNumber;
                _koSeen = runner.MyKnockoutCount;
                _koAt = _streakAt = _ribbonAt = -99f;
                _streak = 0;
                _announce.Clear();
                _haveLastMine = false;
                _lastClockSecond = -1;
                _wasLeader = false;
                _lastMode = _ribbonMode = me.mode;
                _launches = _koThisMatch = 0;
                foreach (Toast t in _toasts) t.at = -99f;
            }
            float now = Time.time;
            KnockoutCard(runner, now);
            Pickups(c, me, mine, now);
            Announcements(runner, c, me, now);
            FeedPills();
            bool sub = _subBanner.text.Length > 0;
            if (_subPill.gameObject.activeSelf != sub) _subPill.gameObject.SetActive(sub);
            if (sub)
            {
                _subPill.rectTransform.anchoredPosition = _subBanner.rectTransform.anchoredPosition + new Vector2(-10f, 6f);
                _subPill.rectTransform.sizeDelta = new Vector2(Mathf.Min(_subBanner.preferredWidth, 420f) + 20f, Mathf.Min(_subBanner.preferredHeight, 60f) + 12f);
            }
            Splash(runner, c, now);
        }

        // ------------------------------------------------------------------ knockout card

        private void KnockoutCard(MatchRunner runner, float now)
        {
            if (runner.MyKnockoutCount != _koSeen)
            {
                _koSeen = runner.MyKnockoutCount;
                _streak = now - _streakAt < StreakWindow ? _streak + 1 : 1;
                _streakAt = now;
                _koAt = now;
                _koThisMatch++;
                _koName.text = runner.MyVictim.ToUpperInvariant();
                GunStats g = CannonSettings.Current.Gun(runner.MyKnockoutGun);
                _koInfo.text = (g != null ? g.title : "BLAST") + "   ·   " + _koThisMatch + " KO";
                _koHead.text = _streak >= 2 ? (_streak == 2 ? "DOUBLE KNOCKOUT!" : _streak == 3 ? "TRIPLE KNOCKOUT!" : _streak + "x KNOCKOUT STREAK!") : runner.MyHitHead ? "KNOCKED OUT  ·  HEAD SHOT" : "KNOCKED OUT";
                _koHead.color = _streak >= 2 ? RushUi.Gold : RushUi.Red;
            }
            float t = now - _koAt, life = 2.6f;
            bool on = t >= 0f && t < life;
            if (_koCard.gameObject.activeSelf != on) _koCard.gameObject.SetActive(on);
            if (!on) return;
            // Slides in from the right edge
            float slide = EaseOut(Mathf.Clamp01(t / 0.2f));
            _koCard.anchoredPosition = new Vector2(-176f + (1f - slide) * 120f, -262f);
            _koGroup.alpha = Mathf.Min(slide, Fade(t, life));
        }

        // ------------------------------------------------------------------ pickup toasts

        /// <summary>What came into the inventory since last frame, as toasts (reloads, throws and heals only take away).</summary>
        private void Pickups(MatchClient c, SnapFighter me, PrivateState mine, float now)
        {
            CannonSettings cfg = CannonSettings.Current;
            bool alive = me.mode == FighterMode.Ground || me.mode == FighterMode.Deck;
            if (_haveLastMine && alive && _lastMode == FighterMode.Ground)
            {
                for (int i = 0; i < 3; i++)
                {
                    GunKind was = _lastMine.Gun(i).kind, kind = mine.Gun(i).kind;
                    if (kind != GunKind.None && kind != was)
                    {
                        ItemType item = Items.FromGun(kind);
                        AddToast("+ " + Items.Title(item), Items.Rarity(item));
                    }
                }
                AmmoToast(mine.ammoLight - _lastMine.ammoLight, ItemType.AmmoLight);
                AmmoToast(mine.ammoHeavy - _lastMine.ammoHeavy, ItemType.AmmoHeavy);
                AmmoToast(mine.ammoShells - _lastMine.ammoShells, ItemType.AmmoShells);
                AmmoToast(mine.ammoExplosive - _lastMine.ammoExplosive, ItemType.AmmoExplosive);
                int thrown = mine.throwables - (mine.throwableKind == _lastMine.throwableKind ? _lastMine.throwables : 0);
                if (mine.throwables > 0 && thrown > 0)
                {
                    ItemType item = Items.FromThrowable(mine.throwableKind);
                    AddToast("+" + thrown + "  " + Items.Title(item), Items.Rarity(item));
                }
                if (mine.bandages > _lastMine.bandages) AddToast("+" + (mine.bandages - _lastMine.bandages) + "  " + Items.Title(ItemType.Bandage), Items.Rarity(ItemType.Bandage));
                if (mine.medkits > _lastMine.medkits) AddToast("+" + (mine.medkits - _lastMine.medkits) + "  " + Items.Title(ItemType.Medkit), Items.Rarity(ItemType.Medkit));
                // A vest jumps the armour up at once (armour only falls otherwise)
                if (me.armour > _lastArmour + 15f)
                    AddToast("+ " + Items.Title(me.armour > cfg.lightVest + 1f ? ItemType.VestMedium : ItemType.VestLight), me.armour > cfg.lightVest + 1f ? 2 : 1);
            }
            _lastMine = mine;
            _lastArmour = me.armour;
            _haveLastMine = true;
            _lastMode = me.mode;

            // Newest at the top: slot 0 is the newest
            for (int i = 0; i < ToastCount; i++)
            {
                Toast t = _toasts[i];
                float age = now - t.at;
                bool on = age >= 0f && age < ToastSeconds;
                if (t.root.gameObject.activeSelf != on) t.root.gameObject.SetActive(on);
                if (!on) continue;
                float slide = Mathf.Clamp01(age / 0.18f);
                t.root.anchoredPosition = ToastPos(i, EaseOut(slide));
                t.group.alpha = Mathf.Min(slide, Fade(age, ToastSeconds));
            }
        }

        private void AmmoToast(int gained, ItemType item)
        {
            if (gained > 0) AddToast("+" + gained + "  " + Items.Title(item), Items.Rarity(item));
        }

        private void AddToast(string text, int rarity)
        {
            // Push the older ones down, the newest takes the top
            Toast last = _toasts[ToastCount - 1];
            for (int i = ToastCount - 1; i > 0; i--) _toasts[i] = _toasts[i - 1];
            _toasts[0] = last;
            last.at = Time.time;
            last.text.text = text;
            Color rc = RarityColour(rarity);
            last.bar.color = rc;
            last.text.color = rarity == 0 ? RushUi.Text : Color.Lerp(rc, Color.white, 0.35f);
        }

        /// <summary>The loot glow's colours (Items.Rarity): white, green, blue, purple, gold.</summary>
        private static Color RarityColour(int r)
        {
            switch (r)
            {
                case 1: return RushUi.Green;
                case 2: return RushUi.Blue;
                case 3: return RushUi.Violet;
                case 4: return RushUi.Gold;
                default: return new Color(0.85f, 0.88f, 0.95f);
            }
        }

        // ------------------------------------------------------------------ announcements

        private void Announcements(MatchRunner runner, MatchClient c, SnapFighter me, float now)
        {
            // The launch, the landing
            if (_ribbonMode == FighterMode.Cannon && me.mode == FighterMode.Flying && !c.Tutorial)
            {
                Announce(_launches > 0 ? "BACK IN!" : "LAUNCH!", _launches > 0 ? "Get your knockouts back" : "Steer for the loot", RushUi.Orange);
                _launches++;
            }
            _ribbonMode = me.mode;

            // The brawl's clock
            if (c.Brawl && c.Phase == MatchPhase.Play && !runner.Over)
            {
                int s = Mathf.CeilToInt(c.SecondsLeftInPhase);
                if (_lastClockSecond > 0 && s != _lastClockSecond)
                {
                    if (s == 60) Announce("1 MINUTE LEFT", "Every knockout counts now", RushUi.Orange);
                    else if (s == 30) Announce("30 SECONDS!", "Go for the lead", RushUi.Red);
                    else if (s <= 5 && s >= 1) Announce(s.ToString(), "", RushUi.Red, true);
                }
                _lastClockSecond = s;

                // The lead: on top of the board with at least one knockout
                bool leader = runner.RankOf(c.MyIndex) == 1 && c.Me.knockouts > 0;
                if (leader != _wasLeader && c.Me.knockouts > 0)
                    Announce(leader ? "YOU TOOK THE LEAD!" : "LEAD LOST", leader ? "Keep it till the whistle" : "Get it back", leader ? RushUi.Gold : RushUi.Violet);
                _wasLeader = leader;
            }

            // One ribbon at a time; a countdown second replaces whatever shows
            float t = now - _ribbonAt;
            if (t >= RibbonSeconds && _announce.Count > 0)
            {
                var a = _announce.Dequeue();
                _ribbonAt = now;
                t = 0f;
                _ribbonText.text = a.text;
                _ribbonSub.text = a.sub;
                _ribbonBack.color = a.colour;
            }
            bool on = t >= 0f && t < RibbonSeconds;
            if (_ribbon.gameObject.activeSelf != on) _ribbon.gameObject.SetActive(on);
            if (!on) return;
            // The band opens out from the middle, the words punch in on it
            float open = EaseOut(Mathf.Clamp01(t / 0.22f));
            _ribbonBack.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(20f, Mathf.Min(440f, Mathf.Max(160f, _ribbonText.preferredWidth + 36f)), open), 36f);
            _ribbonText.rectTransform.localScale = Vector3.one * Punch(t - 0.06f, 1.15f);
            _ribbonGroup.alpha = Fade(t, RibbonSeconds);
        }

        private void Announce(string text, string sub, Color colour, bool now = false)
        {
            if (now)
            {
                _announce.Clear();
                _ribbonAt = -99f;
            }
            if (_announce.Count < 3) _announce.Enqueue((text, sub, colour));
        }

        // ------------------------------------------------------------------ kill feed

        private void FeedPills()
        {
            for (int i = 0; i < _feed.Length; i++)
            {
                bool on = _feed[i].text.Length > 0;
                Image pill = _feedPills[i];
                if (pill.gameObject.activeSelf != on) pill.gameObject.SetActive(on);
                if (!on) continue;
                float w = Mathf.Min(_feed[i].preferredWidth, 440f) + 28f;
                RectTransform line = _feed[i].rectTransform;
                pill.rectTransform.anchoredPosition = new Vector2(-14f, line.anchoredPosition.y);
                pill.rectTransform.sizeDelta = new Vector2(w, 28f);
                bool mine = _feed[i].color == RushUi.Gold;
                pill.color = mine ? new Color(0.55f, 0.38f, 0.05f, 0.85f) : new Color(0.05f, 0.07f, 0.14f, 0.7f);
            }
        }

        // ------------------------------------------------------------------ end splash

        private void Splash(MatchRunner runner, MatchClient c, float now)
        {
            float t = runner.Over ? now - runner.OverAt : -1f;
            bool on = runner.Over && t >= 0f && t < 3f && !c.Tutorial;
            if (_splash.gameObject.activeSelf != on) _splash.gameObject.SetActive(on);
            if (!on) return;
            bool won = runner.Won;
            int place = c.Brawl ? runner.RankOf(c.MyIndex) : Mathf.Max(1, runner.Placement);
            bool art = won && _splashArt.sprite != null;
            if (_splashArt.gameObject.activeSelf != art) _splashArt.gameObject.SetActive(art);
            if (_splashCrown.gameObject.activeSelf != (won && _splashCrown.sprite != null)) _splashCrown.gameObject.SetActive(won && _splashCrown.sprite != null);
            if (_splashShine.gameObject.activeSelf != (won && _splashShine.sprite != null)) _splashShine.gameObject.SetActive(won && _splashShine.sprite != null);
            _splashBig.text = won ? (art ? "" : "YOU WIN!") : "#" + place;
            _splashBig.color = won ? RushUi.Gold : place <= 5 ? RushUi.Text : RushUi.Muted;
            _splashSub.text = won ? (c.Brawl ? "MOST KNOCKOUTS IN THE CITY" : "LAST ONE STANDING") : "PLACE OF " + c.FighterCount + (place <= 5 ? "  ·  TOP FIVE!" : "");
            _splash.localScale = Vector3.one * Punch(t, 1.2f);
            _splashShine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -now * 25f);
            _splashCrown.rectTransform.anchoredPosition = new Vector2(0f, 62f + Mathf.Sin(now * 3f) * 3f);
            _splashGroup.alpha = Fade(t, 3f);
        }

        // ------------------------------------------------------------------ easing

        /// <summary>A scale that starts at <paramref name="from"/>, dips just under 1 and settles (0.25 s).</summary>
        private static float Punch(float t, float from)
        {
            if (t <= 0f) return from;
            if (t >= 0.25f) return 1f;
            float k = t / 0.25f;
            return 1f + (from - 1f) * (1f - EaseOut(k)) - 0.06f * Mathf.Sin(k * Mathf.PI);
        }

        /// <summary>Full, then out over the last 0.4 s of <paramref name="life"/>.</summary>
        private static float Fade(float t, float life) => Mathf.Clamp01((life - t) / 0.4f);

        private static float EaseOut(float k) => 1f - (1f - k) * (1f - k) * (1f - k);
    }
}
