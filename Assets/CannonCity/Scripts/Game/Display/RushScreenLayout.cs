using System.Runtime.InteropServices;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// How the HUD fits the screen: landscape everywhere for now (owner, 2026-12-02; <see cref="CannonSettings.phoneOrientation"/>),
    /// or portrait on phones. The HUD and camera follow whichever way the screen actually is; a touch device held
    /// upright while the game wants landscape gets a TURN YOUR PHONE card. Builds other than YouTube Playables (which
    /// must not lock the orientation) also ask the browser for the orientation on each tap until it agrees;
    /// browsers only allow that in fullscreen.
    /// </summary>
    public static class RushScreenLayout
    {
        // A portal build can carry a stale PLATFORM_YOUTUBE from the project settings next to its own define
#if PLATFORM_YOUTUBE && !PLATFORM_POKI && !PLATFORM_CRAZYGAMES
        public const bool AllowsOrientationLock = false;
#else
        public const bool AllowsOrientationLock = true;
#endif

        /// <summary>
        /// The HUD is designed on a canvas at least this many units on its short side (1280 x 720 landscape,
        /// 720 x 1280 portrait). Phones get exactly this, so 22-unit text is about 12 CSS px and 88-unit buttons
        /// about 48 CSS px; bigger windows grow the canvas up to <see cref="RoomyShortSide"/> so the UI does not balloon.
        /// </summary>
        public const float CompactShortSide = 720f;
        public const float RoomyShortSide = 900f;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern float RushJS_CanvasPixelRatio();
        [DllImport("__Internal")] private static extern int RushJS_IsTouchPrimary();
        [DllImport("__Internal")] private static extern void RushJS_PreferOrientation(int portrait);
        [DllImport("__Internal")] private static extern int RushJS_IsPhone();
#endif

        /// <summary>
        /// Touch devices are played sideways (<see cref="CannonSettings.phoneOrientation"/> Landscape, owner
        /// 2026-12-02). Not on YouTube Playables, which must not lock the orientation: there phones play upright.
        /// </summary>
        public static bool WantsLandscape =>
            AllowsOrientationLock && IsTouchPrimary && CannonSettings.Current.phoneOrientation == PhoneOrientation.Landscape;

        /// <summary>A touch device held upright while the game wants it sideways: the HUD asks the player to turn it.</summary>
        public static bool ShouldTurn => WantsLandscape && IsPortrait;

        /// <summary>
        /// Asks for landscape on touch devices (or portrait on phones when <see cref="CannonSettings.phoneOrientation"/>
        /// says so), where the platform allows it (native mobile, or a browser in fullscreen; iOS browsers never).
        /// Desktops are left alone: the window is what it is.
        /// </summary>
        public static void PreferDeviceOrientation()
        {
            if (!AllowsOrientationLock || !IsTouchPrimary) return;
            bool portrait = IsPhone && !WantsLandscape;
#if UNITY_WEBGL && !UNITY_EDITOR
            RushJS_PreferOrientation(portrait ? 1 : 0);
#else
            Screen.autorotateToPortrait = portrait;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = !portrait;
            Screen.autorotateToLandscapeRight = !portrait;
            Screen.orientation = ScreenOrientation.AutoRotation;
#endif
        }

        private static int _phone = -1;

        /// <summary>A phone (touch first, short side under 600 CSS px), as opposed to a tablet or a desktop.</summary>
        public static bool IsPhone
        {
            get
            {
                if (_phone < 0)
                {
#if UNITY_WEBGL && !UNITY_EDITOR
                    _phone = RushJS_IsPhone() != 0 ? 1 : 0;
#else
                    _phone = IsTouchPrimary && Mathf.Min(Screen.width, Screen.height) / Mathf.Max(1f, Screen.dpi / 160f) < 600f ? 1 : 0;
#endif
                }
                return _phone == 1;
            }
        }

        private static int _touchPrimary = -1;

        /// <summary>
        /// True on phones and tablets, including the ones Unity's isMobilePlatform misses (iPads that report a desktop
        /// Mac, Android in "desktop site" mode). Touchscreen laptops have a fine primary pointer and are not counted.
        /// </summary>
        public static bool IsTouchPrimary
        {
            get
            {
                if (_touchPrimary < 0)
                {
#if UNITY_WEBGL && !UNITY_EDITOR
                    _touchPrimary = Application.isMobilePlatform || RushJS_IsTouchPrimary() != 0 ? 1 : 0;
#else
                    _touchPrimary = Application.isMobilePlatform ? 1 : 0;
#endif
                }
                return _touchPrimary == 1;
            }
        }

        /// <summary>True while the screen is taller than wide.</summary>
        public static bool IsPortrait => Screen.height > Screen.width;

        /// <summary>
        /// Render pixels per CSS pixel. Native phones and tablets use pixels per density-independent pixel (Android's
        /// dp, the same 160-dpi unit browsers base CSS px on); 1 on desktops and in the Editor.
        /// </summary>
        public static float PixelRatio
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                float ratio = RushJS_CanvasPixelRatio();
                return ratio > 0.1f ? ratio : 1f;
#else
                return Application.isMobilePlatform && Screen.dpi > 0f ? Mathf.Max(1f, Screen.dpi / 160f) : 1f;
#endif
            }
        }

        /// <summary>Design-canvas length of the screen's short side for a short side of <paramref name="cssShortSide"/> CSS px.</summary>
        public static float CanvasShortSide(float cssShortSide)
        {
            return Mathf.Lerp(CompactShortSide, RoomyShortSide, Mathf.InverseLerp(430f, 900f, cssShortSide));
        }
    }
}

