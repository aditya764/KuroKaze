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
    /// Ultra-smooth GPU-composited 3D awakening intro (~1.95s, click to skip).
    /// Zero OnRender() per frame, zero PushOpacity() offscreen render targets, zero allocations!
    /// All layers are recorded once into DrawingVisuals and driven strictly by GPU Transform & Opacity.
    /// </summary>
    public class SharinganAwakeningOverlay : FrameworkElement
    {
        private readonly VisualCollection _visuals;
        private readonly DrawingVisual _bgVisual = new DrawingVisual();
        private readonly DrawingVisual _haloVisual = new DrawingVisual();
        private readonly DrawingVisual _orbit1Visual = new DrawingVisual();
        private readonly DrawingVisual _orbit2Visual = new DrawingVisual();
        private readonly DrawingVisual _orbit3Visual = new DrawingVisual();
        private readonly DrawingVisual _ringVisual = new DrawingVisual();
        private readonly DrawingVisual _crestVisual = new DrawingVisual();
        private readonly DrawingVisual _bladesVisual = new DrawingVisual();
        private readonly DrawingVisual _pupilVisual = new DrawingVisual();
        private readonly DrawingVisual _textVisual = new DrawingVisual();

        private readonly ScaleTransform _haloScale = new ScaleTransform(1, 1);
        private readonly TranslateTransform _haloCenter = new TranslateTransform();
        private readonly RotateTransform _orb1Rot = new RotateTransform();
        private readonly ScaleTransform _orb1Scale = new ScaleTransform(1, 1);
        private readonly RotateTransform _orb2Rot = new RotateTransform();
        private readonly ScaleTransform _orb2Scale = new ScaleTransform(1, 1);
        private readonly RotateTransform _orb3Rot = new RotateTransform();
        private readonly ScaleTransform _orb3Scale = new ScaleTransform(1, 1);
        private readonly ScaleTransform _ringScale = new ScaleTransform(1, 1);
        private readonly ScaleTransform _crestScale = new ScaleTransform(1, 1);
        private readonly RotateTransform _bladesRot = new RotateTransform();
        private readonly ScaleTransform _bladesScale = new ScaleTransform(1, 1);
        private readonly TranslateTransform _textShift = new TranslateTransform();
        private readonly TranslateTransform _centerTx = new TranslateTransform();
        private readonly TranslateTransform _ringTx = new TranslateTransform();
        private readonly TranslateTransform _crestTx = new TranslateTransform();
        private readonly TranslateTransform _bladesTx = new TranslateTransform();
        private readonly TranslateTransform _pupilTx = new TranslateTransform();
        private readonly ScaleTransform _pupilScale = new ScaleTransform(1, 1);
        private readonly TranslateTransform _textBaseTx = new TranslateTransform();

        private double _elapsed = 0.0;
        private double _angle = 0.0;
        private double _lastW = -1.0;
        private double _lastH = -1.0;
        private const double TotalDuration = 1.95;
        private bool _done = false;

        private static readonly Geometry BladeGeom = CreateBlade();
        private static readonly SolidColorBrush InkBrush = Freeze(new SolidColorBrush(Color.FromArgb(255, 8, 3, 5)));
        private static readonly SolidColorBrush BgBaseBrush = Freeze(new SolidColorBrush(Color.FromArgb(255, 6, 3, 6)));
        private static readonly SolidColorBrush NodeDotBrush = Freeze(new SolidColorBrush(Color.FromArgb(230, 255, 232, 220)));
        private static readonly SolidColorBrush PupilBrush = Freeze(new SolidColorBrush(Color.FromArgb(255, 255, 58, 86)));
        private static readonly Pen IrisOutlinePen = FreezePen(Color.FromArgb(255, 8, 3, 5), 4.0);
        private static readonly Pen PupilOutlinePen = FreezePen(Color.FromArgb(255, 8, 3, 5), 1.4);
        private static readonly Pen RimHighlightPen = FreezePen(Color.FromArgb(88, 255, 205, 215), 1.6);
        private static readonly Pen RingCrimsonPen = FreezePen(Color.FromArgb(215, 255, 46, 76), 2.5);
        private static readonly Pen RingGoldPen = FreezePen(Color.FromArgb(145, 255, 200, 145), 1.3);
        private static readonly Pen OrbitPen1 = FreezePen(Color.FromArgb(155, 255, 62, 92), 1.6);
        private static readonly Pen OrbitPen2 = FreezePen(Color.FromArgb(115, 192, 132, 252), 1.2);
        private static readonly Pen OrbitPen3 = FreezePen(Color.FromArgb(105, 255, 168, 120), 1.0);
        private static readonly RadialGradientBrush IrisGrad = CreateIrisGrad();
        private static readonly RadialGradientBrush HaloGrad = CreateHaloGrad();
        private static readonly FormattedText TitleText = CreateFrozenText("KUROKAZE", Theme.TypefaceBold, 31, Colors.White);
        private static readonly FormattedText SubText = CreateFrozenText("BLACK   WIND   ·   THERMAL   HUD", Theme.TypefaceMono, 10.5, Color.FromArgb(255, 255, 62, 88));

        public event EventHandler Finished;

        public SharinganAwakeningOverlay()
        {
            _visuals = new VisualCollection(this);
            Cursor = Cursors.Hand;
            MouseLeftButtonDown += delegate { CompleteNow(); };

            _visuals.Add(_bgVisual);
            _visuals.Add(_haloVisual);
            _visuals.Add(_orbit1Visual);
            _visuals.Add(_orbit2Visual);
            _visuals.Add(_orbit3Visual);
            _visuals.Add(_ringVisual);
            _visuals.Add(_crestVisual);
            _visuals.Add(_bladesVisual);
            _visuals.Add(_pupilVisual);
            _visuals.Add(_textVisual);

            _haloVisual.Transform = MakeGroup(_haloScale, _haloCenter);
            _orbit1Visual.Transform = MakeGroup(_orb1Scale, _orb1Rot, _centerTx);
            _orbit2Visual.Transform = MakeGroup(_orb2Scale, _orb2Rot, _centerTx);
            _orbit3Visual.Transform = MakeGroup(_orb3Scale, _orb3Rot, _centerTx);
            _ringVisual.Transform = MakeGroup(_ringScale, _ringTx);
            _crestVisual.Transform = MakeGroup(_crestScale, _crestTx);
            _bladesVisual.Transform = MakeGroup(_bladesRot, _bladesScale, _bladesTx);
            _pupilVisual.Transform = MakeGroup(_pupilScale, _pupilTx);
            _textVisual.Transform = MakeGroup(_textShift, _textBaseTx);

            BuildStaticShapes();
            UpdateLayoutAnchors();
            ApplyFrameState();
            SizeChanged += delegate { UpdateLayoutAnchors(); ApplyFrameState(); };
            Loaded += delegate { UpdateLayoutAnchors(); ApplyFrameState(); };
        }

        protected override int VisualChildrenCount { get { return _visuals != null ? _visuals.Count : 0; } }
        protected override Visual GetVisualChild(int index) { return _visuals[index]; }

        private static TransformGroup MakeGroup(params Transform[] items)
        {
            TransformGroup tg = new TransformGroup();
            for (int i = 0; i < items.Length; i++) tg.Children.Add(items[i]);
            return tg;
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

        private void BuildStaticShapes()
        {
            using (DrawingContext dc = _haloVisual.RenderOpen())
                dc.DrawEllipse(HaloGrad, null, new Point(0, 0), 210, 210);

            DrawStaticOrbit(_orbit1Visual, 134, 38, OrbitPen1, -46);
            DrawStaticOrbit(_orbit2Visual, 152, 46, OrbitPen2, 58);
            DrawStaticOrbit(_orbit3Visual, 118, 30, OrbitPen3, 172);

            using (DrawingContext dc = _ringVisual.RenderOpen())
            {
                dc.DrawEllipse(null, RingCrimsonPen, new Point(0, 0), 100, 100);
                dc.DrawEllipse(null, RingGoldPen, new Point(0, 0), 78, 78);
            }

            using (DrawingContext dc = _crestVisual.RenderOpen())
            {
                dc.DrawEllipse(IrisGrad, IrisOutlinePen, new Point(0, 0), 72, 72);
                dc.DrawEllipse(null, RimHighlightPen, new Point(0, 0), 68, 68);
            }

            using (DrawingContext dc = _bladesVisual.RenderOpen())
            {
                for (int i = 0; i < 3; i++)
                {
                    dc.PushTransform(new RotateTransform(i * 120.0));
                    dc.DrawGeometry(InkBrush, null, BladeGeom);
                    dc.Pop();
                }
            }

            using (DrawingContext dc = _pupilVisual.RenderOpen())
                dc.DrawEllipse(PupilBrush, PupilOutlinePen, new Point(0, 0), 11.5, 11.5);

            using (DrawingContext dc = _textVisual.RenderOpen())
            {
                dc.DrawText(TitleText, new Point(-TitleText.Width / 2.0, 0));
                dc.DrawText(SubText, new Point(-SubText.Width / 2.0, 38));
            }
        }

        private static void DrawStaticOrbit(DrawingVisual v, double rx, double ry, Pen pen, double dotDeg)
        {
            using (DrawingContext dc = v.RenderOpen())
            {
                dc.DrawEllipse(null, pen, new Point(0, 0), rx, ry);
                double rad = dotDeg * Math.PI / 180.0;
                dc.DrawEllipse(NodeDotBrush, null, new Point(Math.Cos(rad) * rx, Math.Sin(rad) * ry), 2.8, 2.8);
            }
        }

        private void UpdateLayoutAnchors()
        {
            double w = ActualWidth > 10 ? ActualWidth : (Width > 10 ? Width : 1088.0);
            double h = ActualHeight > 10 ? ActualHeight : (Height > 10 ? Height : 658.0);
            if (w == _lastW && h == _lastH) return;
            _lastW = w;
            _lastH = h;

            using (DrawingContext dc = _bgVisual.RenderOpen())
                dc.DrawRectangle(BgBaseBrush, null, new Rect(0, 0, w, h));

            double cx = w * 0.5;
            double cy = h * 0.5 - 24.0;
            _haloCenter.X = cx; _haloCenter.Y = cy;
            _centerTx.X = cx; _centerTx.Y = cy;
            _ringTx.X = cx; _ringTx.Y = cy;
            _crestTx.X = cx; _crestTx.Y = cy;
            _bladesTx.X = cx; _bladesTx.Y = cy;
            _pupilTx.X = cx; _pupilTx.Y = cy;
            _textBaseTx.X = cx; _textBaseTx.Y = cy + 100.0;
        }

        // Do NOT call RenderOpen() on child DrawingVisuals inside OnRender (causes WPF re-entrancy)!

        public void SetTimeForPreview(double seconds)
        {
            _elapsed = seconds;
            _angle = seconds * 240.0;
            UpdateLayoutAnchors();
            ApplyFrameState();
        }

        public void Step(double dt)
        {
            if (_done) return;
            _elapsed += dt;
            double spin;
            if (_elapsed < 0.45) spin = 90.0 + (_elapsed / 0.45) * 260.0;
            else if (_elapsed < 1.15) spin = 350.0 + Math.Sin((_elapsed - 0.45) / 0.70 * Math.PI) * 760.0;
            else spin = 180.0 * Math.Max(0.25, 1.0 - (_elapsed - 1.15) / 0.90);

            _angle = (_angle + spin * dt) % 360.0;
            if (_elapsed >= TotalDuration) { CompleteNow(); return; }
            ApplyFrameState();
        }

        private void ApplyFrameState()
        {
            double fadeOut = _elapsed > 1.48 ? Math.Max(0.0, 1.0 - (_elapsed - 1.48) / 0.47) : 1.0;
            double fadeIn = EaseOutCubic(_elapsed / 0.34);
            double a = fadeIn * fadeOut;

            double enterScale = 0.62 + 0.38 * EaseOutBack(Math.Min(1.0, _elapsed / 0.70));
            double exitZoom = _elapsed > 1.48 ? (1.0 + Math.Pow((_elapsed - 1.48) / 0.47, 2.0) * 0.22) : 1.0;
            double ds = enterScale * exitZoom;

            _bgVisual.Opacity = fadeOut;
            _haloVisual.Opacity = a;
            _haloScale.ScaleX = ds; _haloScale.ScaleY = ds;

            _orbit1Visual.Opacity = a; _orb1Scale.ScaleX = ds; _orb1Scale.ScaleY = ds; _orb1Rot.Angle = -22.0 + _elapsed * 32.0;
            _orbit2Visual.Opacity = a; _orb2Scale.ScaleX = ds; _orb2Scale.ScaleY = ds; _orb2Rot.Angle = 28.0 - _elapsed * 26.0;
            _orbit3Visual.Opacity = a; _orb3Scale.ScaleX = ds; _orb3Scale.ScaleY = ds; _orb3Rot.Angle = 82.0 + _elapsed * 42.0;

            if (_elapsed >= 0.74)
            {
                double bt = Math.Min(1.0, (_elapsed - 0.74) / 0.88);
                double rScale = 0.70 + EaseOutCubic(bt) * 3.10;
                _ringVisual.Opacity = (1.0 - bt) * fadeOut;
                _ringScale.ScaleX = rScale; _ringScale.ScaleY = rScale;
            }
            else
            {
                _ringVisual.Opacity = 0.0;
            }

            _crestVisual.Opacity = a; _crestScale.ScaleX = ds; _crestScale.ScaleY = ds;
            _bladesVisual.Opacity = a; _bladesScale.ScaleX = ds; _bladesScale.ScaleY = ds; _bladesRot.Angle = _angle;
            _pupilVisual.Opacity = a; _pupilScale.ScaleX = ds; _pupilScale.ScaleY = ds;

            if (_elapsed >= 0.76)
            {
                double tp = EaseOutCubic((_elapsed - 0.76) / 0.40);
                _textVisual.Opacity = tp * fadeOut;
                _textShift.Y = (1.0 - tp) * 14.0;
            }
            else
            {
                _textVisual.Opacity = 0.0;
            }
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
    }

    /// <summary>
    /// GPU-composited Eclipse Ronin showcase:
    /// - Zero per-frame OnRender(), zero PushOpacity() offscreen render targets, zero GC churn!
    /// - All layers live in pre-recorded DrawingVisuals animated purely via Transform & Opacity.
    /// - Completely still (0% CPU/GPU) once the 0.85s burst or hover tilt settles.
    /// </summary>
    public class ItachiShowcase : FrameworkElement
    {
        private readonly VisualCollection _visuals;
        private readonly DrawingVisual _bgVisual = new DrawingVisual();
        private readonly DrawingVisual _auraVisual = new DrawingVisual();
        private readonly DrawingVisual _portraitVisual = new DrawingVisual();
        private readonly DrawingVisual _sheenVisual = new DrawingVisual();
        private readonly DrawingVisual _ringsVisual = new DrawingVisual();
        private readonly DrawingVisual _flashVisual = new DrawingVisual();
        private readonly DrawingVisual _slashVisual = new DrawingVisual();
        private readonly DrawingVisual _eyesVisual = new DrawingVisual();
        private readonly DrawingVisual _embersVisual = new DrawingVisual();
        private readonly DrawingVisual _hudVisual = new DrawingVisual();

        private readonly TranslateTransform _auraTx = new TranslateTransform();
        private readonly ScaleTransform _portraitScale = new ScaleTransform(1, 1);
        private readonly SkewTransform _portraitSkew = new SkewTransform(0, 0);
        private readonly TranslateTransform _portraitTx = new TranslateTransform();
        private readonly TranslateTransform _sheenTx = new TranslateTransform();
        private readonly ScaleTransform _ringsScale = new ScaleTransform(1, 1);
        private readonly RotateTransform _ringsRot = new RotateTransform(-18.0);
        private readonly TranslateTransform _ringsTx = new TranslateTransform();
        private readonly TranslateTransform _slashTx = new TranslateTransform();
        private readonly ScaleTransform _slashScale = new ScaleTransform(1, 1);
        private readonly TranslateTransform _eyesTx = new TranslateTransform();
        private readonly ScaleTransform _eyesScale = new ScaleTransform(1, 1);
        private readonly TranslateTransform _embersTx = new TranslateTransform();

        private readonly ImageSource _portrait;
        private readonly EmberParticle[] _rageEmbers = new EmberParticle[20];
        private readonly Random _rng = new Random(99);

        private double _burstRemaining = 0.0;
        private const double BurstDuration = 0.85;
        private double _zoom = 1.0;
        private double _targetZoom = 1.0;
        private double _tiltX = 0.0;
        private double _tiltY = 0.0;
        private double _targetTiltX = 0.0;
        private double _targetTiltY = 0.0;
        private bool _hoverActive = false;
        private double _tempC = 52.0;
        private string _tempLabel = "52°C";
        private CharacterPoseMode _mode = CharacterPoseMode.Calm;
        private CharacterPoseMode _builtMode = (CharacterPoseMode)(-1);
        private string _builtTempLabel = "";
        private double _lastW = -1.0;
        private double _lastH = -1.0;
        private double _baseDrawX = 0.0, _baseDrawY = 0.0, _baseDrawW = 0.0, _baseDrawH = 0.0;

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
        private static readonly RadialGradientBrush RageFlashGrad = CreateRadGrad(Color.FromArgb(0, 255, 40, 20), Color.FromArgb(88, 255, 26, 16));
        private static readonly RadialGradientBrush SlashSparkGrad = CreateRadGrad(Color.FromArgb(240, 255, 240, 210), Color.FromArgb(0, 255, 60, 25));
        private static readonly RadialGradientBrush EyeGlowRage = CreateRadGrad(Color.FromArgb(215, 255, 55, 20), Color.FromArgb(0, 255, 0, 20));
        private static readonly RadialGradientBrush EyeGlowAdaptive = CreateRadGrad(Color.FromArgb(155, 240, 48, 120), Color.FromArgb(0, 240, 0, 20));
        private static readonly RadialGradientBrush EyeGlowCalm = CreateRadGrad(Color.FromArgb(155, 255, 34, 68), Color.FromArgb(0, 255, 0, 20));
        private static readonly LinearGradientBrush EyeFlareRage = CreateFlareGrad(Color.FromArgb(245, 255, 160, 95), Color.FromArgb(0, 255, 55, 20));
        private static readonly LinearGradientBrush EyeFlareCalm = CreateFlareGrad(Color.FromArgb(145, 255, 95, 110), Color.FromArgb(0, 255, 34, 68));
        private static readonly LinearGradientBrush SheenGrad = CreateSheenGrad();
        private static readonly Pen ShockOuterPen = FreezePen(Color.FromArgb(225, 255, 64, 30), 2.5);
        private static readonly Pen ShockInnerPen = FreezePen(Color.FromArgb(165, 255, 205, 130), 1.4);
        private static readonly Pen ShockSpherePen = FreezePen(Color.FromArgb(145, 255, 48, 36), 1.6);
        private static readonly Pen SlashGlowPen = CreateRoundPen(Color.FromArgb(155, 255, 40, 26), 9.0);
        private static readonly Pen SlashCorePen = CreateRoundPen(Color.FromArgb(245, 255, 232, 205), 2.2);
        private static readonly FormattedText BrandTitleFt = new FormattedText("KUROKAZE", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Theme.TypefaceBold, 11.5, Theme.TextPrimary);

        public ItachiShowcase()
        {
            _visuals = new VisualCollection(this);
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

            _visuals.Add(_bgVisual);
            _visuals.Add(_auraVisual);
            _visuals.Add(_portraitVisual);
            _visuals.Add(_sheenVisual);
            _visuals.Add(_ringsVisual);
            _visuals.Add(_flashVisual);
            _visuals.Add(_slashVisual);
            _visuals.Add(_eyesVisual);
            _visuals.Add(_embersVisual);
            _visuals.Add(_hudVisual);

            _auraVisual.Transform = _auraTx;
            _portraitVisual.Transform = MakeGroup(_portraitScale, _portraitSkew, _portraitTx);
            _sheenVisual.Transform = _sheenTx;
            _ringsVisual.Transform = MakeGroup(_ringsScale, _ringsRot, _ringsTx);
            _slashVisual.Transform = MakeGroup(_slashScale, _slashTx);
            _eyesVisual.Transform = MakeGroup(_eyesScale, _eyesTx);
            _embersVisual.Transform = _embersTx;

            _sheenVisual.Opacity = 0.0;
            _ringsVisual.Opacity = 0.0;
            _flashVisual.Opacity = 0.0;
            _slashVisual.Opacity = 0.0;

            RebuildStaticScene(true);
            ApplyVisualTransforms();
            SizeChanged += delegate { RebuildStaticScene(true); ApplyVisualTransforms(); };
            Loaded += delegate { RebuildStaticScene(true); ApplyVisualTransforms(); };
        }

        protected override int VisualChildrenCount { get { return _visuals != null ? _visuals.Count : 0; } }
        protected override Visual GetVisualChild(int index) { return _visuals[index]; }

        private static TransformGroup MakeGroup(params Transform[] items)
        {
            TransformGroup tg = new TransformGroup();
            for (int i = 0; i < items.Length; i++) tg.Children.Add(items[i]);
            return tg;
        }

        private static SolidColorBrush Freeze(SolidColorBrush b) { b.Freeze(); return b; }
        private static Pen FreezePen(Color c, double t) { Pen p = new Pen(Freeze(new SolidColorBrush(c)), t); p.Freeze(); return p; }
        private static LinearGradientBrush FreezeGrad(Color a, Color b, Point p1, Point p2)
        {
            LinearGradientBrush g = new LinearGradientBrush(a, b, p1, p2);
            g.Freeze();
            return g;
        }
        private static RadialGradientBrush CreateRadGrad(Color inner, Color outer)
        {
            RadialGradientBrush r = new RadialGradientBrush(inner, outer);
            r.Freeze();
            return r;
        }
        private static LinearGradientBrush CreateFlareGrad(Color mid, Color edge)
        {
            LinearGradientBrush g = new LinearGradientBrush(
                new GradientStopCollection { new GradientStop(edge, 0.0), new GradientStop(mid, 0.5), new GradientStop(edge, 1.0) }, 0.0);
            g.Freeze();
            return g;
        }
        private static LinearGradientBrush CreateSheenGrad()
        {
            LinearGradientBrush g = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(0, 255, 220, 210), 0.0),
                    new GradientStop(Color.FromArgb(140, 255, 215, 200), 0.5),
                    new GradientStop(Color.FromArgb(0, 255, 110, 80), 1.0)
                },
                new Point(0, 0), new Point(1, 0.35));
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
                Math.Abs(nextX - _targetTiltX) > 0.025 ||
                Math.Abs(nextY - _targetTiltY) > 0.025;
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

            if (changed) _burstRemaining = BurstDuration;
            RebuildStaticScene(false);
            ApplyVisualTransforms();
            return changed;
        }

        public void SetBurstPreview(double remainingSeconds)
        {
            _burstRemaining = remainingSeconds;
            _zoom = _targetZoom;
            RebuildStaticScene(false);
            ApplyVisualTransforms();
        }

        public bool Step(double dt)
        {
            bool moving = false;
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

            if (Math.Abs(_targetTiltX - _tiltX) > 0.003 || Math.Abs(_targetTiltY - _tiltY) > 0.003)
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

            if (moving) ApplyVisualTransforms();
            return moving;
        }

        private void RebuildStaticScene(bool forceSize)
        {
            double w = ActualWidth > 10 ? ActualWidth : (Width > 10 ? Width : 340.0);
            double h = ActualHeight > 10 ? ActualHeight : (Height > 10 ? Height : 658.0);
            bool sizeChanged = forceSize || w != _lastW || h != _lastH;
            bool modeChanged = (_mode != _builtMode);
            bool hudChanged = sizeChanged || modeChanged || (_tempLabel != _builtTempLabel);
            if (!sizeChanged && !modeChanged && !hudChanged) return;

            _lastW = w;
            _lastH = h;

            if (sizeChanged)
            {
                using (DrawingContext dc = _bgVisual.RenderOpen())
                    dc.DrawRectangle(VoidBrush, null, new Rect(0, 0, w, h));

                double imgAspect = (_portrait != null && _portrait.Height > 0) ? (_portrait.Width / _portrait.Height) : 0.75;
                _baseDrawH = h * 0.98;
                _baseDrawW = _baseDrawH * imgAspect;
                _baseDrawX = (w - _baseDrawW) * 0.5;
                _baseDrawY = (h - _baseDrawH) * 0.22;

                // Record portrait centered at local origin so GPU ScaleTransform/SkewTransform pivot cleanly
                using (DrawingContext dc = _portraitVisual.RenderOpen())
                {
                    if (_portrait != null)
                        dc.DrawImage(_portrait, new Rect(-_baseDrawW * 0.5, -_baseDrawH * 0.5, _baseDrawW, _baseDrawH));
                }

                // Sheen light bar (translated diagonally on sweep)
                using (DrawingContext dc = _sheenVisual.RenderOpen())
                    dc.DrawRectangle(SheenGrad, null, new Rect(-w * 0.28, -20, w * 0.56, h + 40));

                // Pre-recorded tilted eclipse shockwave rings around origin
                using (DrawingContext dc = _ringsVisual.RenderOpen())
                {
                    dc.DrawEllipse(null, ShockOuterPen, new Point(0, 0), 100, 34);
                    dc.DrawEllipse(null, ShockInnerPen, new Point(0, 0), 68, 38);
                    dc.DrawEllipse(null, ShockSpherePen, new Point(0, 0), 76, 76);
                }

                using (DrawingContext dc = _flashVisual.RenderOpen())
                    dc.DrawRectangle(RageFlashGrad, null, new Rect(0, 0, w, h));

                // Pre-recorded diagonal crimson-white energy slash
                using (DrawingContext dc = _slashVisual.RenderOpen())
                {
                    Point sStart = new Point(-w * 0.06, h * 0.64);
                    Point sEnd = new Point(w * 1.06, h * 0.06);
                    dc.DrawLine(SlashGlowPen, sStart, sEnd);
                    dc.DrawLine(SlashCorePen, sStart, sEnd);
                    dc.DrawEllipse(SlashSparkGrad, null, sEnd, 22.0, 22.0);
                }

                _ringsTx.X = _baseDrawX + _baseDrawW * 0.495;
                _ringsTx.Y = _baseDrawY + _baseDrawH * 0.255;
            }

            if (sizeChanged || modeChanged)
            {
                _builtMode = _mode;
                bool isRage = (_mode == CharacterPoseMode.Rage);

                using (DrawingContext dc = _auraVisual.RenderOpen())
                {
                    if (isRage)
                        dc.DrawEllipse(RageAuraGrad, null, new Point(w * 0.5, h * 0.34), w * 0.78, h * 0.48);
                    else if (_mode == CharacterPoseMode.Adaptive)
                        dc.DrawEllipse(AdaptiveAuraGrad, null, new Point(w * 0.5, h * 0.36), w * 0.65, h * 0.36);
                }

                // Pre-recorded eye glow orbs centered relative to portrait pivot
                double mult = isRage ? 1.55 : (_mode == CharacterPoseMode.Focused ? 1.15 : (_mode == CharacterPoseMode.Adaptive ? 1.05 : 0.82));
                double glowR = Math.Max(14.0, _baseDrawW * 0.056) * mult;
                RadialGradientBrush eg = isRage ? EyeGlowRage : (_mode == CharacterPoseMode.Adaptive ? EyeGlowAdaptive : EyeGlowCalm);
                LinearGradientBrush ef = isRage ? EyeFlareRage : EyeFlareCalm;
                double flareW = glowR * (isRage ? 4.8 : 2.4);
                double flareH = isRage ? 2.8 : 1.6;
                Point eL = new Point((LeftEyeNx - 0.5) * _baseDrawW, (LeftEyeNy - 0.5) * _baseDrawH);
                Point eR = new Point((RightEyeNx - 0.5) * _baseDrawW, (RightEyeNy - 0.5) * _baseDrawH);

                using (DrawingContext dc = _eyesVisual.RenderOpen())
                {
                    dc.DrawEllipse(eg, null, eL, glowR * (isRage ? 1.9 : 1.38), glowR * 0.90);
                    dc.DrawRectangle(ef, null, new Rect(eL.X - flareW * 0.5, eL.Y - flareH * 0.5, flareW, flareH));
                    dc.DrawEllipse(eg, null, eR, glowR * (isRage ? 1.9 : 1.38), glowR * 0.90);
                    dc.DrawRectangle(ef, null, new Rect(eR.X - flareW * 0.5, eR.Y - flareH * 0.5, flareW, flareH));
                }

                int count = isRage ? 18 : (_mode == CharacterPoseMode.Calm ? 6 : 10);
                SolidColorBrush eb = isRage ? RageEmberBrush : CalmEmberBrush;
                using (DrawingContext dc = _embersVisual.RenderOpen())
                {
                    for (int i = 0; i < count; i++)
                    {
                        double ex = _rageEmbers[i].X * w;
                        double ey = _rageEmbers[i].Y * h;
                        double er = isRage ? _rageEmbers[i].Size * 1.02 : _rageEmbers[i].Size * 0.78;
                        dc.DrawEllipse(eb, null, new Point(ex, ey), er, er);
                    }
                }
            }

            if (hudChanged)
            {
                _builtTempLabel = _tempLabel;
                using (DrawingContext dc = _hudVisual.RenderOpen())
                {
                    dc.DrawRectangle(LeftFade, null, new Rect(0, 0, Math.Min(64, w * 0.22), h));
                    dc.DrawRectangle(BotFade, null, new Rect(0, h * 0.72, w, h * 0.28));

                    Pen brPen = _mode == CharacterPoseMode.Rage ? RageBracket : (_mode == CharacterPoseMode.Adaptive ? AdaptiveBracket : CalmBracket);
                    double pad = 16, len = 18;
                    dc.DrawLine(brPen, new Point(w - pad - len, pad + 38), new Point(w - pad, pad + 38));
                    dc.DrawLine(brPen, new Point(w - pad, pad + 38), new Point(w - pad, pad + 38 + len));
                    dc.DrawLine(brPen, new Point(pad + 6, h - pad), new Point(pad + 6 + len, h - pad));
                    dc.DrawLine(brPen, new Point(pad + 6, h - pad), new Point(pad + 6, h - pad - len));
                    dc.DrawLine(brPen, new Point(w - pad - len, h - pad), new Point(w - pad, h - pad));
                    dc.DrawLine(brPen, new Point(w - pad, h - pad), new Point(w - pad, h - pad - len));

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
            }
        }

        private void ApplyVisualTransforms()
        {
            double w = _lastW > 10 ? _lastW : 340.0;
            double burstFrac = _burstRemaining > 0.0 ? Math.Max(0.0, Math.Min(1.0, _burstRemaining / BurstDuration)) : 0.0;
            double burstProg = 1.0 - burstFrac;
            double easeOut = 1.0 - Math.Pow(1.0 - burstProg, 3.0);
            double easeExpo = burstProg >= 1.0 ? 1.0 : (1.0 - Math.Pow(2.0, -9.0 * burstProg));

            double parX = _tiltX * 8.5;
            double parY = _tiltY * 5.5;
            bool isRage = (_mode == CharacterPoseMode.Rage);

            // Aura opposite parallax
            _auraTx.X = -parX * 0.8;
            _auraTx.Y = -parY * 0.8;
            _auraVisual.Opacity = isRage ? (0.80 + 0.20 * burstFrac) : 1.0;

            // Portrait zoom + skew tilt
            double popExtra = (isRage && burstFrac > 0.0)
                ? (0.042 * Math.Sin(burstProg * Math.PI * 0.85) * burstFrac + 0.018 * burstFrac)
                : (burstFrac > 0.0 ? 0.015 * Math.Sin(burstProg * Math.PI) : 0.0);
            double s = _zoom + popExtra;
            double cx = _baseDrawX + _baseDrawW * 0.5 + parX * 0.6;
            double cy = _baseDrawY + _baseDrawH * 0.5 + parY * 0.6;
            _portraitScale.ScaleX = s; _portraitScale.ScaleY = s;
            _portraitSkew.AngleX = _tiltX * -1.4;
            _portraitSkew.AngleY = _tiltY * 0.9;
            _portraitTx.X = cx; _portraitTx.Y = cy;

            // Eyes follow portrait pivot + subtle parallax depth
            _eyesTx.X = cx + parX * 0.25;
            _eyesTx.Y = cy + parY * 0.25;
            double ep = Math.Min(1.0, 0.88 + 0.45 * burstFrac);
            _eyesScale.ScaleX = s; _eyesScale.ScaleY = s;
            _eyesVisual.Opacity = ep;

            // Embers depth shift + upward burst drift
            _embersTx.X = parX * 1.1;
            _embersTx.Y = parY * 1.0 - (burstFrac > 0.0 ? easeOut * 28.0 : 0.0);

            // Specular light sheen sweep (no rectangle clipping artifact!)
            if (burstFrac > 0.0)
            {
                _sheenTx.X = -w * 0.35 + easeExpo * w * 1.70;
                _sheenVisual.Opacity = Math.Sin(burstProg * Math.PI) * (isRage ? 0.45 : 0.24);
            }
            else if (_hoverActive)
            {
                _sheenTx.X = w * (0.5 + _tiltX * 0.5);
                _sheenVisual.Opacity = 0.12;
            }
            else
            {
                _sheenVisual.Opacity = 0.0;
            }

            // One-shot RAGE 3D orbital shockwave + diagonal razor slash + flash
            if (isRage && burstFrac > 0.0)
            {
                double rs = 0.44 + easeOut * 2.10;
                _ringsScale.ScaleX = rs; _ringsScale.ScaleY = rs;
                _ringsRot.Angle = -18.0 + easeOut * 24.0;
                _ringsVisual.Opacity = burstFrac;
                _flashVisual.Opacity = burstFrac;

                double slashAlpha = Math.Sin(burstProg * Math.PI);
                double tip = 0.35 + 0.65 * Math.Min(1.0, burstProg * 1.5);
                _slashScale.ScaleX = tip; _slashScale.ScaleY = tip;
                _slashTx.X = (1.0 - tip) * -20.0;
                _slashTx.Y = (1.0 - tip) * 260.0;
                _slashVisual.Opacity = slashAlpha;
            }
            else
            {
                _ringsVisual.Opacity = 0.0;
                _flashVisual.Opacity = 0.0;
                _slashVisual.Opacity = 0.0;
            }
        }

        // Do NOT call RenderOpen() on child DrawingVisuals inside OnRender (causes WPF re-entrancy)!
    }
}
