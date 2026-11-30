using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CannonCity
{
    /// <summary>
    /// Touch controls (GDD "Controls", phone column): a floating move stick on the left half, a floating aim stick on
    /// the right half (pushed to the edge it fires), and buttons for fire, jump, crouch, scope, reload, heal, the
    /// grenade (hold, drag the landing circle, let go) and pick up. On the cannon a drag anywhere moves the landing
    /// ring and letting go fires; in flight the left stick steers and DIVE lands sooner. Everything is written to
    /// TouchControls, which the game reads. Also the results card.
    /// </summary>
    public partial class RushHud
    {
        private RectTransform _touchRoot;
        private RectTransform _leftBase, _leftKnob, _rightBase, _rightKnob;
        private HoldButton _fire, _jump, _crouch, _scope, _grenade, _dive;
        private GameObject _reload, _heal, _use;
        private TextMeshProUGUI _useLabel;
        private int _leftFinger = -1, _rightFinger = -1, _cannonFinger = -1;
        private Vector2 _leftOrigin, _rightOrigin, _cannonLast;
        private bool _crouchOn, _scopeOn;
        private const float StickRadius = 110f;

        private RectTransform _results;
        private TextMeshProUGUI _resultTitle, _resultPlace, _resultStats;
        private GameObject _watchButton;
        private bool _resultsHidden;
        private int _resultsMatch = -1;
        private bool _breakRunning;

        private void BuildTouch(RectTransform root)
        {
            _touchRoot = CreateStretch("Touch", root);
            _leftBase = CreateSpriteImage("LeftBase", _touchRoot, RushUi.GetRingSprite(), Vector2.zero, Vector2.zero, Vector2.one * StickRadius * 2f, new Color(1f, 1f, 1f, 0.35f)).rectTransform;
            _leftKnob = CreateSpriteImage("LeftKnob", _touchRoot, RushUi.GetSoftSprite(), Vector2.zero, Vector2.zero, Vector2.one * 90f, new Color(1f, 1f, 1f, 0.55f)).rectTransform;
            _rightBase = CreateSpriteImage("RightBase", _touchRoot, RushUi.GetRingSprite(), Vector2.zero, Vector2.zero, Vector2.one * StickRadius * 2f, new Color(1f, 0.5f, 0.4f, 0.35f)).rectTransform;
            _rightKnob = CreateSpriteImage("RightKnob", _touchRoot, RushUi.GetSoftSprite(), Vector2.zero, Vector2.zero, Vector2.one * 90f, new Color(1f, 0.55f, 0.45f, 0.6f)).rectTransform;
            foreach (RectTransform r in new[] { _leftBase, _leftKnob, _rightBase, _rightKnob })
            {
                r.anchorMin = r.anchorMax = Vector2.zero;
                r.gameObject.SetActive(false);
            }

            _fire = Hold("Fire", "FIRE", RushUi.Red, new Vector2(1f, 0f), new Vector2(-120f, 150f), 150f);
            _jump = Hold("Jump", "JUMP", RushUi.Blue, new Vector2(1f, 0f), new Vector2(-260f, 80f), 96f);
            _crouch = Hold("Crouch", "CROUCH", RushUi.Violet, new Vector2(1f, 0f), new Vector2(-270f, 200f), 96f);
            _scope = Hold("Scope", "SCOPE", RushUi.Cyan, new Vector2(1f, 0f), new Vector2(-120f, 300f), 96f);
            _grenade = Hold("Grenade", "NADE", RushUi.Orange, new Vector2(1f, 0f), new Vector2(-250f, 330f), 96f);
            _dive = Hold("Dive", "DIVE", RushUi.Orange, new Vector2(1f, 0f), new Vector2(-130f, 160f), 150f);
            _crouch.onDown = () => _crouchOn = !_crouchOn;
            _scope.onDown = () => _scopeOn = !_scopeOn;
            _grenade.onUp = () => TouchControls.ThrowRelease = true;
            _reload = CreatePressButton("Reload", _touchRoot, "RELOAD", null, RushUi.GlassLight, new Vector2(1f, 0f), new Vector2(-380f, 80f),
                new Vector2(130f, 72f), RushUi.Caption, () => TouchControls.ReloadTap = true, out _).gameObject;
            _heal = CreatePressButton("Heal", _touchRoot, "HEAL", null, RushUi.Green, new Vector2(1f, 0f), new Vector2(-380f, 170f),
                new Vector2(130f, 72f), RushUi.Caption, () => TouchControls.HealTap = true, out _).gameObject;
            Button use = CreatePressButton("Use", _touchRoot, "PICK UP", null, RushUi.Gold, new Vector2(0.5f, 0f), new Vector2(0f, 460f),
                new Vector2(360f, RushUi.Touch), RushUi.Label, () => TouchControls.UseTap = true, out Image face);
            _use = use.gameObject;
            _useLabel = face.GetComponentInChildren<TextMeshProUGUI>();
            _use.SetActive(false);
            _touchRoot.gameObject.SetActive(false);
        }

        private HoldButton Hold(string name, string label, Color color, Vector2 anchor, Vector2 pos, float size)
        {
            Button b = CreateButton(name, _touchRoot, label, null, color, anchor, pos, new Vector2(size, size * 0.8f), RushUi.Caption, null, out _, out _);
            return b.gameObject.AddComponent<HoldButton>();
        }

        private void LayoutTouch(bool portrait)
        {
            if (_use == null) return;
            ((RectTransform)_use.transform).anchoredPosition = new Vector2(0f, portrait ? 640f : 260f);
        }

        private void UpdateUseButton(bool show, string label)
        {
            bool on = show && TouchControls.Active;
            if (_use.activeSelf != on) _use.SetActive(on);
            if (on && _useLabel != null && _useLabel.text != label) _useLabel.text = label;
        }

        private void UpdateTouch(MatchRunner runner)
        {
            MatchClient c = runner != null ? runner.Client : null;
            bool inMatch = runner != null && runner.Playing && c != null && c.InMatch && c.HasSnapshot && c.MyIndex >= 0 && c.MyIndex < c.FighterCount;
            bool on = inMatch && TouchControls.Active;
            if (_touchRoot.gameObject.activeSelf != on) _touchRoot.gameObject.SetActive(on);
            if (!on)
            {
                ClearTouch();
                return;
            }
            FighterMode mode = c.Fighters[c.MyIndex].mode;
            bool ground = mode == FighterMode.Ground || mode == FighterMode.Deck;
            bool fight = mode == FighterMode.Ground;
            SetActive(_fire.gameObject, ground);
            SetActive(_jump.gameObject, ground);
            SetActive(_crouch.gameObject, fight);
            SetActive(_scope.gameObject, fight);
            SetActive(_grenade.gameObject, fight && c.Me.grenades > 0);
            SetActive(_reload, fight);
            SetActive(_heal, fight && (c.Me.bandages > 0 || c.Me.medkits > 0));
            SetActive(_dive.gameObject, mode == FighterMode.Flying);

            Vector2 move = Vector2.zero, aim = Vector2.zero;
            bool aimHeld = false;
            float scale = _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;
            bool cannon = mode == FighterMode.Cannon;
            bool leftSeen = false, rightSeen = false, cannonSeen = false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                bool began = t.phase == TouchPhase.Began;
                if (began && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(t.fingerId)) continue;
                bool ended = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                if (cannon)
                {
                    if (began && _cannonFinger < 0) { _cannonFinger = t.fingerId; _cannonLast = t.position; }
                    if (t.fingerId != _cannonFinger) continue;
                    cannonSeen = true;
                    TouchControls.CannonDrag += t.position - _cannonLast;
                    _cannonLast = t.position;
                    if (ended) { TouchControls.CannonRelease = true; _cannonFinger = -1; }
                    continue;
                }
                if (began)
                {
                    if (t.position.x < Screen.width * 0.5f && _leftFinger < 0) { _leftFinger = t.fingerId; _leftOrigin = t.position; }
                    else if (t.position.x >= Screen.width * 0.5f && _rightFinger < 0 && ground) { _rightFinger = t.fingerId; _rightOrigin = t.position; }
                }
                if (t.fingerId == _leftFinger)
                {
                    leftSeen = !ended;
                    move = Stick(t.position - _leftOrigin, scale);
                    if (ended) _leftFinger = -1;
                    else PlaceStick(_leftBase, _leftKnob, _leftOrigin, move, scale);
                }
                else if (t.fingerId == _rightFinger)
                {
                    rightSeen = !ended;
                    aim = Stick(t.position - _rightOrigin, scale);
                    aimHeld = !ended;
                    if (ended) _rightFinger = -1;
                    else PlaceStick(_rightBase, _rightKnob, _rightOrigin, aim, scale);
                }
            }
            if (!leftSeen) _leftFinger = -1;
            if (!rightSeen) _rightFinger = -1;
            if (!cannonSeen && _cannonFinger >= 0) { TouchControls.CannonRelease = true; _cannonFinger = -1; }
            SetActive(_leftBase.gameObject, leftSeen);
            SetActive(_leftKnob.gameObject, leftSeen);
            SetActive(_rightBase.gameObject, rightSeen);
            SetActive(_rightKnob.gameObject, rightSeen);

            TouchControls.Move = move;
            TouchControls.Aim = aim;
            TouchControls.AimHeld = aimHeld;
            TouchControls.FireHeld = _fire.held && _fire.gameObject.activeSelf;
            TouchControls.Jump = (_jump.held && _jump.gameObject.activeSelf) || (_dive.held && _dive.gameObject.activeSelf);
            if (!fight) _crouchOn = _scopeOn = false;
            TouchControls.Crouch = _crouchOn;
            TouchControls.Scope = _scopeOn;
            TouchControls.ThrowHeld = _grenade.held && _grenade.gameObject.activeSelf;
            TouchControls.ThrowDrag = _grenade.drag;
        }

        private static Vector2 Stick(Vector2 deltaPixels, float scale)
        {
            Vector2 d = deltaPixels / (StickRadius * scale);
            return d.sqrMagnitude > 1f ? d.normalized : d;
        }

        private void PlaceStick(RectTransform b, RectTransform knob, Vector2 originPixels, Vector2 value, float scale)
        {
            RectTransform parent = (RectTransform)b.parent;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, originPixels, null, out Vector2 local);
            Vector2 offset = local + parent.rect.size * parent.pivot;
            b.anchoredPosition = offset;
            knob.anchoredPosition = offset + value * StickRadius;
        }

        private void ClearTouch()
        {
            _leftFinger = _rightFinger = _cannonFinger = -1;
            TouchControls.Move = TouchControls.Aim = Vector2.zero;
            TouchControls.AimHeld = TouchControls.FireHeld = TouchControls.Jump = TouchControls.ThrowHeld = false;
        }

        private static void SetActive(GameObject go, bool on)
        {
            if (go.activeSelf != on) go.SetActive(on);
        }

        // ------------------------------------------------------------------ results

        private void BuildResults(RectTransform root)
        {
            _results = CreateGlassCard("Results", root, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(600f, 440f), RushUi.Gold, true);
            _resultTitle = CreateText("Title", _results, "", RushUi.Heading, RushUi.Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(560f, 60f), true);
            _resultPlace = CreateText("Place", _results, "", RushUi.Title * 1.6f, RushUi.Text, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(560f, 100f), true);
            _resultStats = CreateBody("Stats", _results, "", RushUi.Body, RushUi.Text, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -230f), new Vector2(560f, 80f));
            CreateButton("Again", _results, "PLAY AGAIN", null, RushUi.Green, new Vector2(0.5f, 0f), new Vector2(0f, 110f),
                new Vector2(340f, RushUi.Touch * 1.1f), RushUi.Heading, PlayAgain);
            _watchButton = CreateButton("Watch", _results, "KEEP WATCHING", null, RushUi.Blue, new Vector2(0.5f, 0f), new Vector2(0f, 36f),
                new Vector2(260f, 60f), RushUi.Caption, () => _resultsHidden = true).gameObject;
            _results.gameObject.SetActive(false);
        }

        private void UpdateResults(MatchRunner runner)
        {
            MatchClient c = runner != null ? runner.Client : null;
            if (runner == null || c == null || !runner.Playing)
            {
                SetActive(_results.gameObject, false);
                return;
            }
            if (_resultsMatch != c.MatchNumber)
            {
                _resultsMatch = c.MatchNumber;
                _resultsHidden = false;
            }
            // After a short look at what happened: 2.5 s after a knockout, 3 s after the end
            bool show = !_breakRunning && ((runner.MeOut && Time.time - runner.MeOutAt > 2.5f && !_resultsHidden) || (runner.Over && Time.time - runner.OverAt > 3f));
            SetActive(_results.gameObject, show);
            if (!show) return;
            SetActive(_watchButton, !runner.Over);
            PrivateState me = c.Me;
            int place = runner.Won ? 1 : Mathf.Max(1, runner.Placement);
            _resultTitle.text = runner.Won ? "LAST ONE STANDING!" : runner.MeOut ? "KNOCKED OUT" : "MATCH OVER";
            _resultPlace.text = "#" + place + "<size=50%> / " + c.Roster.Length + "</size>";
            string by = runner.MeOut ? "by " + (runner.KnockedOutBy.IsValid ? c.NameOf(runner.KnockedOutBy) : "the gas") + "\n" : "";
            _resultStats.text = by + me.knockouts + " knockouts · " + me.damage + " damage";
        }

        /// <summary>Between matches a commercial break may run (never during a match, never before the first, GDD).</summary>
        private void PlayAgain()
        {
            MatchRunner runner = Runner;
            if (runner == null || _breakRunning) return;
            _breakRunning = true;
            Portals.Current.CommercialBreak(() =>
            {
                _breakRunning = false;
                runner.Play();
            });
        }
    }

    /// <summary>A button that reports being held and how far the finger dragged since the press (fire, grenade).</summary>
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
    {
        public bool held;
        public Vector2 drag;
        public Action onDown, onUp;

        public void OnPointerDown(PointerEventData e)
        {
            held = true;
            drag = Vector2.zero;
            onDown?.Invoke();
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!held) return;
            held = false;
            onUp?.Invoke();
        }

        public void OnDrag(PointerEventData e) => drag += e.delta;

        private void OnDisable()
        {
            if (held) onUp?.Invoke();
            held = false;
        }
    }
}
