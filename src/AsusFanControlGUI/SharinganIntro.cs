using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AsusFanControlGUI
{
    public struct EmberParticle
    {
        public double X;
        public double Y;
        public double Vx;
        public double Vy;
        public double Size;
        public double Alpha;
    }

    public enum CharacterPoseMode
    {
        Calm,
        Focused,
        Adaptive,
        Rage
    }

    /// <summary>
    /// Lightweight obsidian + crimson cloud & drifting ember backdrop (zero per-frame heap churn).
    /// </summary>
    public class AkatsukiBackdrop : FrameworkElement
    {
        private readonly EmberParticle[] _embers = new EmberParticle[14];
        private readonly Random _rng = new Random(7);
        private double _drift = 0.0;
        private CharacterPoseMode _mode = CharacterPoseMode.Calm;

        private static readonly Geometry CloudGeom = CreateCloudGeometry();
        private static readonly SolidColorBrush CloudFill = Freeze(new SolidColorBrush(Color.FromArgb(20, 225, 29, 72)));
        private static readonly Pen CloudEdge = FreezePen(Color.FromArgb(34, 255, 65, 95), 1.4);
        private static readonly SolidColorBrush EmberBrush = Freeze(new SolidColorBrush(Color.FromArgb(145, 255, 58, 86)));
        private static readonly SolidColorBrush RageEmberBrush = Freeze(new SolidColorBrush(Color.FromArgb(200, 255, 110, 48)));

        public AkatsukiBackdrop()
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
            for (int i = 0; i < _embers.Length; i++)
            {
                _embers[i].X = _rng.NextDouble() * 1080.0;
                _embers[i].Y = _rng.NextDouble() * 660.0;
                _embers[i].Vx = 10.0 + _rng.NextDouble() * 14.0;
                _embers[i].Vy = -14.0 - _rng.NextDouble() * 16.0;
                _embers[i].Size = 1.6 + _rng.NextDouble() * 2.0;
                _embers[i].Alpha = 0.4 + _rng.NextDouble() * 0.4;
            }
        }

        public void SetMode(CharacterPoseMode mode) { _mode = mode; }

        public void Step(double dt)
        {
            // Ambient backdrop is static (zero continuous CPU usage)
        }

        private static SolidColorBrush Freeze(SolidColorBrush b) { b.Freeze(); return b; }
        private static Pen FreezePen(Color c, double t) { Pen p = new Pen(Freeze(new SolidColorBrush(c)), t); p.Freeze(); return p; }

        private static Geometry CreateCloudGeometry()
        {
            PathFigure f = new PathFigure { StartPoint = new Point(0, 26), IsClosed = true };
            f.Segments.Add(new BezierSegment(new Point(2, 10), new Point(22, 6), new Point(30, 14), true));
            f.Segments.Add(new BezierSegment(new Point(38, -2), new Point(66, -2), new Point(72, 14), true));
            f.Segments.Add(new BezierSegment(new Point(86, 4), new Point(108, 12), new Point(104, 28), true));
            f.Segments.Add(new BezierSegment(new Point(98, 42), new Point(72, 42), new Point(64, 34), true));
            f.Segments.Add(new BezierSegment(new Point(48, 44), new Point(22, 42), new Point(14, 34), true));
            f.Segments.Add(new BezierSegment(new Point(2, 36), new Point(-2, 32), new Point(0, 26), true));
            PathGeometry g = new PathGeometry();
            g.Figures.Add(f);
            g.Freeze();
            return g;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth > 10 ? ActualWidth : 748.0;
            double h = ActualHeight > 10 ? ActualHeight : 658.0;

            dc.PushTransform(new TranslateTransform(w * 0.62, 82));
            dc.PushTransform(new ScaleTransform(1.25, 1.25));
            dc.DrawGeometry(CloudFill, CloudEdge, CloudGeom);
            dc.Pop(); dc.Pop();

            dc.PushTransform(new TranslateTransform(w * 0.04, h - 140));
            dc.PushTransform(new ScaleTransform(1.1, 1.1));
            dc.DrawGeometry(CloudFill, CloudEdge, CloudGeom);
            dc.Pop(); dc.Pop();
        }
    }

    /// <summary>
    /// Lightweight awakening splash overlay (~1.9s, click to skip). Released from memory once complete.
    /// </summary>
    public class SharinganAwakeningOverlay : FrameworkElement
    {
        private double _elapsed = 0.0;
        private double _angle = 0.0;
        private const double TotalDuration = 1.95;
        private bool _done = false;
        private static readonly Geometry BladeGeom = CreateBlade();
        private static readonly SolidColorBrush InkBrush = Freeze(new SolidColorBrush(Color.FromArgb(255, 8, 3, 5)));

        public event EventHandler Finished;

        public SharinganAwakeningOverlay()
        {
            Cursor = Cursors.Hand;
            MouseLeftButtonDown += delegate { CompleteNow(); };
        }

        private static SolidColorBrush Freeze(SolidColorBrush b) { b.Freeze(); return b; }

        public void SetTimeForPreview(double seconds)
        {
            _elapsed = seconds;
            _angle = seconds * 220.0;
            InvalidateVisual();
        }

        public void Step(double dt)
        {
            if (_done) return;
            _elapsed += dt;
            double spin = _elapsed < 0.55 ? 110.0 : (_elapsed < 1.10 ? 920.0 : 140.0);
            _angle = (_angle + spin * dt) % 360.0;
            if (_elapsed >= TotalDuration) { CompleteNow(); return; }
            InvalidateVisual();
        }

        private void CompleteNow()
        {
            if (_done) return;
            _done = true;
            Visibility = Visibility.Collapsed;
            if (Finished != null) Finished(this, EventArgs.Empty);
        }

        private static Geometry CreateBlade()
        {
            PathFigure f = new PathFigure { StartPoint = new Point(0, -4), IsClosed = true };
            f.Segments.Add(new BezierSegment(new Point(42, -20), new Point(58, -50), new Point(22, -68), true));
            f.Segments.Add(new BezierSegment(new Point(2, -70), new Point(-20, -42), new Point(-12, -5), true));
            PathGeometry g = new PathGeometry();
            g.Figures.Add(f);
            g.Freeze();
            return g;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth > 10 ? ActualWidth : 1088.0;
            double h = ActualHeight > 10 ? ActualHeight : 658.0;

            double fadeOut = _elapsed > 1.48 ? Math.Max(0.0, 1.0 - (_elapsed - 1.48) / 0.47) : 1.0;
            double a = Math.Min(1.0, _elapsed / 0.35) * fadeOut;

            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)(250 * fadeOut), 6, 3, 6)), null, new Rect(0, 0, w, h), 16, 16);

            Point c = new Point(w / 2.0, h / 2.0 - 26.0);
            double irisR = 72.0;

            RadialGradientBrush glow = new RadialGradientBrush(
                Color.FromArgb((byte)(120 * a), 225, 29, 72), Color.FromArgb(0, 225, 29, 72));
            dc.DrawEllipse(glow, null, c, 175, 175);

            if (_elapsed >= 0.85)
            {
                double bt = _elapsed - 0.85;
                double rRing = 70.0 + bt * 340.0;
                double ra = Math.Max(0.0, 1.0 - bt / 0.85) * fadeOut;
                dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb((byte)(210 * ra), 255, 46, 76)), 3.0), c, rRing, rRing);
            }

            RadialGradientBrush iris = new RadialGradientBrush(
                Color.FromArgb((byte)(255 * a), 255, 42, 68),
                Color.FromArgb((byte)(255 * a), 108, 8, 22));
            dc.DrawEllipse(iris, new Pen(InkBrush, 4.0), c, irisR, irisR);

            double sc = irisR / 72.0;
            dc.PushTransform(new TranslateTransform(c.X, c.Y));
            dc.PushTransform(new ScaleTransform(sc, sc));
            dc.PushTransform(new RotateTransform(_angle));
            for (int i = 0; i < 3; i++)
            {
                dc.PushTransform(new RotateTransform(i * 120.0));
                dc.DrawGeometry(InkBrush, null, BladeGeom);
                dc.Pop();
            }
            dc.Pop(); dc.Pop(); dc.Pop();
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(255 * a), 255, 58, 86)), new Pen(InkBrush, 1.4), c, irisR * 0.16, irisR * 0.16);

            if (_elapsed >= 0.9)
            {
                double ta = Math.Min(1.0, (_elapsed - 0.9) / 0.3) * fadeOut;
                FormattedText ft = new FormattedText("KUROKAZE", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    Theme.TypefaceBold, 30, new SolidColorBrush(Color.FromArgb((byte)(255 * ta), 248, 244, 245)));
                FormattedText sub = new FormattedText("BLACK   WIND   ·   THERMAL   HUD", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    Theme.TypefaceMono, 10.5, new SolidColorBrush(Color.FromArgb((byte)(225 * ta), 255, 62, 88)));
                dc.DrawText(ft, new Point(c.X - ft.Width / 2.0, c.Y + irisR + 26));
                dc.DrawText(sub, new Point(c.X - sub.Width / 2.0, c.Y + irisR + 64));
            }
        }
    }

    /// <summary>
    /// Original copyright-free Eclipse Ronin character showcase with dynamic mode-driven movement
    /// (Calm breathing / Focused / Adaptive violet aura / Rage Mode zoom + shake + lightning + blazing eyes).
    /// Supports optional drop-in custom art at assets\custom_character.jpg/.png.
    /// </summary>
    public class ItachiShowcase : FrameworkElement
    {
        private readonly ImageSource _portrait;
        private readonly EmberParticle[] _rageEmbers = new EmberParticle[20];
        private readonly Random _rng = new Random(99);

        private double _phase = 0.0;
        private double _shakeTime = 0.0;
        private double _burstRemaining = 0.0; // >0 only during brief 0.65s one-shot mode-change transition
        private double _zoom = 1.0;
        private double _targetZoom = 1.0;
        private double _tempC = 52.0;
        private string _tempLabel = "52°C";
        private CharacterPoseMode _mode = CharacterPoseMode.Calm;

        // Normalized eye positions inside crimson_shadow_sovereign_v2 (560x746)
        private const double LeftEyeNx = 0.464;
        private const double LeftEyeNy = 0.258;
        private const double RightEyeNx = 0.525;
        private const double RightEyeNy = 0.253;

        private static readonly SolidColorBrush VoidBrush = Freeze(new SolidColorBrush(Color.FromArgb(255, 7, 5, 8)));
        private static readonly LinearGradientBrush LeftFade = FreezeGrad(Color.FromArgb(255, 7, 5, 8), Color.FromArgb(0, 7, 5, 8), new Point(0, 0), new Point(1, 0));
        private static readonly LinearGradientBrush BotFade = FreezeGrad(Color.FromArgb(0, 7, 5, 8), Color.FromArgb(242, 7, 5, 8), new Point(0, 0), new Point(0, 1));
        private static readonly Pen CalmBracket = FreezePen(Color.FromArgb(140, 255, 46, 76), 1.6);
        private static readonly Pen AdaptiveBracket = FreezePen(Color.FromArgb(170, 192, 132, 252), 1.8);
        private static readonly Pen RageBracket = FreezePen(Color.FromArgb(230, 255, 80, 30), 2.2);

        public ItachiShowcase()
        {
            ClipToBounds = true;
            IsHitTestVisible = false;
            _portrait = LoadLightweightPortrait();
            for (int i = 0; i < _rageEmbers.Length; i++)
            {
                _rageEmbers[i].X = _rng.NextDouble();
                _rageEmbers[i].Y = _rng.NextDouble();
                _rageEmbers[i].Vy = 0.35 + _rng.NextDouble() * 0.55;
                _rageEmbers[i].Vx = (_rng.NextDouble() - 0.5) * 0.14;
                _rageEmbers[i].Size = 1.6 + _rng.NextDouble() * 3.0;
            }
        }

        private static SolidColorBrush Freeze(SolidColorBrush b) { b.Freeze(); return b; }
        private static Pen FreezePen(Color c, double t) { Pen p = new Pen(Freeze(new SolidColorBrush(c)), t); p.Freeze(); return p; }
        private static LinearGradientBrush FreezeGrad(Color a, Color b, Point p1, Point p2)
        {
            LinearGradientBrush g = new LinearGradientBrush(a, b, p1, p2);
            g.Freeze();
            return g;
        }

        private static ImageSource LoadLightweightPortrait()
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string[] customPaths = new string[]
                {
                    Path.Combine(baseDir, "assets", "custom_character.png"),
                    Path.Combine(baseDir, "assets", "custom_character.jpg")
                };
                for (int i = 0; i < customPaths.Length; i++)
                {
                    if (File.Exists(customPaths[i]))
                    {
                        BitmapImage cbi = new BitmapImage();
                        cbi.BeginInit();
                        cbi.UriSource = new Uri(customPaths[i], UriKind.Absolute);
                        cbi.DecodePixelWidth = 380;
                        cbi.CacheOption = BitmapCacheOption.OnLoad;
                        cbi.EndInit();
                        cbi.Freeze();
                        return cbi;
                    }
                }

                Stream s = typeof(ItachiShowcase).Assembly.GetManifestResourceStream("eclipse_warrior.jpg");
                if (s != null)
                {
                    BitmapImage bi = new BitmapImage();
                    bi.BeginInit();
                    bi.StreamSource = s;
                    bi.DecodePixelWidth = 380;
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.EndInit();
                    bi.Freeze();
                    return bi;
                }
            }
            catch { }
            return null;
        }

        public CharacterPoseMode CurrentMode { get { return _mode; } }

        public bool IsTransitioning { get { return _burstRemaining > 0.0; } }

        public bool SetThermalState(string appMode, double tempC, int dutyPercent)
        {
            _tempC = tempC;
            _tempLabel = tempC > 0 ? Math.Round(tempC).ToString("0") + "°C" : "--";

            CharacterPoseMode next;
            double nextZoom;
            if ((appMode == "Manual" && dutyPercent >= 85) || tempC >= 80.0)
            {
                next = CharacterPoseMode.Rage;
                nextZoom = 1.075;
            }
            else if (appMode == "Curve")
            {
                next = CharacterPoseMode.Adaptive;
                nextZoom = 1.03;
            }
            else if (appMode == "Manual")
            {
                next = CharacterPoseMode.Focused;
                nextZoom = 1.02;
            }
            else
            {
                next = CharacterPoseMode.Calm;
                nextZoom = 1.0;
            }

            bool changed = (next != _mode);
            _mode = next;
            _targetZoom = nextZoom;

            if (changed)
            {
                // Play a crisp one-shot transition burst, then settle completely still!
                _burstRemaining = 0.75;
                _phase = 0.0;
                _shakeTime = 0.0;
            }
            InvalidateVisual();
            return changed;
        }

        public void SetBurstPreview(double remainingSeconds)
        {
            _burstRemaining = remainingSeconds;
            _zoom = _targetZoom;
            InvalidateVisual();
        }

        public bool Step(double dt)
        {
            if (_burstRemaining <= 0.0)
            {
                // Completely still — no continuous animation or redraws!
                return false;
            }

            _burstRemaining -= dt;
            _shakeTime += dt;
            _phase = (_phase + dt * 9.0) % (Math.PI * 2.0);
            _zoom += (_targetZoom - _zoom) * Math.Min(1.0, dt * 11.0);

            if (_burstRemaining <= 0.0)
            {
                _burstRemaining = 0.0;
                _zoom = _targetZoom;
            }

            InvalidateVisual();
            return _burstRemaining > 0.0;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 10 || h <= 10) return;

            dc.DrawRectangle(VoidBrush, null, new Rect(0, 0, w, h));

            // Clean cinematic zoom-in snap (zero shaky jitter!) during 0.75s burst
            double burstFrac = _burstRemaining > 0.0 ? Math.Max(0.0, Math.Min(1.0, _burstRemaining / 0.75)) : 0.0;
            double burstProg = 1.0 - burstFrac; // 0 -> 1 over the burst
            double easeOut = 1.0 - Math.Pow(1.0 - burstProg, 3.0);

            // Backdrop aura (blazing crimson solar flare in Rage Mode)
            if (_mode == CharacterPoseMode.Rage)
            {
                double auraP = 0.80 + 0.20 * burstFrac;
                RadialGradientBrush rageAura = new RadialGradientBrush(
                    Color.FromArgb((byte)(165 * auraP), 255, 42, 18),
                    Color.FromArgb(0, 225, 0, 20));
                dc.DrawEllipse(rageAura, null, new Point(w * 0.5, h * 0.34), w * 0.76, h * 0.46);
            }
            else if (_mode == CharacterPoseMode.Adaptive)
            {
                RadialGradientBrush vAura = new RadialGradientBrush(
                    Color.FromArgb(85, 192, 132, 252),
                    Color.FromArgb(0, 120, 30, 180));
                dc.DrawEllipse(vAura, null, new Point(w * 0.5, h * 0.36), w * 0.62, h * 0.34);
            }

            // Draw character scaled smoothly with zoom snap (extra pop on Rage activation!)
            double popExtra = (_mode == CharacterPoseMode.Rage && burstFrac > 0.0) ? (0.035 * burstFrac) : 0.0;
            double imgAspect = (_portrait != null && _portrait.Height > 0) ? (_portrait.Width / _portrait.Height) : 0.75;
            double drawH = h * 0.98 * (_zoom + popExtra);
            double drawW = drawH * imgAspect;
            double drawX = (w - drawW) * 0.5;
            double drawY = (h - drawH) * 0.22;

            if (_portrait != null)
            {
                dc.DrawImage(_portrait, new Rect(drawX, drawY, drawW, drawH));
            }

            // One-shot RAGE shockwave rings + diagonal crimson anime slash flash
            if (_mode == CharacterPoseMode.Rage && burstFrac > 0.0)
            {
                Point eclipseCenter = new Point(drawX + drawW * 0.495, drawY + drawH * 0.255);
                double r1 = 38.0 + easeOut * 195.0;
                double r2 = 20.0 + easeOut * 135.0;
                byte a1 = (byte)(210 * burstFrac);
                byte a2 = (byte)(155 * burstFrac);
                dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(a1, 255, 62, 30)), 2.8 * burstFrac + 0.8), eclipseCenter, r1, r1);
                dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(a2, 255, 195, 120)), 1.4), eclipseCenter, r2, r2);

                // Sleek diagonal crimson-white energy slash flash across frame
                double slashAlpha = Math.Sin(burstProg * Math.PI);
                if (slashAlpha > 0.02)
                {
                    Point s1 = new Point(w * (-0.05 + easeOut * 0.12), h * (0.62 - easeOut * 0.08));
                    Point s2 = new Point(w * (0.98 - easeOut * 0.04), h * (0.08 + easeOut * 0.04));
                    Pen slashGlow = new Pen(new SolidColorBrush(Color.FromArgb((byte)(145 * slashAlpha), 255, 42, 28)), 9.0 * slashAlpha + 2.0);
                    slashGlow.StartLineCap = PenLineCap.Round;
                    slashGlow.EndLineCap = PenLineCap.Round;
                    Pen slashCore = new Pen(new SolidColorBrush(Color.FromArgb((byte)(235 * slashAlpha), 255, 225, 200)), 2.0);
                    slashCore.StartLineCap = PenLineCap.Round;
                    slashCore.EndLineCap = PenLineCap.Round;
                    dc.DrawLine(slashGlow, s1, s2);
                    dc.DrawLine(slashCore, s1, s2);
                }

                // Brief subtle crimson edge vignette flash
                RadialGradientBrush flash = new RadialGradientBrush(
                    Color.FromArgb(0, 255, 40, 20),
                    Color.FromArgb((byte)(80 * burstFrac), 255, 28, 18));
                dc.DrawRectangle(flash, null, new Rect(0, 0, w, h));
            }

            // Crisp steady glowing eye orbs (intensified anamorphic flare during burst!)
            double pulse = 0.88 + 0.42 * burstFrac;
            double mult = _mode == CharacterPoseMode.Rage ? 1.55 : (_mode == CharacterPoseMode.Focused ? 1.15 : (_mode == CharacterPoseMode.Adaptive ? 1.05 : 0.82));
            Color eyeCol = _mode == CharacterPoseMode.Rage
                ? Color.FromArgb(255, 255, 55, 20)
                : (_mode == CharacterPoseMode.Adaptive ? Color.FromArgb(255, 240, 48, 120) : Color.FromArgb(255, 255, 34, 68));

            Point eL = new Point(drawX + drawW * LeftEyeNx, drawY + drawH * LeftEyeNy);
            Point eR = new Point(drawX + drawW * RightEyeNx, drawY + drawH * RightEyeNy);
            double glowR = Math.Max(14.0, drawW * 0.056) * mult * pulse;

            DrawEyeGlow(dc, eL, glowR, eyeCol, Math.Min(1.0, pulse), _mode == CharacterPoseMode.Rage);
            DrawEyeGlow(dc, eR, glowR, eyeCol, Math.Min(1.0, pulse), _mode == CharacterPoseMode.Rage);

            // Subtle static embers (slightly brighter in Rage Mode)
            int count = _mode == CharacterPoseMode.Rage ? 14 : (_mode == CharacterPoseMode.Calm ? 5 : 8);
            for (int i = 0; i < count; i++)
            {
                double ex = _rageEmbers[i].X * w;
                double ey = _rageEmbers[i].Y * h;
                double er = _mode == CharacterPoseMode.Rage ? _rageEmbers[i].Size * 1.0 : _rageEmbers[i].Size * 0.78;
                Color ec = _mode == CharacterPoseMode.Rage ? Color.FromArgb(170, 255, 118, 42) : Color.FromArgb(110, 255, 52, 82);
                dc.DrawEllipse(new SolidColorBrush(ec), null, new Point(ex, ey), er, er);
            }

            // Smooth left & bottom obsidian fade
            dc.DrawRectangle(LeftFade, null, new Rect(0, 0, Math.Min(64, w * 0.22), h));
            dc.DrawRectangle(BotFade, null, new Rect(0, h * 0.72, w, h * 0.28));

            // Dynamic mode-colored HUD corner brackets
            Pen brPen = _mode == CharacterPoseMode.Rage ? RageBracket : (_mode == CharacterPoseMode.Adaptive ? AdaptiveBracket : CalmBracket);
            double pad = 16, len = 18;
            dc.DrawLine(brPen, new Point(w - pad - len, pad + 38), new Point(w - pad, pad + 38));
            dc.DrawLine(brPen, new Point(w - pad, pad + 38), new Point(w - pad, pad + 38 + len));
            dc.DrawLine(brPen, new Point(pad + 6, h - pad), new Point(pad + 6 + len, h - pad));
            dc.DrawLine(brPen, new Point(pad + 6, h - pad), new Point(pad + 6, h - pad - len));
            dc.DrawLine(brPen, new Point(w - pad - len, h - pad), new Point(w - pad, h - pad));
            dc.DrawLine(brPen, new Point(w - pad, h - pad), new Point(w - pad, h - pad - len));

            // Floating HUD mode badge + thermal status
            string modeTitle = _mode == CharacterPoseMode.Rage ? "RAGE  ·  OVERDRIVE"
                : (_mode == CharacterPoseMode.Adaptive ? "CURVE  ·  ADAPTIVE"
                : (_mode == CharacterPoseMode.Focused ? "MANUAL  ·  FOCUSED" : "AUTO  ·  CALM STANCE"));
            Color badgeCol = _mode == CharacterPoseMode.Rage ? Color.FromArgb(255, 255, 92, 36)
                : (_mode == CharacterPoseMode.Adaptive ? Color.FromArgb(255, 192, 132, 252)
                : Color.FromArgb(255, 255, 62, 88));

            FormattedText tFt = new FormattedText("KUROKAZE", CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, Theme.TypefaceBold, 11.5, Theme.TextPrimary);
            FormattedText sFt = new FormattedText(modeTitle + "   ·   " + _tempLabel, CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, Theme.TypefaceMono, 9.2, new SolidColorBrush(badgeCol));
            dc.DrawText(tFt, new Point(w / 2.0 - tFt.Width / 2.0, h - 54));
            dc.DrawText(sFt, new Point(w / 2.0 - sFt.Width / 2.0, h - 36));
        }

        private void DrawRageArcs(DrawingContext dc, double w, double h, double sx, double sy)
        {
            double seed = Math.Floor(_shakeTime * 14.0);
            Random lr = new Random((int)seed * 31 + 7);
            Pen arcGlow = new Pen(new SolidColorBrush(Color.FromArgb(125, 255, 42, 20)), 4.0);
            Pen arcCore = new Pen(new SolidColorBrush(Color.FromArgb(230, 255, 195, 150)), 1.3);

            for (int b = 0; b < 3; b++)
            {
                double startX = (b == 0 ? w * 0.14 : (b == 1 ? w * 0.84 : w * 0.28)) + sx;
                double startY = h * (0.20 + lr.NextDouble() * 0.35) + sy;
                PathFigure pf = new PathFigure { StartPoint = new Point(startX, startY), IsClosed = false };
                double cx = startX, cy = startY;
                for (int s = 0; s < 4; s++)
                {
                    cx += (lr.NextDouble() - 0.5) * 44.0;
                    cy += 22.0 + lr.NextDouble() * 32.0;
                    pf.Segments.Add(new LineSegment(new Point(cx, cy), true));
                }
                PathGeometry pg = new PathGeometry();
                pg.Figures.Add(pf);
                dc.DrawGeometry(null, arcGlow, pg);
                dc.DrawGeometry(null, arcCore, pg);
            }
        }

        private static void DrawEyeGlow(DrawingContext dc, Point center, double glowR, Color col, double pulse, bool rage)
        {
            RadialGradientBrush outer = new RadialGradientBrush(
                Color.FromArgb((byte)Math.Min(235, (rage ? 200 : 145) * pulse), col.R, col.G, col.B),
                Color.FromArgb(0, col.R, 0, 20));
            dc.DrawEllipse(outer, null, center, glowR * (rage ? 1.8 : 1.35), glowR * 0.88);

            // Horizontal anime eye flare streak (massive & fierce in Rage Mode!)
            double flareW = glowR * (rage ? 4.4 : 2.3);
            double flareH = rage ? 2.6 : 1.6;
            LinearGradientBrush flare = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(0, col.R, col.G, col.B), 0.0),
                    new GradientStop(Color.FromArgb((byte)Math.Min(255, (rage ? 240 : 140) * pulse), 255, rage ? (byte)150 : (byte)95, rage ? (byte)90 : (byte)110), 0.5),
                    new GradientStop(Color.FromArgb(0, col.R, col.G, col.B), 1.0)
                }, 0.0);
            dc.DrawRectangle(flare, null, new Rect(center.X - flareW * 0.5, center.Y - flareH * 0.5, flareW, flareH));
        }
    }
}
