using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    [StaticConstructorOnStartup]
    public static class DialogueAssets
    {
        // --- Tactical Sci-Fi Color Palette ---
        public static readonly Color TopAccentColor         = new Color(0.50f, 0.60f, 0.75f, 1f);
        public static readonly Color NameBoxBgColor         = new Color(0.10f, 0.10f, 0.15f, 1f);
        public static readonly Color NameBoxBorderColor     = new Color(0.30f, 0.35f, 0.45f, 1f);
        public static readonly Color DropShadowColor        = new Color(0f, 0f, 0f, 0.45f);
        public static readonly Color OptionCardBgColor      = new Color(0.10f, 0.15f, 0.20f, 0.90f);
        public static readonly Color OptionCardBorderColor  = new Color(0.25f, 0.35f, 0.40f, 0.85f);
        public static readonly Color OptionHoverColor       = new Color(0.20f, 0.25f, 0.33f, 0.95f);
        public static readonly Color OptionHoverBorderColor = new Color(0.55f, 0.66f, 0.80f, 1f);
        public static readonly Color DisabledCardBgColor    = new Color(0.05f, 0.10f, 0.10f, 0.75f);
        public static readonly Color DisabledCardBorderColor = new Color(0.20f, 0.20f, 0.25f, 0.65f);
        public static readonly Color DisabledTextColor      = new Color(0.45f, 0.50f, 0.55f, 0.75f);
        public static readonly Color DisabledIconColor      = new Color(1f, 1f, 1f, 0.35f);
        public static readonly Color BackOptionTextColor    = new Color(0.95f, 0.85f, 0.50f, 1f);
        public static readonly Color DividerLineColor       = new Color(0.30f, 0.35f, 0.45f, 0.55f);
        public static readonly Color MidTierColor           = new Color(0f, 0.75f, 1f);
        public static readonly Color ActiveButtonTextColor  = new Color(0.75f, 0.95f, 1f);
        public static readonly Color ActiveButtonBgColor    = new Color(0.20f, 0.35f, 0.50f, 0.95f);
        public static Color FrameBorderColor;
        public static Color BoxTopBgColor;
        public static Color BoxBottomBgColor;

        // --- Textures & Caches ---
        public static Texture2D DialogueBoxGradientTex;
        private static readonly Dictionary<int, Texture2D> BottomFadedPortraitCache = new Dictionary<int, Texture2D>();

        static DialogueAssets()
        {
            ApplyThemeColor(new Color(0.50f, 0.60f, 0.75f, 1f));
        }

        public static void ApplyThemeColor(Color primaryColor, bool useGradient = true, float alphaScale = 1f)
        {
            alphaScale = Mathf.Clamp01(alphaScale);
            Color.RGBToHSV(primaryColor, out float h, out _, out _);

            float topS = 0.35f, topV = 0.10f, topAlpha = 0.90f;
            float botS = useGradient ? 0.40f : topS;
            float botV = useGradient ? 0.30f : topV;
            float botAlpha = useGradient ? 0.95f : topAlpha;

            FrameBorderColor = WithAlpha(Color.HSVToRGB(h, 0.35f, 0.66f), 0.95f * alphaScale);
            BoxTopBgColor = WithAlpha(Color.HSVToRGB(h, topS, topV), topAlpha * alphaScale);
            BoxBottomBgColor = WithAlpha(Color.HSVToRGB(h, botS, botV), botAlpha * alphaScale);

            if (DialogueBoxGradientTex != null) Object.Destroy(DialogueBoxGradientTex);
            DialogueBoxGradientTex = CreateVerticalGradientTexture(BoxTopBgColor, BoxBottomBgColor, height: 64);
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        // --- Style & Texture Resolvers ---

        public static Texture2D LoadTextureOrNull(string path) =>
            path.NullOrEmpty() ? null : ContentFinder<Texture2D>.Get(path, false);

        public static Color GetAlignmentTierColor(AlignmentTier tier) => tier switch
        {
            AlignmentTier.Low   => ColorLibrary.RedReadable,
            AlignmentTier.Mid   => MidTierColor,
            AlignmentTier.High  => Color.green,
            _ => Color.white
        };

        public static (Color bg, Color border, Color text) GetOptionCardStyle(NovelOptionAction action, bool available, bool hovered)
        {
            if (!available)
                return (DisabledCardBgColor, DisabledCardBorderColor, DisabledTextColor);

            return (
                hovered ? OptionHoverColor : OptionCardBgColor,
                hovered ? OptionHoverBorderColor : OptionCardBorderColor,
                action is BackAction ? BackOptionTextColor : Color.white
            );
        }

        public static Texture2D GetBottomFadedPortrait(Texture2D source, float fadeBottomFraction = 0.10f)
        {
            if (source == null) return null;
            int key = source.GetInstanceID();
            if (BottomFadedPortraitCache.TryGetValue(key, out Texture2D cached) && cached != null)
                return cached;

            int w = source.width;
            int h = source.height;
            if (w <= 0 || h <= 0) return source;

            RenderTexture prevRt = RenderTexture.active;
            RenderTexture tempRt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(source, tempRt);
            RenderTexture.active = tempRt;

            Texture2D copy = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false);
            copy.ReadPixels(new Rect(0f, 0f, w, h), 0, 0);
            copy.Apply(updateMipmaps: false, makeNoLongerReadable: false);

            RenderTexture.active = prevRt;
            RenderTexture.ReleaseTemporary(tempRt);

            int fadeRows = Mathf.Clamp(Mathf.RoundToInt(h * Mathf.Clamp01(fadeBottomFraction)), 1, h);
            Color32[] pixels = copy.GetPixels32();
            for (int y = 0; y < fadeRows; y++)
            {
                float t = (float)y / fadeRows;
                float alphaFactor = Mathf.SmoothStep(0f, 1f, t);
                int rowStart = y * w;

                for (int x = 0; x < w; x++)
                {
                    Color32 c = pixels[rowStart + x];
                    c.a = (byte)Mathf.RoundToInt(c.a * alphaFactor);
                    pixels[rowStart + x] = c;
                }
            }
            copy.SetPixels32(pixels);
            copy.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            BottomFadedPortraitCache[key] = copy;
            return copy;
        }

        // --- Shared UI Controls ---

        public static bool DrawActionButton(Rect rect, string label, bool active = false)
        {
            bool hovered = Mouse.IsOver(rect);
            Color bg = active
                ? (hovered ? OptionHoverColor : ActiveButtonBgColor)
                : (hovered ? OptionHoverColor : OptionCardBgColor);
            Widgets.DrawBoxSolid(rect, bg);

            Color prevColor = GUI.color;
            TextAnchor prevAnchor = Text.Anchor;
            GUI.color = (active || hovered) ? OptionHoverBorderColor : NameBoxBorderColor;
            Widgets.DrawBox(rect, thickness: 1);

            GUI.color = active ? ActiveButtonTextColor : Color.white;
            Text.Anchor = TextAnchor.MiddleCenter;
            AutoSizedWidgets.LabelWithWidth(new Vector2(rect.x, rect.y), label, rect.width, height: rect.height, font: GameFont.Small);

            Text.Anchor = prevAnchor;
            GUI.color = prevColor;
            return Widgets.ButtonInvisible(rect);
        }

        // --- Procedural Generation ---

        private static Texture2D CreateVerticalGradientTexture(Color topColor, Color bottomColor, int height)
        {
            var tex = new Texture2D(1, height, TextureFormat.ARGB32, mipChain: false)
            {
                name = "RimNovel_DialogueBoxGradient",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            // Unity Texture2D.SetPixel: y = 0 is bottom, y = height - 1 is top
            for (int y = 0; y < height; y++)
            {
                float t = y / (float)(height - 1);
                tex.SetPixel(0, y, Color.Lerp(bottomColor, topColor, t));
            }
            tex.Apply();
            return tex;
        }
    }
}
