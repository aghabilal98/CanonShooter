using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CannonCity
{
    /// <summary>
    /// Touch controls (GDD "Controls", phone column): a floating move stick on the left half, a floating aim stick on
    /// the right half (pushed to the edge it fires), and buttons for fire, jump, crouch, scope, reload, heal, the
    /// grenade (hold, drag the landing circle, let go) and pick up (ENTER next to a cannon on the deck). On the cannon
    /// a finger held anywhere aims, its drag draws the flight and letting go fires (a quick tap does not); in flight the left stick steers and DIVE lands sooner. Everything is written to
    /// TouchControls, which the game reads. Also the results card.
    /// </summary>
    public partial class RushHud
    {
        private RectTransform _touchRoot;
        private RectTransform _leftBase, _leftKnob, _rightBase, _rightKnob;
        private HoldButton _fire, _jump, _crouch, _scope, _grenade, _dive;
        private GameObject _reload, _heal, _use, _dance, _board;
        private TextMeshProUGUI _boardLabel;
        private TextMeshProUGUI _useLabel;
        private int _leftFinger = -1, _rightFinger = -1, _cannonFinger = -1;
        private Vector2 _leftOrigin, _rightOrigin, _cannonLast;
        private bool _crouchOn, _scopeOn;
        private const float StickRadius = 110f;

        private RectTransform _results;
        private TextMeshProUGUI _resultTitle, _resultPlace, _resultStats;
        private GameObject _watchButton, _doubleButton;
        private RectTransform _againButton;
        private TextMeshProUGUI _doubleLabel;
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
            _grenade = Hold("Grenade", "THROW", RushUi.Orange, new Vector2(1f, 0f), new Vector2(-250f, 330f), 96f);
            _dive = Hold("Dive", "DIVE", RushUi.Orange, new Vector2(1f, 0f), new Vector2(-130f, 160f), 150f);
            _crouch.onDown = () => _crouchOn = !_crouchOn;
            _scope.onDown = () => _scopeOn = !_scopeOn;
            _grenade.onUp = () => TouchControls.ThrowRelease = true;
            // Above SCOPE and THROW, so the cluster stays 330 units wide and the stats bar fits beside it on a 16:9 phone
            // (session 11: they sat 445 in from the edge, under the bar's right end)
            _reload = CreatePressButton("Reload", _touchRoot, "RELOAD", null, RushUi.GlassLight, new Vector2(1f, 0f), new Vector2(-120f, 400f),
                new Vector2(130f, 72f), RushUi.Caption, () => TouchControls.ReloadTap = true, out _).gameObject;
            _heal = CreatePressButton("Heal", _touchRoot, "HEAL", null, RushUi.Green, new Vector2(1f, 0f), new Vector2(-265f, 420f),
                new Vector2(130f, 72f), RushUi.Caption, () => TouchControls.HealTap = true, out _).gameObject;
            // Emotes (session 14): each tap dances the next of three; at the left edge, above where the move stick lives
            _dance = CreatePressButton("Dance", _touchRoot, "DANCE", null, RushUi.Violet, new Vector2(0f, 0.5f), new Vector2(90f, 70f),
                new Vector2(130f, 64f), RushUi.Caption, () => TouchControls.EmoteTap = true, out _).gameObject;
            // The skateboard (session 19): on and off, just above DANCE
            _board = CreatePressButton("Board", _touchRoot, "BOARD", null, RushUi.Cyan, new Vector2(0f, 0.5f), new Vector2(90f, 150f),
                new Vector2(130f, 64f), RushUi.Caption, () => TouchControls.BoardTap = true, out Image boardFace).gameObject;
            _boardLabel = boardFace.GetComponentInChildren<TextMeshProUGUI>();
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
            SetActive(_grenade.gameObject, fight && c.Me.throwables > 0);
            SetActive(_reload, fight);
            SetActive(_heal, fight && (c.Me.bandages > 0 || c.Me.medkits > 0));
            SetActive(_dance, ground && CannonSettings.Current.emoteSeconds > 0f && !c.Tutorial);
            SetActive(_board, ground && CannonSettings.Current.board);
            if (_boardLabel != null)
            {
                string boardText = c.Fighters[c.MyIndex].Has(SnapFlags.Board) ? "GET OFF" : "BOARD";
                if (_boardLabel.text != boardText) _boardLabel.text = boardText;
            }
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
            TouchControls.CannonHeld = _cannonFinger >= 0;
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
            TouchControls.AimHeld = TouchControls.FireHeld = TouchControls.Jump = TouchControls.ThrowHeld = TouchControls.CannonHeld = false;
        }

        private static void SetActive(GameObject go, bool on)
        {
            if (go.activeSelf != on) go.SetActive(on);
        }

        // ------------------------------------------------------------------ results

        private void BuildResults(RectTransform root)
        {
            _results = CreateGlassCard("Results", root, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(620f, 660f), RushUi.Gold, true);
            _resultTitle = CreateText("Title", _results, "", RushUi.Heading, RushUi.Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(580f, 60f), true);
            _resultPlace = CreateText("Place", _results, "", RushUi.Title * 1.5f, RushUi.Text, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(580f, 96f), true);
            // Your total and, in a brawl, the top five
            _resultStats = CreateBody("Stats", _results, "", RushUi.Body, RushUi.Text, TextAlignmentOptions.Top, new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(580f, 300f));
            _againButton = CreateButton("Again", _results, "PLAY AGAIN", null, RushUi.Green, new Vector2(0.5f, 0f), new Vector2(0f, 110f),
                new Vector2(340f, RushUi.Touch * 1.1f), RushUi.Heading, PlayAgain).GetComponent<RectTransform>();
            // A rewarded video that pays the match's coins again (it says what it pays)
            _doubleButton = CreateButton("Double", _results, "DOUBLE COINS", null, RushUi.Gold, new Vector2(0.5f, 0f), new Vector2(170f, 110f),
                new Vector2(250f, RushUi.Touch * 1.1f), RushUi.Caption, DoubleCoins, out _, out _doubleLabel).gameObject;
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
            // After a short look at what happened: 2.5 s after a knockout (battle royale: you are out), 3 s after the end
            bool show = !_breakRunning && ((!c.Brawl && runner.MeOut && Time.time - runner.MeOutAt > 2.5f && !_resultsHidden) || (runner.Over && Time.time - runner.OverAt > 3f));
            SetActive(_results.gameObject, show);
            if (!show) return;
            SetActive(_watchButton, !runner.Over);
            // DOUBLE COINS beside PLAY AGAIN while it can pay (an ad network, coins paid, not doubled yet)
            bool canDouble = CannonSettings.Current.rewardedDoubleCoins && Portals.Current.RewardedAdsAvailable &&
                             runner.MatchCoins > 0 && !runner.CoinsDoubled;
            SetActive(_doubleButton, canDouble);
            _againButton.anchoredPosition = new Vector2(canDouble ? -135f : 0f, 110f);
            if (canDouble) _doubleLabel.text = "WATCH AD\n+" + runner.MatchCoins + " COINS";
            PrivateState me = c.Me;
            // The first-match training (RushHud.Tutorial.cs)
            if (c.Tutorial)
            {
                TutorialResults(runner);
                return;
            }
            SetAgainLabel("PLAY AGAIN");
            if (c.Brawl)
            {
                BrawlResults(runner, c);
                return;
            }
            int place = runner.Won ? 1 : Mathf.Max(1, runner.Placement);
            _resultTitle.text = runner.Won ? "LAST ONE STANDING!" : runner.MeOut ? "KNOCKED OUT" : "MATCH OVER";
            _resultPlace.text = "#" + place + "<size=50%> / " + c.Roster.Length + "</size>";
            string by = runner.MeOut ? "by " + (runner.KnockedOutBy.IsValid ? c.NameOf(runner.KnockedOutBy) : "the gas") + "\n" : "";
            _resultStats.text = CoinsLine(runner) + ProgressLine(runner) + by + me.knockouts + " knockouts · " + me.damage + " damage";
        }

        /// <summary>The match's coins at the top of the end card, and the total.</summary>
        private static string CoinsLine(MatchRunner runner) =>
            runner.MatchCoins <= 0 ? "" :
            "<color=#FFD24A><b>+" + (runner.CoinsDoubled ? runner.MatchCoins * 2 + " COINS (DOUBLED!)" : runner.MatchCoins + " COINS") +
            "</b></color>  <size=80%>· " + Coins.Total + " in all</size>\n";

        /// <summary>The rewarded video for DOUBLE COINS (only on a player's press; pays only when watched through).</summary>
        private void DoubleCoins()
        {
            MatchRunner runner = Runner;
            if (runner == null || _breakRunning || runner.CoinsDoubled) return;
            _breakRunning = true;
            Portals.Current.RewardedBreak("double_coins", watched =>
            {
                _breakRunning = false;
                if (watched) runner.DoubleCoins();
                else ShowNotice("NO COINS: THE VIDEO DID NOT FINISH");
            });
        }

        private readonly List<int> _order = new List<int>(64);

        /// <summary>The brawl's end: your place, your total knockouts and the top five by knockouts.</summary>
        private void BrawlResults(MatchRunner runner, MatchClient c)
        {
            int n = c.FighterCount;
            int myRank = runner.RankOf(c.MyIndex);
            SnapFighter mine = c.Fighters[c.MyIndex];
            _resultTitle.text = runner.Won ? "YOU WIN!" : "TIME UP!";
            _resultPlace.text = "#" + myRank + "<size=50%> / " + n + "</size>";
            _order.Clear();
            for (int i = 0; i < n; i++) _order.Add(i);
            _order.Sort((x, y) => runner.RankOf(x).CompareTo(runner.RankOf(y)));
            System.Text.StringBuilder sb = new System.Text.StringBuilder(256);
            sb.Append(CoinsLine(runner));
            sb.Append(ProgressLine(runner));
            sb.Append("<size=120%><b>").Append(mine.kills).Append(mine.kills == 1 ? " KNOCKOUT" : " KNOCKOUTS").Append("</b></size>\n");
            sb.Append("knocked out ").Append(mine.deaths).Append(mine.deaths == 1 ? " time" : " times").Append(" · ").Append(c.Me.damage).Append(" damage\n");
            for (int k = 0; k < _order.Count && k < 5; k++)
            {
                int i = _order[k];
                bool me = i == c.MyIndex;
                if (me) sb.Append("<color=#FFD24A>");
                sb.Append(k + 1).Append(".  ").Append(c.NameOf(new NetId((uint)(i + 1)))).Append("   ").Append(c.Fighters[i].kills).Append(" KO");
                if (me) sb.Append("</color>");
                sb.Append('\n');
            }
            if (myRank > 5) sb.Append("<color=#FFD24A>").Append(myRank).Append(".  YOU   ").Append(mine.kills).Append(" KO</color>");
            _resultStats.text = sb.ToString();
        }

        /// <summary>Between matches a commercial break may run (never during a match, never before the first, GDD).</summary>
        private void PlayAgain()
        {
            MatchRunner runner = Runner;
            if (runner == null || _breakRunning) return;
            // After the training a break too, unless switched off: then straight into the first real match
            if (runner.Tutorial && !CannonSettings.Current.tutorialBreak)
            {
                runner.Play();
                return;
            }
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
