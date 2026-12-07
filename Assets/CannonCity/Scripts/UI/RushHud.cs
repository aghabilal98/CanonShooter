using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CannonCity
{
    /// <summary>
    /// The game's screen-space UI, built in code on a 1280 x 720 design canvas (720 wide in portrait). Shared helpers
    /// live in RushHudPrimitives.cs. Screens: home (PLAY), the match HUD (RushHud.Match.cs), touch controls
    /// (RushHud.Touch.cs) and the results card. It reads the game through CannonGame.Instance and never changes game
    /// state except through <see cref="MatchRunner.Play"/> and the controls (TouchControls).
    /// </summary>
    public partial class RushHud
    {
        private Canvas _canvas;
        private CanvasScaler _scaler;
        private RectTransform _safeRoot;
        private int _lastScreenWidth, _lastScreenHeight;
        private int _layoutScreenWidth, _layoutScreenHeight;

        private RectTransform _home;
        private TextMeshProUGUI _homeInfo;
        private TextMeshProUGUI _soundLabel;
        private TextMeshProUGUI _notice;
        private TextMeshProUGUI _dev;
        private float _noticeUntil, _nextRefresh;
        private int _frames;
        private float _fpsTime, _fps;
        private bool _showDev;
        private readonly StringBuilder _text = new StringBuilder(512);

        private MatchRunner Runner => CannonGame.Instance != null ? CannonGame.Instance.Match : null;

        private void Awake() => BuildUI();

        public void BuildUI()
        {
            if (_canvas != null) return;
            // Landscape on touch devices for now (settings: phoneOrientation); the layout follows the screen either way
            RushScreenLayout.PreferDeviceOrientation();
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                GameObject es = new GameObject("EventSystem");
                es.transform.SetParent(transform, false);
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            GameObject canvasObject = new GameObject("CannonCanvas");
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 50;
            _scaler = canvasObject.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasObject.AddComponent<GraphicRaycaster>();
            RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();

            _safeRoot = CreateStretch("SafeArea", canvasRect);
            ApplySafeArea(true);
            TouchControls.Active = RushScreenLayout.IsTouchPrimary;
            _showDev = CannonSettings.Current.showFps || (Application.absoluteURL ?? "").Contains("fps=1");

            BuildMatchHud(_safeRoot);
            BuildTutorial(_matchRoot);
            BuildTouch(_safeRoot);
            BuildResults(_safeRoot);
            BuildHome(_safeRoot);

            _notice = CreateText("Notice", _safeRoot, "", RushUi.Heading, RushUi.Gold, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1000f, 60f), true);
            _notice.gameObject.SetActive(false);
            _dev = CreateText("Dev", _safeRoot, "", RushUi.Caption * 0.8f, RushUi.Muted, TextAlignmentOptions.BottomLeft,
                new Vector2(0f, 0f), new Vector2(330f, 16f), new Vector2(640f, 30f), true);
            _dev.gameObject.SetActive(_showDev);
            BuildTurnCard((RectTransform)_canvas.transform);
            ApplyOrientation(true);
        }

        private RectTransform _turn, _turnPhone;

        /// <summary>
        /// Landscape only on touch devices for now (owner, 2026-12-02): a full-screen card over everything, shown while
        /// the device is held upright, with a phone that tips over to show which way to turn it. Browsers lock the
        /// orientation only in fullscreen (iOS never), so this is what holds most phones to landscape.
        /// </summary>
        private void BuildTurnCard(RectTransform root)
        {
            _turn = (RectTransform)CreateFullScreenLayer("TurnYourPhone", root, new Color(0.03f, 0.05f, 0.11f, 0.97f)).transform;
            _turn.GetComponent<Image>().raycastTarget = true;
            _turnPhone = CreateRect("Phone", _turn, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(150f, 260f));
            CreatePanel("Body", _turnPhone, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 260f), RushUi.Gold);
            CreatePanel("Screen", _turnPhone, new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(122f, 200f), RushUi.GlassSolid);
            CreatePanel("Button", _turnPhone, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(34f, 10f), RushUi.Darker(RushUi.Gold), true);
            CreateText("Title", _turn, "TURN YOUR PHONE", RushUi.Title, RushUi.Gold, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(640f, 80f), true);
            CreateText("Line", _turn, "Cannon City plays sideways", RushUi.Label, RushUi.Muted, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -180f), new Vector2(640f, 60f), true);
            _turn.gameObject.SetActive(false);
        }

        private void UpdateTurnCard()
        {
            bool turn = RushScreenLayout.ShouldTurn;
            if (_turn.gameObject.activeSelf != turn) _turn.gameObject.SetActive(turn);
            if (!turn) return;
            // Upright, tip over a quarter turn, hold, tip back: every 2.4 s
            float c = Mathf.Repeat(Time.unscaledTime / 2.4f, 1f);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.4f, c)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 0.95f, c)));
            _turnPhone.localEulerAngles = new Vector3(0f, 0f, -90f * k);
        }

        private void Update()
        {
            ApplySafeArea(false);
            ApplyOrientation(false);
            UpdateTurnCard();
            // A touch screen that did not say so (a touch laptop): the touch layout from the first touch on
            if (Input.touchCount > 0 && !TouchControls.Active)
            {
                TouchControls.Active = true;
                ApplyOrientation(true);
            }

            _frames++;
            _fpsTime += Time.unscaledDeltaTime;
            if (_fpsTime >= 0.5f)
            {
                _fps = _frames / _fpsTime;
                _frames = 0;
                _fpsTime = 0f;
            }

            MatchRunner runner = Runner;
            bool playing = runner != null && runner.Playing;
            if (_home.gameObject.activeSelf == playing) _home.gameObject.SetActive(!playing);
            UpdateMatchHud(runner);
            UpdateTutorial(runner);
            UpdateTouch(runner);
            UpdateResults(runner);

            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + 0.25f;
                RefreshHome();
                RefreshDev(runner);
            }
            if (_notice.gameObject.activeSelf && Time.unscaledTime > _noticeUntil) _notice.gameObject.SetActive(false);
        }

        private void ApplySafeArea(bool force)
        {
            if (_safeRoot == null || Screen.width <= 0 || Screen.height <= 0) return;
            if (!force && _lastScreenWidth == Screen.width && _lastScreenHeight == Screen.height) return;
            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;
            Rect a = Screen.safeArea;
            _safeRoot.anchorMin = new Vector2(a.xMin / Screen.width, a.yMin / Screen.height);
            _safeRoot.anchorMax = new Vector2(a.xMax / Screen.width, a.yMax / Screen.height);
            _safeRoot.offsetMin = _safeRoot.offsetMax = Vector2.zero;
        }

        private void ApplyOrientation(bool force)
        {
            if (!force && Screen.width == _layoutScreenWidth && Screen.height == _layoutScreenHeight) return;
            _layoutScreenWidth = Screen.width;
            _layoutScreenHeight = Screen.height;

            bool portrait = RushScreenLayout.IsPortrait;
            if (_scaler != null)
            {
                // The short side sets the scale: 720 design units on phones, up to 900 on big windows
                float cssShortSide = Mathf.Min(Screen.width, Screen.height) / RushScreenLayout.PixelRatio;
                float units = RushScreenLayout.CanvasShortSide(cssShortSide);
                _scaler.referenceResolution = portrait ? new Vector2(units, 1280f) : new Vector2(1280f, units);
                _scaler.matchWidthOrHeight = portrait ? 0f : 1f;
            }
            LayoutMatchHud(portrait);
            LayoutTutorial(portrait);
            LayoutTouch(portrait);
        }

        // ------------------------------------------------------------------ home

        private void BuildHome(RectTransform root)
        {
            _home = CreateStretch("Home", root);
            CreateText("Title", _home, "CANNON CITY", RushUi.Title * 1.5f, RushUi.Gold, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(900f, 110f), true);
            int fighters = CannonSettings.Current.lobbySize;
            CreateText("Subtitle", _home, CannonSettings.Current.matchMode == MatchMode.Brawl ? fighters + " FIGHTERS · FIRED FROM CANNONS · MOST KNOCKOUTS WINS" : fighters + " FIGHTERS · ONE CANNON EACH · LAST ONE STANDING", RushUi.Label, RushUi.Text, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(700f, 80f), true);

            RectTransform card = CreateGlassCard("Card", _home, new Vector2(0.5f, 0f), new Vector2(0f, 230f), new Vector2(620f, 330f), RushUi.Gold);
            _homeInfo = CreateBody("Info", card, "", RushUi.Body, RushUi.Text, TextAlignmentOptions.Top,
                new Vector2(0.5f, 1f), new Vector2(0f, -95f), new Vector2(560f, 120f));
            CreateButton("Play", card, "PLAY", null, RushUi.Green, new Vector2(0.5f, 0f), new Vector2(0f, 120f),
                new Vector2(380f, RushUi.Touch * 1.3f), RushUi.Heading, () => Runner?.Play());
            CreateButton("Sound", card, "SOUND", null, RushUi.Blue, new Vector2(0.5f, 0f), new Vector2(0f, 38f),
                new Vector2(220f, 64f), RushUi.Caption, ToggleSound, out _, out _soundLabel);
            BuildMeta(card);
            RefreshHome();
        }

        private void RefreshHome()
        {
            if (_homeInfo == null || !_home.gameObject.activeSelf) return;
            CannonGame game = CannonGame.Instance;
            NetServices net = game != null ? game.Net : null;
            _text.Clear();
            if (net != null && net.Identity != null) _text.Append("<color=#FFC83D>").Append(net.Identity.DisplayName).Append("</color>");
            _text.Append("  <color=#FFD24A>").Append(Coins.Total).Append(" COINS</color>\n");
            _text.Append(TouchControls.Active
                ? "Left stick: move · right stick: aim, push to the edge to fire"
                : "WASD move · mouse aim · click fire · G throw · E pick up · R reload · H heal · Q board · B dance");
            _homeInfo.text = _text.ToString();
            if (_soundLabel != null) _soundLabel.text = RushAudio.Muted ? "SOUND OFF" : "SOUND ON";
            RefreshMeta();
        }

        private void RefreshDev(MatchRunner runner)
        {
            if (!_showDev || _dev == null) return;
            _text.Clear();
            _text.Append(Mathf.RoundToInt(_fps)).Append(" FPS · ").Append(Screen.width).Append('x').Append(Screen.height);
            // The quality ladder's rung (RushPerformance): 0 is the top
            _text.Append(" · q").Append(RushPerformance.Rung).Append('/').Append(RushPerformance.Rungs - 1).Append(' ').Append(RushPerformance.Tier.name);
            if (runner != null && runner.Session != null)
            {
                MatchClient c = runner.Client;
                INetBackend b = runner.Session.Backend;
                _text.Append(" · ").Append(b.Kind).Append(" ping ").Append(Mathf.RoundToInt(b.PingMs(b.LocalPeer))).Append(" ms");
                if (runner.Host != null) _text.Append(" · up ").Append((runner.Host.BytesPerSecond / 1024f).ToString("0.0")).Append(" KB/s");
                if (c != null && c.InMatch) _text.Append(" · corr ").Append(c.LastCorrection.ToString("0.00")).Append(" m");
            }
            _dev.text = _text.ToString();
        }

        private void ToggleSound()
        {
            RushAudio.Muted = !RushAudio.Muted;
            RefreshHome();
        }

        private void ShowNotice(string message, float seconds = 2.5f)
        {
            if (_notice == null) return;
            _notice.text = message;
            _notice.gameObject.SetActive(true);
            _noticeUntil = Time.unscaledTime + seconds;
        }
    }
}
