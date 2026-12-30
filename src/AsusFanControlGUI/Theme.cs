using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace AsusFanControlGUI
{
    public static class Theme
    {
        // Surface palette: Mangekyo Eclipse (Obsidian Ink & Sharingan Crimson)
        public static readonly Color BgWindowColor = ColorFromHex("#070508");
        public static readonly Color BgSidebarColor = ColorFromHex("#0D080C");
        public static readonly Color BgCardColor = ColorFromHex("#120C11");
        public static readonly Color BgCardHoverColor = ColorFromHex("#1C1219");
        public static readonly Color BgRecessedColor = ColorFromHex("#0A070A");
        public static readonly Color BorderColor = ColorFromHex("#2E1922");
        public static readonly Color BorderStrongColor = ColorFromHex("#4B2330");
        public static readonly Color BorderHighlightColor = ColorFromHex("#28FF2E4C");

        // Text hierarchy
        public static readonly Color TextPrimaryColor = ColorFromHex("#F8F4F5");
        public static readonly Color TextSecondaryColor = ColorFromHex("#B3A2A8");
        public static readonly Color TextMutedColor = ColorFromHex("#7B656D");

        // Semantic Accents (mapped onto Itachi / Akatsuki / Sharingan aesthetic)
        public static readonly Color CyanColor = ColorFromHex("#FF2E4C");    // Primary Sharingan Crimson
        public static readonly Color TealColor = ColorFromHex("#E11D48");    // Deep Scarlet
        public static readonly Color EmeraldColor = ColorFromHex("#FB7185"); // Pale Blood Rose (Auto/Active)
        public static readonly Color VioletColor = ColorFromHex("#C084FC");  // Tsukuyomi Violet (Curve mode)
        public static readonly Color AmberColor = ColorFromHex("#F97316");   // Amaterasu Ember (Warning/Warm)
        public static readonly Color CoralColor = ColorFromHex("#FF1744");   // Blazing Scarlet (Hot/Turbo)
        public static readonly Color LiveGreenColor = ColorFromHex("#EF4444"); // Glowing Eye Red for LIVE badge

        // Frozen brushes
        public static readonly SolidColorBrush BgWindow = Freeze(new SolidColorBrush(BgWindowColor));
        public static readonly SolidColorBrush BgSidebar = Freeze(new SolidColorBrush(BgSidebarColor));
        public static readonly SolidColorBrush BgCard = Freeze(new SolidColorBrush(BgCardColor));
        public static readonly SolidColorBrush BgCardHover = Freeze(new SolidColorBrush(BgCardHoverColor));
        public static readonly SolidColorBrush BgRecessed = Freeze(new SolidColorBrush(BgRecessedColor));
        public static readonly SolidColorBrush Border = Freeze(new SolidColorBrush(BorderColor));
        public static readonly SolidColorBrush BorderStrong = Freeze(new SolidColorBrush(BorderStrongColor));

        public static readonly SolidColorBrush TextPrimary = Freeze(new SolidColorBrush(TextPrimaryColor));
        public static readonly SolidColorBrush TextSecondary = Freeze(new SolidColorBrush(TextSecondaryColor));
        public static readonly SolidColorBrush TextMuted = Freeze(new SolidColorBrush(TextMutedColor));

        public static readonly SolidColorBrush Cyan = Freeze(new SolidColorBrush(CyanColor));
        public static readonly SolidColorBrush Teal = Freeze(new SolidColorBrush(TealColor));
        public static readonly SolidColorBrush Emerald = Freeze(new SolidColorBrush(EmeraldColor));
        public static readonly SolidColorBrush Violet = Freeze(new SolidColorBrush(VioletColor));
        public static readonly SolidColorBrush Amber = Freeze(new SolidColorBrush(AmberColor));
        public static readonly SolidColorBrush Coral = Freeze(new SolidColorBrush(CoralColor));

        public static readonly FontFamily FontUI = new FontFamily("Segoe UI, Arial");
        public static readonly FontFamily FontMono = new FontFamily("Consolas, Segoe UI");

        public static readonly Typeface TypefaceRegular = new Typeface(FontUI, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        public static readonly Typeface TypefaceMedium = new Typeface(FontUI, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);
        public static readonly Typeface TypefaceSemiBold = new Typeface(FontUI, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        public static readonly Typeface TypefaceBold = new Typeface(FontUI, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        public static readonly Typeface TypefaceMono = new Typeface(FontMono, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);

        public static Color ColorFromHex(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        public static SolidColorBrush BrushAlpha(Color c, byte alpha)
        {
            return Freeze(new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B)));
        }

        public static SolidColorBrush Freeze(SolidColorBrush b)
        {
            if (b.CanFreeze) b.Freeze();
            return b;
        }

        public static Pen FreezePen(Color c, double thickness)
        {
            SolidColorBrush b = Freeze(new SolidColorBrush(c));
            Pen p = new Pen(b, thickness);
            if (p.CanFreeze) p.Freeze();
            return p;
        }

        public static Color LerpColor(Color a, Color b, double t)
        {
            if (t < 0) t = 0;
            if (t > 1) t = 1;
            return Color.FromArgb(
                (byte)(a.A + (b.A - a.A) * t),
                (byte)(a.R + (b.R - a.R) * t),
                (byte)(a.G + (b.G - a.G) * t),
                (byte)(a.B + (b.B - a.B) * t)
            );
        }

        public static Color TempColor(double tempC)
        {
            if (tempC <= 50.0) return ColorFromHex("#F43F5E");
            if (tempC <= 66.0) return LerpColor(ColorFromHex("#F43F5E"), ColorFromHex("#FF2E4C"), (tempC - 50.0) / 16.0);
            if (tempC <= 78.0) return LerpColor(ColorFromHex("#FF2E4C"), ColorFromHex("#F97316"), (tempC - 66.0) / 12.0);
            return ColorFromHex("#FF1744");
        }

        public static string TempStatusLabel(double tempC)
        {
            if (tempC <= 50.0) return "CALM";
            if (tempC <= 66.0) return "AWAKENED";
            if (tempC <= 79.0) return "IGNITED";
            return "AMATERASU";
        }

        public static Color DutyColor(double percent)
        {
            if (percent <= 0) return TextMutedColor;
            if (percent < 50) return ColorFromHex("#E11D48");
            if (percent < 78) return ColorFromHex("#FF2E4C");
            if (percent < 92) return ColorFromHex("#F97316");
            return ColorFromHex("#FF1744");
        }

        public static DropShadowEffect SubtleGlow(Color c, double blur, double opacity)
        {
            DropShadowEffect e = new DropShadowEffect();
            e.Color = c;
            e.ShadowDepth = 0;
            e.BlurRadius = blur;
            e.Opacity = opacity;
            return e;
        }
    }
}
