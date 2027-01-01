using System;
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
    /// Lightweight static obsidian + crimson cloud backdrop (0% idle CPU usage).
    /// </summary>
    public class AkatsukiBackdrop : FrameworkElement
    {
        private static readonly Geometry CloudGeom = CreateCloudGeometry();
        private static readonly SolidColorBrush CloudFill = Freeze(new SolidColorBrush(Color.FromArgb(20, 225, 29, 72)));
        private static readonly Pen CloudEdge = FreezePen(Color.FromArgb(34, 255, 65, 95), 1.4);

        public AkatsukiBackdrop()
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
        }

        public void SetMode(CharacterPoseMode mode) { }
        public void Step(double dt) { }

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
    /// 60 FPS 3D-style awakening splash overlay (~2.05s, click to skip).
    /// Features intersecting tilted 3D orbital rings, depth-pop crest, shockwave pulse & specular gleam.
    /// Completely detached and released from memory once complete.
    /// </summary>
    public class SharinganAwakeningOverlay : FrameworkElement
    {
        private double _elapsed = 0.0;
        private double _angle = 0.0;
        private const double TotalDuration = 2.05;
        private bool _done = false;
        private static readonly Geometry BladeGeom = CreateBlade();
        private static readonly SolidColorBrush InkBrush = Freeze(new SolidColorBrush(Color.FromArgb(255, 8, 3, 5)));

        private static readonly SolidColorBrush BgBaseBrush = Freeze(new SolidColorBrush(Color.FromArgb(255, 6, 3, 6)));
        private static readonly SolidColorBrush NodeDotBrush = Freeze(new SolidColorBrush(Color.FromArgb(225, 255, 232, 220)));
        private static readonly Pen IrisOutlinePen = FreezePen(Color.FromArgb(255, 8, 3, 5), 4.0);
        private static readonly Pen PupilOutlinePen = FreezePen(Color.FromArgb(255, 8, 3, 5), 1.4);
        private static readonly Pen RimHighlightPen = FreezePen(Color.FromArgb(85, 255, 205, 215), 1.6);
        private static readonly RadialGradientBrush IrisGrad = CreateIrisGrad();
        private static readonly RadialGradientBrush HaloGrad = CreateHaloGrad();
        private static readonly FormattedText TitleText = CreateFrozenText("KUROKAZE", Theme.TypefaceBold, 31, Colors.White);
        private static readonly FormattedText SubText = CreateFrozenText("BLACK   WIND   ·   THERMAL   HUD", Theme.TypefaceMono, 10.5, Color.FromArgb(255, 255, 62, 88));
        private static readonly SolidColorBrush PupilBrush = Freeze(new SolidColorBrush(Color.FromArgb(255, 255, 58, 86)));
        private static readonly Pen RingCrimsonPen = FreezePen(Color.FromArgb(215, 255, 46, 76), 2.4);
        private static readonly Pen RingGoldPen = FreezePen(Color.FromArgb(140, 255, 200, 145), 1.3);
        private static readonly Pen OrbitPen1 = FreezePen(Color.FromArgb(150, 255, 62, 92), 1.6);
        private static readonly Pen OrbitPen2 = FreezePen(Color.FromArgb(110, 192, 132, 252), 1.2);
        private static readonly Pen OrbitPen3 = FreezePen(Color.FromArgb(100, 255, 168, 120), 1.0);

        public event EventHandler Finished;

        public SharinganAwakeningOverlay()
        {
            Cursor = Cursors.Hand;
            MouseLeftButtonDown += delegate { CompleteNow(); };
        }

        private static SolidColorBrush Freeze(SolidColorBrush b) { b.Freeze(); return b; }
        private static Pen FreezePen(Color c, double t) { Pen p = new Pen(Freeze(new SolidColorBrush(c)), t); p.Freeze(); return p; }
        private static RadialGradientBrush CreateIrisGrad()
        {
            RadialGradientBrush r = new RadialGradientBrush(Color.FromArgb(255, 255, 46, 72), Color.FromArgb(255, 98, 6, 20));
            r.GradientOrigin = new Point(0.36, 0.34);
            r.Freeze();
            return r;
        }
        private static RadialGradientBrush CreateHaloGrad()
        {
            RadialGradientBrush r = new RadialGradientBrush(Color.FromArgb(145, 225, 29, 72), Color.FromArgb(0, 225, 29, 72));
            r.Freeze();
            return r;
        }
        private static FormattedText CreateFrozenText(string text, Typeface tf, double size, Color c)
        {
            return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, size, Freeze(new SolidColorBrush(c)));
        }

        public void SetTimeForPreview(double seconds)
        {
            _elapsed = seconds;
            _angle = seconds * 240.0;
            InvalidateVisual();
        }

        public void Step(double dt)
        {
            if (_done) return;
            _elapsed += dt;
            // Smooth spin curve: slow awaken -> rapid vortex -> confident lock-in
            double spin;
            if (_elapsed < 0.45) spin = 90.0 + (_elapsed / 0.45) * 260.0;
            else if (_elapsed < 1.15) spin = 350.0 + Math.Sin((_elapsed - 0.45) / 0.70 * Math.PI) * 760.0;
            else spin = 180.0 * Math.Max(0.25, 1.0 - (_elapsed - 1.15) / 0.90);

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

        private static double EaseOutCubic(double t)
        {
            t = Math.Max(0.0, Math.Min(1.0, t));
            return 1.0 - Math.Pow(1.0 - t, 3.0);
        }

        private static double EaseOutBack(double t)
        {
            t = Math.Max(0.0, Math.Min(1.0, t));
            const double c1 = 1.70158;
            const double c3 = c1 + 1.0;
            return 1.0 + c3 * Math.Pow(t - 1.0, 3.0) + c1 * Math.Pow(t - 1.0, 2.0);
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

            double fadeOut = _elapsed > 1.52 ? Math.Max(0.0, 1.0 - (_elapsed - 1.52) / 0.53) : 1.0;
            double fadeIn = EaseOutCubic(_elapsed / 0.36);
            double a = fadeIn * fadeOut;

            // Smooth 3D depth zoom: emerges from deep space -> slight overshoot -> settles -> dissolves forward
            double enterScale = 0.62 + 0.38 * EaseOutBack(Math.Min(1.0, _elapsed / 0.72));
            double exitZoom = _elapsed > 1.52 ? (1.0 + Math.Pow((_elapsed - 1.52) / 0.53, 2.0) * 0.22) : 1.0;
            double depthScale = enterScale * exitZoom;

            dc.PushOpacity(fadeOut);
            dc.DrawRectangle(BgBaseBrush, null, new Rect(0, 0, w, h));
            dc.Pop();

            Point c = new Point(w / 2.0, h / 2.0 - 24.0);
            double irisR = 72.0;

            // Deep atmospheric halo (cached frozen gradient + PushOpacity = zero GC allocation!)
            dc.PushOpacity(a);
            dc.DrawEllipse(HaloGrad, null, c, 210 * depthScale, 210 * depthScale);

            // 3D tilted orbital gyroscope rings
            DrawOrbitalRing(dc, c, 134 * depthScale, 38 * depthScale, -22.0 + _elapsed * 32.0, OrbitPen1);
            DrawOrbitalRing(dc, c, 152 * depthScale, 46 * depthScale, 28.0 - _elapsed * 26.0, OrbitPen2);
            DrawOrbitalRing(dc, c, 118 * depthScale, 30 * depthScale, 82.0 + _elapsed * 42.0, OrbitPen3);
            dc.Pop();

            // Twin expanding 3D shockwave pulses
            if (_elapsed >= 0.78)
            {
                double bt = Math.Min(1.0, (_elapsed - 0.78) / 0.90);
                double be = EaseOutCubic(bt);
                double rRing = (70.0 + be * 310.0);
                double ra = (1.0 - bt) * fadeOut;
                dc.PushOpacity(ra);
                dc.DrawEllipse(null, RingCrimsonPen, c, rRing, rRing);
                dc.DrawEllipse(null, RingGoldPen, c, rRing * 0.78, rRing * 0.78);
                dc.Pop();
            }

            // Central 3D-scaled crest emblem (zero per-frame gradient/brush allocation!)
            dc.PushOpacity(a);
            dc.PushTransform(new TranslateTransform(c.X, c.Y));
            dc.PushTransform(new ScaleTransform(depthScale, depthScale));

            dc.DrawEllipse(IrisGrad, IrisOutlinePen, new Point(0, 0), irisR, irisR);
            dc.DrawEllipse(null, RimHighlightPen, new Point(0, 0), irisR - 4.0, irisR - 4.0);

            dc.PushTransform(new RotateTransform(_angle));
            for (int i = 0; i < 3; i++)
            {
                dc.PushTransform(new RotateTransform(i * 120.0));
                dc.DrawGeometry(InkBrush, null, BladeGeom);
                dc.Pop();
            }
            dc.Pop();

            dc.DrawEllipse(PupilBrush, PupilOutlinePen, new Point(0, 0), irisR * 0.16, irisR * 0.16);
            dc.Pop();
            dc.Pop();
            dc.Pop();

            // Cached FormattedText title reveal
            if (_elapsed >= 0.80)
            {
                double tp = EaseOutCubic((_elapsed - 0.80) / 0.42);
                double ty = c.Y + irisR + 28 + (1.0 - tp) * 14.0;
                dc.PushOpacity(tp * fadeOut);
                dc.DrawText(TitleText, new Point(c.X - TitleText.Width / 2.0, ty));
                dc.DrawText(SubText, new Point(c.X - SubText.Width / 2.0, ty + 38));
                dc.Pop();
            }
        }

        private static void DrawOrbitalRing(DrawingContext dc, Point center, double rx, double ry, double angleDeg, Pen p)
        {
            dc.PushTransform(new TranslateTransform(center.X, center.Y));
            dc.PushTransform(new RotateTransform(angleDeg));
            dc.DrawEllipse(null, p, new Point(0, 0), rx, ry);
            double rad = (angleDeg * 2.1) * Math.PI / 180.0;
            dc.DrawEllipse(NodeDotBrush, null,
                new Point(Math.Cos(rad) * rx, Math.Sin(rad) * ry), 2.8, 2.8);
            dc.Pop();
            dc.Pop();
        }
    }

    /// <summary>
    /// Copyright-free Eclipse Ronin character showcase with smooth 60 FPS 3D-style animations:
    /// - One-shot 0.90s mode-switch burst (3D perspective zoom snap, tilted orbital shockwaves,
    ///   diagonal crimson-white razor slash, specular light sheen & blazing eye flare).
    /// - Optional interactive 3D hover tilt/parallax on mouse move (0% idle CPU when still).
    /// </summary>
    public class ItachiShowcase : FrameworkElement
    {
        private readonly ImageSource _portrait;
        private readonly EmberParticle[] _rageEmbers = new EmberParticle[22];
        private readonly Random _rng = new Random(99);

        private double _burstRemaining = 0.0;
        private const double BurstDuration = 0.90;
        private double _zoom = 1.0;
        private double _targetZoom = 1.0;
        private double _tiltX = 0.0; // -1..1 normalized mouse hover parallax
        private double _tiltY = 0.0;
        private double _targetTiltX = 0.0;
        private double _targetTiltY = 0.0;
        private bool _hoverActive = false;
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
        private static readonly Pen CalmBracket = FreezePen(Color.FromArgb(145, 255, 46, 76), 1.6);
        private static readonly Pen AdaptiveBracket = FreezePen(Color.FromArgb(175, 192, 132, 252), 1.8);
        private static readonly Pen RageBracket = FreezePen(Color.FromArgb(235, 255, 82, 32), 2.2);
        private static readonly SolidColorBrush RageEmberBrush = Freeze(new SolidColorBrush(Color.FromArgb(185, 255, 118, 42)));
        private static readonly SolidColorBrush CalmEmberBrush = Freeze(new SolidColorBrush(Color.FromArgb(115, 255, 52, 82)));
        private static readonly SolidColorBrush BadgeRageBrush = Freeze(new SolidColorBrush(Color.FromArgb(255, 255, 92, 36)));
        private static readonly SolidColorBrush BadgeAdaptiveBrush = Freeze(new SolidColorBrush(Color.FromArgb(255, 192, 132, 252)));
        private static readonly SolidColorBrush BadgeCalmBrush = Freeze(new SolidColorBrush(Color.FromArgb(255, 255, 62, 88)));
        private static readonly RadialGradientBrush RageAuraGrad = CreateRadGrad(Color.FromArgb(172, 255, 42, 18), Color.FromArgb(0, 225, 0, 20));
        private static readonly RadialGradientBrush AdaptiveAuraGrad = CreateRadGrad(Color.FromArgb(95, 192, 132, 252), Color.FromArgb(0, 120, 30, 180));
        private static readonly RadialGradientBrush RageFlashGrad = CreateRadGrad(Color.FromArgb(0, 255, 40, 20), Color.FromArgb(86, 255, 26, 16));
        private static readonly RadialGradientBrush SlashSparkGrad = CreateRadGrad(Color.FromArgb(240, 255, 240, 210), Color.FromArgb(0, 255, 60, 25));
        private static readonly RadialGradientBrush EyeGlowRage = CreateRadGrad(Color.FromArgb(215, 255, 55, 20), Color.FromArgb(0, 255, 0, 20));
        private static readonly RadialGradientBrush EyeGlowAdaptive = CreateRadGrad(Color.FromArgb(155, 240, 48, 120), Color.FromArgb(0, 240, 0, 20));
        private static readonly RadialGradientBrush EyeGlowCalm = CreateRadGrad(Color.FromArgb(155, 255, 34, 68), Color.FromArgb(0, 255, 0, 20));
        private static readonly LinearGradientBrush EyeFlareRage = CreateFlareGrad(Color.FromArgb(245, 255, 160, 95), Color.FromArgb(0, 255, 55, 20));
        private static readonly LinearGradientBrush EyeFlareCalm = CreateFlareGrad(Color.FromArgb(145, 255, 95, 110), Color.FromArgb(0, 255, 34, 68));
        private static readonly Pen ShockOuterPen = FreezePen(Color.FromArgb(220, 255, 64, 30), 2.6);
        private static readonly Pen ShockInnerPen = FreezePen(Color.FromArgb(165, 255, 205, 130), 1.4);
        private static readonly Pen ShockSpherePen = FreezePen(Color.FromArgb(145, 255, 48, 36), 1.6);
        private static readonly Pen SlashGlowPen = CreateRoundPen(Color.FromArgb(155, 255, 40, 26), 9.0);
        private static readonly Pen SlashCorePen = CreateRoundPen(Color.FromArgb(245, 255, 232, 205), 2.2);
        private static readonly FormattedText BrandTitleFt = new FormattedText("KUROKAZE", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Theme.TypefaceBold, 11.5, Theme.TextPrimary);

        private static RadialGradientBrush CreateRadGrad(Color inner, Color outer)
        {
            RadialGradientBrush r = new RadialGradientBrush(inner, outer);
            r.Freeze();
            return r;
        }
        private static LinearGradientBrush CreateFlareGrad(Color mid, Color edge)
        {
            LinearGradientBrush g = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(edge, 0.0),
                    new GradientStop(mid, 0.5),
                    new GradientStop(edge, 1.0)
                }, 0.0);
            g.Freeze();
            return g;
        }
        private static Pen CreateRoundPen(Color c, double t)
        {
            Pen p = new Pen(Freeze(new SolidColorBrush(c)), t);
            p.StartLineCap = PenLineCap.Round;
            p.EndLineCap = PenLineCap.Round;
            p.Freeze();
            return p;
        }

        public ItachiShowcase()
        {
            ClipToBounds = true;
            IsHitTestVisible = false;
            _portrait = LoadLightweightPortrait();
            for (int i = 0; i < _rageEmbers.Length; i++)
            {
                _rageEmbers[i].X = _rng.NextDouble();
                _rageEmbers[i].Y = _rng.NextDouble();
                _rageEmbers[i].Vy = 0.30 + _rng.NextDouble() * 0.55;
                _rageEmbers[i].Vx = (_rng.NextDouble() - 0.5) * 0.14;
                _rageEmbers[i].Size = 1.5 + _rng.NextDouble() * 2.8;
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
                        using (FileStream fs = File.OpenRead(customPaths[i]))
                        {
                            BitmapImage cbi = new BitmapImage();
                            cbi.BeginInit();
                            cbi.StreamSource = fs;
                            cbi.DecodePixelWidth = 380;
                            cbi.CacheOption = BitmapCacheOption.OnLoad;
                            cbi.EndInit();
                            cbi.Freeze();
                            return cbi;
                        }
                    }
                }

                using (Stream s = typeof(ItachiShowcase).Assembly.GetManifestResourceStream("eclipse_warrior.jpg"))
                {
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
            }
            catch { }
            return null;
        }

        public CharacterPoseMode CurrentMode { get { return _mode; } }
        public bool IsTransitioning { get { return _burstRemaining > 0.0; } }

        public bool SetHoverTarget(bool active, double nx, double ny)
        {
            double nextX = active ? Math.Max(-1.0, Math.Min(1.0, nx)) : 0.0;
            double nextY = active ? Math.Max(-1.0, Math.Min(1.0, ny)) : 0.0;
            bool changed = active != _hoverActive ||
                Math.Abs(nextX - _targetTiltX) > 0.018 ||
                Math.Abs(nextY - _targetTiltY) > 0.018;
            if (!changed) return false;
            _hoverActive = active;
            _targetTiltX = nextX;
            _targetTiltY = nextY;
            return true;
        }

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
                nextZoom = 1.032;
            }
            else if (appMode == "Manual")
            {
                next = CharacterPoseMode.Focused;
                nextZoom = 1.022;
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
                _burstRemaining = BurstDuration;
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
            bool moving = false;

            // Smooth exponential damping (frame-rate independent at 60/120/144 Hz!)
            double zFactor = 1.0 - Math.Exp(-10.5 * dt);
            double tFactor = 1.0 - Math.Exp(-13.0 * dt);

            if (_burstRemaining > 0.0)
            {
                _burstRemaining = Math.Max(0.0, _burstRemaining - dt);
                moving = true;
            }

            if (Math.Abs(_targetZoom - _zoom) > 0.0005)
            {
                _zoom += (_targetZoom - _zoom) * zFactor;
                moving = true;
            }
            else _zoom = _targetZoom;

            if (Math.Abs(_targetTiltX - _tiltX) > 0.002 || Math.Abs(_targetTiltY - _tiltY) > 0.002)
            {
                _tiltX += (_targetTiltX - _tiltX) * tFactor;
                _tiltY += (_targetTiltY - _tiltY) * tFactor;
                moving = true;
            }
            else
            {
                _tiltX = _targetTiltX;
                _tiltY = _targetTiltY;
            }

            if (moving) InvalidateVisual();
            return moving;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 10 || h <= 10) return;

            dc.DrawRectangle(VoidBrush, null, new Rect(0, 0, w, h));

            double burstFrac = _burstRemaining > 0.0 ? Math.Max(0.0, Math.Min(1.0, _burstRemaining / BurstDuration)) : 0.0;
            double burstProg = 1.0 - burstFrac;
            double easeOut = 1.0 - Math.Pow(1.0 - burstProg, 3.0);
            double easeExpo = burstProg >= 1.0 ? 1.0 : (1.0 - Math.Pow(2.0, -9.0 * burstProg));

            // 3D depth parallax offsets from hover + slight forward snap during burst
            double parX = _tiltX * 9.0;
            double parY = _tiltY * 6.0;
            double skewDeg = _tiltX * -1.4;

            // Background layer aura (cached frozen gradient + PushOpacity = zero GC churn!)
            double auraShiftX = -parX * 0.8;
            double auraShiftY = -parY * 0.8;
            if (_mode == CharacterPoseMode.Rage)
            {
                dc.PushOpacity(0.80 + 0.20 * burstFrac);
                dc.DrawEllipse(RageAuraGrad, null, new Point(w * 0.5 + auraShiftX, h * 0.34 + auraShiftY), w * 0.78, h * 0.48);
                dc.Pop();
            }
            else if (_mode == CharacterPoseMode.Adaptive)
            {
                dc.DrawEllipse(AdaptiveAuraGrad, null, new Point(w * 0.5 + auraShiftX, h * 0.36 + auraShiftY), w * 0.65, h * 0.36);
            }

            // Character portrait with smooth 3D perspective zoom + skew tilt
            double popExtra = (_mode == CharacterPoseMode.Rage && burstFrac > 0.0) ? (0.042 * Math.Sin(burstProg * Math.PI * 0.85) * burstFrac + 0.018 * burstFrac) : (0.016 * Math.Sin(burstProg * Math.PI));
            double imgAspect = (_portrait != null && _portrait.Height > 0) ? (_portrait.Width / _portrait.Height) : 0.75;
            double drawH = h * 0.98 * (_zoom + popExtra);
            double drawW = drawH * imgAspect;
            double drawX = (w - drawW) * 0.5 + parX * 0.6;
            double drawY = (h - drawH) * 0.22 + parY * 0.6;

            dc.PushTransform(new SkewTransform(skewDeg, _tiltY * 0.9, w * 0.5, h * 0.45));
            if (_portrait != null)
            {
                dc.DrawImage(_portrait, new Rect(drawX, drawY, drawW, drawH));
            }
            dc.Pop();

            // Specular diagonal light sheen sweeping smoothly across card on hover or mode burst
            double sheenPos = -1.0;
            double sheenAlpha = 0.0;
            if (burstFrac > 0.0)
            {
                sheenPos = -0.35 + easeExpo * 1.75;
                sheenAlpha = Math.Sin(burstProg * Math.PI) * (_mode == CharacterPoseMode.Rage ? 0.55 : 0.30);
            }
            else if (_hoverActive)
            {
                sheenPos = 0.5 + _tiltX * 0.55;
                sheenAlpha = 0.12;
            }
            if (sheenAlpha > 0.01 && sheenPos > -0.18 && sheenPos < 1.18)
            {
                double pMid = Math.Max(0.02, Math.Min(0.98, sheenPos));
                double pLo = Math.Max(0.0, pMid - 0.18);
                double pHi = Math.Min(1.0, pMid + 0.18);
                LinearGradientBrush sheen = new LinearGradientBrush(
                    new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(0, 255, 220, 210), 0.0),
                        new GradientStop(Color.FromArgb(0, 255, 220, 210), pLo),
                        new GradientStop(Color.FromArgb((byte)(145 * sheenAlpha), 255, 215, 200), pMid),
                        new GradientStop(Color.FromArgb(0, 255, 110, 80), pHi),
                        new GradientStop(Color.FromArgb(0, 255, 110, 80), 1.0)
                    },
                    new Point(0, 0), new Point(1, 0.7));
                dc.DrawRectangle(sheen, null, new Rect(0, 0, w, h));
            }

            // One-shot 3D tilted eclipse shockwave rings + diagonal crimson-white razor slash on RAGE
            if (_mode == CharacterPoseMode.Rage && burstFrac > 0.0)
            {
                Point ecCenter = new Point(drawX + drawW * 0.495, drawY + drawH * 0.255);
                double rOuter = 44.0 + easeOut * 210.0;
                double rInner = 26.0 + easeOut * 145.0;

                dc.PushOpacity(burstFrac);
                dc.PushTransform(new TranslateTransform(ecCenter.X, ecCenter.Y));
                dc.PushTransform(new RotateTransform(-18.0 + easeOut * 24.0));
                dc.DrawEllipse(null, ShockOuterPen, new Point(0, 0), rOuter, rOuter * 0.34);
                dc.DrawEllipse(null, ShockInnerPen, new Point(0, 0), rInner, rInner * 0.56);
                dc.Pop();
                dc.Pop();
                dc.DrawEllipse(null, ShockSpherePen, ecCenter, rInner * 1.15, rInner * 1.15);
                dc.DrawRectangle(RageFlashGrad, null, new Rect(0, 0, w, h));
                dc.Pop();

                double slashAlpha = Math.Sin(burstProg * Math.PI);
                if (slashAlpha > 0.02)
                {
                    double tip = Math.Min(1.0, burstProg * 1.45);
                    Point sStart = new Point(w * -0.06, h * 0.64);
                    Point sEnd = new Point(w * (-0.06 + 1.12 * EaseOutExpo(tip)), h * (0.64 - 0.58 * EaseOutExpo(tip)));

                    dc.PushOpacity(slashAlpha);
                    dc.DrawLine(SlashGlowPen, sStart, sEnd);
                    dc.DrawLine(SlashCorePen, sStart, sEnd);
                    dc.DrawEllipse(SlashSparkGrad, null, sEnd, 22.0, 22.0);
                    dc.Pop();
                }
            }

            // Crisp glowing eye orbs (cached frozen gradients!)
            double pulse = 0.88 + 0.45 * burstFrac;
            double mult = _mode == CharacterPoseMode.Rage ? 1.55 : (_mode == CharacterPoseMode.Focused ? 1.15 : (_mode == CharacterPoseMode.Adaptive ? 1.05 : 0.82));
            Point eL = new Point(drawX + drawW * LeftEyeNx + parX * 0.25, drawY + drawH * LeftEyeNy + parY * 0.25);
            Point eR = new Point(drawX + drawW * RightEyeNx + parX * 0.25, drawY + drawH * RightEyeNy + parY * 0.25);
            double glowR = Math.Max(14.0, drawW * 0.056) * mult * pulse;
            bool isRage = (_mode == CharacterPoseMode.Rage);
            RadialGradientBrush eg = isRage ? EyeGlowRage : (_mode == CharacterPoseMode.Adaptive ? EyeGlowAdaptive : EyeGlowCalm);
            LinearGradientBrush ef = isRage ? EyeFlareRage : EyeFlareCalm;

            dc.PushOpacity(Math.Min(1.0, pulse));
            DrawEyeGlowCached(dc, eL, glowR, eg, ef, isRage);
            DrawEyeGlowCached(dc, eR, glowR, eg, ef, isRage);
            dc.Pop();

            // Foreground embers (cached frozen brushes!)
            int count = isRage ? 18 : (_mode == CharacterPoseMode.Calm ? 6 : 10);
            SolidColorBrush emberBr = isRage ? RageEmberBrush : CalmEmberBrush;
            for (int i = 0; i < count; i++)
            {
                double depth = 0.6 + (i % 4) * 0.35;
                double ex = _rageEmbers[i].X * w + parX * depth * 1.4;
                double ey = _rageEmbers[i].Y * h - (burstProg * 52.0 * _rageEmbers[i].Vy * (burstFrac > 0.0 ? 1.0 : 0.0)) + parY * depth * 1.2;
                double er = isRage ? _rageEmbers[i].Size * 1.02 : _rageEmbers[i].Size * 0.78;
                dc.DrawEllipse(emberBr, null, new Point(ex, ey), er, er * (burstFrac > 0.0 ? 1.65 : 1.0));
            }

            // Smooth left & bottom obsidian fade
            dc.DrawRectangle(LeftFade, null, new Rect(0, 0, Math.Min(64, w * 0.22), h));
            dc.DrawRectangle(BotFade, null, new Rect(0, h * 0.72, w, h * 0.28));

            // Dynamic mode-colored HUD corner brackets (subtle float in 3D foreground!)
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
            SolidColorBrush badgeBr = _mode == CharacterPoseMode.Rage ? BadgeRageBrush
                : (_mode == CharacterPoseMode.Adaptive ? BadgeAdaptiveBrush : BadgeCalmBrush);

            FormattedText sFt = new FormattedText(modeTitle + "   ·   " + _tempLabel, CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, Theme.TypefaceMono, 9.2, badgeBr);
            dc.DrawText(BrandTitleFt, new Point(w / 2.0 - BrandTitleFt.Width / 2.0, h - 54));
            dc.DrawText(sFt, new Point(w / 2.0 - sFt.Width / 2.0, h - 36));
        }

        private static double EaseOutExpo(double t)
        {
            return t >= 1.0 ? 1.0 : (1.0 - Math.Pow(2.0, -10.0 * Math.Max(0.0, t)));
        }

        private static void DrawEyeGlowCached(DrawingContext dc, Point center, double glowR, RadialGradientBrush outer, LinearGradientBrush flare, bool rage)
        {
            dc.DrawEllipse(outer, null, center, glowR * (rage ? 1.9 : 1.38), glowR * 0.90);
            double flareW = glowR * (rage ? 4.8 : 2.4);
            double flareH = rage ? 2.8 : 1.6;
            dc.DrawRectangle(flare, null, new Rect(center.X - flareW * 0.5, center.Y - flareH * 0.5, flareW, flareH));
        }
    }
}
