using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace AsusFanControlGUI
{
    public class TelemetrySample
    {
        public DateTime Time { get; set; }
        public double TempC { get; set; }
        public double AvgRpm { get; set; }
        public double DutyPercent { get; set; }

        public TelemetrySample(DateTime time, double tempC, double avgRpm, double dutyPercent)
        {
            Time = time;
            TempC = tempC;
            AvgRpm = avgRpm;
            DutyPercent = dutyPercent;
        }
    }

    // -------------------------------------------------------------------------
    // Circular Temperature Hero Dial
    // -------------------------------------------------------------------------
    public class TempHeroDial : FrameworkElement
    {
        private double _targetTemp = 48.0;
        private double _displayTemp = 48.0;
        private string _subtitle = "CPU PACKAGE";

        public double Temperature
        {
            get { return _targetTemp; }
            set { _targetTemp = value; InvalidateVisual(); }
        }

        public string Subtitle
        {
            get { return _subtitle; }
            set { _subtitle = value; InvalidateVisual(); }
        }

        public void StepAnimation(double dt)
        {
            double diff = _targetTemp - _displayTemp;
            if (Math.Abs(diff) > 0.05)
            {
                _displayTemp += diff * (1.0 - Math.Exp(-7.5 * dt));
                InvalidateVisual();
            }
            else if (_displayTemp != _targetTemp)
            {
                _displayTemp = _targetTemp;
                InvalidateVisual();
            }
        }

        private static Geometry BuildArc(Point center, double radius, double startDeg, double sweepDeg)
        {
            if (Math.Abs(sweepDeg) < 0.01) return Geometry.Empty;
            if (sweepDeg >= 360.0) sweepDeg = 359.99;

            double sRad = startDeg * Math.PI / 180.0;
            double eRad = (startDeg + sweepDeg) * Math.PI / 180.0;

            Point start = new Point(center.X + Math.Cos(sRad) * radius, center.Y + Math.Sin(sRad) * radius);
            Point end = new Point(center.X + Math.Cos(eRad) * radius, center.Y + Math.Sin(eRad) * radius);

            PathFigure fig = new PathFigure();
            fig.StartPoint = start;
            fig.IsClosed = false;
            fig.Segments.Add(new ArcSegment(end, new Size(radius, radius), 0, Math.Abs(sweepDeg) > 180.0, SweepDirection.Clockwise, true));

            PathGeometry g = new PathGeometry();
            g.Figures.Add(fig);
            return g;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 20 || h <= 20) return;

            Point c = new Point(w / 2.0, h / 2.0 + 4);
            double r = Math.Min(w, h) / 2.0 - 18.0;
            double stroke = Math.Max(8.0, r * 0.145);

            // Outer subtle halo
            Color accent = Theme.TempColor(_displayTemp);
            RadialGradientBrush glow = new RadialGradientBrush(
                Color.FromArgb(40, accent.R, accent.G, accent.B),
                Color.FromArgb(0, accent.R, accent.G, accent.B));
            dc.DrawEllipse(glow, null, c, r * 1.15, r * 1.15);

            // Tick marks
            const double startDeg = 140.0;
            const double totalSweep = 260.0;
            int ticks = 28;
            for (int i = 0; i <= ticks; i++)
            {
                double frac = (double)i / ticks;
                double ang = (startDeg + frac * totalSweep) * Math.PI / 180.0;
                double innerR = r - stroke * 0.92;
                double outerR = r - stroke * 0.68;
                if (i % 7 == 0) innerR -= 3.5;

                Point p1 = new Point(c.X + Math.Cos(ang) * innerR, c.Y + Math.Sin(ang) * innerR);
                Point p2 = new Point(c.X + Math.Cos(ang) * outerR, c.Y + Math.Sin(ang) * outerR);

                bool lit = frac <= Math.Max(0, Math.Min(1, (_displayTemp - 20.0) / 80.0));
                Color tc = lit ? Color.FromArgb(190, accent.R, accent.G, accent.B) : Color.FromArgb(65, 148, 163, 184);
                Pen tp = new Pen(new SolidColorBrush(tc), i % 7 == 0 ? 1.8 : 1.0);
                tp.StartLineCap = PenLineCap.Round;
                tp.EndLineCap = PenLineCap.Round;
                dc.DrawLine(tp, p1, p2);
            }

            // Recessed track arc
            Pen trackPen = new Pen(new SolidColorBrush(Color.FromArgb(255, 22, 30, 44)), stroke);
            trackPen.StartLineCap = PenLineCap.Round;
            trackPen.EndLineCap = PenLineCap.Round;
            dc.DrawGeometry(null, trackPen, BuildArc(c, r, startDeg, totalSweep));

            // Active progress arc (20°C to 100°C)
            double norm = Math.Max(0.0, Math.Min(1.0, (_displayTemp - 20.0) / 80.0));
            double activeSweep = Math.Max(3.0, norm * totalSweep);
            Geometry activeArc = BuildArc(c, r, startDeg, activeSweep);

            // Soft glow underlay
            Pen glowPen = new Pen(new SolidColorBrush(Color.FromArgb(55, accent.R, accent.G, accent.B)), stroke + 6.0);
            glowPen.StartLineCap = PenLineCap.Round;
            glowPen.EndLineCap = PenLineCap.Round;
            dc.DrawGeometry(null, glowPen, activeArc);

            // Crisp active arc
            LinearGradientBrush grad = new LinearGradientBrush(
                Theme.LerpColor(Theme.CyanColor, accent, 0.35),
                accent,
                new Point(0, 1),
                new Point(1, 0));
            Pen activePen = new Pen(grad, stroke);
            activePen.StartLineCap = PenLineCap.Round;
            activePen.EndLineCap = PenLineCap.Round;
            dc.DrawGeometry(null, activePen, activeArc);

            // Glowing knob dot at arc tip
            double tipRad = (startDeg + activeSweep) * Math.PI / 180.0;
            Point tip = new Point(c.X + Math.Cos(tipRad) * r, c.Y + Math.Sin(tipRad) * r);
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(95, accent.R, accent.G, accent.B)), null, tip, stroke * 0.62, stroke * 0.62);
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(255, 241, 245, 249)), null, tip, stroke * 0.28, stroke * 0.28);

            // Subtle scale end labels (20° / 100°)
            double sAng = startDeg * Math.PI / 180.0;
            double eAng = (startDeg + totalSweep) * Math.PI / 180.0;
            FormattedText minLbl = new FormattedText("20°", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Theme.TypefaceMono, 8.5, Theme.TextMuted);
            FormattedText maxLbl = new FormattedText("100°", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Theme.TypefaceMono, 8.5, Theme.TextMuted);
            dc.DrawText(minLbl, new Point(c.X + Math.Cos(sAng) * (r + 12) - minLbl.Width / 2.0, c.Y + Math.Sin(sAng) * (r + 10) + 2));
            dc.DrawText(maxLbl, new Point(c.X + Math.Cos(eAng) * (r + 14) - maxLbl.Width / 2.0, c.Y + Math.Sin(eAng) * (r + 10) + 2));

            // Status pill inside top of dial with live dot
            string status = Theme.TempStatusLabel(_displayTemp);
            FormattedText stFt = new FormattedText(
                status,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                Theme.TypefaceSemiBold,
                9.5,
                new SolidColorBrush(accent));
            double pw = stFt.Width + 24;
            double ph = 18;
            Rect pill = new Rect(c.X - pw / 2.0, c.Y - r * 0.56, pw, ph);
            dc.DrawRoundedRectangle(
                new SolidColorBrush(Color.FromArgb(40, accent.R, accent.G, accent.B)),
                new Pen(new SolidColorBrush(Color.FromArgb(120, accent.R, accent.G, accent.B)), 1),
                pill, 9, 9);
            dc.DrawEllipse(new SolidColorBrush(accent), null, new Point(pill.Left + 8.5, pill.Top + ph / 2.0), 2.5, 2.5);
            dc.DrawText(stFt, new Point(pill.Left + 15, pill.Y + (ph - stFt.Height) / 2.0));

            // Center giant temperature readout
            string tempStr = _targetTemp > 0 ? Math.Round(_displayTemp).ToString("0") : "--";
            FormattedText numFt = new FormattedText(
                tempStr,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                Theme.TypefaceBold,
                46,
                Theme.TextPrimary);
            FormattedText degFt = new FormattedText(
                "°C",
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                Theme.TypefaceSemiBold,
                18,
                Theme.TextSecondary);

            double totalTextW = numFt.Width + degFt.Width + 2;
            double tx = c.X - totalTextW / 2.0 + 3;
            double ty = c.Y - numFt.Height / 2.0 + 2;
            dc.DrawText(numFt, new Point(tx, ty));
            dc.DrawText(degFt, new Point(tx + numFt.Width + 1, ty + 9));

            // Subtitle below
            FormattedText subFt = new FormattedText(
                _subtitle,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                Theme.TypefaceSemiBold,
                10,
                Theme.TextMuted);
            dc.DrawText(subFt, new Point(c.X - subFt.Width / 2.0, c.Y + r * 0.52));
        }
    }

    // -------------------------------------------------------------------------
    // GPU-Composited Vector Turbine Fan Gauge
    // Static outer ring/iris live in _ringVisual; rotor blades live in _rotorVisual
    // and spin strictly via RotateTransform.Angle (ZERO per-frame redraw/allocation/lag!).
    // -------------------------------------------------------------------------
    public class TurbineFanGauge : FrameworkElement
    {
        private readonly VisualCollection _visuals;
        private readonly DrawingVisual _ringVisual;
        private readonly DrawingVisual _rotorVisual;
        private readonly DrawingVisual _overlayVisual;
        private readonly RotateTransform _rotorRotate = new RotateTransform(0.0);
        private readonly TranslateTransform _rotorCenter = new TranslateTransform(0.0, 0.0);
        private readonly ScaleTransform _rotorScale = new ScaleTransform(1.0, 1.0);
        private readonly TransformGroup _rotorTransform = new TransformGroup();
        private readonly AnimationClock _rotorClock;
        private bool _spinActive = true;
        private double _lastSpeedRatio = 0.35;

        private double _rpm = 0.0;
        private double _displayDuty = 0.0;
        private double _targetDuty = 0.0;
        private double _lastDrawnDuty = -999.0;
        private double _lastDrawnRpm = -999.0;
        private bool _lastDrawnManual = false;
        private bool _lastRotorManual = false;
        private bool _rotorBuilt = false;
        private double _lastSize = -1.0;
        private double _lastW = -1.0;
        private double _lastH = -1.0;
        private bool _isManual = false;

        private static readonly Geometry BladeGeom = CreateBladeGeometry();
        private static readonly Geometry TomoeGeom = CreateTomoeGeometry(44, 9.5);
        private static readonly SolidColorBrush TrackBrush = Freeze(new SolidColorBrush(Color.FromArgb(255, 36, 18, 24)));
        private static readonly Pen TrackPen = FreezePen(TrackBrush, 4.6);
        private static readonly SolidColorBrush InkBlackBrush = Freeze(new SolidColorBrush(Color.FromArgb(255, 8, 3, 5)));
        private static readonly SolidColorBrush PupilRedBrush = Freeze(new SolidColorBrush(Color.FromArgb(255, 255, 52, 82)));
        private static readonly SolidColorBrush GlintBrush = Freeze(new SolidColorBrush(Color.FromArgb(75, 255, 235, 240)));
        private static readonly Pen IrisEdgePen = FreezePen(Freeze(new SolidColorBrush(Color.FromArgb(255, 10, 4, 6))), 2.2);
        private static readonly Pen IrisInnerRingPen = FreezePen(Freeze(new SolidColorBrush(Color.FromArgb(140, 12, 4, 6))), 1.0);
        private static readonly Pen BladeEdgePen = FreezePen(Freeze(new SolidColorBrush(Color.FromArgb(80, 255, 70, 95))), 0.7);
        private static readonly Pen TomoeRingPen = FreezePen(InkBlackBrush, 2.2);
        private static readonly Pen PupilEdgePen = FreezePen(Freeze(new SolidColorBrush(Color.FromArgb(255, 10, 4, 6))), 1.0);
        private static readonly RadialGradientBrush IrisGradBrush = CreateIrisGrad();
        private Color _cachedAccent = Color.FromArgb(0, 0, 0, 0);
        private RadialGradientBrush _cachedHaloGrad;
        private Pen _cachedArcGlowPen;
        private Pen _cachedArcPen;

        public TurbineFanGauge()
        {
            _visuals = new VisualCollection(this);
            _ringVisual = new DrawingVisual();
            _rotorVisual = new DrawingVisual();
            _overlayVisual = new DrawingVisual();

            // GPU transform order: rotate around (0,0) -> scale -> translate to center
            _rotorTransform.Children.Add(_rotorRotate);
            _rotorTransform.Children.Add(_rotorScale);
            _rotorTransform.Children.Add(_rotorCenter);
            _rotorVisual.Transform = _rotorTransform;
            // Tiny 88x88 GPU texture cache (~30 KB) so spinning never re-tessellates vector curves
            _rotorVisual.CacheMode = new BitmapCache { EnableClearType = false, RenderAtScale = 1.0 };

            _visuals.Add(_ringVisual);
            _visuals.Add(_rotorVisual);
            _visuals.Add(_overlayVisual);

            // Native MIL render-thread rotation (0 managed callbacks, 0 UI-thread lag!)
            DoubleAnimation spinAnim = new DoubleAnimation(0.0, 360.0, TimeSpan.FromSeconds(1.0));
            spinAnim.RepeatBehavior = RepeatBehavior.Forever;
            Timeline.SetDesiredFrameRate(spinAnim, 60);
            _rotorClock = spinAnim.CreateClock();
            _rotorClock.Controller.SpeedRatio = _lastSpeedRatio;
            _rotorRotate.ApplyAnimationClock(RotateTransform.AngleProperty, _rotorClock);

            SizeChanged += delegate { RebuildStaticLayers(true); };
            Loaded += delegate { RebuildStaticLayers(true); UpdateSpinSpeed(); };
            Unloaded += delegate { SetSpinActive(false); };
        }

        public void SetSpinActive(bool active)
        {
            if (_spinActive == active) return;
            _spinActive = active;
            try
            {
                if (active) _rotorClock.Controller.Resume();
                else _rotorClock.Controller.Pause();
            }
            catch { }
        }

        private void UpdateSpinSpeed()
        {
            double rpmEff = _rpm > 50 ? _rpm : (_targetDuty > 0 ? _targetDuty * 45.0 : 180.0);
            double degPerSec = 34.0 + (rpmEff / 5500.0) * 720.0;
            double ratio = Math.Max(0.08, Math.Min(3.0, degPerSec / 360.0));
            if (Math.Abs(ratio - _lastSpeedRatio) > 0.02)
            {
                _lastSpeedRatio = ratio;
                try { _rotorClock.Controller.SpeedRatio = ratio; } catch { }
            }
        }

        protected override int VisualChildrenCount { get { return _visuals.Count; } }
        protected override Visual GetVisualChild(int index) { return _visuals[index]; }

        private static SolidColorBrush Freeze(SolidColorBrush b) { b.Freeze(); return b; }
        private static Pen FreezePen(Brush b, double t)
        {
            Pen p = new Pen(b, t);
            p.StartLineCap = PenLineCap.Round;
            p.EndLineCap = PenLineCap.Round;
            p.Freeze();
            return p;
        }
        private static RadialGradientBrush CreateIrisGrad()
        {
            RadialGradientBrush r = new RadialGradientBrush(Color.FromArgb(255, 255, 42, 68), Color.FromArgb(255, 118, 9, 24));
            r.GradientStops.Add(new GradientStop(Color.FromArgb(255, 225, 24, 52), 0.52));
            r.Freeze();
            return r;
        }

        private void EnsureAccentBrushes(Color accent, double ringStroke)
        {
            if (_cachedHaloGrad != null && _cachedAccent == accent) return;
            _cachedAccent = accent;
            RadialGradientBrush halo = new RadialGradientBrush(
                Color.FromArgb(72, accent.R, accent.G, accent.B),
                Color.FromArgb(0, accent.R, accent.G, accent.B));
            halo.Freeze();
            _cachedHaloGrad = halo;
            _cachedArcGlowPen = FreezePen(Freeze(new SolidColorBrush(Color.FromArgb(70, accent.R, accent.G, accent.B))), ringStroke + 5);
            _cachedArcPen = FreezePen(Freeze(new SolidColorBrush(accent)), ringStroke);
        }

        public double Rpm
        {
            get { return _rpm; }
            set
            {
                bool changedZero = (_rpm <= 10) != (value <= 10);
                _rpm = value;
                UpdateSpinSpeed();
                if (changedZero || (!_isManual && _displayDuty <= 0)) RebuildStaticLayers(false);
            }
        }

        public double DutyPercent
        {
            get { return _targetDuty; }
            set
            {
                _targetDuty = value;
                if (_displayDuty == 0 && value > 0) _displayDuty = value;
                UpdateSpinSpeed();
                RebuildStaticLayers(false);
            }
        }

        public bool IsManual
        {
            get { return _isManual; }
            set
            {
                if (_isManual != value)
                {
                    _isManual = value;
                    RebuildStaticLayers(true);
                }
            }
        }

        public void StepAnimation(double dt)
        {
            // Rotation runs natively on WPF's GPU render thread via _rotorClock; only ease duty arc during bursts.
            UpdateSpinSpeed();
            double diff = _targetDuty - _displayDuty;
            if (Math.Abs(diff) > 0.25)
            {
                _displayDuty += diff * (1.0 - Math.Exp(-9.5 * dt));
                if (Math.Abs(_displayDuty - _lastDrawnDuty) >= 0.8) RebuildStaticLayers(false);
            }
            else if (_displayDuty != _targetDuty)
            {
                _displayDuty = _targetDuty;
                RebuildStaticLayers(false);
            }
        }

        private static Geometry CreateBladeGeometry()
        {
            PathFigure fig = new PathFigure();
            fig.StartPoint = new Point(0, -4);
            fig.IsClosed = true;
            fig.Segments.Add(new BezierSegment(new Point(42, -20), new Point(58, -50), new Point(22, -68), true));
            fig.Segments.Add(new BezierSegment(new Point(2, -70), new Point(-20, -42), new Point(-12, -5), true));
            PathGeometry g = new PathGeometry();
            g.Figures.Add(fig);
            g.Freeze();
            return g;
        }

        private static Geometry CreateTomoeGeometry(double dist, double size)
        {
            PathFigure fig = new PathFigure();
            fig.StartPoint = new Point(0, -dist - size);
            fig.IsClosed = true;
            fig.Segments.Add(new BezierSegment(new Point(size * 1.4, -dist - size * 0.6), new Point(size * 1.2, -dist + size * 1.1), new Point(-size * 0.2, -dist + size * 1.1), true));
            fig.Segments.Add(new BezierSegment(new Point(-size * 1.1, -dist + size * 0.8), new Point(-size * 1.5, -dist - size * 0.2), new Point(-size * 2.2, -dist + size * 0.35), true));
            fig.Segments.Add(new BezierSegment(new Point(-size * 1.5, -dist - size * 0.9), new Point(-size * 0.7, -dist - size * 1.05), new Point(0, -dist - size), true));
            PathGeometry g = new PathGeometry();
            g.Figures.Add(fig);
            g.Freeze();
            return g;
        }

        private void RebuildStaticLayers(bool force)
        {
            double aw = ActualWidth > 20 ? ActualWidth : Width;
            double ah = ActualHeight > 20 ? ActualHeight : Height;
            if (double.IsNaN(aw) || double.IsNaN(ah) || aw <= 20 || ah <= 20) return;

            double size = Math.Min(aw, ah);
            bool useMangekyo = (_isManual || _displayDuty > 0);
            if (!force && _lastSize == size && _lastW == aw && _lastH == ah &&
                Math.Abs(_displayDuty - _lastDrawnDuty) < 0.8 &&
                (useMangekyo || Math.Abs(_rpm - _lastDrawnRpm) < 60.0) &&
                _lastDrawnManual == _isManual && _lastRotorManual == useMangekyo)
                return;

            _lastSize = size;
            _lastW = aw;
            _lastH = ah;
            _lastDrawnDuty = _displayDuty;
            _lastDrawnRpm = _rpm;
            _lastDrawnManual = _isManual;

            Point c = new Point(aw / 2.0, ah / 2.0);
            double outerR = size / 2.0 - 9.0;
            double irisR = outerR - 6.0;
            double ringStroke = 4.6;

            Color accent = _isManual ? Theme.DutyColor(_displayDuty) : Color.FromArgb(255, 225, 29, 72);
            if (_rpm <= 10 && !_isManual) accent = Theme.TextMutedColor;
            EnsureAccentBrushes(accent, ringStroke);

            // Static outer halo + track + progress arc + crimson iris
            using (DrawingContext dc = _ringVisual.RenderOpen())
            {
                dc.DrawEllipse(_cachedHaloGrad, null, c, outerR + 8, outerR + 8);
                dc.DrawEllipse(null, TrackPen, c, outerR, outerR);

                double normDuty = _displayDuty > 0
                    ? Math.Max(0.0, Math.Min(1.0, _displayDuty / 100.0))
                    : Math.Max(0.0, Math.Min(1.0, _rpm / 5500.0));
                if (normDuty > 0.01)
                {
                    double sweep = normDuty * 359.9;
                    double sRad = -Math.PI / 2.0;
                    double eRad = sRad + sweep * Math.PI / 180.0;
                    Point pStart = new Point(c.X + Math.Cos(sRad) * outerR, c.Y + Math.Sin(sRad) * outerR);
                    Point pEnd = new Point(c.X + Math.Cos(eRad) * outerR, c.Y + Math.Sin(eRad) * outerR);
                    PathFigure pf = new PathFigure { StartPoint = pStart };
                    pf.Segments.Add(new ArcSegment(pEnd, new Size(outerR, outerR), 0, sweep > 180.0, SweepDirection.Clockwise, true));
                    PathGeometry pg = new PathGeometry();
                    pg.Figures.Add(pf);
                    pg.Freeze();

                    dc.DrawGeometry(null, _cachedArcGlowPen, pg);
                    dc.DrawGeometry(null, _cachedArcPen, pg);
                }

                dc.DrawEllipse(IrisGradBrush, IrisEdgePen, c, irisR, irisR);
                dc.DrawEllipse(null, IrisInnerRingPen, c, irisR * 0.62, irisR * 0.62);
            }

            // Update GPU rotor center/scale transform
            double scale = irisR / 72.0;
            _rotorScale.ScaleX = scale;
            _rotorScale.ScaleY = scale;
            _rotorCenter.X = c.X;
            _rotorCenter.Y = c.Y;

            // Only re-record rotor geometry when switching Auto (Tomoe) <-> Manual (Mangekyo)
            if (!_rotorBuilt || _lastRotorManual != useMangekyo)
            {
                _rotorBuilt = true;
                _lastRotorManual = useMangekyo;
                using (DrawingContext rdc = _rotorVisual.RenderOpen())
                {
                    if (useMangekyo)
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            rdc.PushTransform(new RotateTransform(i * 120.0));
                            rdc.DrawGeometry(InkBlackBrush, BladeEdgePen, BladeGeom);
                            rdc.Pop();
                        }
                    }
                    else
                    {
                        rdc.DrawEllipse(null, TomoeRingPen, new Point(0, 0), 44, 44);
                        for (int i = 0; i < 3; i++)
                        {
                            rdc.PushTransform(new RotateTransform(i * 120.0));
                            rdc.DrawGeometry(InkBlackBrush, null, TomoeGeom);
                            rdc.Pop();
                        }
                        rdc.DrawEllipse(InkBlackBrush, null, new Point(0, 0), 14, 14);
                    }
                }
            }

            // Static foreground pupil dot & glass specular reflection
            using (DrawingContext odc = _overlayVisual.RenderOpen())
            {
                if (useMangekyo)
                {
                    double dotR = Math.Max(4.5, irisR * 0.16);
                    odc.DrawEllipse(PupilRedBrush, PupilEdgePen, c, dotR, dotR);
                }
                odc.DrawEllipse(GlintBrush, null, new Point(c.X - irisR * 0.34, c.Y - irisR * 0.34), irisR * 0.11, irisR * 0.08);
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            RebuildStaticLayers(false);
        }
    }

    // -------------------------------------------------------------------------
    // Dual-Series Telemetry Sparkline Chart with Hover Crosshair
    // -------------------------------------------------------------------------
    public class SparklineChart : FrameworkElement
    {
        private List<TelemetrySample> _samples = new List<TelemetrySample>();
        private int _hoverIndex = -1;

        public SparklineChart()
        {
            ClipToBounds = true;
            MouseMove += OnMouseMove;
            MouseLeave += delegate { _hoverIndex = -1; InvalidateVisual(); };
        }

        public void SetSamples(List<TelemetrySample> samples)
        {
            _samples = samples ?? new List<TelemetrySample>();
            InvalidateVisual();
        }

        private Rect PlotRect
        {
            get
            {
                return new Rect(8, 10, Math.Max(10, ActualWidth - 44), Math.Max(10, ActualHeight - 28));
            }
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (_samples.Count < 2) { _hoverIndex = -1; return; }
            Rect plot = PlotRect;
            Point pos = e.GetPosition(this);
            if (!plot.Contains(pos)) { _hoverIndex = -1; InvalidateVisual(); return; }
            double frac = (pos.X - plot.Left) / plot.Width;
            int idx = (int)Math.Round(frac * (_samples.Count - 1));
            if (idx < 0) idx = 0;
            if (idx >= _samples.Count) idx = _samples.Count - 1;
            if (idx != _hoverIndex)
            {
                _hoverIndex = idx;
                InvalidateVisual();
            }
        }

        private static PathFigure BuildSmoothSpline(Point[] pts, double plotTop, double plotBottom)
        {
            PathFigure fig = new PathFigure { StartPoint = pts[0], IsClosed = false };
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Point p0 = i > 0 ? pts[i - 1] : pts[i];
                Point p1 = pts[i];
                Point p2 = pts[i + 1];
                Point p3 = i + 2 < pts.Length ? pts[i + 2] : p2;

                double t = 0.18;
                Point c1 = new Point(p1.X + (p2.X - p0.X) * t, Math.Max(plotTop, Math.Min(plotBottom, p1.Y + (p2.Y - p0.Y) * t)));
                Point c2 = new Point(p2.X - (p3.X - p1.X) * t, Math.Max(plotTop, Math.Min(plotBottom, p2.Y - (p3.Y - p1.Y) * t)));
                fig.Segments.Add(new BezierSegment(c1, c2, p2, true));
            }
            return fig;
        }

        protected override void OnRender(DrawingContext dc)
        {
            Rect plot = PlotRect;
            if (plot.Width < 20 || plot.Height < 20) return;

            const double minTemp = 25.0;
            const double maxTemp = 100.0;

            // Gridlines
            Pen gridPen = new Pen(new SolidColorBrush(Color.FromArgb(38, 148, 163, 184)), 1.0);
            gridPen.DashStyle = new DashStyle(new double[] { 3, 4 }, 0);
            int[] marks = new int[] { 40, 60, 80, 100 };
            for (int i = 0; i < marks.Length; i++)
            {
                double frac = (marks[i] - minTemp) / (maxTemp - minTemp);
                double y = plot.Bottom - frac * plot.Height;
                dc.DrawLine(gridPen, new Point(plot.Left, y), new Point(plot.Right, y));

                FormattedText ft = new FormattedText(
                    marks[i].ToString() + "°",
                    CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    Theme.TypefaceMono,
                    9.5,
                    Theme.TextMuted);
                dc.DrawText(ft, new Point(plot.Right + 6, y - ft.Height / 2.0));
            }

            if (_samples.Count < 2)
            {
                FormattedText emptyFt = new FormattedText(
                    "Collecting telemetry...",
                    CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    Theme.TypefaceRegular,
                    11,
                    Theme.TextMuted);
                dc.DrawText(emptyFt, new Point(plot.Left + (plot.Width - emptyFt.Width) / 2.0, plot.Top + (plot.Height - emptyFt.Height) / 2.0));
                return;
            }

            int n = _samples.Count;
            Point[] tempPts = new Point[n];
            Point[] dutyPts = new Point[n];
            for (int i = 0; i < n; i++)
            {
                double x = plot.Left + (double)i / (n - 1) * plot.Width;
                double tNorm = Math.Max(0.0, Math.Min(1.0, (_samples[i].TempC - minTemp) / (maxTemp - minTemp)));
                double dNorm = Math.Max(0.0, Math.Min(1.0, _samples[i].DutyPercent / 100.0));
                tempPts[i] = new Point(x, plot.Bottom - tNorm * plot.Height);
                dutyPts[i] = new Point(x, plot.Bottom - dNorm * plot.Height);
            }

            // Duty smooth dashed curve (secondary series)
            PathGeometry dGeo = new PathGeometry();
            dGeo.Figures.Add(BuildSmoothSpline(dutyPts, plot.Top, plot.Bottom));
            Pen dutyPen = new Pen(new SolidColorBrush(Color.FromArgb(165, 249, 115, 22)), 1.6);
            dutyPen.DashStyle = new DashStyle(new double[] { 4, 3 }, 0);
            dc.DrawGeometry(null, dutyPen, dGeo);

            // Temp smooth area fill
            double latestTemp = _samples[n - 1].TempC;
            Color accent = Theme.TempColor(latestTemp);
            PathFigure smoothLine = BuildSmoothSpline(tempPts, plot.Top, plot.Bottom);
            PathFigure areaFig = smoothLine.Clone();
            areaFig.IsClosed = true;
            areaFig.Segments.Add(new LineSegment(new Point(tempPts[n - 1].X, plot.Bottom), true));
            areaFig.Segments.Add(new LineSegment(new Point(tempPts[0].X, plot.Bottom), true));
            areaFig.Segments.Add(new LineSegment(tempPts[0], true));
            PathGeometry areaGeo = new PathGeometry();
            areaGeo.Figures.Add(areaFig);
            LinearGradientBrush areaBrush = new LinearGradientBrush(
                Color.FromArgb(88, accent.R, accent.G, accent.B),
                Color.FromArgb(2, accent.R, accent.G, accent.B),
                new Point(0, 0), new Point(0, 1));
            dc.DrawGeometry(areaBrush, null, areaGeo);

            // Temp glow underlay + crisp stroke
            PathGeometry tGeo = new PathGeometry();
            tGeo.Figures.Add(smoothLine);
            dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(52, accent.R, accent.G, accent.B)), 6.0), tGeo);
            Pen tempPen = new Pen(new SolidColorBrush(accent), 2.3);
            tempPen.LineJoin = PenLineJoin.Round;
            dc.DrawGeometry(null, tempPen, tGeo);

            // Time-span caption along bottom
            int spanSec = (int)Math.Max(1, Math.Round((_samples[n - 1].Time - _samples[0].Time).TotalSeconds));
            FormattedText leftTime = new FormattedText("-" + spanSec + "s", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Theme.TypefaceMono, 8.5, Theme.TextMuted);
            FormattedText rightTime = new FormattedText("NOW", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Theme.TypefaceMono, 8.5, Theme.BrushAlpha(accent, 210));
            dc.DrawText(leftTime, new Point(plot.Left, plot.Bottom + 4));
            dc.DrawText(rightTime, new Point(plot.Right - rightTime.Width, plot.Bottom + 4));

            // Latest dot beacon
            Point lastPt = tempPts[n - 1];
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(75, accent.R, accent.G, accent.B)), null, lastPt, 8.5, 8.5);
            dc.DrawEllipse(new SolidColorBrush(accent), new Pen(Theme.BgCard, 1.8), lastPt, 4.0, 4.0);

            // Hover crosshair & tooltip
            if (_hoverIndex >= 0 && _hoverIndex < n)
            {
                TelemetrySample s = _samples[_hoverIndex];
                Point hp = tempPts[_hoverIndex];
                dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(100, 241, 245, 249)), 1.0),
                    new Point(hp.X, plot.Top), new Point(hp.X, plot.Bottom));
                dc.DrawEllipse(Theme.TextPrimary, new Pen(new SolidColorBrush(accent), 2), hp, 4.5, 4.5);

                string tip = string.Format("{0:HH:mm:ss}   {1:0}°C   {2:0} RPM", s.Time, s.TempC, s.AvgRpm);
                FormattedText tipFt = new FormattedText(
                    tip,
                    CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    Theme.TypefaceMono,
                    10,
                    Theme.TextPrimary);
                double tw = tipFt.Width + 14;
                double th = 22;
                double tx = hp.X - tw / 2.0;
                if (tx < plot.Left) tx = plot.Left;
                if (tx + tw > plot.Right) tx = plot.Right - tw;
                double ty = plot.Top + 2;
                dc.DrawRoundedRectangle(
                    new SolidColorBrush(Color.FromArgb(235, 16, 22, 34)),
                    Theme.FreezePen(Theme.BorderStrongColor, 1.0),
                    new Rect(tx, ty, tw, th), 5, 5);
                dc.DrawText(tipFt, new Point(tx + 7, ty + (th - tipFt.Height) / 2.0));
            }
        }
    }

    // -------------------------------------------------------------------------
    // Interactive Fan Curve Editor
    // -------------------------------------------------------------------------
    public class FanCurveEditor : FrameworkElement
    {
        private const double MinTemp = 30.0;
        private const double MaxTemp = 100.0;
        private const double MinDuty = 0.0;
        private const double MaxDuty = 100.0;

        private List<CurvePoint> _points = new List<CurvePoint>();
        private double _currentTemp = 52.0;
        private bool _forbidUnsafe = true;
        private int _dragIndex = -1;
        private int _hoverIndex = -1;

        public event EventHandler CurveChanged;

        public FanCurveEditor()
        {
            Focusable = true;
            MouseLeftButtonDown += OnMouseDown;
            MouseLeftButtonUp += OnMouseUp;
            MouseMove += OnMouseMove;
            MouseRightButtonDown += OnRightClick;
            MouseLeave += delegate { if (_dragIndex == -1) { _hoverIndex = -1; InvalidateVisual(); } };
        }

        public List<CurvePoint> Points
        {
            get { return _points; }
            set { _points = value ?? new List<CurvePoint>(); SortPoints(); InvalidateVisual(); }
        }

        public double CurrentTemperature
        {
            get { return _currentTemp; }
            set { _currentTemp = value; InvalidateVisual(); }
        }

        public bool ForbidUnsafe
        {
            get { return _forbidUnsafe; }
            set { _forbidUnsafe = value; InvalidateVisual(); }
        }

        private Rect PlotRect
        {
            get
            {
                return new Rect(46, 24, Math.Max(40, ActualWidth - 70), Math.Max(40, ActualHeight - 58));
            }
        }

        private Point ToScreen(double temp, double duty, Rect plot)
        {
            double x = plot.Left + (temp - MinTemp) / (MaxTemp - MinTemp) * plot.Width;
            double y = plot.Bottom - (duty - MinDuty) / (MaxDuty - MinDuty) * plot.Height;
            return new Point(x, y);
        }

        private CurvePoint ToData(Point pt, Rect plot)
        {
            double t = MinTemp + (pt.X - plot.Left) / plot.Width * (MaxTemp - MinTemp);
            double d = MinDuty + (plot.Bottom - pt.Y) / plot.Height * (MaxDuty - MinDuty);
            t = Math.Max(MinTemp, Math.Min(MaxTemp, Math.Round(t)));
            d = Math.Max(_forbidUnsafe ? AppSettings.SafeMin : 0, Math.Min(_forbidUnsafe ? AppSettings.SafeMax : 100, Math.Round(d)));
            return new CurvePoint(t, d);
        }

        private void SortPoints()
        {
            _points.Sort(delegate(CurvePoint a, CurvePoint b) { return a.Temp.CompareTo(b.Temp); });
        }

        private int HitTest(Point pos, Rect plot)
        {
            for (int i = 0; i < _points.Count; i++)
            {
                Point p = ToScreen(_points[i].Temp, _points[i].Duty, plot);
                double dx = p.X - pos.X;
                double dy = p.Y - pos.Y;
                if (dx * dx + dy * dy <= 16 * 16) return i;
            }
            return -1;
        }

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            Rect plot = PlotRect;
            Point pos = e.GetPosition(this);
            int idx = HitTest(pos, plot);
            if (idx >= 0)
            {
                _dragIndex = idx;
                CaptureMouse();
                InvalidateVisual();
                return;
            }

            if (e.ClickCount == 2 && plot.Contains(pos) && _points.Count < 8)
            {
                CurvePoint np = ToData(pos, plot);
                _points.Add(np);
                SortPoints();
                InvalidateVisual();
                if (CurveChanged != null) CurveChanged(this, EventArgs.Empty);
            }
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            Rect plot = PlotRect;
            Point pos = e.GetPosition(this);
            if (_dragIndex >= 0 && _dragIndex < _points.Count)
            {
                CurvePoint nd = ToData(pos, plot);
                // Keep order strictly non-overlapping with neighbors
                double minT = _dragIndex > 0 ? _points[_dragIndex - 1].Temp + 2 : MinTemp;
                double maxT = _dragIndex < _points.Count - 1 ? _points[_dragIndex + 1].Temp - 2 : MaxTemp;
                if (nd.Temp < minT) nd.Temp = minT;
                if (nd.Temp > maxT) nd.Temp = maxT;
                _points[_dragIndex].Temp = nd.Temp;
                _points[_dragIndex].Duty = nd.Duty;
                InvalidateVisual();
                return;
            }

            int h = HitTest(pos, plot);
            if (h != _hoverIndex)
            {
                _hoverIndex = h;
                Cursor = h >= 0 ? Cursors.SizeAll : Cursors.Cross;
                InvalidateVisual();
            }
        }

        private void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_dragIndex >= 0)
            {
                _dragIndex = -1;
                ReleaseMouseCapture();
                SortPoints();
                InvalidateVisual();
                if (CurveChanged != null) CurveChanged(this, EventArgs.Empty);
            }
        }

        private void OnRightClick(object sender, MouseButtonEventArgs e)
        {
            if (_points.Count <= 2) return;
            Rect plot = PlotRect;
            int idx = HitTest(e.GetPosition(this), plot);
            if (idx >= 0)
            {
                _points.RemoveAt(idx);
                _hoverIndex = -1;
                InvalidateVisual();
                if (CurveChanged != null) CurveChanged(this, EventArgs.Empty);
            }
        }

        private double Eval(double temp)
        {
            if (_points.Count == 0) return 50;
            if (temp <= _points[0].Temp) return _points[0].Duty;
            if (temp >= _points[_points.Count - 1].Temp) return _points[_points.Count - 1].Duty;
            for (int i = 0; i < _points.Count - 1; i++)
            {
                if (temp >= _points[i].Temp && temp <= _points[i + 1].Temp)
                {
                    double span = _points[i + 1].Temp - _points[i].Temp;
                    double f = span > 0.001 ? (temp - _points[i].Temp) / span : 0;
                    return _points[i].Duty + (_points[i + 1].Duty - _points[i].Duty) * f;
                }
            }
            return _points[0].Duty;
        }

        protected override void OnRender(DrawingContext dc)
        {
            Rect plot = PlotRect;
            if (plot.Width < 30 || plot.Height < 30) return;

            // Chart background
            dc.DrawRoundedRectangle(Theme.BgRecessed, Theme.FreezePen(Theme.BorderColor, 1.0), plot, 8, 8);

            // Unsafe zone (<40%) when guard active
            if (_forbidUnsafe)
            {
                Point pTop = ToScreen(MinTemp, AppSettings.SafeMin, plot);
                Rect safeBand = new Rect(plot.Left + 1, pTop.Y, plot.Width - 2, plot.Bottom - pTop.Y - 1);
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(20, 245, 158, 11)), null, safeBand);
                Pen warnLine = new Pen(new SolidColorBrush(Color.FromArgb(80, 245, 158, 11)), 1.0);
                warnLine.DashStyle = new DashStyle(new double[] { 4, 4 }, 0);
                dc.DrawLine(warnLine, new Point(plot.Left, pTop.Y), new Point(plot.Right, pTop.Y));

                FormattedText wf = new FormattedText("Safety Guard Floor (40%)", CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight, Theme.TypefaceMedium, 9.5, Theme.BrushAlpha(Theme.AmberColor, 155));
                dc.DrawText(wf, new Point(plot.Left + 10, plot.Bottom - wf.Height - 6));
            }

            // Grid lines & labels
            Pen gp = new Pen(new SolidColorBrush(Color.FromArgb(32, 148, 163, 184)), 1.0);
            for (int d = 0; d <= 100; d += 20)
            {
                Point p = ToScreen(MinTemp, d, plot);
                if (d > 0 && d < 100)
                    dc.DrawLine(gp, new Point(plot.Left, p.Y), new Point(plot.Right, p.Y));
                FormattedText lf = new FormattedText(d + "%", CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight, Theme.TypefaceMono, 10, Theme.TextMuted);
                dc.DrawText(lf, new Point(plot.Left - lf.Width - 8, p.Y - lf.Height / 2.0));
            }
            for (int t = 30; t <= 100; t += 10)
            {
                Point p = ToScreen(t, MinDuty, plot);
                if (t > 30 && t < 100)
                    dc.DrawLine(gp, new Point(p.X, plot.Top), new Point(p.X, plot.Bottom));
                FormattedText tf = new FormattedText(t + "°", CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight, Theme.TypefaceMono, 10, Theme.TextMuted);
                dc.DrawText(tf, new Point(p.X - tf.Width / 2.0, plot.Bottom + 8));
            }

            if (_points.Count >= 2)
            {
                // Fill under curve
                PathFigure areaFig = new PathFigure { IsClosed = true };
                Point first = ToScreen(_points[0].Temp, _points[0].Duty, plot);
                areaFig.StartPoint = new Point(plot.Left, plot.Bottom);
                areaFig.Segments.Add(new LineSegment(new Point(plot.Left, first.Y), true));
                for (int i = 0; i < _points.Count; i++)
                    areaFig.Segments.Add(new LineSegment(ToScreen(_points[i].Temp, _points[i].Duty, plot), true));
                Point last = ToScreen(_points[_points.Count - 1].Temp, _points[_points.Count - 1].Duty, plot);
                areaFig.Segments.Add(new LineSegment(new Point(plot.Right, last.Y), true));
                areaFig.Segments.Add(new LineSegment(new Point(plot.Right, plot.Bottom), true));

                PathGeometry areaGeo = new PathGeometry();
                areaGeo.Figures.Add(areaFig);
                LinearGradientBrush fill = new LinearGradientBrush(
                    Color.FromArgb(78, 255, 46, 76),
                    Color.FromArgb(6, 225, 29, 72),
                    new Point(0, 0), new Point(0, 1));
                dc.DrawGeometry(fill, null, areaGeo);

                // Curve stroke
                PathFigure lineFig = new PathFigure { StartPoint = new Point(plot.Left, first.Y), IsClosed = false };
                for (int i = 0; i < _points.Count; i++)
                    lineFig.Segments.Add(new LineSegment(ToScreen(_points[i].Temp, _points[i].Duty, plot), true));
                lineFig.Segments.Add(new LineSegment(new Point(plot.Right, last.Y), true));
                PathGeometry lineGeo = new PathGeometry();
                lineGeo.Figures.Add(lineFig);

                dc.DrawGeometry(null, Theme.FreezePen(Color.FromArgb(65, 255, 46, 76), 7), lineGeo);
                Pen curvePen = new Pen(Theme.Cyan, 2.5);
                curvePen.LineJoin = PenLineJoin.Round;
                dc.DrawGeometry(null, curvePen, lineGeo);
            }

            // Live CPU temperature crosshair line
            if (_currentTemp >= MinTemp && _currentTemp <= MaxTemp)
            {
                double curDuty = Eval(_currentTemp);
                Point cp = ToScreen(_currentTemp, curDuty, plot);
                Color tc = Theme.TempColor(_currentTemp);
                Pen liveLine = new Pen(new SolidColorBrush(Color.FromArgb(140, tc.R, tc.G, tc.B)), 1.4);
                liveLine.DashStyle = new DashStyle(new double[] { 3, 3 }, 0);
                dc.DrawLine(liveLine, new Point(cp.X, plot.Top), new Point(cp.X, plot.Bottom));
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(70, tc.R, tc.G, tc.B)), null, cp, 10, 10);
                dc.DrawEllipse(new SolidColorBrush(tc), new Pen(Theme.BgRecessed, 2), cp, 5, 5);

                string badge = string.Format("NOW  {0:0}°C → {1:0}%", _currentTemp, curDuty);
                FormattedText bf = new FormattedText(badge, CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight, Theme.TypefaceMono, 9.5, Theme.TextPrimary);
                double bw = bf.Width + 12;
                double bx = cp.X - bw / 2.0;
                if (bx < plot.Left) bx = plot.Left;
                if (bx + bw > plot.Right) bx = plot.Right - bw;
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(220, tc.R, tc.G, tc.B)), null,
                    new Rect(bx, plot.Top - 21, bw, 17), 4, 4);
                dc.DrawText(bf, new Point(bx + 6, plot.Top - 21 + (17 - bf.Height) / 2.0));
            }

            // Nodes
            for (int i = 0; i < _points.Count; i++)
            {
                Point p = ToScreen(_points[i].Temp, _points[i].Duty, plot);
                bool active = (i == _dragIndex || i == _hoverIndex);
                if (active)
                {
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(75, 255, 46, 76)), null, p, 14, 14);
                }
                dc.DrawEllipse(active ? Theme.Cyan : Theme.BgCard, new Pen(Theme.Cyan, 2.5), p, active ? 7.5 : 6.0, active ? 7.5 : 6.0);

                // Value pill
                string lbl = string.Format("{0:0}°  {1:0}%", _points[i].Temp, _points[i].Duty);
                FormattedText lf = new FormattedText(lbl, CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight, Theme.TypefaceMono, 9.5, active ? Theme.TextPrimary : Theme.TextSecondary);
                double lw = lf.Width + 10;
                double lh = 18;
                double lx = p.X - lw / 2.0;
                double ly = p.Y - 27;
                if (ly < plot.Top + 4) ly = p.Y + 12;
                if (lx < plot.Left + 2) lx = plot.Left + 2;
                if (lx + lw > plot.Right - 2) lx = plot.Right - lw - 2;
                dc.DrawRoundedRectangle(
                    new SolidColorBrush(Color.FromArgb(active ? (byte)245 : (byte)195, 17, 22, 34)),
                    new Pen(active ? Theme.Cyan : Theme.BorderStrong, 1.0),
                    new Rect(lx, ly, lw, lh), 4, 4);
                dc.DrawText(lf, new Point(lx + 5, ly + (lh - lf.Height) / 2.0));
            }
        }
    }

    // -------------------------------------------------------------------------
    // Sleek Vector Slider Control
    // -------------------------------------------------------------------------
    public class SleekSlider : FrameworkElement
    {
        private int _value = 65;
        private bool _dragging = false;
        private bool _hovering = false;
        private bool _forbidUnsafe = true;
        private bool _isEnabled = true;

        public event EventHandler<int> ValueChanged;
        public event EventHandler<int> ValueCommitted;

        public SleekSlider()
        {
            Height = 36;
            Cursor = Cursors.Hand;
            MouseLeftButtonDown += OnDown;
            MouseMove += OnMove;
            MouseLeftButtonUp += OnUp;
            MouseEnter += delegate { _hovering = true; InvalidateVisual(); };
            MouseLeave += delegate { _hovering = false; InvalidateVisual(); };
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int v = Math.Max(0, Math.Min(100, value));
                if (v != _value)
                {
                    _value = v;
                    InvalidateVisual();
                }
            }
        }

        public bool ForbidUnsafe
        {
            get { return _forbidUnsafe; }
            set { _forbidUnsafe = value; InvalidateVisual(); }
        }

        public bool ControlActive
        {
            get { return _isEnabled; }
            set { _isEnabled = value; Cursor = value ? Cursors.Hand : Cursors.Arrow; InvalidateVisual(); }
        }

        private int PosToValue(Point p)
        {
            double pad = 10.0;
            double usable = Math.Max(1.0, ActualWidth - pad * 2);
            double frac = Math.Max(0.0, Math.Min(1.0, (p.X - pad) / usable));
            return (int)Math.Round(frac * 100.0);
        }

        private void OnDown(object sender, MouseButtonEventArgs e)
        {
            if (!_isEnabled) return;
            _dragging = true;
            CaptureMouse();
            int v = PosToValue(e.GetPosition(this));
            _value = v;
            InvalidateVisual();
            if (ValueChanged != null) ValueChanged(this, _value);
        }

        private void OnMove(object sender, MouseEventArgs e)
        {
            if (!_dragging || !_isEnabled) return;
            int v = PosToValue(e.GetPosition(this));
            if (v != _value)
            {
                _value = v;
                InvalidateVisual();
                if (ValueChanged != null) ValueChanged(this, _value);
            }
        }

        private void OnUp(object sender, MouseButtonEventArgs e)
        {
            if (!_dragging) return;
            _dragging = false;
            ReleaseMouseCapture();
            if (_forbidUnsafe)
            {
                if (_value < AppSettings.SafeMin) _value = AppSettings.SafeMin;
                if (_value > AppSettings.SafeMax) _value = AppSettings.SafeMax;
            }
            InvalidateVisual();
            if (ValueCommitted != null) ValueCommitted(this, _value);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 24) return;

            double pad = 10.0;
            double trackW = w - pad * 2;
            double cy = 11.0;
            double th = 7.0;

            Rect track = new Rect(pad, cy - th / 2.0, trackW, th);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(255, 22, 30, 44)), new Pen(new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), 0.7), track, 3.5, 3.5);

            // Unsafe zone indicator
            if (_forbidUnsafe)
            {
                double unsafeW = trackW * (AppSettings.SafeMin / 100.0);
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(44, 245, 158, 11)), null,
                    new Rect(pad, cy - th / 2.0, unsafeW, th), 3.5, 3.5);
            }

            // Active fill with subtle glow
            double frac = _value / 100.0;
            double fillW = Math.Max(0, trackW * frac);
            Color c = _isEnabled ? Theme.DutyColor(_value) : Theme.TextMutedColor;
            if (fillW > 1)
            {
                LinearGradientBrush fb = new LinearGradientBrush(
                    Theme.LerpColor(Theme.CyanColor, c, 0.2),
                    c,
                    new Point(0, 0), new Point(1, 0));
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(48, c.R, c.G, c.B)), null, new Rect(pad, cy - th / 2.0 - 2.0, fillW, th + 4.0), 5.0, 5.0);
                dc.DrawRoundedRectangle(fb, null, new Rect(pad, cy - th / 2.0, fillW, th), 3.5, 3.5);
            }

            // Crisp tick marks + percentage scale labels
            int[] stops = new int[] { 0, 40, 60, 80, _forbidUnsafe ? 99 : 100 };
            for (int i = 0; i < stops.Length; i++)
            {
                double sx = pad + trackW * (stops[i] / 100.0);
                dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(95, 148, 163, 184)), 1.0),
                    new Point(sx, cy + 7.5), new Point(sx, cy + 10.5));
                string txt = stops[i] + "%";
                FormattedText st = new FormattedText(txt, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Theme.TypefaceMono, 8.2,
                    (stops[i] == 40 && _forbidUnsafe) ? Theme.BrushAlpha(Theme.AmberColor, 185) : Theme.TextMuted);
                double lx = sx - st.Width / 2.0;
                if (i == 0) lx = pad;
                if (i == stops.Length - 1) lx = w - pad - st.Width;
                dc.DrawText(st, new Point(lx, cy + 12.0));
            }

            // Thumb
            double tx = pad + trackW * frac;
            double tr = (_dragging || _hovering) && _isEnabled ? 8.5 : 7.0;
            if ((_dragging || _hovering) && _isEnabled)
            {
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(70, c.R, c.G, c.B)), null, new Point(tx, cy), tr + 5.5, tr + 5.5);
            }
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(255, 248, 250, 252)), new Pen(new SolidColorBrush(c), 2.6), new Point(tx, cy), tr, tr);
        }
    }

    // -------------------------------------------------------------------------
    // Modern Pill Toggle Switch
    // -------------------------------------------------------------------------
    public class ToggleSwitch : FrameworkElement
    {
        private bool _isOn = false;
        private double _pos = 0.0; // 0=off, 1=on
        private bool _hover = false;

        public event EventHandler<bool> Toggled;

        public ToggleSwitch()
        {
            Width = 42;
            Height = 22;
            Cursor = Cursors.Hand;
            MouseLeftButtonDown += OnClick;
            MouseEnter += delegate { _hover = true; InvalidateVisual(); };
            MouseLeave += delegate { _hover = false; InvalidateVisual(); };
        }

        public bool IsOn
        {
            get { return _isOn; }
            set
            {
                _isOn = value;
                _pos = value ? 1.0 : 0.0;
                InvalidateVisual();
            }
        }

        public void SetCheckedSilent(bool value)
        {
            _isOn = value;
            _pos = value ? 1.0 : 0.0;
            InvalidateVisual();
        }

        private void OnClick(object sender, MouseButtonEventArgs e)
        {
            _isOn = !_isOn;
            _pos = _isOn ? 1.0 : 0.0;
            InvalidateVisual();
            if (Toggled != null) Toggled(this, _isOn);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            Color bg = _isOn
                ? (_hover ? Theme.TealColor : Theme.CyanColor)
                : (_hover ? ColorFromRgb(56, 28, 38) : ColorFromRgb(38, 20, 28));
            Color border = _isOn ? bg : Theme.BorderStrongColor;
            dc.DrawRoundedRectangle(new SolidColorBrush(bg), new Pen(new SolidColorBrush(border), 1.0),
                new Rect(0.5, 0.5, w - 1, h - 1), (h - 1) / 2.0, (h - 1) / 2.0);

            double r = h / 2.0 - 3.5;
            double cx = 3.5 + r + _pos * (w - 7.0 - 2 * r);
            dc.DrawEllipse(new SolidColorBrush(Colors.White), null, new Point(cx, h / 2.0), r, r);
        }

        private static Color ColorFromRgb(byte r, byte g, byte b)
        {
            return Color.FromArgb(255, r, g, b);
        }
    }
}
