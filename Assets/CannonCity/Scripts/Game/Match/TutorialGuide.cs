using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// The first-match training's steps (owner, 2026-12-03: "a tutorial FTUE ... on desktop it will tell to move the
    /// crosshair towards the enemy after picking the weapon, a guide on weapon shifting and on mobile, proper
    /// indication that enemy is locked and how aim works visually"). Each step completes from what the client shows,
    /// never from the rules: 1 walk to the gun, 2 pick it up, 3 aim and hit the practice enemy, 4 pick up the second
    /// gun and switch to it, 5 knock the practice enemy out. The runner updates it every frame; the HUD words it and
    /// the views draw the arrow at <see cref="Marker"/>.
    /// </summary>
    public sealed class TutorialGuide
    {
        public const int Steps = 5;

        /// <summary>The step on screen (1..5), 6 once the training is done, 0 outside the training.</summary>
        public int Step { get; private set; }
        /// <summary>Where the bouncing arrow's tip goes this frame (the gun to walk to, or the practice enemy), or null.</summary>
        public Vector3? Marker { get; private set; }
        /// <summary>Step 4: the second gun is in a slot, so the words turn from picking it up to switching.</summary>
        public bool SecondGunHeld { get; private set; }
        /// <summary>The training gun still on the ground (the second one first), None when both are picked up.</summary>
        public GunKind NextGun { get; private set; }
        /// <summary>When the current step started (Time.time), for the panel's pop.</summary>
        public float StepAt { get; private set; }
        /// <summary>The practice enemy's fighter index (-1 until known).</summary>
        public int Enemy { get; private set; } = -1;

        private int _switchFrom = -1;

        public void Reset(bool tutorial)
        {
            SetStep(tutorial ? 1 : 0);
            Marker = null;
            SecondGunHeld = false;
            Enemy = -1;
            _switchFrom = -1;
        }

        private void SetStep(int step)
        {
            Step = step;
            StepAt = Time.time;
        }

        public void Update(MatchClient c, MatchRunner runner)
        {
            Marker = null;
            if (Step <= 0 || c == null || !c.Tutorial || c.MyIndex < 0 || c.MyIndex >= c.FighterCount) return;
            CannonSettings cfg = CannonSettings.Current;
            SnapFighter me = c.Fighters[c.MyIndex];
            PrivateState mine = c.Me;
            Enemy = -1;
            for (int i = 0; i < c.FighterCount; i++)
                if (i != c.MyIndex) { Enemy = i; break; }
            bool enemyUp = Enemy >= 0 && c.Fighters[Enemy].mode == FighterMode.Ground;

            bool anyHeld = false;
            int guns = 0;
            for (int s = 0; s < 3; s++)
                if (mine.Gun(s).kind != GunKind.None) { guns++; anyHeld = true; }
            // Two guns in the slots, whichever was picked up first
            SecondGunHeld = guns >= 2;
            bool firstLying = FindGun(c, cfg.tutorialFirstGun, out Vector3 firstAt);
            bool secondLying = FindGun(c, cfg.tutorialSecondGun, out Vector3 secondAt);
            NextGun = secondLying ? cfg.tutorialSecondGun : firstLying ? cfg.tutorialFirstGun : GunKind.None;

            if (runner.Won || runner.Over)
            {
                if (Step != Steps + 1) SetStep(Steps + 1);
                return;
            }
            switch (Step)
            {
                case 1:
                    // At the gun (or already holding it)
                    if (anyHeld || (firstLying && Flat(firstAt - me.position) < 2.5f)) SetStep(2);
                    break;
                case 2:
                    if (anyHeld) SetStep(3);
                    break;
                case 3:
                    // A hit on the practice enemy
                    if (runner.MyHitAt >= StepAt) SetStep(4);
                    break;
                case 4:
                    if (!SecondGunHeld) break;
                    if (_switchFrom < 0) _switchFrom = mine.activeSlot;
                    else if (mine.activeSlot != _switchFrom) SetStep(5);
                    break;
            }

            // The arrow: over the gun to get, else over the practice enemy until they are under the aim
            if (Step <= 2 && firstLying) Marker = firstAt;
            else if (Step == 4 && !SecondGunHeld && (secondLying || firstLying)) Marker = secondLying ? secondAt : firstAt;
            else if ((Step == 3 || Step == 5) && enemyUp && runner.Controls.AimTarget != Enemy)
                Marker = c.Fighters[Enemy].position + Vector3.up * 2.9f;
            if (Marker.HasValue && Step != 3 && Step != 5) Marker = Marker.Value + Vector3.up * 0.8f;
        }

        private static bool Holds(PrivateState mine, GunKind kind)
        {
            for (int s = 0; s < 3; s++)
                if (mine.Gun(s).kind == kind) return true;
            return false;
        }

        private static bool FindGun(MatchClient c, GunKind kind, out Vector3 at)
        {
            ItemType type = Items.FromGun(kind);
            foreach (Pickup p in c.Pickups.Values)
                if (p.type == type)
                {
                    at = p.position;
                    return true;
                }
            at = default;
            return false;
        }

        private static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;
    }
}
