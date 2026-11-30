using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CannonCity
{
    /// <summary>
    /// Port of FoxGamePuzzle's UI theme palette (Vars.uss), procedural 9-slice shape generator (UiKit.cs),
    /// icon/font loader (from Assets/CannonCity/Resources/FoxUI/), and tactile toy-lip button/card animations.
    /// </summary>
    public static class FoxUiKit
    {
        // Exact palette from FoxGamePuzzle/Assets/_Project/Game/UI/Theme/Vars.uss
        public static readonly Color Leaf = Hex("#48B34B");
        public static readonly Color LeafDark = Hex("#23753A");
        public static readonly Color LeafLight = Hex("#8ED65C");
        public static readonly Color Sun = Hex("#FFC23D");
        public static readonly Color SunDark = Hex("#D9860F");
        public static readonly Color Fox = Hex("#FF7A2E");
        public static readonly Color FoxDark = Hex("#BF4A12");
        public static readonly Color Berry = Hex("#FF5C8A");
        public static readonly Color BerryDark = Hex("#B8305A");
        public static readonly Color Sky = Hex("#4AA3E8");
        public static readonly Color SkyDark = Hex("#24689F");
        public static readonly Color Grape = Hex("#9B5CF0");
        public static readonly Color GrapeDark = Hex("#5E2FA8");
        public static readonly Color Cream = Hex("#FFF6E2");
        public static readonly Color CreamDark = Hex("#E3CFA6");
        public static readonly Color Bark = Hex("#5A3826");
        public static readonly Color BarkLight = Hex("#8A5A3A");
        public static readonly Color OutlineColor = Hex("#3A2416");
        public static readonly Color LockGrey = Hex("#A39B90");
        public static readonly Color LockDark = Hex("#6E675F");
        public static readonly Color DimOverlay = new Color(18f / 255f, 38f / 255f, 22f / 255f, 0.62f);
        public static readonly Color ShadowColor = new Color(30f / 255f, 20f / 255f, 10f / 255f, 0.38f);

        private static Font _dosisFont;
        private static Sprite _roundedSprite;
        private static Sprite _pillSprite;
        private static Sprite _circleSprite;
        private static Sprite _ribbonSprite;
        private static Sprite _raysSprite;
        private static Sprite _hollowReticleSprite;
        private static Sprite _hollowCrosshairSprite;
        private static readonly Dictionary<string, Sprite> _iconCache = new Dictionary<string, Sprite>();

        public static Font GetFont()
        {
            if (_dosisFont == null)
            {
                _dosisFont = Resources.Load<Font>("FoxUI/Fonts/Dosis-ExtraBold");
                if (_dosisFont == null)
                {
                    _dosisFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }
                if (_dosisFont == null)
                {
                    _dosisFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
            }
            return _dosisFont;
        }

        /// <summary>9-sliced rounded rectangle (64x64, r=22, border=22).</summary>
        public static Sprite GetRoundedSprite()
        {
            if (_roundedSprite == null)
            {
                Texture2D tex = BuildRoundedTexture(64, 22);
                _roundedSprite = ToSprite(tex, new Vector4(22, 22, 22, 22));
            }
            return _roundedSprite;
        }

        /// <summary>9-sliced capsule/pill (64x64, r=30, border=30).</summary>
        public static Sprite GetPillSprite()
        {
            if (_pillSprite == null)
            {
                Texture2D tex = BuildRoundedTexture(64, 30);
                _pillSprite = ToSprite(tex, new Vector4(30, 30, 30, 30));
            }
            return _pillSprite;
        }

        public static Sprite GetCircleSprite()
        {
            if (_circleSprite == null)
            {
                Texture2D tex = BuildCircleTexture(128);
                _circleSprite = ToSprite(tex);
            }
            return _circleSprite;
        }

        /// <summary>FoxGamePuzzle notched ribbon banner with shaded lower band (slice L/R = 26).</summary>
        public static Sprite GetRibbonSprite()
        {
            if (_ribbonSprite == null)
            {
                Texture2D tex = BuildRibbonTexture(128, 64, 22);
                _ribbonSprite = ToSprite(tex, new Vector4(26, 0, 26, 0));
            }
            return _ribbonSprite;
        }

        /// <summary>Loads FoxGamePuzzle's radial_lines sunburst or generates it procedurally.</summary>
        public static Sprite GetRaysSprite()
        {
            if (_raysSprite == null)
            {
                _raysSprite = LoadResourceSprite("FoxUI/Tutorial/radial_lines");
                if (_raysSprite == null)
                {
                    Texture2D tex = BuildRaysTexture(512, 16);
                    _raysSprite = ToSprite(tex);
                }
            }
            return _raysSprite;
        }

        /// <summary>
        /// Crisp hollow 4-corner L-bracket target lock reticle with a 100% transparent center.
        /// Never obscures the 3D object being targeted.
        /// </summary>
        public static Sprite GetHollowBracketReticleSprite()
        {
            if (_hollowReticleSprite == null)
            {
                Texture2D tex = BuildHollowBracketsTexture(128, 28, 5, 4);
                _hollowReticleSprite = ToSprite(tex);
            }
            return _hollowReticleSprite;
        }

        /// <summary>
        /// Subtle hollow aircraft HUD sight ring with 4 tick marks and a 100% transparent center.
        /// </summary>
        public static Sprite GetHollowCrosshairSprite()
        {
            if (_hollowCrosshairSprite == null)
            {
                Texture2D tex = BuildHollowCrosshairTexture(96);
                _hollowCrosshairSprite = ToSprite(tex);
            }
            return _hollowCrosshairSprite;
        }

        /// <summary>
        /// Loads an icon sprite from Assets/CannonCity/Resources/FoxUI/ (works whether imported as Sprite or Texture2D).
        /// </summary>
        public static Sprite GetIcon(string resourceSubPath)
        {
            if (string.IsNullOrEmpty(resourceSubPath)) return null;
            if (_iconCache.TryGetValue(resourceSubPath, out Sprite cached) && cached != null)
            {
                return cached;
            }

            Sprite s = LoadResourceSprite("FoxUI/" + resourceSubPath);
            _iconCache[resourceSubPath] = s;
            return s;
        }

        private static Sprite LoadResourceSprite(string fullResourcePath)
        {
            Sprite s = Resources.Load<Sprite>(fullResourcePath);
            if (s != null) return s;

            Texture2D tex = Resources.Load<Texture2D>(fullResourcePath);
            if (tex != null)
            {
                return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            return null;
        }

        public static void ApplyOutlinedTextStyle(Text txt, bool outlinedWhite)
        {
            if (txt == null) return;
            txt.font = GetFont();
            txt.fontStyle = FontStyle.Bold;

            if (outlinedWhite)
            {
                txt.color = Color.white;
                Outline outline = txt.GetComponent<Outline>();
                if (outline == null) outline = txt.gameObject.AddComponent<Outline>();
                outline.effectColor = OutlineColor;
                outline.effectDistance = new Vector2(2.4f, -2.4f);

                Shadow shadow = txt.GetComponent<Shadow>();
                if (shadow == null) shadow = txt.gameObject.AddComponent<Shadow>();
                shadow.effectColor = ShadowColor;
                shadow.effectDistance = new Vector2(0f, -4.5f);
            }
            else
            {
                txt.color = Bark;
            }
        }

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }

        private static Sprite ToSprite(Texture2D tex, Vector4 border = default)
        {
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        private static Texture2D BuildRoundedTexture(int size, int radius)
        {
            return Build(size, size, (x, y) =>
            {
                float dx = Mathf.Max(Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)), 0f);
                float dy = Mathf.Max(Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)), 0f);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255f);
                return new Color32(255, 255, 255, a);
            });
        }

        private static Texture2D BuildCircleTexture(int size)
        {
            return Build(size, size, (x, y) =>
            {
                float fx = (x + 0.5f) / size - 0.5f;
                float fy = (y + 0.5f) / size - 0.5f;
                float d = Mathf.Sqrt(fx * fx + fy * fy);
                byte a = (byte)(Mathf.Clamp01((0.5f - d) * size + 0.5f) * 255f);
                return new Color32(255, 255, 255, a);
            });
        }

        private static Texture2D BuildRibbonTexture(int width, int height, int notch)
        {
            return Build(width, height, (x, y) =>
            {
                float fy = Mathf.Abs((y + 0.5f) / height - 0.5f) * 2f;
                float cut = notch * (1f - fy);
                float a = 1f;
                if (x < cut || x > width - 1 - cut) a = 0f;
                if (y < 2 || y > height - 3) a = 0f;
                byte shade = (byte)(y < height * 0.22f ? 215 : 255);
                return new Color32(shade, shade, shade, (byte)(a * 255));
            });
        }

        private static Texture2D BuildRaysTexture(int size, int rayCount)
        {
            return Build(size, size, (x, y) =>
            {
                float fx = (x + 0.5f) / size - 0.5f;
                float fy = (y + 0.5f) / size - 0.5f;
                float d = Mathf.Sqrt(fx * fx + fy * fy) * 2f;
                float ray = Mathf.Cos(Mathf.Atan2(fy, fx) * rayCount);
                float edge = Mathf.SmoothStep(0.15f, 0.55f, ray);
                float fade = Mathf.Clamp01(1f - d) * Mathf.Clamp01(d * 6f);
                byte a = (byte)(Mathf.Clamp01(edge * fade) * 255f);
                return new Color32(255, 255, 255, a);
            });
        }

        private static Texture2D BuildHollowBracketsTexture(int size, int armLen, int thickness, int margin)
        {
            return Build(size, size, (x, y) =>
            {
                int dx = Mathf.Min(x, size - 1 - x);
                int dy = Mathf.Min(y, size - 1 - y);

                if (dx < margin || dy < margin) return new Color32(0, 0, 0, 0);

                bool inCornerSpan = (dx < margin + armLen) && (dy < margin + armLen);
                if (!inCornerSpan) return new Color32(0, 0, 0, 0);

                bool onStroke = (dx < margin + thickness) || (dy < margin + thickness);
                if (onStroke)
                {
                    return new Color32(255, 255, 255, 240);
                }

                bool onOutline = (dx < margin + thickness + 2) || (dy < margin + thickness + 2);
                if (onOutline)
                {
                    return new Color32(35, 22, 14, 150);
                }

                return new Color32(0, 0, 0, 0);
            });
        }

        private static Texture2D BuildHollowCrosshairTexture(int size)
        {
            float half = size * 0.5f;
            float ringRadius = size * 0.32f;
            return Build(size, size, (x, y) =>
            {
                float fx = (x + 0.5f) - half;
                float fy = (y + 0.5f) - half;
                float dist = Mathf.Sqrt(fx * fx + fy * fy);

                // Thin hollow ring with a gap along diagonals
                float ringDelta = Mathf.Abs(dist - ringRadius);
                if (ringDelta < 1.6f)
                {
                    byte a = (byte)(Mathf.Clamp01(1.6f - ringDelta) * 195f);
                    return new Color32(255, 255, 255, a);
                }

                // 4 tiny cardinal ticks outside the ring
                bool onAxisX = Mathf.Abs(fy) < 1.3f && dist >= ringRadius + 2f && dist <= ringRadius + 8f;
                bool onAxisY = Mathf.Abs(fx) < 1.3f && dist >= ringRadius + 2f && dist <= ringRadius + 8f;
                if (onAxisX || onAxisY)
                {
                    return new Color32(255, 255, 255, 210);
                }

                return new Color32(0, 0, 0, 0);
            });
        }

        private static Texture2D Build(int w, int h, System.Func<int, int, Color32> pixel)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    px[y * w + x] = pixel(x, y);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }
    }

    /// <summary>
    /// Animates FoxGamePuzzle's tactile toy button press (hover scale 1.04, active press down into the darker lip + scale 0.98).
    /// </summary>
    public class FoxToyButtonAnimator : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public RectTransform faceRect;
        public Button button;
        public float lipOffset = 10f;

        private bool _hovered;
        private bool _pressed;
        private Vector2 _baseFacePos;

        private void Awake()
        {
            if (faceRect != null)
            {
                _baseFacePos = faceRect.anchoredPosition;
            }
        }

        private void Update()
        {
            bool interactable = button == null || button.interactable;
            float targetScale = !interactable ? 1f : (_pressed ? 0.97f : (_hovered ? 1.04f : 1.0f));
            // Only touch the transforms while animating: any write marks the canvas for a rebuild
            Vector3 scale = transform.localScale;
            if (Mathf.Abs(scale.x - targetScale) > 0.0005f)
            {
                transform.localScale = Vector3.Lerp(scale, Vector3.one * targetScale, Time.unscaledDeltaTime * 18f);
            }

            if (faceRect != null)
            {
                Vector2 targetPos = _baseFacePos + (_pressed && interactable ? new Vector2(0f, -lipOffset * 0.65f) : Vector2.zero);
                Vector2 pos = faceRect.anchoredPosition;
                if ((pos - targetPos).sqrMagnitude > 0.0001f)
                {
                    faceRect.anchoredPosition = Vector2.Lerp(pos, targetPos, Time.unscaledDeltaTime * 22f);
                }
            }
        }

        public void OnPointerDown(PointerEventData eventData) => _pressed = true;
        public void OnPointerUp(PointerEventData eventData) => _pressed = false;
        public void OnPointerEnter(PointerEventData eventData) => _hovered = true;
        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
            _pressed = false;
        }
    }

    /// <summary>
    /// Plays FoxGamePuzzle's 0.22s EaseOutBack Pop() animation when a card or banner is enabled.
    /// </summary>
    public class FoxPopAnimator : MonoBehaviour
    {
        private float _elapsed;
        private const float Duration = 0.22f;

        private void OnEnable()
        {
            _elapsed = 0f;
            transform.localScale = Vector3.one * 0.7f * BaseScale;
        }

        /// <summary>Resting scale: below 1 when a <see cref="FoxFitToScreen"/> shrinks the panel to fit the screen.</summary>
        private float BaseScale
        {
            get
            {
                FoxFitToScreen fit = GetComponent<FoxFitToScreen>();
                return fit != null ? fit.Scale : 1f;
            }
        }

        private void Update()
        {
            if (_elapsed >= Duration) return;
            _elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_elapsed / Duration);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            float scale = 1f + c3 * u * u * u + c1 * u * u;
            transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.7f, 1.0f, scale) * BaseScale;
        }

        public bool IsPlaying => _elapsed < Duration;
    }

    /// <summary>
    /// Keeps a 9-sliced rounded sprite's corners round at any size. Unity squeezes slice borders only along the axis that
    /// is too short, so a thin bar drawn with the pill sprite got flat, smeared end caps; this scales the borders evenly
    /// instead. A pill always ends in half circles; a rounded panel keeps its radius until the panel is too small for it.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class FoxRoundFit : MonoBehaviour
    {
        [Tooltip("The sprite's slice border in pixels (30 for the pill, 22 for the rounded panel).")]
        public float borderPixels = 30f;
        [Tooltip("Largest corner radius in canvas units (pills: unlimited, so the ends are always half circles).")]
        public float maxRadius = 10000f;
        private Image _image;

        private void OnEnable() => Refit();

        private void OnRectTransformDimensionsChange() => Refit();

        public void Refit()
        {
            if (_image == null) _image = GetComponent<Image>();
            Rect rect = ((RectTransform)transform).rect;
            float radius = Mathf.Min(maxRadius, Mathf.Min(rect.width, rect.height) * 0.5f);
            if (_image == null || radius < 0.5f) return;
            // Sprites are 100 px per unit on a 100 reference-px canvas, so the border spans borderPixels / multiplier units
            float multiplier = borderPixels / radius;
            if (Mathf.Abs(_image.pixelsPerUnitMultiplier - multiplier) > 0.001f) _image.pixelsPerUnitMultiplier = multiplier;
        }

        /// <summary>Adds the fit for the pill (true) or rounded-panel sprite to an Image.</summary>
        public static FoxRoundFit Attach(Image image, bool pill)
        {
            FoxRoundFit fit = image.GetComponent<FoxRoundFit>();
            if (fit == null) fit = image.gameObject.AddComponent<FoxRoundFit>();
            fit.borderPixels = pill ? 30f : 22f;
            fit.maxRadius = pill ? 10000f : 19f;
            fit.Refit();
            return fit;
        }
    }

    /// <summary>
    /// Shrinks a centred dialog uniformly when its parent is smaller than the dialog plus a margin (odd window shapes);
    /// never enlarges it. Works with <see cref="FoxPopAnimator"/>, which scales around this value.
    /// </summary>
    public class FoxFitToScreen : MonoBehaviour
    {
        public float margin = 24f;
        public float Scale { get; private set; } = 1f;
        private Vector2 _lastParentSize;

        private void OnEnable() => Refit();

        private void LateUpdate() => Refit();

        private void Refit()
        {
            RectTransform rt = (RectTransform)transform;
            RectTransform parent = rt.parent as RectTransform;
            if (parent == null) return;
            Vector2 size = parent.rect.size;
            if (size == _lastParentSize) return;
            _lastParentSize = size;
            Vector2 own = rt.rect.size;
            if (own.x <= 0f || own.y <= 0f) return;
            Scale = Mathf.Min(1f, (size.x - margin * 2f) / own.x, (size.y - margin * 2f) / own.y);
            FoxPopAnimator pop = GetComponent<FoxPopAnimator>();
            if (pop == null || !pop.IsPlaying) rt.localScale = Vector3.one * Scale;
        }
    }
}
