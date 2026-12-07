using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CannonCity
{
    /// <summary>HUD palette: dark glass panels with bright racing accents.</summary>
    public static class RushUi
    {
        public static readonly Color Glass = new Color(0.07f, 0.10f, 0.20f, 0.86f);
        public static readonly Color GlassSolid = new Color(0.09f, 0.12f, 0.23f, 0.97f);
        public static readonly Color GlassLight = new Color(0.20f, 0.27f, 0.42f, 0.96f);
        public static readonly Color Line = new Color(0.22f, 0.31f, 0.48f, 1f);
        public static readonly Color Text = new Color(0.97f, 0.98f, 1f, 1f);
        public static readonly Color Muted = new Color(0.72f, 0.78f, 0.90f, 1f);

        // Type ramp (design units on the 1280 x 720 canvas; phones show 1 unit at about 0.54 CSS px)
        public const float Caption = 22f;
        public const float Body = 26f;
        public const float Label = 30f;
        public const float Heading = 40f;
        public const float Title = 54f;

        /// <summary>Smallest comfortable touch target (about 48 CSS px on a phone).</summary>
        public const float Touch = 88f;
        public static readonly Color Cyan = Hex("#2EE6FF");
        public static readonly Color Gold = Hex("#FFC83D");
        public static readonly Color Red = Hex("#FF3B5C");
        public static readonly Color Green = Hex("#34E07A");
        public static readonly Color Violet = Hex("#9B6BFF");
        public static readonly Color Orange = Hex("#FF8A2B");
        public static readonly Color Blue = Hex("#3D8BFF");
        public static readonly Color Locked = new Color(0.30f, 0.34f, 0.42f, 1f);

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }

        public static Color Darker(Color c, float amount = 0.35f)
        {
            return Color.Lerp(c, Color.black, amount);
        }

        private static Sprite _vignette;
        private static Sprite _arrow;
        private static Sprite _soft;

        /// <summary>Transparent centre fading to opaque edges, tinted at runtime (damage / missile warning).</summary>
        public static Sprite GetVignetteSprite()
        {
            if (_vignette != null) return _vignette;
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 1.2f);
                    // Transparent inside, ramping to opaque at the edges (Mathf.SmoothStep interpolates values, so do it by hand)
                    float t = Mathf.InverseLerp(0.6f, 1.3f, d);
                    float a = t * t * (3f - 2f * t);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            _vignette = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _vignette;
        }

        /// <summary>Solid arrow head pointing up (+Y), used for off-screen threat markers.</summary>
        public static Sprite GetArrowSprite()
        {
            if (_arrow != null) return _arrow;
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size - 0.5f;
                    float v = (y + 0.5f) / size;
                    // Chevron: inside the outer triangle, outside a notch at the bottom
                    float halfWidth = (1f - v) * 0.5f;
                    float notch = Mathf.Max(0f, 0.38f - v) * 0.9f;
                    float edge = halfWidth - Mathf.Abs(u);
                    bool inside = edge > 0f && Mathf.Abs(u) >= notch * 0.9f - 0.001f && v > 0.04f;
                    float a = inside ? Mathf.Clamp01(edge * size * 0.6f) : 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            _arrow = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _arrow;
        }

        private static readonly System.Collections.Generic.Dictionary<int, Sprite> _iconCache = new System.Collections.Generic.Dictionary<int, Sprite>();

        /// <summary>White six-sided badge (flat top and bottom): the weapon gate's shape, for its HUD badge.</summary>
        public static Sprite GetHexSprite()
        {
            return GetPaintedIcon(400, p => Hexagon(p, new Vector2(0.5f, 0.5f), 0.4f) - 0.02f);
        }

        /// <summary>Signed distance to a hexagon with flat top and bottom; r is the distance from centre to an edge.</summary>
        private static float Hexagon(Vector2 p, Vector2 c, float r)
        {
            const float kx = -0.8660254f, ky = 0.5f, kz = 0.57735027f;
            float x = Mathf.Abs(p.x - c.x), y = Mathf.Abs(p.y - c.y);
            float fold = 2f * Mathf.Min(kx * x + ky * y, 0f);
            x -= fold * kx;
            y -= fold * ky;
            x -= Mathf.Clamp(x, -kz * r, kz * r);
            y -= r;
            return Mathf.Sqrt(x * x + y * y) * Mathf.Sign(y);
        }

        public const int IconRank = 0, IconMission = 1, IconBrush = 2, IconWings = 3, IconNose = 4, IconTail = 5, IconFlame = 6, IconWind = 7;

        /// <summary>White silhouettes for the progression screens: rank chevrons, mission target, paint brush, part slots, flame, wind.</summary>
        public static Sprite GetMetaIcon(int which)
        {
            return GetPaintedIcon(300 + which, p => MetaShape(which, p));
        }

        /// <summary>Signed distance to a triangle (negative inside).</summary>
        private static float Triangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
            Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d0 = new Vector2(pq0.sqrMagnitude, s * (v0.x * e0.y - v0.y * e0.x));
            Vector2 d1 = new Vector2(pq1.sqrMagnitude, s * (v1.x * e1.y - v1.y * e1.x));
            Vector2 d2 = new Vector2(pq2.sqrMagnitude, s * (v2.x * e2.y - v2.y * e2.x));
            Vector2 d = Vector2.Min(Vector2.Min(d0, d1), d2);
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        private static float MetaShape(int which, Vector2 p)
        {
            switch (which)
            {
                case IconRank:
                {
                    float upper = Mathf.Min(Capsule(p, new Vector2(0.2f, 0.5f), new Vector2(0.5f, 0.72f), 0.075f), Capsule(p, new Vector2(0.5f, 0.72f), new Vector2(0.8f, 0.5f), 0.075f));
                    float lower = Mathf.Min(Capsule(p, new Vector2(0.2f, 0.26f), new Vector2(0.5f, 0.48f), 0.075f), Capsule(p, new Vector2(0.5f, 0.48f), new Vector2(0.8f, 0.26f), 0.075f));
                    return Mathf.Min(upper, lower);
                }
                case IconMission:
                {
                    Vector2 c = new Vector2(0.5f, 0.5f);
                    return Mathf.Min(Ring(p, c, 0.33f, 0.05f), Mathf.Min(Ring(p, c, 0.18f, 0.05f), Circle(p, c, 0.06f)));
                }
                case IconBrush:
                    return Mathf.Min(Capsule(p, new Vector2(0.22f, 0.2f), new Vector2(0.56f, 0.54f), 0.055f),
                        Capsule(p, new Vector2(0.6f, 0.58f), new Vector2(0.76f, 0.74f), 0.12f));
                case IconWings:
                    return Mathf.Min(Capsule(p, new Vector2(0.5f, 0.14f), new Vector2(0.5f, 0.86f), 0.07f),
                        Triangle(p, new Vector2(0.1f, 0.3f), new Vector2(0.9f, 0.3f), new Vector2(0.5f, 0.68f)));
                case IconNose:
                    return Mathf.Min(Triangle(p, new Vector2(0.28f, 0.16f), new Vector2(0.72f, 0.16f), new Vector2(0.5f, 0.8f)),
                        Capsule(p, new Vector2(0.5f, 0.78f), new Vector2(0.5f, 0.92f), 0.03f));
                case IconTail:
                    return Mathf.Min(Triangle(p, new Vector2(0.22f, 0.2f), new Vector2(0.74f, 0.2f), new Vector2(0.66f, 0.84f)),
                        Capsule(p, new Vector2(0.12f, 0.18f), new Vector2(0.88f, 0.18f), 0.05f));
                case IconFlame:
                    return Mathf.Min(Circle(p, new Vector2(0.5f, 0.36f), 0.21f),
                        Triangle(p, new Vector2(0.3f, 0.42f), new Vector2(0.7f, 0.42f), new Vector2(0.52f, 0.9f)));
                default: // IconWind: three streaks
                    return Mathf.Min(Capsule(p, new Vector2(0.14f, 0.66f), new Vector2(0.7f, 0.66f), 0.05f),
                        Mathf.Min(Capsule(p, new Vector2(0.28f, 0.5f), new Vector2(0.86f, 0.5f), 0.05f),
                                  Capsule(p, new Vector2(0.14f, 0.34f), new Vector2(0.62f, 0.34f), 0.05f)));
            }
        }

        private static Sprite GetPaintedIcon(int key, Func<Vector2, float> sdf)
        {
            if (_iconCache.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            const int size = 96;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = sdf(new Vector2((x + 0.5f) / size, (y + 0.5f) / size));
                    float a = Mathf.Clamp01(0.5f - d * size);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            Sprite s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _iconCache[key] = s;
            return s;
        }

        private static float Capsule(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        private static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;
        private static float Ring(Vector2 p, Vector2 c, float r, float t) => Mathf.Abs((p - c).magnitude - r) - t;

        private static float Missile(Vector2 p, Vector2 tail, Vector2 nose, float r)
        {
            Vector2 dir = (nose - tail).normalized;
            Vector2 side = new Vector2(-dir.y, dir.x);
            float d = Capsule(p, tail, nose, r);
            Vector2 finRoot = tail + dir * r * 1.6f;
            d = Mathf.Min(d, Capsule(p, finRoot, finRoot - dir * r * 1.4f + side * r * 2.2f, r * 0.45f));
            d = Mathf.Min(d, Capsule(p, finRoot, finRoot - dir * r * 1.4f - side * r * 2.2f, r * 0.45f));
            return d;
        }

        /// <summary>Soft round glow.</summary>
        private static Sprite _ring;
        private static Sprite _spotlight;
        private static Sprite _star;
        private static Sprite _speedStreaks;
        private static Sprite _mouseBody;
        private static readonly Sprite[] _mouseButtons = new Sprite[2];

        // Mouse drawing, in the sprite's -1..1 space: a rounded body, a split line between the buttons and one under them
        private const float MouseHalfW = 0.62f, MouseHalfH = 0.94f, MouseOutline = 0.09f, MouseSplitY = 0.06f, MouseGap = 0.05f;

        private static float MouseBodyDistance(float x, float y)
        {
            // Superellipse: flat-ish sides, round ends
            float nx = Mathf.Abs(x) / MouseHalfW, ny = Mathf.Abs(y) / MouseHalfH;
            float k = Mathf.Pow(Mathf.Pow(nx, 2.6f) + Mathf.Pow(ny, 2.6f), 1f / 2.6f);
            return (k - 1f) * Mathf.Min(MouseHalfW, MouseHalfH);
        }

        /// <summary>A computer mouse: white body with a dark outline and dark lines splitting the two buttons.</summary>
        public static Sprite GetMouseSprite()
        {
            if (_mouseBody != null) return _mouseBody;
            const int size = 96;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color dark = new Color(0.08f, 0.10f, 0.16f, 1f);
            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    float x = (px + 0.5f) / size * 2f - 1f;
                    float y = (py + 0.5f) / size * 2f - 1f;
                    float d = MouseBodyDistance(x, y);
                    float alpha = Mathf.Clamp01(-d * size * 0.5f + 0.5f);
                    bool outline = d > -MouseOutline;
                    bool split = (y > MouseSplitY && Mathf.Abs(x) < MouseGap * 0.5f) || Mathf.Abs(y - MouseSplitY) < MouseGap * 0.5f;
                    Color c = outline || split ? dark : new Color(0.93f, 0.95f, 0.99f, 1f);
                    c.a = alpha;
                    tex.SetPixel(px, py, c);
                }
            }
            tex.Apply();
            _mouseBody = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _mouseBody;
        }

        /// <summary>The left or right button of <see cref="GetMouseSprite"/> as a white shape, to tint and blink over it.</summary>
        public static Sprite GetMouseButtonSprite(bool left)
        {
            int index = left ? 0 : 1;
            if (_mouseButtons[index] != null) return _mouseButtons[index];
            const int size = 96;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    float x = (px + 0.5f) / size * 2f - 1f;
                    float y = (py + 0.5f) / size * 2f - 1f;
                    float d = MouseBodyDistance(x, y) + MouseOutline;
                    bool side = left ? x < -MouseGap * 0.5f : x > MouseGap * 0.5f;
                    bool inButton = side && y > MouseSplitY + MouseGap * 0.5f;
                    float alpha = inButton ? Mathf.Clamp01(-d * size * 0.5f + 0.5f) : 0f;
                    tex.SetPixel(px, py, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            _mouseButtons[index] = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _mouseButtons[index];
        }

        /// <summary>
        /// Comic-style speed streaks: soft white rays of uneven length coming in from the screen edges, clear in the
        /// middle. Stretched over the screen while boosting, so they read as motion blur around the view.
        /// </summary>
        public static Sprite GetSpeedStreakSprite()
        {
            if (_speedStreaks != null) return _speedStreaks;
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) / size * 2f - 1f;
                    float py = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(px * px + py * py);
                    float c = r > 0.0001f ? px / r : 1f, s = r > 0.0001f ? py / r : 0f;
                    // Sampling noise on a circle keeps the pattern seamless all the way round
                    float rays = Mathf.PerlinNoise(c * 34f + 50f, s * 34f + 50f);
                    float ray = Mathf.Clamp01((rays - 0.52f) / 0.3f);
                    float start = 0.5f + 0.35f * Mathf.PerlinNoise(c * 6f + 20f, s * 6f + 20f);
                    float radial = Mathf.Clamp01((r - start) / 0.35f);
                    float a = ray * ray * radial * radial;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            _speedStreaks = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _speedStreaks;
        }

        /// <summary>
        /// Clean five-pointed star with a lighter upper half and a soft dark rim. White: tint gold for an earned
        /// star, slate for an empty one.
        /// </summary>
        public static Sprite GetStarSprite()
        {
            if (_star != null) return _star;
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f + 0.06f);
                    float d = StarDistance(p, 0.92f, 0.42f);
                    float alpha = Mathf.Clamp01(-d * size * 0.5f + 0.5f);
                    float rim = Mathf.Clamp01(1f - (-d) / 0.09f);              // 1 at the edge, 0 deeper inside
                    float light = Mathf.Lerp(0.82f, 1f, Mathf.Clamp01(p.y * 0.7f + 0.55f));
                    float v = light * Mathf.Lerp(1f, 0.62f, rim * rim);
                    tex.SetPixel(x, y, new Color(v, v, v, alpha));
                }
            }
            tex.Apply();
            _star = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _star;
        }

        /// <summary>Signed distance (approximate) to a five-pointed star pointing up.</summary>
        private static float StarDistance(Vector2 p, float outer, float inner)
        {
            float best = float.MaxValue;
            bool inside = false;
            Vector2[] pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                float r = i % 2 == 0 ? outer : inner;
                pts[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }
            for (int i = 0, j = 9; i < 10; j = i++)
            {
                Vector2 a = pts[i], b = pts[j];
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, (p - (a + ab * t)).magnitude);
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside ? -best : best;
        }

        /// <summary>Anti-aliased ring (outline of a circle), for button highlights and the roll timing ring.</summary>
        public static Sprite GetRingSprite()
        {
            if (_ring != null) return _ring;
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - 0.88f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((0.07f - d) * size * 0.5f)));
                }
            }
            tex.Apply();
            _ring = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _ring;
        }

        /// <summary>
        /// Dark everywhere except a soft transparent hole in the middle. Drawn very large and centred on a button,
        /// it dims the screen around that button (the tutorial spotlight). The hole is 9% of the sprite's width.
        /// </summary>
        public static Sprite GetSpotlightSprite()
        {
            if (_spotlight != null) return _spotlight;
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float t = Mathf.InverseLerp(0.09f, 0.16f, Mathf.Sqrt(dx * dx + dy * dy));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, t * t * (3f - 2f * t)));
                }
            }
            tex.Apply();
            _spotlight = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _spotlight;
        }

        public static Sprite GetSoftSprite()
        {
            if (_soft != null) return _soft;
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }
            tex.Apply();
            _soft = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _soft;
        }
    }

    /// <summary>
    /// Russo One as a TextMeshPro SDF font. The editor scene builder bakes "RussoOne SDF" into Resources; if that
    /// asset is missing the font is converted at runtime, and as a last resort TMP's default font is used.
    /// </summary>
    public static class RushFonts
    {
        private static TMP_FontAsset _font;
        private static Material _outlined;
        private static Material _plain;

        public const string BakedAssetPath = "FoxUI/Fonts/RussoOne SDF";
        public const string SourceFontPath = "FoxUI/Fonts/RussoOne-Regular";

        public static TMP_FontAsset Font
        {
            get
            {
                if (_font != null) return _font;
                // The hyper-casual kit's Bumpo when the UI kit is built, Russo One otherwise
                UiKit kit = UiKit.Current;
                if (kit != null && kit.font != null) return _font = kit.font;
                _font = Resources.Load<TMP_FontAsset>(BakedAssetPath);
                if (_font == null)
                {
                    Font source = Resources.Load<Font>(SourceFontPath);
                    if (source != null) _font = TMP_FontAsset.CreateFontAsset(source);
                }
                if (_font == null) _font = TMP_Settings.defaultFontAsset;
                return _font;
            }
        }

        private static TMP_FontAsset _body;
        private static Material _bodyOutlined;

        /// <summary>Russo One, for sentences (Bumpo is a display face).</summary>
        public static TMP_FontAsset Body => _body != null ? _body : (_body = Resources.Load<TMP_FontAsset>(BakedAssetPath));

        public static Material BodyOutlined
        {
            get
            {
                if (_bodyOutlined != null || Body == null) return _bodyOutlined;
                _bodyOutlined = new Material(Body.material) { name = "Body Outlined" };
                _bodyOutlined.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.2f);
                _bodyOutlined.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0.10f, 0.12f, 0.26f, 1f));
                _bodyOutlined.SetFloat(ShaderUtilities.ID_FaceDilate, 0.1f);
                return _bodyOutlined;
            }
        }

        public static Material Plain
        {
            get
            {
                if (_plain == null && Font != null) _plain = Font.material;
                return _plain;
            }
        }

        /// <summary>A bold dark outline and a hard drop shadow (the kit's look), for text over the 3D world.</summary>
        public static Material Outlined
        {
            get
            {
                if (_outlined != null || Font == null) return _outlined;
                _outlined = new Material(Font.material) { name = "Display Outlined" };
                _outlined.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
                _outlined.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0.10f, 0.12f, 0.26f, 1f));
                _outlined.SetFloat(ShaderUtilities.ID_FaceDilate, 0.12f);
                if (_outlined.HasProperty(ShaderUtilities.ID_UnderlayColor))
                {
                    _outlined.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                    _outlined.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.10f, 0.12f, 0.26f, 0.9f));
                    _outlined.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.9f);
                    _outlined.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.05f);
                    _outlined.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.35f);
                }
                return _outlined;
            }
        }
    }

    /// <summary>Layout helpers shared by every screen of the HUD.</summary>
    public partial class RushHud : MonoBehaviour
    {
        protected static RectTransform CreateRect(string name, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        protected static RectTransform CreateStretch(string name, RectTransform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        protected static GameObject CreateFullScreenLayer(string name, RectTransform parent, Color bgColor)
        {
            RectTransform rt = CreateStretch(name, parent);
            if (bgColor.a > 0.001f)
            {
                Image img = rt.gameObject.AddComponent<Image>();
                img.color = bgColor;
            }
            return rt.gameObject;
        }

        /// <summary>Rounded panel. Pill-shaped when <paramref name="pill"/> is set.</summary>
        protected static Image CreatePanel(string name, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color, bool pill = false)
        {
            RectTransform rt = CreateRect(name, parent, anchor, pos, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = pill ? FoxUiKit.GetPillSprite() : FoxUiKit.GetRoundedSprite();
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            // Round ends and corners at every size (thin bars used to get flat, smeared caps)
            FoxRoundFit.Attach(img, pill);
            return img;
        }

        /// <summary>Glass card with a coloured accent strip along its top edge.</summary>
        protected static RectTransform CreateGlassCard(string name, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color accent, bool solid = false)
        {
            Image card = CreatePanel(name, parent, anchor, pos, size, solid ? RushUi.GlassSolid : RushUi.Glass);
            card.raycastTarget = true;
            RectTransform rt = card.rectTransform;
            // Thin light rim and a soft drop shadow lift the card off the 3D scene
            Outline rim = card.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(1f, 1f, 1f, 0.10f);
            rim.effectDistance = new Vector2(2f, -2f);
            Shadow shadow = card.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0.04f, 0.45f);
            shadow.effectDistance = new Vector2(0f, -8f);
            if (accent.a > 0f)
            {
                // A short coloured tab on the top edge marks the card's theme
                Image strip = CreatePanel("Accent", rt, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(Mathf.Min(140f, size.x * 0.4f), 8f), accent, true);
                strip.raycastTarget = false;
            }
            return rt;
        }

        protected static TextMeshProUGUI CreateText(
            string name,
            RectTransform parent,
            string content,
            float fontSize,
            Color color,
            TextAlignmentOptions align,
            Vector2 anchor,
            Vector2 pos,
            Vector2 size,
            bool outlined = false)
        {
            RectTransform rt = CreateRect(name, parent, anchor, pos, size);
            TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = RushFonts.Font;
            if (outlined && RushFonts.Outlined != null) tmp.fontSharedMaterial = RushFonts.Outlined;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            tmp.characterSpacing = 1.5f;
            tmp.richText = true;
            return tmp;
        }

        protected static Image CreateIcon(string name, RectTransform parent, string resourceSubPath, Vector2 anchor, Vector2 pos, Vector2 size, Color tint)
        {
            RectTransform rt = CreateRect(name, parent, anchor, pos, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = FoxUiKit.GetIcon(resourceSubPath);
            img.preserveAspect = true;
            img.color = tint;
            img.raycastTarget = false;
            return img;
        }

        protected static Image CreateSpriteImage(string name, RectTransform parent, Sprite sprite, Vector2 anchor, Vector2 pos, Vector2 size, Color tint)
        {
            RectTransform rt = CreateRect(name, parent, anchor, pos, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = tint;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// Thin progress bar. Returns the fill; drive it with anchorMax.x. The returned rect is a mask over a
        /// full-length pill, so a low value shows a cleanly cut bar instead of a squashed one. Its Image is the
        /// child (GetComponentInChildren).
        /// </summary>
        protected static RectTransform CreateBar(string name, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color fill)
        {
            Image back = CreatePanel(name, parent, anchor, pos, size, new Color(1f, 1f, 1f, 0.16f), true);
            RectTransform clip = CreateStretch(name + "Fill", back.rectTransform);
            clip.gameObject.AddComponent<RectMask2D>();
            RectTransform f = CreateRect("Bar", clip, new Vector2(0f, 0.5f), Vector2.zero, size);
            f.pivot = new Vector2(0f, 0.5f);
            f.anchoredPosition = Vector2.zero;
            Image img = f.gameObject.AddComponent<Image>();
            img.sprite = FoxUiKit.GetPillSprite();
            img.type = Image.Type.Sliced;
            img.color = fill;
            img.raycastTarget = false;
            FoxRoundFit.Attach(img, true);
            // A soft highlight along the top half makes the fill read as a glossy tube rather than a flat stripe
            RectTransform shine = CreateRect("Shine", f, new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            shine.anchorMin = new Vector2(0f, 0.5f);
            shine.anchorMax = new Vector2(1f, 1f);
            shine.offsetMin = new Vector2(size.y * 0.35f, 0f);
            shine.offsetMax = new Vector2(-size.y * 0.35f, -size.y * 0.12f);
            Image gloss = shine.gameObject.AddComponent<Image>();
            gloss.sprite = FoxUiKit.GetPillSprite();
            gloss.type = Image.Type.Sliced;
            gloss.color = new Color(1f, 1f, 1f, 0.28f);
            gloss.raycastTarget = false;
            FoxRoundFit.Attach(gloss, true);
            return clip;
        }

        /// <summary>
        /// Chunky button: a darker lip under a coloured face that dips when pressed. Icon is optional and sits left
        /// of the label (or centred when there is no label).
        /// </summary>
        protected Button CreateButton(
            string name,
            RectTransform parent,
            string label,
            string icon,
            Color color,
            Vector2 anchor,
            Vector2 pos,
            Vector2 size,
            float fontSize,
            Action onClick,
            out Image face,
            out TextMeshProUGUI text)
        {
            RectTransform rt = CreateRect(name, parent, anchor, pos, size);

            Image lip = CreatePanel("Lip", rt, new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), size, RushUi.Darker(color, 0.45f));
            lip.raycastTarget = false;
            face = CreatePanel("Face", rt, new Vector2(0.5f, 0.5f), Vector2.zero, size, color);
            face.raycastTarget = true;

            // Glossy top highlight
            Image gloss = CreatePanel("Gloss", face.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -size.y * 0.2f),
                new Vector2(size.x - 18f, size.y * 0.34f), new Color(1f, 1f, 1f, 0.16f));
            gloss.raycastTarget = false;

            // The hyper-casual kit's pill (it has its own lip, gloss and white rim) when the UI kit is built
            Sprite pill = PillFor(color);
            if (pill != null)
            {
                UsePill(face, pill, size.y);
                lip.enabled = false;
                gloss.enabled = false;
            }

            float textShift = 0f;
            if (!string.IsNullOrEmpty(icon))
            {
                bool centred = string.IsNullOrEmpty(label);
                float iconSize = centred ? Mathf.Min(size.x, size.y) * 0.56f : Mathf.Min(size.y * 0.5f, 54f);
                CreateIcon("Icon", face.rectTransform, icon, centred ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 0.5f),
                    centred ? Vector2.zero : new Vector2(iconSize * 0.5f + 22f, 0f), new Vector2(iconSize, iconSize), Color.white);
                if (!centred) textShift = (iconSize + 22f) * 0.5f;
            }

            text = null;
            if (!string.IsNullOrEmpty(label))
            {
                text = CreateText("Label", face.rectTransform, label, fontSize, Color.white, TextAlignmentOptions.Center,
                    new Vector2(0.5f, 0.5f), new Vector2(textShift, 0f), size - new Vector2(24f + textShift * 2f, 8f), true);
                text.enableAutoSizing = true;
                text.fontSizeMin = fontSize * 0.6f;
                text.fontSizeMax = fontSize;
            }

            Button btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = face;
            btn.transition = Selectable.Transition.None;
            if (onClick != null)
            {
                btn.onClick.AddListener(() =>
                {
                    RushAudio.Play(RushSfx.UiClick, 0.55f);
                    onClick();
                });
            }

            FoxToyButtonAnimator anim = rt.gameObject.AddComponent<FoxToyButtonAnimator>();
            anim.faceRect = face.rectTransform;
            anim.button = btn;
            anim.lipOffset = 8f;
            return btn;
        }

        /// <summary>The kit pill nearest in colour: green, blue, purple, or yellow for the warm colours.</summary>
        protected static Sprite PillFor(Color c)
        {
            UiKit kit = UiKit.Current;
            if (kit == null) return null;
            Color.RGBToHSV(c, out float h, out float s, out _);
            if (s < 0.2f) return kit.pillSlate;
            if (h > 0.22f && h < 0.45f) return kit.pillGreen;
            if (h >= 0.45f && h < 0.7f) return kit.pillBlue;
            if (h >= 0.7f && h < 0.92f) return kit.pillPurple;
            return kit.pillYellow;
        }

        /// <summary>Puts a 9-sliced kit sprite on an image, scaled so its rounded ends fit <paramref name="height"/>.</summary>
        protected static void UsePill(Image image, Sprite sprite, float height)
        {
            FoxRoundFit fit = image.GetComponent<FoxRoundFit>();
            if (fit != null) UnityEngine.Object.Destroy(fit);
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = Color.white;
            image.pixelsPerUnitMultiplier = Mathf.Max(0.01f, sprite.rect.height / Mathf.Max(1f, height));
        }

        /// <summary>A kit sprite as a plain image (word art, shines, icons), aspect kept.</summary>
        protected static Image CreateKitImage(string name, RectTransform parent, Sprite sprite, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            Image img = CreateSpriteImage(name, parent, sprite, anchor, pos, size, Color.white);
            img.preserveAspect = true;
            return img;
        }

        /// <summary>Readable small text (Russo One) for sentences; the display font is for titles and numbers.</summary>
        protected static TextMeshProUGUI CreateBody(string name, RectTransform parent, string content, float fontSize, Color color,
            TextAlignmentOptions align, Vector2 anchor, Vector2 pos, Vector2 size, bool outlined = false)
        {
            TextMeshProUGUI t = CreateText(name, parent, content, fontSize, color, align, anchor, pos, size, false);
            if (RushFonts.Body != null)
            {
                t.font = RushFonts.Body;
                if (outlined && RushFonts.BodyOutlined != null) t.fontSharedMaterial = RushFonts.BodyOutlined;
            }
            return t;
        }

        protected Button CreateButton(string name, RectTransform parent, string label, string icon, Color color,
            Vector2 anchor, Vector2 pos, Vector2 size, float fontSize, Action onClick)
        {
            return CreateButton(name, parent, label, icon, color, anchor, pos, size, fontSize, onClick, out _, out _);
        }

        /// <summary>A keyboard key drawn as a light cap with a darker base ("SPACE", "LMB", "1"...).</summary>
        protected static TextMeshProUGUI CreateKeyCap(string name, RectTransform parent, Vector2 anchor, Vector2 pos, string key, float fontSize)
        {
            float width = Mathf.Max(fontSize * 2.2f, fontSize * 0.78f * key.Length + fontSize * 1.3f);
            Vector2 size = new Vector2(width, fontSize * 1.9f);
            RectTransform rt = CreateRect(name, parent, anchor, pos, size);
            CreatePanel("Base", rt, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), size, new Color(0.55f, 0.60f, 0.70f, 1f));
            CreatePanel("Top", rt, new Vector2(0.5f, 0.5f), Vector2.zero, size, new Color(0.97f, 0.98f, 1f, 1f));
            TextMeshProUGUI text = CreateText("Key", rt, key, fontSize, new Color(0.08f, 0.10f, 0.16f, 1f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), size);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        /// <summary>A mouse picture with its left or right button lit. Returns the button image, to tint and blink.</summary>
        protected static Image CreateMouseIcon(string name, RectTransform parent, Vector2 anchor, Vector2 pos, float size, bool left)
        {
            RectTransform rt = CreateRect(name, parent, anchor, pos, new Vector2(size, size));
            CreateSpriteImage("Body", rt, RushUi.GetMouseSprite(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size), Color.white);
            return CreateSpriteImage("Button", rt, RushUi.GetMouseButtonSprite(left), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(size, size), RushUi.Gold);
        }

        /// <summary>Re-labels a key cap and resizes it to fit.</summary>
        protected static void SetKeyCap(TextMeshProUGUI keyText, string key)
        {
            if (keyText == null || keyText.text == key) return;
            keyText.text = key;
            RectTransform cap = (RectTransform)keyText.transform.parent;
            float fontSize = keyText.fontSize;
            Vector2 size = new Vector2(Mathf.Max(fontSize * 2.2f, fontSize * 0.78f * key.Length + fontSize * 1.3f), fontSize * 1.9f);
            cap.sizeDelta = size;
            for (int i = 0; i < cap.childCount; i++) ((RectTransform)cap.GetChild(i)).sizeDelta = size;
        }

        /// <summary>Speech bubble with a pointer under it, pointing down at whatever sits below.</summary>
        protected static TextMeshProUGUI CreateCallout(string name, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color, out GameObject root)
        {
            RectTransform rt = CreateRect(name, parent, anchor, pos, size);
            Image tail = CreatePanel("Tail", rt, new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(26f, 26f), color);
            tail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            CreatePanel("Bubble", rt, new Vector2(0.5f, 0.5f), Vector2.zero, size, color, true);
            TextMeshProUGUI text = CreateText("Text", rt, "", RushUi.Caption, new Color(0.06f, 0.08f, 0.14f, 1f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), size - new Vector2(20f, 6f));
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.enableAutoSizing = true;
            text.fontSizeMin = 16f;
            text.fontSizeMax = RushUi.Caption;
            root = rt.gameObject;
            return text;
        }

        protected static void SetButtonColor(Button button, Image face, Color color)
        {
            if (face != null) face.color = color;
            Transform lip = button != null ? button.transform.Find("Lip") : null;
            if (lip != null) lip.GetComponent<Image>().color = RushUi.Darker(color, 0.45f);
        }

        /// <summary>
        /// A flight-control button that acts the moment a finger lands on it. Button.onClick waits for the release
        /// and is lost when the finger slides off, which made the roll feel unresponsive on phones.
        /// </summary>
        protected Button CreatePressButton(string name, RectTransform parent, string label, string icon, Color color,
            Vector2 anchor, Vector2 pos, Vector2 size, float fontSize, Action onPress, out Image face)
        {
            Button button = CreateButton(name, parent, label, icon, color, anchor, pos, size, fontSize, null, out face, out _);
            button.gameObject.AddComponent<RushPressTrigger>().onPress = onPress;
            return button;
        }
    }

    public class RushPressTrigger : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler
    {
        public Action onPress;
        private Button _button;

        private void Awake() => _button = GetComponent<Button>();

        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData eventData)
        {
            if (_button != null && !_button.interactable) return;
            onPress?.Invoke();
        }
    }
}
