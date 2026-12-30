using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace AsusFanControlInstaller
{
    public class InstallerTurbine : FrameworkElement
    {
        private double _angle = 0.0;
        private double _speed = 38.0;
        private Color _accent = Color.FromArgb(255, 255, 46, 76);
        private static readonly Geometry BladeGeom = CreateBlade();

        public Color Accent
        {
            get { return _accent; }
            set { _accent = value; InvalidateVisual(); }
        }

        public double SpeedDegPerSec
        {
            get { return _speed; }
            set { _speed = value; }
        }

        public void Step(double dt)
        {
            _angle = (_angle + _speed * dt) % 360.0;
            InvalidateVisual();
        }

        private static Geometry CreateBlade()
        {
            PathFigure f = new PathFigure { StartPoint = new Point(0, -4), IsClosed = true };
            f.Segments.Add(new BezierSegment(new Point(42, -20), new Point(58, -50), new Point(22, -68), true));
            f.Segments.Add(new BezierSegment(new Point(2, -70), new Point(-20, -42), new Point(-12, -5), true));
            PathGeometry g = new PathGeometry();
            g.Figures.Add(f);
            if (g.CanFreeze) g.Freeze();
            return g;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double s = Math.Min(ActualWidth, ActualHeight);
            if (s < 20) return;
            Point c = new Point(ActualWidth / 2.0, ActualHeight / 2.0);
            double r = s / 2.0 - 8.0;

            // Crimson blood-moon radial glow
            RadialGradientBrush glow = new RadialGradientBrush(
                Color.FromArgb(95, _accent.R, _accent.G, _accent.B),
                Color.FromArgb(0, _accent.R, _accent.G, _accent.B));
            dc.DrawEllipse(glow, null, c, r + 9, r + 9);

            // Sharingan crimson iris
            RadialGradientBrush iris = new RadialGradientBrush(
                Color.FromArgb(255, 255, 46, 76),
                Color.FromArgb(255, 110, 8, 22));
            dc.DrawEllipse(iris, new Pen(new SolidColorBrush(Color.FromArgb(255, 10, 4, 6)), 2.8), c, r, r);

            // Outer glowing ring
            dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(165, _accent.R, _accent.G, _accent.B)), 1.4), c, r + 3, r + 3);

            // 3 ink-black Mangekyo blades
            double scale = r / 72.0;
            dc.PushTransform(new TranslateTransform(c.X, c.Y));
            dc.PushTransform(new ScaleTransform(scale, scale));
            dc.PushTransform(new RotateTransform(_angle));
            SolidColorBrush ink = new SolidColorBrush(Color.FromArgb(255, 8, 3, 5));
            for (int i = 0; i < 3; i++)
            {
                dc.PushTransform(new RotateTransform(i * 120.0));
                dc.DrawGeometry(ink, new Pen(new SolidColorBrush(Color.FromArgb(90, 255, 70, 95)), 0.8), BladeGeom);
                dc.Pop();
            }
            dc.Pop();
            dc.Pop();
            dc.Pop();

            // Glowing scarlet center pupil
            double dotR = r * 0.16;
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(255, 255, 62, 88)), new Pen(ink, 1.2), c, dotR, dotR);
        }
    }

    public class InstallerToggle : FrameworkElement
    {
        private bool _isOn;
        public event EventHandler<bool> Toggled;

        public InstallerToggle(bool initial)
        {
            _isOn = initial;
            Width = 38;
            Height = 20;
            Cursor = Cursors.Hand;
            MouseLeftButtonDown += delegate
            {
                _isOn = !_isOn;
                InvalidateVisual();
                if (Toggled != null) Toggled(this, _isOn);
            };
        }

        public bool IsOn
        {
            get { return _isOn; }
            set { _isOn = value; InvalidateVisual(); }
        }

        protected override void OnRender(DrawingContext dc)
        {
            Color bg = _isOn ? Color.FromArgb(255, 56, 189, 248) : Color.FromArgb(255, 30, 39, 55);
            Color bd = _isOn ? bg : Color.FromArgb(255, 45, 59, 82);
            dc.DrawRoundedRectangle(new SolidColorBrush(bg), new Pen(new SolidColorBrush(bd), 1),
                new Rect(0.5, 0.5, ActualWidth - 1, ActualHeight - 1), (ActualHeight - 1) / 2.0, (ActualHeight - 1) / 2.0);
            double r = ActualHeight / 2.0 - 3.0;
            double cx = _isOn ? (ActualWidth - 3.0 - r) : (3.0 + r);
            dc.DrawEllipse(Brushes.White, null, new Point(cx, ActualHeight / 2.0), r, r);
        }
    }

    public class InstallerWindow : Window
    {
        private static readonly Color BgWindow = FromHex("#070508");
        private static readonly Color BgPanel = FromHex("#0D080C");
        private static readonly Color BgCard = FromHex("#130C12");
        private static readonly Color BgRecessed = FromHex("#0A0609");
        private static readonly Color BorderCol = FromHex("#2E1922");
        private static readonly Color BorderStrong = FromHex("#4B2330");
        private static readonly Color TextPrimary = FromHex("#F8F4F5");
        private static readonly Color TextSecondary = FromHex("#B3A2A8");
        private static readonly Color TextMuted = FromHex("#7B656D");
        private static readonly Color Cyan = FromHex("#FF2E4C");
        private static readonly Color Emerald = FromHex("#FB7185");
        private static readonly Color Violet = FromHex("#C084FC");
        private static readonly Color Amber = FromHex("#F97316");
        private static readonly Color Coral = FromHex("#FF1744");

        private readonly FontFamily _fontUI = new FontFamily("Segoe UI, Arial");
        private readonly FontFamily _fontMono = new FontFamily("Consolas, Segoe UI");

        private readonly InstallOptions _options;
        private readonly bool _uninstallMode;
        private readonly bool _autoStartInstall;
        private bool _launchAfterFinish = true;

        private Border _frame;
        private InstallerTurbine _turbine;
        private DispatcherTimer _animTimer;
        private DateTime _lastTick = DateTime.Now;

        // Sidebar step indicators
        private readonly List<Ellipse> _stepDots = new List<Ellipse>();
        private readonly List<TextBlock> _stepLabels = new List<TextBlock>();
        private readonly List<Border> _stepLines = new List<Border>();

        // Pages
        private Grid _pageWelcome;
        private Grid _pageLicense;
        private Grid _pageOptions;
        private Grid _pageProgress;
        private Grid _pageComplete;
        private Grid _pageUninstall;

        // Controls
        private bool _licenseAccepted = false;
        private Border _licenseNextBtn;
        private TextBox _pathBox;
        private TextBlock _diskSpaceText;
        private TextBlock _progressTitle;
        private TextBlock _progressPct;
        private Border _progressFill;
        private TextBlock _progressStatus;
        private TextBox _installLogBox;
        private TextBlock _summaryPathText;
        private TextBlock _summaryShortcutsText;
        private TextBlock _completeHeadline;
        private TextBlock _completeSub;
        private bool _isUninstallComplete = false;
        private InstallerToggle _launchToggle;

        public InstallerWindow(InstallOptions opts, bool uninstallMode, bool autoStartInstall)
        {
            _options = opts;
            _uninstallMode = uninstallMode;
            _autoStartInstall = autoStartInstall;

            Title = "KuroKaze Setup";
            Width = 716;
            Height = 492;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            TryLoadIcon();
            BuildUI();

            Loaded += OnLoaded;
        }

        private static Color FromHex(string h) { return (Color)ColorConverter.ConvertFromString(h); }
        private static SolidColorBrush Br(Color c) { return new SolidColorBrush(c); }
        private static SolidColorBrush BrA(Color c, byte a) { return new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B)); }

        private void TryLoadIcon()
        {
            try
            {
                Stream s = typeof(InstallerWindow).Assembly.GetManifestResourceStream("app.ico");
                if (s != null) Icon = BitmapFrame.Create(s);
            }
            catch { }
        }

        private void BuildUI()
        {
            Grid outer = new Grid { Margin = new Thickness(18) };

            _frame = new Border
            {
                Background = Br(BgWindow),
                BorderBrush = Br(FromHex("#26344C")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                ClipToBounds = true
            };
            DropShadowEffect sh = new DropShadowEffect { BlurRadius = 26, ShadowDepth = 4, Opacity = 0.7, Color = Colors.Black };
            _frame.Effect = sh;

            Grid root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(236) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left Brand Sidebar
            Border sidebar = BuildSidebar();
            Grid.SetColumn(sidebar, 0);
            root.Children.Add(sidebar);

            // Right Interactive Panel
            Grid right = new Grid();
            right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(40) });
            right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Drag & Window Controls Bar
            Grid topBar = new Grid { Background = Brushes.Transparent };
            topBar.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } }
            };
            StackPanel winBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 10, 0) };
            winBtns.Children.Add(CreateWinBtn("—", false, delegate { WindowState = WindowState.Minimized; }));
            winBtns.Children.Add(CreateWinBtn("×", true, delegate { Close(); }));
            topBar.Children.Add(winBtns);
            Grid.SetRow(topBar, 0);
            right.Children.Add(topBar);

            // Pages host
            Grid host = new Grid { Margin = new Thickness(32, 6, 32, 26) };
            Grid.SetRow(host, 1);

            _pageWelcome = BuildWelcomePage();
            _pageLicense = BuildLicensePage();
            _pageOptions = BuildOptionsPage();
            _pageProgress = BuildProgressPage();
            _pageComplete = BuildCompletePage();
            _pageUninstall = BuildUninstallPage();

            host.Children.Add(_pageWelcome);
            host.Children.Add(_pageLicense);
            host.Children.Add(_pageOptions);
            host.Children.Add(_pageProgress);
            host.Children.Add(_pageComplete);
            host.Children.Add(_pageUninstall);
            right.Children.Add(host);

            Grid.SetColumn(right, 1);
            root.Children.Add(right);

            _frame.Child = root;
            outer.Children.Add(_frame);
            Content = outer;

            if (_uninstallMode) ShowPage("Uninstall");
            else if (_autoStartInstall) ShowPage("Installing");
            else ShowPage("Welcome");
        }

        private Border BuildSidebar()
        {
            LinearGradientBrush bg = new LinearGradientBrush(
                FromHex("#220A12"), FromHex("#080407"), new Point(0, 0), new Point(0.8, 1));
            Border sb = new Border
            {
                Background = bg,
                BorderBrush = Br(BorderCol),
                BorderThickness = new Thickness(0, 0, 1, 0),
                CornerRadius = new CornerRadius(14, 0, 0, 14),
                Padding = new Thickness(22, 24, 22, 20)
            };
            sb.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } }
            };

            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(148) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Full-character Itachi Uchiha art blended softly behind sidebar elements
            try
            {
                Stream imgStream = typeof(InstallerWindow).Assembly.GetManifestResourceStream("eclipse_warrior.jpg");
                if (imgStream != null)
                {
                    BitmapImage bi = new BitmapImage();
                    bi.BeginInit();
                    bi.StreamSource = imgStream;
                    bi.DecodePixelWidth = 300;
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.EndInit();
                    bi.Freeze();
                    Image heroArt = new Image
                    {
                        Source = bi,
                        Stretch = Stretch.UniformToFill,
                        Opacity = 0.52,
                        Margin = new Thickness(-22, -24, -22, -20),
                        IsHitTestVisible = false
                    };
                    Grid.SetRowSpan(heroArt, 4);
                    g.Children.Add(heroArt);
                    Border fade = new Border
                    {
                        Margin = new Thickness(-22, -24, -22, -20),
                        IsHitTestVisible = false,
                        Background = new LinearGradientBrush(
                            Color.FromArgb(80, 10, 4, 8),
                            Color.FromArgb(238, 8, 4, 7),
                            new Point(0, 0), new Point(0, 1))
                    };
                    Grid.SetRowSpan(fade, 4);
                    g.Children.Add(fade);
                }
            }
            catch { }

            _turbine = new InstallerTurbine { Width = 62, Height = 62, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 0, 0), Opacity = 0.96, Visibility = Visibility.Collapsed };
            if (_uninstallMode) _turbine.Accent = Coral;
            Grid.SetRow(_turbine, 0);
            g.Children.Add(_turbine);

            StackPanel titleStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 26, 0, 0) };
            titleStack.Children.Add(new TextBlock
            {
                Text = "KUROKAZE",
                FontFamily = _fontUI,
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = Br(TextPrimary),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = "BLACK WIND THERMAL",
                FontFamily = _fontUI,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = Br(TextMuted),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 1, 0, 8)
            });

            Border verPill = new Border
            {
                Background = BrA(_uninstallMode ? Coral : Cyan, 26),
                BorderBrush = BrA(_uninstallMode ? Coral : Cyan, 100),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(10, 2, 10, 2),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            verPill.Child = new TextBlock
            {
                Text = _uninstallMode ? "UNINSTALLER" : "v2.0  ·  SETUP",
                FontFamily = _fontMono,
                FontSize = 9,
                FontWeight = FontWeights.Bold,
                Foreground = Br(_uninstallMode ? Coral : Cyan)
            };
            titleStack.Children.Add(verPill);
            Grid.SetRow(titleStack, 1);
            g.Children.Add(titleStack);

            // Step indicator
            StackPanel steps = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 4, 0, 4) };
            string[] names = _uninstallMode
                ? new string[] { "Confirm", "Removing", "Done" }
                : new string[] { "Welcome", "License", "Options", "Installing", "Complete" };
            for (int i = 0; i < names.Length; i++)
            {
                StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Height = 20 };
                Ellipse dot = new Ellipse { Width = 8, Height = 8, Fill = Br(BorderStrong), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 11, 0) };
                TextBlock lbl = new TextBlock { Text = names[i], FontFamily = _fontUI, FontSize = 11.5, FontWeight = FontWeights.Medium, Foreground = Br(TextMuted), VerticalAlignment = VerticalAlignment.Center };
                row.Children.Add(dot);
                row.Children.Add(lbl);
                steps.Children.Add(row);
                _stepDots.Add(dot);
                _stepLabels.Add(lbl);

                if (i < names.Length - 1)
                {
                    Border line = new Border { Width = 1.5, Height = 12, Background = Br(BorderCol), Margin = new Thickness(3.2, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
                    steps.Children.Add(line);
                    _stepLines.Add(line);
                }
            }
            Grid.SetRow(steps, 2);
            g.Children.Add(steps);

            // Bottom offline badge
            Border offBadge = new Border
            {
                Background = BrA(Emerald, 22),
                BorderBrush = BrA(Emerald, 85),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 5, 10, 5),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            StackPanel obc = new StackPanel { Orientation = Orientation.Horizontal };
            obc.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = Br(Emerald), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
            obc.Children.Add(new TextBlock { Text = "100% Offline Bundle", FontFamily = _fontMono, FontSize = 9.5, FontWeight = FontWeights.SemiBold, Foreground = Br(Emerald), VerticalAlignment = VerticalAlignment.Center });
            offBadge.Child = obc;
            Grid.SetRow(offBadge, 3);
            g.Children.Add(offBadge);

            sb.Child = g;
            return sb;
        }

        private Grid BuildWelcomePage()
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel hdr = new StackPanel();
            hdr.Children.Add(new TextBlock
            {
                Text = "Thermal control,\nrefined.",
                FontFamily = _fontUI,
                FontSize = 27,
                FontWeight = FontWeights.Bold,
                Foreground = Br(TextPrimary),
                LineHeight = 32
            });
            hdr.Children.Add(new TextBlock
            {
                Text = "Install KuroKaze — an offline thermal & fan control HUD built for ASUS laptops with zero internet required.",
                FontFamily = _fontUI,
                FontSize = 12.2,
                Foreground = Br(TextSecondary),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 10, 0, 0)
            });
            Grid.SetRow(hdr, 0);
            g.Children.Add(hdr);

            StackPanel feats = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 8, 0, 8) };
            feats.Children.Add(CreateFeatureRow(Cyan, "Direct ATKACPI Hardware Control", "Reads & writes ASUS EC fan curves directly — no PsExec needed."));
            feats.Children.Add(CreateFeatureRow(Violet, "Interactive Curves & Telemetry", "Real-time CPU temp dial, smooth spline chart & drag curve editor."));
            feats.Children.Add(CreateFeatureRow(Emerald, "Self-Contained Offline Setup", "Zero downloads, zero telemetry — works in Airplane Mode."));
            Grid.SetRow(feats, 1);
            g.Children.Add(feats);

            Grid btns = new Grid();
            btns.Children.Add(new TextBlock
            {
                Text = "Size: ~2.1 MB  ·  Windows x64",
                FontFamily = _fontMono,
                FontSize = 10,
                Foreground = Br(TextMuted),
                VerticalAlignment = VerticalAlignment.Center
            });
            Border nextBtn = CreatePrimaryButton("Get Started  →", Cyan, delegate { ShowPage("License"); });
            nextBtn.HorizontalAlignment = HorizontalAlignment.Right;
            btns.Children.Add(nextBtn);
            Grid.SetRow(btns, 2);
            g.Children.Add(btns);

            return g;
        }

        private Grid BuildLicensePage()
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel hdr = new StackPanel();
            hdr.Children.Add(new TextBlock { Text = "License Agreement", FontFamily = _fontUI, FontSize = 22, FontWeight = FontWeights.Bold, Foreground = Br(TextPrimary) });
            hdr.Children.Add(new TextBlock { Text = "Please review the terms before installing KuroKaze.", FontFamily = _fontUI, FontSize = 11.5, Foreground = Br(TextSecondary), Margin = new Thickness(0, 4, 0, 12) });
            Grid.SetRow(hdr, 0);
            g.Children.Add(hdr);

            Border box = new Border
            {
                Background = Br(BgRecessed),
                BorderBrush = Br(BorderCol),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 12)
            };
            TextBox tb = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = Br(TextSecondary),
                FontFamily = _fontMono,
                FontSize = 9.1,
                Text = "MIT License  —  Copyright (c) 2026 KuroKaze Contributors\r\n\r\n" +
                       "Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the \"Software\"), to deal in the Software without restriction, including the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, subject to including this copyright and permission notice.\r\n\r\n" +
                       "THE SOFTWARE IS PROVIDED \"AS IS\", WITHOUT WARRANTY OF ANY KIND. Direct fan control affects laptop thermals; keep Safety Guard (40-99%) and Turn off control on exit enabled during normal use.\r\n\r\n" +
                       "Third-party fallback binaries (AsusWinIO64.dll by ASUSTeK Computer Inc. and PsExec.exe by Microsoft Sysinternals) remain subject to their respective owners' terms."
            };
            box.Child = tb;
            Grid.SetRow(box, 1);
            g.Children.Add(box);

            Grid acceptRow = new Grid { Margin = new Thickness(2, 0, 2, 14) };
            acceptRow.Children.Add(new TextBlock { Text = "I accept the license terms", FontFamily = _fontUI, FontSize = 12, FontWeight = FontWeights.Medium, Foreground = Br(TextPrimary), VerticalAlignment = VerticalAlignment.Center });
            InstallerToggle accToggle = new InstallerToggle(false) { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            accToggle.Toggled += delegate(object s, bool v)
            {
                _licenseAccepted = v;
                _licenseNextBtn.Opacity = v ? 1.0 : 0.4;
                _licenseNextBtn.IsEnabled = v;
            };
            acceptRow.Children.Add(accToggle);
            Grid.SetRow(acceptRow, 2);
            g.Children.Add(acceptRow);

            Grid btns = new Grid();
            Border backBtn = CreateSecondaryButton("←  Back", delegate { ShowPage("Welcome"); });
            backBtn.HorizontalAlignment = HorizontalAlignment.Left;
            _licenseNextBtn = CreatePrimaryButton("Next  →", Cyan, delegate { if (_licenseAccepted) ShowPage("Options"); });
            _licenseNextBtn.HorizontalAlignment = HorizontalAlignment.Right;
            _licenseNextBtn.Opacity = 0.4;
            _licenseNextBtn.IsEnabled = false;
            btns.Children.Add(backBtn);
            btns.Children.Add(_licenseNextBtn);
            Grid.SetRow(btns, 3);
            g.Children.Add(btns);

            return g;
        }

        private Border CreateFeatureRow(Color dotColor, string title, string sub)
        {
            Border b = new Border
            {
                Background = Br(BgCard),
                BorderBrush = Br(BorderCol),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(13, 10, 13, 10),
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid r = new Grid();
            r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border glowDot = new Border
            {
                Width = 9, Height = 9, CornerRadius = new CornerRadius(4.5),
                Background = Br(dotColor), VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            Grid.SetColumn(glowDot, 0);
            r.Children.Add(glowDot);

            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = title, FontFamily = _fontUI, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Br(TextPrimary) });
            sp.Children.Add(new TextBlock { Text = sub, FontFamily = _fontUI, FontSize = 10.5, Foreground = Br(TextMuted), Margin = new Thickness(0, 1, 0, 0) });
            Grid.SetColumn(sp, 1);
            r.Children.Add(sp);
            b.Child = r;
            return b;
        }

        private Grid BuildOptionsPage()
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel hdr = new StackPanel();
            hdr.Children.Add(new TextBlock { Text = "Install Options", FontFamily = _fontUI, FontSize = 22, FontWeight = FontWeights.Bold, Foreground = Br(TextPrimary) });
            hdr.Children.Add(new TextBlock { Text = "Choose where to place KuroKaze and which shortcuts to add.", FontFamily = _fontUI, FontSize = 11.5, Foreground = Br(TextSecondary), Margin = new Thickness(0, 4, 0, 14) });
            Grid.SetRow(hdr, 0);
            g.Children.Add(hdr);

            StackPanel body = new StackPanel();
            body.Children.Add(new TextBlock { Text = "DESTINATION FOLDER", FontFamily = _fontUI, FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Br(TextMuted), Margin = new Thickness(0, 0, 0, 6) });

            Grid pathRow = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border pathWrap = new Border { Background = Br(BgRecessed), BorderBrush = Br(BorderStrong), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 6, 10, 6) };
            _pathBox = new TextBox
            {
                Text = _options.InstallDir,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = Br(TextPrimary),
                CaretBrush = Br(Cyan),
                FontFamily = _fontMono,
                FontSize = 11,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            pathWrap.Child = _pathBox;
            Grid.SetColumn(pathWrap, 0);
            pathRow.Children.Add(pathWrap);

            Border browseBtn = CreateSecondaryButton("Browse...", delegate
            {
                Forms.FolderBrowserDialog dlg = new Forms.FolderBrowserDialog();
                dlg.Description = "Choose install folder for Asus Fan Control";
                dlg.SelectedPath = _pathBox.Text;
                if (dlg.ShowDialog() == Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
                {
                    string picked = dlg.SelectedPath;
                    if (!picked.EndsWith("AsusFanControl", StringComparison.OrdinalIgnoreCase))
                        picked = System.IO.Path.Combine(picked, "AsusFanControl");
                    _pathBox.Text = picked;
                }
            });
            Grid.SetColumn(browseBtn, 2);
            pathRow.Children.Add(browseBtn);
            body.Children.Add(pathRow);

            _diskSpaceText = new TextBlock
            {
                Text = "Space required: 2.2 MB  ·  Available: " + InstallerEngine.GetAvailableDiskSpaceLabel(_options.InstallDir),
                FontFamily = _fontMono,
                FontSize = 9.5,
                Foreground = Br(TextMuted),
                Margin = new Thickness(2, -8, 0, 12)
            };
            body.Children.Add(_diskSpaceText);

            _pathBox.TextChanged += delegate
            {
                if (_diskSpaceText != null)
                    _diskSpaceText.Text = "Space required: 2.2 MB  ·  Available: " + InstallerEngine.GetAvailableDiskSpaceLabel(_pathBox.Text);
            };

            Border optsCard = new Border { Background = Br(BgCard), BorderBrush = Br(BorderCol), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 4, 14, 4) };
            StackPanel ol = new StackPanel();
            ol.Children.Add(CreateOptionToggle("Create Desktop shortcut", _options.CreateDesktopShortcut, delegate(bool v) { _options.CreateDesktopShortcut = v; }));
            ol.Children.Add(new Border { Height = 1, Background = Br(BorderCol) });
            ol.Children.Add(CreateOptionToggle("Create Start Menu shortcuts", _options.CreateStartMenuShortcut, delegate(bool v) { _options.CreateStartMenuShortcut = v; }));
            ol.Children.Add(new Border { Height = 1, Background = Br(BorderCol) });
            ol.Children.Add(CreateOptionToggle("Launch at Windows startup", _options.RunAtStartup, delegate(bool v) { _options.RunAtStartup = v; }));
            ol.Children.Add(new Border { Height = 1, Background = Br(BorderCol) });
            ol.Children.Add(CreateOptionToggle("Add Uninstall entry in Windows", _options.RegisterUninstall, delegate(bool v) { _options.RegisterUninstall = v; }));
            optsCard.Child = ol;
            body.Children.Add(optsCard);

            Grid.SetRow(body, 1);
            g.Children.Add(body);

            Grid btns = new Grid();
            Border backBtn = CreateSecondaryButton("←  Back", delegate { ShowPage("License"); });
            backBtn.HorizontalAlignment = HorizontalAlignment.Left;
            Border instBtn = CreatePrimaryButton("Install Now", Cyan, delegate { OnInstallClicked(); });
            instBtn.HorizontalAlignment = HorizontalAlignment.Right;
            btns.Children.Add(backBtn);
            btns.Children.Add(instBtn);
            Grid.SetRow(btns, 2);
            g.Children.Add(btns);

            return g;
        }

        private UIElement CreateOptionToggle(string text, bool initial, Action<bool> onChange)
        {
            Grid r = new Grid { Height = 40 };
            r.Children.Add(new TextBlock { Text = text, FontFamily = _fontUI, FontSize = 12, FontWeight = FontWeights.Medium, Foreground = Br(TextPrimary), VerticalAlignment = VerticalAlignment.Center });
            InstallerToggle t = new InstallerToggle(initial) { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            t.Toggled += delegate(object s, bool v) { onChange(v); };
            r.Children.Add(t);
            return r;
        }

        private Grid BuildProgressPage()
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _progressTitle = new TextBlock { Text = "Installing KuroKaze...", FontFamily = _fontUI, FontSize = 22, FontWeight = FontWeights.Bold, Foreground = Br(TextPrimary) };
            sp.Children.Add(_progressTitle);

            Grid pctRow = new Grid { Margin = new Thickness(0, 24, 0, 8) };
            pctRow.Children.Add(new TextBlock { Text = "PROGRESS", FontFamily = _fontUI, FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Br(TextMuted), VerticalAlignment = VerticalAlignment.Center });
            _progressPct = new TextBlock { Text = "0%", FontFamily = _fontMono, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Br(Cyan), HorizontalAlignment = HorizontalAlignment.Right };
            pctRow.Children.Add(_progressPct);
            sp.Children.Add(pctRow);

            Border track = new Border { Height = 10, CornerRadius = new CornerRadius(5), Background = Br(BgRecessed), BorderBrush = Br(BorderCol), BorderThickness = new Thickness(1) };
            _progressFill = new Border
            {
                Height = 8,
                CornerRadius = new CornerRadius(4),
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 0,
                Background = new LinearGradientBrush(Cyan, FromHex("#22D3EE"), new Point(0, 0), new Point(1, 0))
            };
            track.Child = _progressFill;
            sp.Children.Add(track);

            Border statusCard = new Border { Background = Br(BgCard), BorderBrush = Br(BorderCol), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 14, 0, 10) };
            _progressStatus = new TextBlock { Text = "Preparing offline bundle...", FontFamily = _fontMono, FontSize = 10.5, Foreground = Br(Cyan), TextTrimming = TextTrimming.CharacterEllipsis };
            statusCard.Child = _progressStatus;
            sp.Children.Add(statusCard);

            Border logWrap = new Border { Background = Br(BgRecessed), BorderBrush = Br(BorderCol), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 8, 10, 8), Height = 132 };
            _installLogBox = new TextBox
            {
                IsReadOnly = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = Br(TextMuted),
                FontFamily = _fontMono,
                FontSize = 9.5,
                Text = ""
            };
            logWrap.Child = _installLogBox;
            sp.Children.Add(logWrap);

            g.Children.Add(sp);
            return g;
        }

        private Grid BuildCompletePage()
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };

            Border checkBadge = new Border
            {
                Width = 54, Height = 54, CornerRadius = new CornerRadius(27),
                Background = BrA(Emerald, 32), BorderBrush = BrA(Emerald, 170), BorderThickness = new Thickness(2),
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 18)
            };
            checkBadge.Child = new TextBlock { Text = "✓", FontFamily = _fontUI, FontSize = 26, FontWeight = FontWeights.Bold, Foreground = Br(Emerald), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -2, 0, 0) };
            sp.Children.Add(checkBadge);

            _completeHeadline = new TextBlock { Text = "You're all set.", FontFamily = _fontUI, FontSize = 26, FontWeight = FontWeights.Bold, Foreground = Br(TextPrimary) };
            sp.Children.Add(_completeHeadline);
            _completeSub = new TextBlock { Text = "KuroKaze has been installed offline and unblocked for smooth local execution.", FontFamily = _fontUI, FontSize = 12, Foreground = Br(TextSecondary), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 18) };
            sp.Children.Add(_completeSub);

            Border sumCard = new Border { Background = Br(BgCard), BorderBrush = Br(BorderCol), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 12, 14, 12) };
            StackPanel sc = new StackPanel();
            _summaryPathText = new TextBlock { Text = _options.InstallDir, FontFamily = _fontMono, FontSize = 10.5, Foreground = Br(TextPrimary), TextTrimming = TextTrimming.CharacterEllipsis };
            _summaryShortcutsText = new TextBlock { Text = "Shortcuts ready  ·  100% offline", FontFamily = _fontUI, FontSize = 10.5, Foreground = Br(TextMuted), Margin = new Thickness(0, 4, 0, 0) };
            sc.Children.Add(_summaryPathText);
            sc.Children.Add(_summaryShortcutsText);
            sumCard.Child = sc;
            sp.Children.Add(sumCard);

            Grid launchRow = new Grid { Margin = new Thickness(2, 16, 2, 0) };
            launchRow.Children.Add(new TextBlock { Text = "Launch KuroKaze now", FontFamily = _fontUI, FontSize = 12, FontWeight = FontWeights.Medium, Foreground = Br(TextPrimary), VerticalAlignment = VerticalAlignment.Center });
            _launchToggle = new InstallerToggle(true) { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            _launchToggle.Toggled += delegate(object s, bool v) { _launchAfterFinish = v; };
            launchRow.Children.Add(_launchToggle);
            sp.Children.Add(launchRow);

            Grid.SetRow(sp, 0);
            g.Children.Add(sp);

            Border finBtn = CreatePrimaryButton("Finish", Emerald, delegate
            {
                if (!_isUninstallComplete && _launchAfterFinish)
                {
                    InstallerEngine.LaunchInstalledApp(_options.InstallDir);
                }
                Close();
            });
            finBtn.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetRow(finBtn, 1);
            g.Children.Add(finBtn);

            return g;
        }

        private Grid BuildUninstallPage()
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = "Uninstall\nKuroKaze?", FontFamily = _fontUI, FontSize = 25, FontWeight = FontWeights.Bold, Foreground = Br(TextPrimary), LineHeight = 30 });
            sp.Children.Add(new TextBlock { Text = "This removes the app binaries, shortcuts, and Windows uninstall entry cleanly.", FontFamily = _fontUI, FontSize = 12, Foreground = Br(TextSecondary), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 18) });

            Border pathCard = new Border { Background = Br(BgCard), BorderBrush = Br(BorderCol), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 12, 14, 12) };
            StackPanel pc = new StackPanel();
            pc.Children.Add(new TextBlock { Text = "INSTALL LOCATION", FontFamily = _fontUI, FontSize = 9, FontWeight = FontWeights.Bold, Foreground = Br(TextMuted) });
            pc.Children.Add(new TextBlock { Text = _options.InstallDir, FontFamily = _fontMono, FontSize = 10.5, Foreground = Br(TextPrimary), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 4, 0, 0) });
            pathCard.Child = pc;
            sp.Children.Add(pathCard);

            Grid delRow = new Grid { Margin = new Thickness(2, 16, 2, 0) };
            delRow.Children.Add(new TextBlock { Text = "Also remove saved settings.json", FontFamily = _fontUI, FontSize = 12, Foreground = Br(TextPrimary), VerticalAlignment = VerticalAlignment.Center });
            InstallerToggle dt = new InstallerToggle(false) { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            dt.Toggled += delegate(object s, bool v) { _options.DeleteSettingsOnUninstall = v; };
            delRow.Children.Add(dt);
            sp.Children.Add(delRow);

            Grid.SetRow(sp, 0);
            g.Children.Add(sp);

            Grid btns = new Grid();
            Border cancelBtn = CreateSecondaryButton("Cancel", delegate { Close(); });
            cancelBtn.HorizontalAlignment = HorizontalAlignment.Left;
            Border remBtn = CreatePrimaryButton("Uninstall", Coral, delegate { OnUninstallClicked(); });
            remBtn.HorizontalAlignment = HorizontalAlignment.Right;
            btns.Children.Add(cancelBtn);
            btns.Children.Add(remBtn);
            Grid.SetRow(btns, 1);
            g.Children.Add(btns);

            return g;
        }

        private Border CreatePrimaryButton(string text, Color accent, Action onClick)
        {
            Border b = new Border
            {
                Background = Br(accent),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(22, 10, 22, 10),
                Cursor = Cursors.Hand
            };
            b.Child = new TextBlock
            {
                Text = text,
                FontFamily = _fontUI,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = Br(accent == Coral ? Colors.White : BgWindow)
            };
            b.MouseEnter += delegate { b.Opacity = 0.88; };
            b.MouseLeave += delegate { b.Opacity = 1.0; };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; onClick(); };
            return b;
        }

        private Border CreateSecondaryButton(string text, Action onClick)
        {
            Border b = new Border
            {
                Background = Br(BgCard),
                BorderBrush = Br(BorderStrong),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(16, 9, 16, 9),
                Cursor = Cursors.Hand
            };
            TextBlock tb = new TextBlock { Text = text, FontFamily = _fontUI, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Br(TextSecondary) };
            b.Child = tb;
            b.MouseEnter += delegate { b.Background = Br(FromHex("#182032")); tb.Foreground = Br(TextPrimary); };
            b.MouseLeave += delegate { b.Background = Br(BgCard); tb.Foreground = Br(TextSecondary); };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; onClick(); };
            return b;
        }

        private Border CreateWinBtn(string glyph, bool isClose, Action onClick)
        {
            Border b = new Border { Width = 28, Height = 24, CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(2, 0, 0, 0) };
            TextBlock tb = new TextBlock { Text = glyph, FontFamily = _fontUI, FontSize = isClose ? 15 : 12, Foreground = Br(TextMuted), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, isClose ? -2 : 0, 0, 0) };
            b.Child = tb;
            b.MouseEnter += delegate { b.Background = isClose ? BrA(Coral, 200) : Br(BgCard); tb.Foreground = Brushes.White; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; tb.Foreground = Br(TextMuted); };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; onClick(); };
            return b;
        }

        public void ShowPage(string name)
        {
            _pageWelcome.Visibility = name == "Welcome" ? Visibility.Visible : Visibility.Collapsed;
            _pageLicense.Visibility = name == "License" ? Visibility.Visible : Visibility.Collapsed;
            _pageOptions.Visibility = name == "Options" ? Visibility.Visible : Visibility.Collapsed;
            _pageProgress.Visibility = name == "Installing" ? Visibility.Visible : Visibility.Collapsed;
            _pageComplete.Visibility = name == "Complete" ? Visibility.Visible : Visibility.Collapsed;
            _pageUninstall.Visibility = name == "Uninstall" ? Visibility.Visible : Visibility.Collapsed;

            int activeIdx = 0;
            if (_uninstallMode)
            {
                activeIdx = name == "Uninstall" ? 0 : (name == "Installing" ? 1 : 2);
            }
            else
            {
                if (name == "Welcome") activeIdx = 0;
                else if (name == "License") activeIdx = 1;
                else if (name == "Options") activeIdx = 2;
                else if (name == "Installing") activeIdx = 3;
                else if (name == "Complete") activeIdx = 4;
            }

            if (_turbine != null)
            {
                _turbine.SpeedDegPerSec = name == "Installing" ? 210.0 : 38.0;
                if (name == "Complete") _turbine.Accent = Emerald;
                else if (_uninstallMode) _turbine.Accent = Coral;
                else _turbine.Accent = Cyan;
            }

            Color activeCol = _uninstallMode ? (name == "Complete" ? Emerald : Coral) : (name == "Complete" ? Emerald : Cyan);
            for (int i = 0; i < _stepDots.Count; i++)
            {
                if (i < activeIdx)
                {
                    _stepDots[i].Fill = Br(Emerald);
                    _stepLabels[i].Foreground = Br(TextSecondary);
                }
                else if (i == activeIdx)
                {
                    _stepDots[i].Fill = Br(activeCol);
                    _stepLabels[i].Foreground = Br(TextPrimary);
                }
                else
                {
                    _stepDots[i].Fill = Br(BorderStrong);
                    _stepLabels[i].Foreground = Br(TextMuted);
                }
                if (i < _stepLines.Count)
                {
                    _stepLines[i].Background = i < activeIdx ? BrA(Emerald, 140) : Br(BorderCol);
                }
            }
        }

        private void SetProgressUI(int pct, string status)
        {
            _progressPct.Text = pct + "%";
            _progressStatus.Text = status;
            double maxW = 378.0;
            _progressFill.Width = Math.Max(0, Math.Min(maxW, maxW * (pct / 100.0)));
            if (_installLogBox != null && !string.IsNullOrEmpty(status))
            {
                _installLogBox.AppendText("✓  " + status + "\r\n");
                _installLogBox.ScrollToEnd();
            }
        }

        private void OnInstallClicked()
        {
            _options.InstallDir = _pathBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(_options.InstallDir)) return;

            if (InstallerEngine.NeedsElevationForPath(_options.InstallDir, _options.RegisterUninstall))
            {
                if (InstallerEngine.RelaunchElevated(InstallerEngine.BuildArgs(_options)))
                {
                    Close();
                }
                return;
            }

            StartInstallWorker();
        }

        private void OnUninstallClicked()
        {
            if (InstallerEngine.NeedsElevationForPath(_options.InstallDir, true))
            {
                string extra = _options.DeleteSettingsOnUninstall ? " --delete-settings" : "";
                if (InstallerEngine.RelaunchElevated("--uninstall --auto-uninstall --dir=\"" + _options.InstallDir.TrimEnd('\\') + "\"" + extra))
                {
                    Close();
                }
                return;
            }
            StartUninstallWorker();
        }

        private void StartInstallWorker()
        {
            _progressTitle.Text = "Installing KuroKaze...";
            ShowPage("Installing");
            SetProgressUI(2, "Starting offline installation...");

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    InstallerEngine.PerformInstall(_options, delegate(int pct, string msg)
                    {
                        Dispatcher.Invoke(new Action(delegate { SetProgressUI(pct, msg); }));
                        Thread.Sleep(95);
                    });

                    Dispatcher.Invoke(new Action(delegate
                    {
                        _isUninstallComplete = false;
                        _summaryPathText.Text = _options.InstallDir;
                        List<string> sc = new List<string>();
                        if (_options.CreateDesktopShortcut) sc.Add("Desktop shortcut");
                        if (_options.CreateStartMenuShortcut) sc.Add("Start Menu");
                        if (_options.RunAtStartup) sc.Add("Startup");
                        _summaryShortcutsText.Text = sc.Count > 0 ? string.Join("  ·  ", sc) + "  ·  100% offline" : "Installed  ·  100% offline";
                        ShowPage("Complete");
                    }));
                }
                catch (Exception ex)
                {
                    Dispatcher.Invoke(new Action(delegate
                    {
                        MessageBox.Show("Installation failed:\n\n" + ex.Message, "Asus Fan Control Setup", MessageBoxButton.OK, MessageBoxImage.Error);
                        ShowPage("Options");
                    }));
                }
            });
        }

        private void StartUninstallWorker()
        {
            _progressTitle.Text = "Removing KuroKaze...";
            ShowPage("Installing");
            SetProgressUI(5, "Starting uninstall...");

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    InstallerEngine.PerformUninstall(_options.InstallDir, _options.DeleteSettingsOnUninstall, delegate(int pct, string msg)
                    {
                        Dispatcher.Invoke(new Action(delegate { SetProgressUI(pct, msg); }));
                        Thread.Sleep(90);
                    });
                    Dispatcher.Invoke(new Action(delegate
                    {
                        _isUninstallComplete = true;
                        _completeHeadline.Text = "Removed cleanly.";
                        _completeSub.Text = "KuroKaze has been uninstalled from your computer.";
                        _summaryPathText.Text = _options.InstallDir;
                        _summaryShortcutsText.Text = "Shortcuts & uninstall entry removed";
                        _launchToggle.Visibility = Visibility.Collapsed;
                        ShowPage("Complete");
                    }));
                }
                catch (Exception ex)
                {
                    Dispatcher.Invoke(new Action(delegate
                    {
                        MessageBox.Show("Uninstall failed:\n\n" + ex.Message, "Asus Fan Control Uninstaller", MessageBoxButton.OK, MessageBoxImage.Error);
                        Close();
                    }));
                }
            });
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            // Static installer sidebar (zero continuous animation timer running)
            if (_autoStartInstall)
            {
                if (_uninstallMode) StartUninstallWorker();
                else StartInstallWorker();
            }
        }

        public void RenderAllPagesToPng(string outDir)
        {
            Directory.CreateDirectory(outDir);
            Effect orig = _frame.Effect;
            _frame.Effect = null;

            string[] pages = new string[] { "Welcome", "License", "Options", "Installing", "Complete" };
            string[] files = new string[] { "setup_welcome.png", "setup_license.png", "setup_options.png", "setup_installing.png", "setup_complete.png" };
            _installLogBox.Text = "";
            SetProgressUI(18, "Extracting AsusFanControl.exe...");
            SetProgressUI(34, "Extracting AsusFanControlGUI.exe...");
            SetProgressUI(56, "Extracting AsusWinIO64.dll...");
            SetProgressUI(74, "Configuring offline runtime settings...");

            for (int i = 0; i < pages.Length; i++)
            {
                ShowPage(pages[i]);
                Size sz = new Size(680, 456);
                _frame.Width = sz.Width;
                _frame.Height = sz.Height;
                _frame.Measure(sz);
                _frame.Arrange(new Rect(new Point(0, 0), sz));
                _frame.UpdateLayout();

                RenderTargetBitmap rtb = new RenderTargetBitmap((int)sz.Width, (int)sz.Height, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(_frame);
                PngBitmapEncoder enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                using (FileStream fs = File.Create(System.IO.Path.Combine(outDir, files[i])))
                {
                    enc.Save(fs);
                }
            }

            _frame.Effect = orig;
        }
    }
}
