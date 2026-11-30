using TMPro;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// The hyper-casual UI art (from Pocket Sniper's "GUI Mobile Hyper-Casual" kit and its own level screens) in one
    /// asset: Resources/UiKit, filled by the editor menu Cannon City/Build UI Kit. Only what it references ships.
    /// Pills and popups are 9-sliced so they stretch to any width.
    /// </summary>
    public sealed class UiKit : ScriptableObject
    {
        public const string ResourcePath = "UiKit";

        [Header("Font")]
        public TMP_FontAsset font;

        [Header("Buttons and panels (9-sliced)")]
        public Sprite pillBlue;
        public Sprite pillYellow;
        public Sprite pillPurple;
        public Sprite pillGreen;
        public Sprite pillSlate;
        public Sprite popupGreen;
        public Sprite popupYellow;
        public Sprite popupPurple;
        public Sprite winHeader;

        [Header("Progress bar")]
        public Sprite barBack;
        public Sprite barFill;

        [Header("Word art")]
        public Sprite nice;
        public Sprite great;
        public Sprite excellent;
        public Sprite awesome;
        public Sprite levelCompleted;
        public Sprite win;
        public Sprite tryAgain;
        public Sprite soNear;
        public Sprite almostNear;
        public Sprite neverGiveUp;

        [Header("Icons and shine")]
        public Sprite radialShine;
        public Sprite bolt;
        public Sprite crown;
        public Sprite sadFace;
        public Sprite happyFace;

        private static UiKit _current;
        private static bool _loaded;

        public static UiKit Current
        {
            get
            {
                if (!_loaded)
                {
                    _loaded = true;
                    _current = Resources.Load<UiKit>(ResourcePath);
                }
                return _current;
            }
        }
    }
}
