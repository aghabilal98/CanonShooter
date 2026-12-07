using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CannonCity
{
    /// <summary>
    /// The aim and danger layer of the match HUD. The crosshair: four ticks that ease open with the gun's spread and
    /// kick out on every shot, a dot, a ring round it that is the magazine (gold when low, red when empty) and fills
    /// up during a reload, a hit marker that flashes on a hit (orange on a head shot) and bursts red on a knockout,
    /// red ticks over an enemy (orange when they are past the gun's range); it stays up the whole time on foot. The
    /// shot markers: a fighter who fires is marked with their distance, over their head on screen or by an arrow at
    /// the screen's edge off it, red and pulsing when close, orange near, yellow far; whoever hits you gets a big red
    /// one. And the camera switch under the minimap (a button on touch, a V hint on desktop). The crosshair and the
    /// markers have their own canvases, so moving them every frame does not rebuild the HUD.
    /// </summary>
    public partial class RushHud
    {
        private static readonly Color Ink = new Color(0.04f, 0.04f, 0.1f, 0.85f);

        private RectTransform _cross;
        private readonly Image[] _crossTicks = new Image[4];
        private readonly Image[] _hitTicks = new Image[4];
        private Image _crossDot, _crossRing, _crossRingBack;
        private TextMeshProUGUI _crossLabel;
        private bool _cursorHidden;
        private float _crossGap = 10f;

        private RectTransform _threatRoot;
        private readonly Image[] _threats = new Image[8];

        private RectTransform _camButton;
        private TextMeshProUGUI _camLabel, _camHint;
        private CanvasGroup _camGroup, _camHintGroup;
        private float _viewNoticeAt = -99f;

        private void BuildCrosshair(RectTransform root)
        {
            Vector2 mid = new Vector2(0.5f, 0.5f);
            _cross = CreateRect("Crosshair", root, mid, Vector2.zero, new Vector2(160f, 160f));
            _cross.gameObject.AddComponent<Canvas>();
            // The magazine ring: a faint full ring under a filled one
            _crossRingBack = CreateSpriteImage("RingBack", _cross, RushUi.GetRingSprite(), mid, Vector2.zero, Vector2.one * 64f, new Color(0.04f, 0.04f, 0.1f, 0.35f));
            _crossRing = CreateSpriteImage("Ring", _cross, RushUi.GetRingSprite(), mid, Vector2.zero, Vector2.one * 64f, Color.white);
            _crossRing.type = Image.Type.Filled;
            _crossRing.fillMethod = Image.FillMethod.Radial360;
            _crossRing.fillOrigin = (int)Image.Origin360.Top;
            _crossRing.fillClockwise = true;
            for (int i = 0; i < 4; i++)
            {
                _crossTicks[i] = CreateSpriteImage("Tick" + i, _cross, null, mid, Vector2.zero, new Vector2(3.5f, 13f), Color.white);
                _crossTicks[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f * i);
                Outlined(_crossTicks[i]);
                // The hit marker: short bars on the diagonals
                _hitTicks[i] = CreateSpriteImage("Hit" + i, _cross, null, mid, Vector2.zero, new Vector2(3f, 11f), Color.white);
                _hitTicks[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f - 90f * i);
                Outlined(_hitTicks[i]);
                _hitTicks[i].gameObject.SetActive(false);
            }
            _crossDot = CreateSpriteImage("Dot", _cross, null, mid, Vector2.zero, new Vector2(4.5f, 4.5f), Color.white);
            Outlined(_crossDot);
            _crossLabel = CreateText("Label", _cross, "", RushUi.Caption * 0.72f, RushUi.Gold, TextAlignmentOptions.Center, mid, new Vector2(0f, -62f), new Vector2(260f, 30f), true);
            _crossLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _cross.gameObject.SetActive(false);
        }

        private static void Outlined(Image image)
        {
            Outline o = image.gameObject.AddComponent<Outline>();
            o.effectColor = Ink;
            o.effectDistance = new Vector2(1.5f, -1.5f);
        }

        /// <summary>The crosshair at the mouse (or, on touch, where the gun points; with the third-person camera, in the middle of the screen).</summary>
        private void UpdateCrosshair(MatchRunner runner, MatchClient c, SnapFighter me, bool on)
        {
            CannonSettings cfg = CannonSettings.Current;
            // Up the whole time the fighter is on foot (owner, 2026-12-01: also while running); dimmer when the gun
            // is not ready (sprinting, hanging, throwing, no gun). Gone once the match is over, so the end card has the
            // mouse pointer back (owner, 2026-12-03: a third-person player saw no pointer on it, only the centred cross)
            bool show = on && cfg.crosshair && !runner.MeOut && !runner.Over && me.mode == FighterMode.Ground;
            bool ready = runner.Controls.Aiming;
            if (_cross.gameObject.activeSelf != show) _cross.gameObject.SetActive(show);
            bool hideCursor = show && !TouchControls.Active;
            if (hideCursor != _cursorHidden)
            {
                Cursor.visible = !hideCursor;
                _cursorHidden = hideCursor;
            }
            if (!show) return;
            Camera cam = runner.Cam != null ? runner.Cam.Cam : Camera.main;
            // Third person: the middle of the screen, where the camera looks and the shot goes (the pointer is locked)
            Vector3 screen = runner.Cam != null && runner.Cam.TurnsWithPlayer ? new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f)
                : !TouchControls.Active ? Input.mousePosition : cam != null ? cam.WorldToScreenPoint(runner.Controls.AimPoint) : Vector3.zero;
            _cross.position = new Vector3(screen.x, screen.y, 0f);

            float now = Time.time, dt = Time.unscaledDeltaTime, s = cfg.crosshairScale;
            GunStats g = cfg.Gun(me.gun);
            PrivateState mine = c.Me;
            float speed01 = Mathf.Clamp01(new Vector2(c.Predicted.velocity.x, c.Predicted.velocity.z).magnitude / Mathf.Max(0.1f, cfg.runSpeed));
            float spread = g != null ? g.spread + g.moveSpread * speed01 : 2f;
            if (me.Has(SnapFlags.Crouched) || me.Has(SnapFlags.Aiming)) spread *= cfg.steadySpread;
            // Sprinting: wide open, the gun is not up
            if (!ready && g != null) spread += 4f;
            // The gap eases to the spread (fast out, slower back in) and kicks out on each shot
            float kick = Mathf.Clamp01(1f - (now - runner.MyShotAt) / 0.12f);
            float want = 6f + spread * 3.2f + kick * 8f;
            _crossGap = Mathf.Lerp(_crossGap, want, 1f - Mathf.Exp(-dt * (want > _crossGap ? 35f : 10f)));
            float gap = _crossGap * s;

            // Red over an enemy, orange when they are past the gun's range (the shot falls off)
            int target = runner.Controls.AimTarget;
            bool enemy = target >= 0 && target < c.FighterCount;
            bool far = enemy && g != null && (c.Fighters[target].position - me.position).magnitude > g.range;
            Color col = !enemy ? Color.white : far ? new Color(1f, 0.62f, 0.2f) : new Color(1f, 0.22f, 0.24f);
            if (!ready) col.a = 0.6f;
            float lockScale = enemy ? 1f + 0.06f * Mathf.Sin(now * 12f) : 1f;
            for (int i = 0; i < 4; i++)
            {
                RectTransform t = _crossTicks[i].rectTransform;
                t.sizeDelta = new Vector2(3.5f, 13f) * s * lockScale;
                // Each tick stands on its own diagonal of the plus: up, right, down, left
                t.anchoredPosition = Quaternion.Euler(0f, 0f, -90f * i) * new Vector3(0f, gap + 6.5f * s, 0f);
                _crossTicks[i].color = col;
            }
            _crossDot.color = col;
            _crossDot.rectTransform.sizeDelta = Vector2.one * 4.5f * s;

            // The ring: the magazine, or the reload filling it up
            string label = "";
            bool ring = g != null;
            if (_crossRing.gameObject.activeSelf != ring)
            {
                _crossRing.gameObject.SetActive(ring);
                _crossRingBack.gameObject.SetActive(ring);
            }
            if (ring)
            {
                int mag = mine.Gun(mine.activeSlot).mag;
                float size = (gap + 21f * s) * 2f / 0.88f;
                _crossRing.rectTransform.sizeDelta = _crossRingBack.rectTransform.sizeDelta = Vector2.one * size;
                if (mine.reload01 > 0f)
                {
                    _crossRing.fillAmount = mine.reload01;
                    _crossRing.color = new Color(0.35f, 0.9f, 1f, 0.9f);
                }
                else
                {
                    _crossRing.fillAmount = Mathf.Clamp01(mag / (float)Mathf.Max(1, g.magazine));
                    bool low = mag <= Mathf.Max(1, g.magazine / 4);
                    _crossRing.color = low ? new Color(1f, 0.78f, 0.25f, 0.95f) : new Color(1f, 1f, 1f, 0.55f);
                    if (mag == 0)
                    {
                        label = mine.Ammo(g.ammo) > 0 ? (TouchControls.Active ? "RELOAD" : "[R] RELOAD") : "NO AMMO";
                        _crossRingBack.color = new Color(1f, 0.2f, 0.2f, 0.35f + 0.25f * Mathf.Sin(now * 10f));
                    }
                }
                if (mag > 0 || mine.reload01 > 0f) _crossRingBack.color = new Color(0.04f, 0.04f, 0.1f, 0.35f);
            }
            if (_crossLabel.text != label) _crossLabel.text = label;

            // Hit marker: a white flash on a hit, orange on a head shot, a bigger red burst on a knockout
            float koAge = (now - runner.MyKnockoutAt) / 0.45f, hitAge = (now - runner.MyHitAt) / 0.2f;
            bool ko = koAge < 1f, hit = ko || hitAge < 1f;
            float age = ko ? koAge : hitAge;
            Color hc = ko ? new Color(1f, 0.2f, 0.2f) : runner.MyHitHead ? new Color(1f, 0.6f, 0.15f) : Color.white;
            hc.a = 1f - age * age;
            for (int i = 0; i < 4; i++)
            {
                Image h = _hitTicks[i];
                if (h.gameObject.activeSelf != hit) h.gameObject.SetActive(hit);
                if (!hit) continue;
                float r = ((ko ? 13f : 9f) + age * (ko ? 12f : 5f)) * s;
                h.rectTransform.anchoredPosition = Quaternion.Euler(0f, 0f, -45f - 90f * i) * new Vector3(0f, r, 0f);
                h.rectTransform.sizeDelta = new Vector2(ko ? 4f : 3f, ko ? 15f : 11f) * s;
                h.color = hc;
            }
        }

        // ------------------------------------------------------------------ off-screen arrows

        private void BuildThreats(RectTransform root)
        {
            Vector2 mid = new Vector2(0.5f, 0.5f);
            _threatRoot = CreateStretch("Threats", root);
            _threatRoot.gameObject.AddComponent<Canvas>();
            for (int i = 0; i < _threats.Length; i++)
            {
                _threats[i] = CreateSpriteImage("Arrow" + i, _threatRoot, RushUi.GetArrowSprite(), mid, Vector2.zero, Vector2.one * 48f, Color.red);
                Outline o = _threats[i].gameObject.AddComponent<Outline>();
                o.effectColor = Ink;
                o.effectDistance = new Vector2(2f, -2f);
                _threats[i].gameObject.SetActive(false);
                _threatDist[i] = CreateText("ArrowDist" + i, _threatRoot, "", RushUi.Caption * 0.62f, Color.white, TextAlignmentOptions.Center, mid, Vector2.zero, new Vector2(100f, 26f), true);
                _threatDist[i].textWrappingMode = TextWrappingModes.NoWrap;
                _threatDist[i].gameObject.SetActive(false);
            }
            // Shot markers over the heads of fighters on screen who fire: a ring that pings out with each shot, a
            // "!" (two when close) and the distance
            for (int i = 0; i < _marks.Length; i++)
            {
                _marks[i] = CreateRect("Mark" + i, _threatRoot, mid, Vector2.zero, new Vector2(64f, 64f));
                _markRings[i] = CreateSpriteImage("Ring", _marks[i], RushUi.GetRingSprite(), mid, Vector2.zero, Vector2.one * 52f, Color.red);
                _markBangs[i] = CreateText("Bang", _marks[i], "!", RushUi.Label, Color.white, TextAlignmentOptions.Center, mid, new Vector2(0f, 1f), new Vector2(64f, 50f), true);
                _markBangs[i].textWrappingMode = TextWrappingModes.NoWrap;
                _markDist[i] = CreateText("Dist", _marks[i], "", RushUi.Caption * 0.6f, Color.white, TextAlignmentOptions.Center, mid, new Vector2(0f, -40f), new Vector2(100f, 24f), true);
                _markDist[i].textWrappingMode = TextWrappingModes.NoWrap;
                _marks[i].gameObject.SetActive(false);
            }
        }

        private readonly TextMeshProUGUI[] _threatDist = new TextMeshProUGUI[8];
        private readonly int[] _threatMetres = new int[8];
        private readonly RectTransform[] _marks = new RectTransform[8];
        private readonly Image[] _markRings = new Image[8];
        private readonly TextMeshProUGUI[] _markBangs = new TextMeshProUGUI[8], _markDist = new TextMeshProUGUI[8];
        private readonly int[] _markMetres = new int[8];

        private static readonly Color MarkClose = new Color(1f, 0.16f, 0.2f), MarkNear = new Color(1f, 0.55f, 0.15f), MarkFar = new Color(1f, 0.88f, 0.3f);

        /// <summary>
        /// Who is shooting, and how close (owner, 2026-12-01): a fighter who fires is marked with their distance,
        /// over their head when on screen, by an arrow at the screen's edge towards them when off it. Close is red,
        /// big and pulsing with "!!", near orange, far yellow and small. Whoever just hit you gets a big red mark.
        /// </summary>
        private void UpdateThreats(MatchRunner runner, MatchClient c, SnapFighter me)
        {
            CannonSettings cfg = CannonSettings.Current;
            Camera cam = runner.Cam != null ? runner.Cam.Cam : null;
            int used = 0, marked = 0;
            if ((cfg.offscreenArrows || cfg.shotMarkers) && cam != null && me.mode == FighterMode.Ground && !runner.MeOut)
            {
                float now = Time.time, scale = _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;
                Rect safe = Screen.safeArea;
                Vector2 centre = safe.center;
                float inset = 46f * scale, hx = safe.width * 0.5f - inset, hy = safe.height * 0.5f - inset;
                float head = 2.35f * cfg.fighterScale;
                for (int i = 0; i < c.FighterCount; i++)
                {
                    if (i == c.MyIndex) continue;
                    SnapFighter o = c.Fighters[i];
                    if (o.mode != FighterMode.Ground) continue;
                    float hitAge = now - runner.HitMeAt(i), shotAge = now - runner.ShotAt(i);
                    Vector3 to = o.position - me.position;
                    float dist = new Vector2(to.x, to.z).magnitude;
                    bool hurt = hitAge < 1.6f;
                    bool firing = cfg.shotMarkers && shotAge < 1.2f && dist < cfg.shotMarkerRange;
                    if (!hurt && !firing) continue;
                    int band = hurt || dist < cfg.shotMarkerBands.x ? 0 : dist < cfg.shotMarkerBands.y ? 1 : 2;
                    Color col = band == 0 ? MarkClose : band == 1 ? MarkNear : MarkFar;
                    col.a = hurt ? Mathf.Clamp01((1.6f - hitAge) / 0.6f) : Mathf.Clamp01((1.2f - shotAge) / 0.5f);
                    float size = hurt ? 1.3f : band == 0 ? 1.15f : band == 1 ? 0.92f : 0.7f;
                    float pulse = band == 0 ? 1f + 0.16f * Mathf.Sin(now * 17f) : 1f;
                    int metres = Mathf.RoundToInt(dist);

                    Vector3 sp = cam.WorldToScreenPoint(o.position + Vector3.up * head);
                    bool behind = sp.z < 0f;
                    if (behind) sp = new Vector3(2f * centre.x - sp.x, 2f * centre.y - sp.y, 0f);
                    if (!behind && safe.Contains(new Vector2(sp.x, sp.y)))
                    {
                        // On screen: the mark over their head, the ring pinging out on each shot
                        if (!cfg.shotMarkers || marked >= _marks.Length) continue;
                        int m = marked++;
                        RectTransform mark = _marks[m];
                        if (!mark.gameObject.activeSelf) mark.gameObject.SetActive(true);
                        mark.position = new Vector3(sp.x, sp.y + 26f * scale, 0f);
                        mark.localScale = Vector3.one * size * pulse;
                        float ping = Mathf.Clamp01(1f - Mathf.Min(shotAge, hitAge) / 0.3f);
                        _markRings[m].rectTransform.sizeDelta = Vector2.one * 50f * (1f + 0.45f * ping);
                        _markRings[m].color = col;
                        _markBangs[m].color = col;
                        string bang = band == 0 ? "!!" : "!";
                        if (_markBangs[m].text != bang) _markBangs[m].text = bang;
                        _markDist[m].color = new Color(1f, 1f, 1f, col.a);
                        if (_markMetres[m] != metres || _markDist[m].text.Length == 0)
                        {
                            _markMetres[m] = metres;
                            _markDist[m].text = metres + "m";
                        }
                        continue;
                    }
                    // Off screen: an arrow at the edge towards them, its size and colour by closeness, the distance inside it
                    if (!cfg.offscreenArrows || used >= _threats.Length) continue;
                    Vector2 d = new Vector2(sp.x, sp.y) - centre;
                    if (d.sqrMagnitude < 1f) continue;
                    float k = Mathf.Min(hx / Mathf.Max(1e-3f, Mathf.Abs(d.x)), hy / Mathf.Max(1e-3f, Mathf.Abs(d.y)));
                    Vector2 at = centre + d * k;
                    int u = used++;
                    Image a = _threats[u];
                    if (!a.gameObject.activeSelf) a.gameObject.SetActive(true);
                    a.rectTransform.position = new Vector3(at.x, at.y, 0f);
                    a.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
                    a.rectTransform.sizeDelta = Vector2.one * 50f * size * pulse;
                    a.color = col;
                    TextMeshProUGUI label = _threatDist[u];
                    if (!label.gameObject.activeSelf) label.gameObject.SetActive(true);
                    Vector2 inside = at - d.normalized * (40f * scale * size);
                    label.rectTransform.position = new Vector3(inside.x, inside.y, 0f);
                    label.color = new Color(1f, 1f, 1f, col.a);
                    if (_threatMetres[u] != metres || label.text.Length == 0)
                    {
                        _threatMetres[u] = metres;
                        label.text = metres + "m";
                    }
                }
            }
            for (int k = used; k < _threats.Length; k++)
            {
                if (_threats[k].gameObject.activeSelf) _threats[k].gameObject.SetActive(false);
                if (_threatDist[k].gameObject.activeSelf) _threatDist[k].gameObject.SetActive(false);
            }
            for (int k = marked; k < _marks.Length; k++)
                if (_marks[k].gameObject.activeSelf) _marks[k].gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ camera switch

        private void BuildCameraButton(RectTransform root)
        {
            Vector2 corner = new Vector2(1f, 1f);
            Button b = CreateButton("Camera", root, "CAM", null, RushUi.GlassLight, corner, Vector2.zero, new Vector2(190f, 50f), RushUi.Caption * 0.75f,
                () => Runner?.NextView(), out _, out _camLabel);
            _camButton = (RectTransform)b.transform;
            _camGroup = b.gameObject.AddComponent<CanvasGroup>();
            _camHint = CreateText("CameraHint", root, "", RushUi.Caption * 0.7f, RushUi.Muted, TextAlignmentOptions.Center, corner, Vector2.zero, new Vector2(260f, 30f), true);
            _camHint.textWrappingMode = TextWrappingModes.NoWrap;
            _camHintGroup = _camHint.gameObject.AddComponent<CanvasGroup>();
        }

        private void UpdateCameraButton(MatchRunner runner, SnapFighter me)
        {
            FollowCamera cam = runner.Cam;
            if (cam == null) return;
            // Hidden while there is one camera (isometric default, or cameraSwitch off)
            bool allowed = CannonSettings.Current.cameraSwitch;
            bool touch = TouchControls.Active;
            SetActive(_camButton.gameObject, touch && allowed);
            SetActive(_camHint.gameObject, !touch && allowed);
            if (!allowed) return;
            string title = cam.Rig.title;
            if (touch)
            {
                string label = "CAM · " + title;
                if (_camLabel != null && _camLabel.text != label) _camLabel.text = label;
            }
            else
            {
                string hint = "[V] CAMERA · " + title;
                if (_camHint.text != hint) _camHint.text = hint;
            }
            if (runner.ViewChangedAt > _viewNoticeAt)
            {
                _viewNoticeAt = runner.ViewChangedAt;
                ShowNotice("CAMERA: " + runner.ViewTitle, 1.4f);
            }
        }
    }
}
