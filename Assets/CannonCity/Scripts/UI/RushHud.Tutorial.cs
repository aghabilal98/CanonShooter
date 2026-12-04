using TMPro;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// The first-match training's step panel (owner, 2026-12-03: "a tutorial FTUE ... on desktop it will tell to move
    /// the crosshair towards the enemy after picking the weapon, a guide on weapon shifting and on mobile, proper
    /// indication that enemy is locked and how aim works visually"): near the top centre, in place of the clock pills,
    /// STEP n/5 over the step and how to do it, worded for the mouse, the third-person mouse or touch. The steps are
    /// the game's (<see cref="TutorialGuide"/>); this only words them. Also the training's end card.
    /// </summary>
    public partial class RushHud
    {
        private const float TutorialWidth = 640f, TutorialHeight = 156f;

        private RectTransform _tut;
        private TextMeshProUGUI _tutStep, _tutTitle, _tutLine, _againLabel;

        private void BuildTutorial(RectTransform root)
        {
            _tut = CreateGlassCard("Tutorial", root, new Vector2(0.5f, 1f), new Vector2(0f, -94f), new Vector2(TutorialWidth, TutorialHeight), RushUi.Gold);
            _tut.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            _tutStep = CreateText("Step", _tut, "", RushUi.Caption * 0.9f, RushUi.Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(TutorialWidth - 40f, 28f), true);
            _tutTitle = CreateText("Title", _tut, "", RushUi.Heading, RushUi.Text, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(TutorialWidth - 40f, 46f), true);
            _tutLine = CreateText("Line", _tut, "", RushUi.Caption, RushUi.Muted, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -116f), new Vector2(TutorialWidth - 30f, 76f), true);
            _tut.gameObject.SetActive(false);
        }

        /// <summary>
        /// Under the top edge in landscape, kept clear of the minimap on a narrow screen (a 4:3 tablet); under the
        /// minimap in portrait.
        /// </summary>
        private void LayoutTutorial(bool portrait)
        {
            if (_tut == null) return;
            float units = _scaler != null ? (portrait ? _scaler.referenceResolution.x : _scaler.referenceResolution.y) : 720f;
            float canvasWidth = portrait ? units : Screen.safeArea.width * units / Mathf.Max(1f, Screen.height);
            float width = Mathf.Min(TutorialWidth, canvasWidth - 40f);
            float x = portrait ? 0f : Mathf.Min(0f, canvasWidth * 0.5f - (MiniSize + 50f) - width * 0.5f);
            _tut.sizeDelta = new Vector2(width, TutorialHeight);
            _tut.anchoredPosition = new Vector2(x, portrait ? -400f : -94f);
            foreach (TextMeshProUGUI t in new[] { _tutStep, _tutTitle, _tutLine }) t.rectTransform.sizeDelta = new Vector2(width - 30f, t.rectTransform.sizeDelta.y);
        }

        private void UpdateTutorial(MatchRunner runner)
        {
            MatchClient c = runner != null ? runner.Client : null;
            bool training = runner != null && runner.Playing && runner.Tutorial && _matchRoot.gameObject.activeSelf;
            // The training has no clock and no score to race for: its panel stands in for the top pills
            SetActive(_top.gameObject, !training);
            int step = training ? runner.Guide.Step : 0;
            bool on = step >= 1 && step <= TutorialGuide.Steps;
            SetActive(_tut.gameObject, on);
            if (!on) return;

            CannonSettings cfg = CannonSettings.Current;
            bool touch = TouchControls.Active;
            bool look = runner.Cam != null && runner.Cam.TurnsWithPlayer;
            string title, line;
            switch (step)
            {
                case 1:
                    title = "WALK TO THE GUN";
                    line = touch ? "Left stick to move · follow the arrow" : "WASD to move · follow the arrow";
                    break;
                case 2:
                    title = "PICK IT UP";
                    line = "Walk over the " + GunTitle(cfg.tutorialFirstGun) + " to pick it up";
                    break;
                case 3:
                    title = "AIM AND SHOOT";
                    line = touch ? "Drag the right stick toward the enemy. The red ring and LOCKED mean you are aimed; push the stick to the edge to fire"
                        : look ? "Move the mouse to put the crosshair on the enemy (it turns red) and click to shoot"
                        : "Move the crosshair onto the enemy (it turns red) and click to shoot";
                    break;
                case 4:
                    if (!runner.Guide.SecondGunHeld)
                    {
                        title = "GRAB A SECOND GUN";
                        line = runner.Guide.NextGun != GunKind.None ? "Walk over the " + GunTitle(runner.Guide.NextGun) + " up ahead" : "Walk over the gun up ahead";
                    }
                    else
                    {
                        title = "SWITCH WEAPONS";
                        line = touch ? "Tap a weapon slot at the bottom to switch" : "Press 1 / 2 or scroll the mouse wheel to switch";
                    }
                    break;
                default:
                    title = "KNOCK THEM OUT!";
                    line = touch ? "Keep the right stick on them, pushed to the edge, until they go down" : "Keep shooting until they go down";
                    break;
            }
            string stepText = "STEP " + step + " / " + TutorialGuide.Steps + "  ·  TRAINING";
            if (_tutStep.text != stepText) _tutStep.text = stepText;
            if (_tutTitle.text != title) _tutTitle.text = title;
            if (_tutLine.text != line) _tutLine.text = line;
            // A little pop as each step comes up
            float k = Mathf.Clamp01((Time.time - runner.Guide.StepAt) / 0.3f);
            _tut.localScale = Vector3.one * (1f + (1f - k) * (1f - k) * 0.15f);

            // Switching on touch: the slot to tap glows
            if (step == 4 && runner.Guide.SecondGunHeld && c != null)
            {
                int active = runner.Controls.Slot;
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 7f);
                for (int i = 0; i < 3; i++)
                    if (i != active && c.Me.Gun(i).kind != GunKind.None)
                        _slotFaces[i].color = Color.Lerp(RushUi.GlassLight, RushUi.Cyan, pulse);
            }
        }

        private static string GunTitle(GunKind kind)
        {
            GunStats g = CannonSettings.Current.Gun(kind);
            return g != null ? g.title : "GUN";
        }

        /// <summary>The training's end card: TRAINING DONE, and a button into a real match (a break before it, tutorialBreak).</summary>
        private void TutorialResults(MatchRunner runner)
        {
            _resultTitle.text = "TRAINING DONE";
            _resultPlace.text = "READY!";
            _resultStats.text = CoinsLine(runner) + "You can move, pick up guns, aim, shoot and switch weapons.\n" +
                                CannonSettings.Current.lobbySize + " fighters are waiting in the real match.";
            SetAgainLabel("PLAY FOR REAL");
        }

        private void SetAgainLabel(string text)
        {
            if (_againLabel == null && _againButton != null) _againLabel = _againButton.GetComponentInChildren<TextMeshProUGUI>();
            if (_againLabel != null && _againLabel.text != text) _againLabel.text = text;
        }
    }
}
