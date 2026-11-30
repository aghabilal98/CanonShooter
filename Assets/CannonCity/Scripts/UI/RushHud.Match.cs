using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CannonCity
{
    /// <summary>
    /// The match HUD (GDD "HUD"): fighters left, knockouts and the zone timer at the top, the minimap top right, the
    /// kill feed top left, health and armour above the weapon slots at the bottom; the deck and cannon prompts, the
    /// pick-up prompt, reload and heal progress, the gas tint outside the zone and a red flash when hit.
    /// </summary>
    public partial class RushHud
    {
        private const int MiniSize = 200;

        private RectTransform _matchRoot;
        private TextMeshProUGUI _alive, _kos, _zone, _banner, _subBanner, _context, _progressLabel, _spectating, _healthText;
        private readonly TextMeshProUGUI[] _feed = new TextMeshProUGUI[5];
        private RectTransform _health, _armour, _progress, _bottom, _top, _feedRoot;
        private GameObject _progressRoot;
        private readonly Image[] _slotFaces = new Image[3];
        private readonly TextMeshProUGUI[] _slotNames = new TextMeshProUGUI[3];
        private readonly TextMeshProUGUI[] _slotAmmo = new TextMeshProUGUI[3];
        private TextMeshProUGUI _items;
        private Image _gasTint, _hitFlash;
        private float _hitUntil;
        private int _lastHealth = -1;

        private RectTransform _mini;
        private RectTransform _miniMe, _miniZone, _miniNext, _miniAim;
        private readonly StringBuilder _sb = new StringBuilder(128);

        private void BuildMatchHud(RectTransform root)
        {
            _matchRoot = CreateStretch("Match", root);

            _gasTint = CreateSpriteImage("Gas", _matchRoot, RushUi.GetVignetteSprite(), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.62f, 0.2f, 0.95f, 0f));
            Stretch(_gasTint.rectTransform);
            _hitFlash = CreateSpriteImage("Hit", _matchRoot, RushUi.GetVignetteSprite(), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(1f, 0.15f, 0.2f, 0f));
            Stretch(_hitFlash.rectTransform);

            // Top: fighters left, knockouts, zone
            _top = CreateRect("Top", _matchRoot, new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(640f, 64f));
            Image alivePill = CreatePanel("AlivePill", _top, new Vector2(0.5f, 0.5f), new Vector2(-190f, 0f), new Vector2(170f, 56f), RushUi.Glass, true);
            _alive = CreateText("Alive", alivePill.rectTransform, "16 LEFT", RushUi.Label, RushUi.Text, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(160f, 50f), true);
            Image koPill = CreatePanel("KoPill", _top, new Vector2(0.5f, 0.5f), new Vector2(-40f, 0f), new Vector2(110f, 56f), RushUi.Glass, true);
            _kos = CreateText("Kos", koPill.rectTransform, "0 KO", RushUi.Label, RushUi.Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100f, 50f), true);
            Image zonePill = CreatePanel("ZonePill", _top, new Vector2(0.5f, 0.5f), new Vector2(150f, 0f), new Vector2(250f, 56f), RushUi.Glass, true);
            _zone = CreateText("Zone", zonePill.rectTransform, "", RushUi.Caption, RushUi.Violet, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240f, 50f), true);

            _banner = CreateText("Banner", _matchRoot, "", RushUi.Title, RushUi.Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1100f, 80f), true);
            _subBanner = CreateText("SubBanner", _matchRoot, "", RushUi.Label, RushUi.Text, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -210f), new Vector2(1000f, 50f), true);
            _spectating = CreateText("Spectating", _matchRoot, "", RushUi.Label, RushUi.Muted, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(900f, 50f), true);

            // Kill feed, top left
            _feedRoot = CreateRect("Feed", _matchRoot, new Vector2(0f, 1f), new Vector2(230f, -60f), new Vector2(440f, 180f));
            for (int i = 0; i < _feed.Length; i++)
                _feed[i] = CreateBody("Line" + i, _feedRoot, "", RushUi.Caption * 0.85f, RushUi.Text, TextAlignmentOptions.Left, new Vector2(0.5f, 1f), new Vector2(0f, -16f - i * 30f), new Vector2(440f, 30f), true);

            BuildMinimap(_matchRoot);

            // Bottom: health, armour, weapon slots, items
            _bottom = CreateRect("Bottom", _matchRoot, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(520f, 190f));
            _armour = CreateBar("Armour", _bottom, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(420f, 14f), RushUi.Blue);
            _health = CreateBar("Health", _bottom, new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(420f, 22f), RushUi.Green);
            _healthText = CreateText("HealthText", _bottom, "100", RushUi.Caption, RushUi.Text, TextAlignmentOptions.Left, new Vector2(0.5f, 1f), new Vector2(250f, -36f), new Vector2(80f, 30f), true);
            for (int i = 0; i < 3; i++)
            {
                int slot = i;
                Vector2 pos = new Vector2(-160f + i * 160f, -100f);
                Button b = CreateButton("Slot" + i, _bottom, "", null, RushUi.GlassLight, new Vector2(0.5f, 1f), pos, new Vector2(150f, 76f), RushUi.Caption,
                    () => TouchControls.SlotTap = slot, out _slotFaces[i], out _);
                _slotNames[i] = CreateText("Name", _slotFaces[i].rectTransform, "", RushUi.Caption * 0.9f, RushUi.Text, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(140f, 30f), true);
                _slotAmmo[i] = CreateText("Ammo", _slotFaces[i].rectTransform, "", RushUi.Caption * 0.8f, RushUi.Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, -16f), new Vector2(140f, 28f), true);
            }
            _items = CreateText("Items", _bottom, "", RushUi.Caption * 0.85f, RushUi.Muted, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(520f, 30f), true);

            _context = CreateText("Context", _matchRoot, "", RushUi.Label, RushUi.Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 330f), new Vector2(700f, 44f), true);
            _progressRoot = CreateRect("Progress", _matchRoot, new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(300f, 50f)).gameObject;
            _progressLabel = CreateText("Label", (RectTransform)_progressRoot.transform, "", RushUi.Caption, RushUi.Text, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(300f, 30f), true);
            _progress = CreateBar("Bar", (RectTransform)_progressRoot.transform, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(260f, 12f), RushUi.Cyan);
            _progressRoot.SetActive(false);
            _matchRoot.gameObject.SetActive(false);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private void LayoutMatchHud(bool portrait)
        {
            if (_bottom == null) return;
            // Portrait: the stats sit higher, above the thumbs' area; landscape: at the bottom between the controls
            bool touch = TouchControls.Active;
            _bottom.anchoredPosition = new Vector2(0f, portrait ? (touch ? 330f : 120f) : 110f);
            _context.rectTransform.anchoredPosition = new Vector2(0f, portrait ? (touch ? 540f : 330f) : 330f);
            _mini.anchoredPosition = portrait ? new Vector2(-MiniSize * 0.5f - 14f, -MiniSize * 0.5f - 100f) : new Vector2(-MiniSize * 0.5f - 18f, -MiniSize * 0.5f - 18f);
            _top.anchoredPosition = new Vector2(portrait ? 0f : -40f, -44f);
            _feedRoot.anchoredPosition = portrait ? new Vector2(230f, -100f) : new Vector2(230f, -60f);
        }

        // ------------------------------------------------------------------ minimap

        private void BuildMinimap(RectTransform root)
        {
            _mini = CreateGlassCard("Minimap", root, new Vector2(1f, 1f), new Vector2(-MiniSize * 0.5f - 18f, -MiniSize * 0.5f - 18f), new Vector2(MiniSize + 12f, MiniSize + 12f), new Color(0f, 0f, 0f, 0f));
            RectTransform img = CreateRect("Map", _mini, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MiniSize, MiniSize));
            RawImage raw = img.gameObject.AddComponent<RawImage>();
            raw.texture = MinimapTexture(MapLayout.Map1);
            raw.raycastTarget = false;
            img.gameObject.AddComponent<RectMask2D>();
            _miniZone = CreateSpriteImage("Zone", img, RushUi.GetRingSprite(), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 10f, new Color(0.75f, 0.3f, 1f)).rectTransform;
            _miniNext = CreateSpriteImage("Next", img, RushUi.GetRingSprite(), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 10f, Color.white).rectTransform;
            _miniAim = CreateSpriteImage("Aim", img, RushUi.GetRingSprite(), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 16f, RushUi.Gold).rectTransform;
            _miniMe = CreateSpriteImage("Me", img, RushUi.GetArrowSprite(), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 20f, RushUi.Gold).rectTransform;
        }

        /// <summary>A flat picture of Map 1: streets, block grounds by place, buildings darker.</summary>
        private static Texture2D MinimapTexture(MapLayout map)
        {
            const int n = 192;
            float h = MapLayout.Half;
            Color[] px = new Color[n * n];
            Color street = new Color(0.55f, 0.58f, 0.66f), block = new Color(0.82f, 0.80f, 0.74f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float wx = -h + (x + 0.5f) / n * 2f * h, wz = -h + (y + 0.5f) / n * 2f * h;
                Color c = MapLayout.OnStreet(wx, wz) ? street : block;
                MapPlace p = map.PlaceAt(wx, wz);
                if (p != null && !MapLayout.OnStreet(wx, wz))
                    switch (p.kind)
                    {
                        case PlaceKind.Park: c = new Color(0.45f, 0.75f, 0.38f); break;
                        case PlaceKind.Plaza: c = new Color(0.98f, 0.86f, 0.60f); break;
                        case PlaceKind.Docks: c = new Color(0.62f, 0.66f, 0.74f); break;
                        default: c = new Color(0.88f, 0.76f, 0.62f); break;
                    }
                px[y * n + x] = c;
            }
            foreach (Building b in map.buildings)
            {
                int x0 = Mathf.Clamp(Mathf.FloorToInt((b.min.x + h) / (2f * h) * n), 0, n - 1), x1 = Mathf.Clamp(Mathf.CeilToInt((b.max.x + h) / (2f * h) * n), 0, n - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt((b.min.z + h) / (2f * h) * n), 0, n - 1), y1 = Mathf.Clamp(Mathf.CeilToInt((b.max.z + h) / (2f * h) * n), 0, n - 1);
                Color c = Color.Lerp(new Color(0.30f, 0.34f, 0.46f), new Color(0.20f, 0.22f, 0.32f), Mathf.Clamp01(b.max.y / 34f));
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++) px[y * n + x] = c;
            }
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Vector2 MiniPos(Vector3 world) => new Vector2(world.x, world.z) / (2f * MapLayout.Half) * MiniSize;

        // ------------------------------------------------------------------ update

        private void UpdateMatchHud(MatchRunner runner)
        {
            MatchClient c = runner != null ? runner.Client : null;
            bool on = runner != null && runner.Playing && c != null && c.InMatch && c.HasSnapshot && c.MyIndex >= 0 && c.MyIndex < c.FighterCount;
            if (_matchRoot.gameObject.activeSelf != on) _matchRoot.gameObject.SetActive(on);
            if (!on) return;

            SnapFighter me = c.Fighters[c.MyIndex];
            PrivateState mine = c.Me;
            CannonSettings cfg = CannonSettings.Current;
            ZoneState z = c.ZoneNow;

            _alive.text = c.Alive + " LEFT";
            _kos.text = mine.knockouts + " KO";
            if (!z.shown) _zone.text = "";
            else if (z.phase > c.Zone.Phases) _zone.text = "GAS EVERYWHERE";
            else _zone.text = (z.closing ? "GAS CLOSING " : "GAS IN ") + Clock(z.secondsLeft);

            // Phase banners
            string banner = "", sub = "";
            if (me.mode == FighterMode.Deck)
            {
                banner = "LAUNCH IN " + Mathf.CeilToInt(c.SecondsLeftInPhase);
                sub = "Brawl on the deck. Fists only, nobody gets hurt.";
            }
            else if (me.mode == FighterMode.Cannon)
            {
                banner = "AIM YOUR CANNON";
                sub = (TouchControls.Active ? "Drag to move the ring, let go to fire" : "Hold the mouse and drag, let go to fire (or Space)") +
                      " · auto-fire in " + Mathf.CeilToInt(c.SecondsLeftInPhase);
            }
            else if (me.mode == FighterMode.Flying)
            {
                banner = "";
                sub = TouchControls.Active ? "Steer with the stick · DIVE to land sooner" : "Steer with WASD · Space to dive";
            }
            else if (runner.Won) banner = "LAST ONE STANDING!";
            else if (runner.Over && !runner.MeOut) banner = "MATCH OVER";
            if (_banner.text != banner) _banner.text = banner;
            if (_subBanner.text != sub) _subBanner.text = sub;

            // Health, armour and the hit flash
            int hp = me.health;
            SetBar(_health, hp / cfg.maxHealth);
            SetBar(_armour, me.armour / cfg.maxArmour);
            _healthText.text = hp.ToString();
            if (_lastHealth >= 0 && hp < _lastHealth) _hitUntil = Time.time + 0.35f;
            _lastHealth = me.mode == FighterMode.Out ? -1 : hp;
            float hit = Mathf.Clamp01((_hitUntil - Time.time) / 0.35f);
            _hitFlash.color = new Color(1f, 0.15f, 0.2f, hit * 0.55f + (hp < 30 && me.mode == FighterMode.Ground ? 0.2f + Mathf.Sin(Time.time * 6f) * 0.08f : 0f));
            bool outside = me.mode == FighterMode.Ground && z.Outside(me.position);
            Color gas = _gasTint.color;
            gas.a = Mathf.MoveTowards(gas.a, outside ? 0.65f : 0f, Time.deltaTime * 2f);
            _gasTint.color = gas;

            // Slots and items
            bool ground = me.mode == FighterMode.Ground;
            if (_bottom.gameObject.activeSelf != ground) _bottom.gameObject.SetActive(ground);
            int active = runner.Controls.Slot;
            for (int i = 0; i < 3; i++)
            {
                GunSlot s = mine.Gun(i);
                GunStats g = cfg.Gun(s.kind);
                _slotNames[i].text = g != null ? g.title : (i == 0 ? "FISTS" : "—");
                _slotAmmo[i].text = g != null ? s.mag + " / " + mine.Ammo(g.ammo) : "";
                _slotFaces[i].color = i == active ? RushUi.Gold : RushUi.GlassLight;
                _slotNames[i].color = i == active ? new Color(0.15f, 0.12f, 0.05f) : RushUi.Text;
            }
            _sb.Clear();
            _sb.Append("GRENADES ").Append(mine.grenades).Append("   BANDAGES ").Append(mine.bandages).Append("   MEDKITS ").Append(mine.medkits);
            _items.text = _sb.ToString();

            // Pick-up prompt for the gun underfoot
            string context = "";
            if (ground && MatchSim.NearestGun(c.Pickups, me.position, cfg.pickupRange, out Pickup gun))
            {
                bool free = mine.gun0.kind == GunKind.None || mine.gun1.kind == GunKind.None || mine.gun2.kind == GunKind.None;
                if (!free && Items.Gun(gun.type) != mine.Gun(active).kind)
                    context = (TouchControls.Active ? "PICK UP " : "[E] PICK UP ") + Items.Title(gun.type);
            }
            if (outside) context = "YOU ARE IN THE GAS: GET INSIDE THE CIRCLE";
            if (_context.text != context) _context.text = context;
            UpdateUseButton(ground && context.StartsWith("PICK"), context);

            // Reload and heal progress
            bool reloading = mine.reload01 > 0f, healing = mine.healKind != 0;
            if (_progressRoot.activeSelf != (reloading || healing)) _progressRoot.SetActive(reloading || healing);
            if (reloading || healing)
            {
                _progressLabel.text = healing ? (mine.healKind == 2 ? "MEDKIT..." : "BANDAGING...") : "RELOADING...";
                SetBar(_progress, healing ? mine.heal01 : mine.reload01);
            }

            // Spectating
            string spec = "";
            if (runner.MeOut && !runner.Over)
            {
                string by = runner.KnockedOutBy.IsValid ? c.NameOf(runner.KnockedOutBy) : "THE GAS";
                spec = "KNOCKED OUT BY " + by;
            }
            if (_spectating.text != spec) _spectating.text = spec;

            // Kill feed: newest at the top, fading after 8 s
            int lines = runner.Feed.Count;
            for (int i = 0; i < _feed.Length; i++)
            {
                int k = lines - 1 - i;
                if (k < 0 || Time.time - runner.Feed[k].time > 8f)
                {
                    if (_feed[i].text.Length > 0) _feed[i].text = "";
                    continue;
                }
                MatchRunner.FeedLine f = runner.Feed[k];
                _feed[i].text = f.text;
                _feed[i].color = f.mine ? RushUi.Gold : RushUi.Text;
            }

            UpdateMinimap(c, me, z, runner);
        }

        private void UpdateMinimap(MatchClient c, SnapFighter me, ZoneState z, MatchRunner runner)
        {
            _miniMe.anchoredPosition = MiniPos(me.position);
            _miniMe.localRotation = Quaternion.Euler(0f, 0f, -me.yaw);
            _miniMe.gameObject.SetActive(me.mode != FighterMode.Cannon);
            bool aim = me.mode == FighterMode.Cannon;
            if (_miniAim.gameObject.activeSelf != aim) _miniAim.gameObject.SetActive(aim);
            if (aim) _miniAim.anchoredPosition = MiniPos(runner.Controls.CannonAim);
            _miniZone.gameObject.SetActive(z.shown);
            _miniNext.gameObject.SetActive(z.shown && z.nextRadius < z.radius);
            if (!z.shown) return;
            float scale = MiniSize / (2f * MapLayout.Half);
            _miniZone.anchoredPosition = new Vector2(z.center.x, z.center.y) * scale;
            _miniZone.sizeDelta = Vector2.one * Mathf.Max(4f, z.radius * 2f * scale / 0.88f);
            _miniNext.anchoredPosition = new Vector2(z.nextCenter.x, z.nextCenter.y) * scale;
            _miniNext.sizeDelta = Vector2.one * Mathf.Max(4f, z.nextRadius * 2f * scale / 0.88f);
        }

        private static void SetBar(RectTransform clip, float v)
        {
            v = Mathf.Clamp01(v);
            clip.anchorMax = new Vector2(v, 1f);
        }

        private static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }
    }
}
