using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using AsusFanControl;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace AsusFanControlGUI
{
    public class FanCardRefs
    {
        public int Index;
        public Border Root;
        public Border TopAccent;
        public TurbineFanGauge Gauge;
        public TextBlock RpmText;
        public TextBlock DutyBadge;
        public Border DutyBadgeBg;
        public TextBlock PwmSubText;
        public TextBlock AcousticText;
        public SleekSlider Slider;
    }

    public class MainWindow : Window
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct DWM_MARGINS { public int Left, Right, Top, Bottom; }

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref DWM_MARGINS margins);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

        private static void TrimProcessMemory()
        {
            // Run asynchronously on ThreadPool with NO WaitForPendingFinalizers stall on UI thread!
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    GC.Collect(2, GCCollectionMode.Optimized);
                    SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, new IntPtr(-1), new IntPtr(-1));
                }
                catch { }
            });
        }

        private readonly AsusControl _control;
        private readonly AppSettings _settings;
        private readonly bool _demoMode;
        private readonly int _fanCount;

        private readonly object _hwWriteLock = new object();
        private bool _pollInFlight = false;
        private readonly List<TelemetrySample> _history = new List<TelemetrySample>();
        private readonly List<FanCardRefs> _fanCards = new List<FanCardRefs>();
        private int[] _lastAppliedDuty;
        private double _currentTemp = 48.0;
        private int[] _currentRpms;
        private double _tempMin = double.MaxValue;
        private double _tempMax = 0.0;
        private double _tempSum = 0.0;
        private int _tempCount = 0;
        private double _lastCurveTemp = -999;
        private double _demoPhase = 0.0;
        private int _winIoKeepAliveTicks = 0;

        private DispatcherTimer _pollTimer;
        private readonly Stopwatch _animClock = new Stopwatch();
        private double _lastFrameSec = 0.0;
        private bool _renderingHooked = false;
        private Forms.NotifyIcon _trayIcon;
        private bool _forceExit = false;

        // UI navigation
        private string _activeTab = "Overview";
        private readonly Dictionary<string, Border> _tabButtons = new Dictionary<string, Border>();
        private readonly Dictionary<string, TextBlock> _tabLabels = new Dictionary<string, TextBlock>();
        private Grid _viewOverview;
        private Grid _viewCurve;
        private Grid _viewSettings;

        // Overview refs
        private TempHeroDial _tempDial;
        private TextBlock _statMinText;
        private TextBlock _statAvgText;
        private TextBlock _statPeakText;
        private TextBlock _extraSensorText;
        private SparklineChart _sparkline;
        private readonly Dictionary<string, Border> _modeBtns = new Dictionary<string, Border>();
        private readonly Dictionary<string, TextBlock> _modeLabels = new Dictionary<string, TextBlock>();
        private readonly List<KeyValuePair<int, Border>> _presetBtns = new List<KeyValuePair<int, Border>>();
        private readonly List<KeyValuePair<int, TextBlock>> _presetLabels = new List<KeyValuePair<int, TextBlock>>();
        private TextBlock _turboPresetLabel;
        private ToggleSwitch _syncToggle;
        private Grid _fanCardsGrid;

        // Footer & header refs
        private ToggleSwitch _masterToggle;
        private TextBlock _footerStatusText;
        private TextBlock _guardBadgeText;
        private Border _guardBadgeBorder;
        private Border _demoBanner;
        private TextBlock _liveBadgeText;

        // Curve refs
        private FanCurveEditor _curveEditor;
        private Border _activateCurveBtn;
        private TextBlock _activateCurveText;
        private readonly Dictionary<int, Border> _hystBtns = new Dictionary<int, Border>();

        // Settings refs
        private ToggleSwitch _swTurnOffExit;
        private ToggleSwitch _swForbidUnsafe;
        private ToggleSwitch _swAutoRefresh;
        private ToggleSwitch _swMinToTray;
        private readonly Dictionary<int, Border> _intervalBtns = new Dictionary<int, Border>();

        // Main root border (for offscreen rendering checks)
        private Border _windowFrame;
        private AkatsukiBackdrop _backdrop;
        private SharinganAwakeningOverlay _introOverlay;
        private ItachiShowcase _itachiPanel;
        private readonly Dictionary<string, Border> _tabAccentBars = new Dictionary<string, Border>();

        public MainWindow() : this(false) { }

        public MainWindow(bool forceWinIo)
        {
            _control = new AsusControl(forceWinIo);
            _settings = AppSettings.Load();
            _demoMode = !_control.IsAvailable;

            int detected = _control.IsAvailable ? _control.HealthyTable_FanCounts() : 0;
            _fanCount = detected > 0 ? Math.Min(detected, 4) : 2;
            _currentRpms = new int[_fanCount];
            _lastAppliedDuty = new int[_fanCount];
            for (int i = 0; i < _fanCount; i++) _lastAppliedDuty[i] = -1;

            EnsurePerFanList();

            // Window setup: opaque DirectX Tier-2 GPU-accelerated frame (NO AllowsTransparency / NO software blur!)
            // Native rounded corners & drop shadow are applied via DWM in OnSourceInitialized.
            Title = "KuroKaze — Thermal Control";
            Width = 1088;
            Height = 658;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = false;
            Background = Theme.BgWindow;
            ResizeMode = ResizeMode.NoResize;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            TryLoadWindowIcon();
            BuildShell();
            SetupTrayIcon();

            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
            Closing += OnWindowClosing;
            Loaded += OnWindowLoaded;
            StateChanged += delegate
            {
                if (WindowState == WindowState.Minimized) { SetFanSpinActive(false); TrimProcessMemory(); }
                else if (IsVisible) { SetFanSpinActive(_activeTab == "Overview"); }
            };
            IsVisibleChanged += delegate
            {
                if (IsVisible && WindowState != WindowState.Minimized) { SetFanSpinActive(_activeTab == "Overview"); }
                else if (!IsVisible) { SetFanSpinActive(false); TrimProcessMemory(); }
            };
        }

        private void EnsurePerFanList()
        {
            while (_settings.PerFanSpeeds.Count < _fanCount)
            {
                _settings.PerFanSpeeds.Add(_settings.ClampDuty(_settings.FanSpeed));
            }
        }

        private void TryLoadWindowIcon()
        {
            try
            {
                string icoPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "app.ico");
                if (File.Exists(icoPath))
                {
                    Icon = BitmapFrame.Create(new Uri(icoPath, UriKind.Absolute));
                }
            }
            catch { }
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;

                // Native Windows 11 rounded corners (DWMWCP_ROUND = 2) + crimson border (#5C2030 -> BGR 0x0030205C)
                int cornerPref = 2;
                DwmSetWindowAttribute(hwnd, 33, ref cornerPref, sizeof(int));
                int borderColor = 0x0030205C;
                DwmSetWindowAttribute(hwnd, 34, ref borderColor, sizeof(int));

                // 1px glass extension enables native hardware DWM drop shadow with zero CPU blur cost
                DWM_MARGINS m = new DWM_MARGINS { Left = 0, Right = 0, Top = 0, Bottom = 1 };
                DwmExtendFrameIntoClientArea(hwnd, ref m);
            }
            catch { }
        }

        private void BuildShell()
        {
            Grid outer = new Grid();

            _windowFrame = new Border();
            _windowFrame.Background = Theme.BgWindow;
            _windowFrame.CornerRadius = new CornerRadius(0);
            _windowFrame.BorderBrush = Theme.Freeze(new SolidColorBrush(Color.FromArgb(255, 92, 32, 48)));
            _windowFrame.BorderThickness = new Thickness(1);
            _windowFrame.ClipToBounds = true;

            // Main 3-Column Asymmetric Layout:
            // Col 0: Sleek Vertical Icon Rail (74px)
            // Col 1: Main Glass Command HUD (*)
            // Col 2: Full-Character Itachi Glowing-Eye Showcase (340px)
            Grid root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(74) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });

            // Embedded atmospheric blood-moon JPG backdrop (low decode width, disposed stream, no bloated BitmapCache)
            try
            {
                using (System.IO.Stream bs = typeof(MainWindow).Assembly.GetManifestResourceStream("crimson_bg.jpg"))
                {
                    if (bs != null)
                    {
                        BitmapImage bi = new BitmapImage();
                        bi.BeginInit();
                        bi.StreamSource = bs;
                        bi.DecodePixelWidth = 480;
                        bi.CacheOption = BitmapCacheOption.OnLoad;
                        bi.EndInit();
                        bi.Freeze();
                        Image bgImg = new Image { Source = bi, Stretch = Stretch.UniformToFill, Opacity = 0.55, IsHitTestVisible = false };
                        RenderOptions.SetBitmapScalingMode(bgImg, BitmapScalingMode.LowQuality);
                        Grid.SetColumnSpan(bgImg, 3);
                        root.Children.Add(bgImg);
                    }
                }
            }
            catch { }

            // Lightweight static Akatsuki cloud silhouettes (0% idle CPU, no extra surface allocation)
            _backdrop = new AkatsukiBackdrop();
            Grid.SetColumnSpan(_backdrop, 2);
            root.Children.Add(_backdrop);

            // Col 2: Full-Character Showcase with hardware-accelerated 3D parallax & burst
            _itachiPanel = new ItachiShowcase();
            RenderOptions.SetBitmapScalingMode(_itachiPanel, BitmapScalingMode.Linear);
            Grid.SetColumn(_itachiPanel, 2);
            root.Children.Add(_itachiPanel);

            // Col 0: Vertical Navigation Rail
            UIElement rail = BuildVerticalRail();
            Grid.SetColumn(rail, 0);
            root.Children.Add(rail);

            // Col 1: Center Command HUD (Header + Active View + Optional Banner + Footer)
            Grid center = new Grid();
            center.RowDefinitions.Add(new RowDefinition { Height = new GridLength(56) }); // Editorial Header
            center.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Content
            center.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Optional preview banner
            center.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) }); // Footer

            UIElement titleBar = BuildTitleBar();
            Grid.SetRow(titleBar, 0);
            center.Children.Add(titleBar);

            Grid contentHost = new Grid { Margin = new Thickness(18, 4, 14, 12) };
            Grid.SetRow(contentHost, 1);

            _viewOverview = BuildOverviewTab();
            _viewCurve = BuildCurveTab();
            _viewSettings = BuildSettingsTab();
            contentHost.Children.Add(_viewOverview);
            contentHost.Children.Add(_viewCurve);
            contentHost.Children.Add(_viewSettings);
            center.Children.Add(contentHost);

            _demoBanner = BuildDemoBanner();
            _demoBanner.Visibility = (_demoMode || (_control.BackendName == "ATKACPI" && _control.ArmouryCrateDetected))
                ? Visibility.Visible
                : Visibility.Collapsed;
            Grid.SetRow(_demoBanner, 2);
            center.Children.Add(_demoBanner);

            UIElement footer = BuildFooter();
            Grid.SetRow(footer, 3);
            center.Children.Add(footer);

            Grid.SetColumn(center, 1);
            root.Children.Add(center);

            // Floating window controls anchored top-right over the dark crow void
            StackPanel winBtns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 12, 14, 0)
            };
            winBtns.Children.Add(CreateIconButton("↻", "Refresh stats now", false, delegate { PollTelemetryOnce(false); }));
            winBtns.Children.Add(CreateIconButton("—", "Minimize window", false, delegate { WindowState = WindowState.Minimized; }));
            winBtns.Children.Add(CreateIconButton("×", "Close", true, delegate { Close(); }));
            Grid.SetColumn(winBtns, 2);
            Panel.SetZIndex(winBtns, 50);
            root.Children.Add(winBtns);

            // Drag handle across top strip of character panel too
            Border dragTop = new Border { Height = 44, VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent };
            dragTop.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } }
            };
            Grid.SetColumn(dragTop, 2);
            Panel.SetZIndex(dragTop, 40);
            root.Children.Add(dragTop);

            // Sharingan Awakening opening splash overlay (~1.9s, click to skip, released after completion)
            _introOverlay = new SharinganAwakeningOverlay();
            _introOverlay.Finished += delegate
            {
                if (_introOverlay != null)
                {
                    root.Children.Remove(_introOverlay);
                    _introOverlay = null;
                    TrimProcessMemory();
                }
            };
            Grid.SetColumnSpan(_introOverlay, 3);
            Panel.SetZIndex(_introOverlay, 99);
            root.Children.Add(_introOverlay);

            _windowFrame.Child = root;
            outer.Children.Add(_windowFrame);
            Content = outer;

            // Smooth interactive 3D parallax tilt on mouse hover over the character showcase (zero idle CPU)
            root.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (_itachiPanel == null || _introOverlay != null) return;
                Point pt = e.GetPosition(_itachiPanel);
                double pw = _itachiPanel.ActualWidth;
                double ph = _itachiPanel.ActualHeight;
                if (pw > 10 && ph > 10 && pt.X >= 0 && pt.X <= pw && pt.Y >= 0 && pt.Y <= ph)
                {
                    double nx = (pt.X / pw) * 2.0 - 1.0;
                    double ny = (pt.Y / ph) * 2.0 - 1.0;
                    if (_itachiPanel.SetHoverTarget(true, nx, ny)) EnsureRenderLoop();
                }
                else
                {
                    if (_itachiPanel.SetHoverTarget(false, 0.0, 0.0)) EnsureRenderLoop();
                }
            };
            root.MouseLeave += delegate
            {
                if (_itachiPanel != null && _itachiPanel.SetHoverTarget(false, 0.0, 0.0)) EnsureRenderLoop();
            };

            SwitchTab("Overview");
            RefreshModeVisuals();
            RefreshPresetVisuals();
            SyncMasterControlsUI();
        }

        private UIElement BuildVerticalRail()
        {
            Border rail = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(215, 11, 6, 10)),
                BorderBrush = Theme.Border,
                BorderThickness = new Thickness(0, 0, 1, 0)
            };
            rail.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } }
            };

            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(76) }); // Logo
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Nav
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(60) }); // Bottom status

            // Sharingan crest emblem
            Image logoImg = new Image { Width = 38, Height = 38, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            RenderOptions.SetBitmapScalingMode(logoImg, BitmapScalingMode.HighQuality);
            try
            {
                string pngPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "icon_256.png");
                if (File.Exists(pngPath))
                {
                    using (FileStream fs = File.OpenRead(pngPath))
                    {
                        BitmapImage bi = new BitmapImage();
                        bi.BeginInit();
                        bi.StreamSource = fs;
                        bi.DecodePixelWidth = 64;
                        bi.CacheOption = BitmapCacheOption.OnLoad;
                        bi.EndInit();
                        bi.Freeze();
                        logoImg.Source = bi;
                    }
                }
            }
            catch { }
            Grid.SetRow(logoImg, 0);
            g.Children.Add(logoImg);

            // Vertical nav pills
            StackPanel nav = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            string[] keys = new string[] { "Overview", "Fan Curve", "Settings" };
            string[] glyphs = new string[] { "◉", "∿", "⚙" };
            string[] shortNames = new string[] { "HUB", "CURVE", "SYS" };
            for (int i = 0; i < keys.Length; i++)
            {
                string tabKey = keys[i];
                Border item = new Border
                {
                    Height = 62,
                    Margin = new Thickness(6, 4, 6, 4),
                    CornerRadius = new CornerRadius(10, 3, 10, 3),
                    Cursor = Cursors.Hand,
                    BorderThickness = new Thickness(1),
                    Background = Brushes.Transparent,
                    BorderBrush = Brushes.Transparent
                };

                Grid ig = new Grid();
                Border accentBar = new Border
                {
                    Width = 3,
                    Height = 26,
                    CornerRadius = new CornerRadius(2),
                    Background = Theme.Cyan,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(-1, 0, 0, 0),
                    Visibility = Visibility.Collapsed
                };
                ig.Children.Add(accentBar);

                StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                sp.Children.Add(new TextBlock
                {
                    Text = glyphs[i],
                    FontFamily = Theme.FontUI,
                    FontSize = 18,
                    Foreground = Theme.TextSecondary,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                TextBlock lbl = new TextBlock
                {
                    Text = shortNames[i],
                    FontFamily = Theme.FontMono,
                    FontSize = 9,
                    FontWeight = FontWeights.Bold,
                    Foreground = Theme.TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 3, 0, 0)
                };
                sp.Children.Add(lbl);
                ig.Children.Add(sp);
                item.Child = ig;

                item.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    SwitchTab(tabKey);
                };

                _tabButtons[tabKey] = item;
                _tabLabels[tabKey] = lbl;
                _tabAccentBars[tabKey] = accentBar;
                nav.Children.Add(item);
            }
            Grid.SetRow(nav, 1);
            g.Children.Add(nav);

            // Bottom live backend beacon
            Color sc = _demoMode ? Theme.AmberColor : Theme.CyanColor;
            StackPanel bot = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            bot.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = new SolidColorBrush(sc), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) });
            bot.Children.Add(new TextBlock
            {
                Text = _demoMode ? "DEMO" : "LIVE",
                FontFamily = Theme.FontMono,
                FontSize = 8.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(sc),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            Grid.SetRow(bot, 2);
            g.Children.Add(bot);

            rail.Child = g;
            return rail;
        }

        private UIElement BuildTitleBar()
        {
            Grid bar = new Grid { Background = Brushes.Transparent, Margin = new Thickness(20, 6, 14, 0) };
            bar.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(new TextBlock
            {
                Text = "KUROKAZE",
                FontFamily = Theme.FontUI,
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            });
            left.Children.Add(new TextBlock
            {
                Text = "//  BLACK WIND THERMAL",
                FontFamily = Theme.FontMono,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 3, 12, 0)
            });

            Color sc = _demoMode ? Theme.AmberColor : Theme.EmeraldColor;
            Border pill = new Border
            {
                Background = Theme.BrushAlpha(sc, 28),
                BorderBrush = Theme.BrushAlpha(sc, 110),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8, 2, 8, 2),
                Padding = new Thickness(9, 2, 9, 2),
                VerticalAlignment = VerticalAlignment.Center
            };
            StackPanel pc = new StackPanel { Orientation = Orientation.Horizontal };
            pc.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = new SolidColorBrush(sc), Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center });
            _liveBadgeText = new TextBlock
            {
                Text = _demoMode ? "PREVIEW" : ("LIVE · " + _control.BackendName),
                FontFamily = Theme.FontMono,
                FontSize = 9.2,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(sc),
                VerticalAlignment = VerticalAlignment.Center
            };
            pc.Children.Add(_liveBadgeText);
            pill.Child = pc;
            left.Children.Add(pill);
            bar.Children.Add(left);

            return bar;
        }

        private Border CreateIconButton(string glyph, string tooltip, bool isClose, Action onClick)
        {
            Border b = new Border();
            b.Width = 32;
            b.Height = 28;
            b.CornerRadius = new CornerRadius(7);
            b.Background = Brushes.Transparent;
            b.Cursor = Cursors.Hand;
            b.Margin = new Thickness(3, 0, 0, 0);
            b.ToolTip = tooltip;

            TextBlock tb = new TextBlock
            {
                Text = glyph,
                FontFamily = Theme.FontUI,
                FontSize = isClose ? 16 : 13,
                Foreground = Theme.TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, isClose ? -2 : 0, 0, 0)
            };
            b.Child = tb;

            b.MouseEnter += delegate
            {
                b.Background = isClose ? Theme.BrushAlpha(Theme.CoralColor, 200) : Theme.BgCardHover;
                tb.Foreground = isClose ? Brushes.White : Theme.TextPrimary;
            };
            b.MouseLeave += delegate
            {
                b.Background = Brushes.Transparent;
                tb.Foreground = Theme.TextSecondary;
            };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                onClick();
            };
            return b;
        }

        private Border CreateCard(Thickness padding)
        {
            LinearGradientBrush topHighlight = new LinearGradientBrush(
                Color.FromArgb(255, 110, 36, 54),
                Theme.BorderColor,
                new Point(0, 0), new Point(0, 1));
            Border card = new Border();
            // Translucent smoked-glass card with chamfered asymmetric anime corners + subtle 3D hover lift
            card.Background = new SolidColorBrush(Color.FromArgb(206, 17, 10, 15));
            card.BorderBrush = topHighlight;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(14, 3, 14, 3);
            card.Padding = padding;
            card.RenderTransformOrigin = new Point(0.5, 0.5);
            TransformGroup tg = new TransformGroup();
            ScaleTransform st = new ScaleTransform(1.0, 1.0);
            TranslateTransform tt = new TranslateTransform(0.0, 0.0);
            tg.Children.Add(st);
            tg.Children.Add(tt);
            card.RenderTransform = tg;

            CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            card.MouseEnter += delegate
            {
                DoubleAnimation sa = new DoubleAnimation(1.008, TimeSpan.FromMilliseconds(150)) { EasingFunction = ease };
                DoubleAnimation ta = new DoubleAnimation(-1.5, TimeSpan.FromMilliseconds(150)) { EasingFunction = ease };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, sa);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, sa);
                tt.BeginAnimation(TranslateTransform.YProperty, ta);
            };
            card.MouseLeave += delegate
            {
                DoubleAnimation sa = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(190)) { EasingFunction = ease };
                DoubleAnimation ta = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(190)) { EasingFunction = ease };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, sa);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, sa);
                tt.BeginAnimation(TranslateTransform.YProperty, ta);
            };
            return card;
        }

        private TextBlock CreateSectionHeader(string text)
        {
            return new TextBlock
            {
                Text = text.ToUpperInvariant(),
                FontFamily = Theme.FontUI,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.TextMuted
            };
        }

        // ---------------------------------------------------------------------
        // Tab 1: Overview
        // ---------------------------------------------------------------------
        private Grid BuildOverviewTab()
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(252) }); // Hero row
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });  // Gap
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Fan units

            // Hero Row
            Grid hero = new Grid();
            // Narrow Hero Left column slightly so center HUD fits cleanly beside Itachi!
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(232) });
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left Hero Card: CPU Temp Dial + Min/Avg/Peak
            Border tempCard = CreateCard(new Thickness(16, 12, 16, 12));
            Grid tempGrid = new Grid();
            tempGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(16) });
            tempGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            tempGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });
            tempGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            TextBlock th = CreateSectionHeader("THERMAL CORE");
            Grid.SetRow(th, 0);
            tempGrid.Children.Add(th);

            _tempDial = new TempHeroDial();
            _tempDial.Width = 178;
            _tempDial.Height = 168;
            _tempDial.HorizontalAlignment = HorizontalAlignment.Center;
            _tempDial.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(_tempDial, 1);
            tempGrid.Children.Add(_tempDial);

            // Min / Avg / Peak strip
            Grid stats = new Grid();
            stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            stats.Children.Add(CreateMiniStat("MIN", out _statMinText, 0));
            stats.Children.Add(CreateMiniStat("AVG", out _statAvgText, 1));
            stats.Children.Add(CreateMiniStat("PEAK", out _statPeakText, 2));
            Grid.SetRow(stats, 2);
            tempGrid.Children.Add(stats);

            _extraSensorText = new TextBlock
            {
                Text = "",
                FontFamily = Theme.FontMono,
                FontSize = 9.5,
                Foreground = Theme.TextMuted,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0),
                Visibility = Visibility.Collapsed
            };
            Grid.SetRow(_extraSensorText, 3);
            tempGrid.Children.Add(_extraSensorText);

            tempCard.Child = tempGrid;
            Grid.SetColumn(tempCard, 0);
            hero.Children.Add(tempCard);

            // Right Hero Card: Sparkline Telemetry + Mode & Presets
            Border teleCard = CreateCard(new Thickness(18, 12, 18, 14));
            Grid teleGrid = new Grid();
            teleGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(20) }); // Header + legend
            teleGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Sparkline
            teleGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            teleGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) }); // Mode bar
            teleGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            teleGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(34) }); // Presets bar

            Grid teleHeader = new Grid();
            teleHeader.Children.Add(CreateSectionHeader("TELEMETRY HISTORY"));
            StackPanel legend = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            legend.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = Theme.Cyan, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center });
            legend.Children.Add(new TextBlock { Text = "Temp °C", FontFamily = Theme.FontMono, FontSize = 9.5, Foreground = Theme.TextSecondary, Margin = new Thickness(0, 0, 12, 0) });
            legend.Children.Add(new Rectangle { Width = 10, Height = 2, Fill = Theme.Violet, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center });
            legend.Children.Add(new TextBlock { Text = "Duty %", FontFamily = Theme.FontMono, FontSize = 9.5, Foreground = Theme.TextSecondary });
            teleHeader.Children.Add(legend);
            Grid.SetRow(teleHeader, 0);
            teleGrid.Children.Add(teleHeader);

            _sparkline = new SparklineChart();
            _sparkline.Margin = new Thickness(0, 4, 0, 0);
            Grid.SetRow(_sparkline, 1);
            teleGrid.Children.Add(_sparkline);

            // Mode segmented control
            Grid modeRow = new Grid();
            modeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
            modeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            TextBlock ml = new TextBlock { Text = "MODE", FontFamily = Theme.FontUI, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Theme.TextMuted, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(ml, 0);
            modeRow.Children.Add(ml);

            Border modeTrack = new Border
            {
                Background = Theme.BgRecessed,
                BorderBrush = Theme.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(3)
            };
            Grid modeBtnsGrid = new Grid();
            string[] modes = new string[] { "Auto", "Manual", "Curve" };
            string[] modeTitles = new string[] { "Auto (EC)", "Manual", "Fan Curve" };
            for (int i = 0; i < modes.Length; i++)
            {
                modeBtnsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                string modeKey = modes[i];
                Border mb = new Border { CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand };
                TextBlock mt = new TextBlock
                {
                    Text = modeTitles[i],
                    FontFamily = Theme.FontUI,
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Theme.TextSecondary,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                mb.Child = mt;
                mb.MouseLeftButtonDown += delegate { SetMode(modeKey, true); };
                _modeBtns[modeKey] = mb;
                _modeLabels[modeKey] = mt;
                Grid.SetColumn(mb, i);
                modeBtnsGrid.Children.Add(mb);
            }
            modeTrack.Child = modeBtnsGrid;
            Grid.SetColumn(modeTrack, 1);
            modeRow.Children.Add(modeTrack);
            Grid.SetRow(modeRow, 3);
            teleGrid.Children.Add(modeRow);

            // Quick Preset Chips
            Grid presetRow = new Grid();
            presetRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
            presetRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            TextBlock pl = new TextBlock { Text = "PRESETS", FontFamily = Theme.FontUI, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Theme.TextMuted, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(pl, 0);
            presetRow.Children.Add(pl);

            Grid chips = new Grid();
            int[] pVals = new int[] { 45, 60, 80, 99 };
            string[] pNames = new string[] { "Quiet 45%", "Bal 60%", "Perf 80%", "Max 99%" };
            for (int i = 0; i < pVals.Length; i++)
            {
                chips.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                int pv = pVals[i];
                Border pb = new Border
                {
                    Background = Theme.BgRecessed,
                    BorderBrush = Theme.Border,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    Margin = new Thickness(i == 0 ? 0 : 6, 0, 0, 0),
                    Cursor = Cursors.Hand
                };
                TextBlock pt = new TextBlock
                {
                    Text = pNames[i],
                    FontFamily = Theme.FontUI,
                    FontSize = 11,
                    FontWeight = FontWeights.Medium,
                    Foreground = Theme.TextSecondary,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                if (i == 3) _turboPresetLabel = pt;
                pb.Child = pt;
                pb.MouseLeftButtonDown += delegate
                {
                    int target = (pv == 99 && !_settings.ForbidUnsafeSettings) ? 100 : _settings.ClampDuty(pv);
                    ApplyPresetSpeed(target);
                };
                _presetBtns.Add(new KeyValuePair<int, Border>(pv, pb));
                _presetLabels.Add(new KeyValuePair<int, TextBlock>(pv, pt));
                Grid.SetColumn(pb, i);
                chips.Children.Add(pb);
            }
            Grid.SetColumn(chips, 1);
            presetRow.Children.Add(chips);
            Grid.SetRow(presetRow, 5);
            teleGrid.Children.Add(presetRow);

            teleCard.Child = teleGrid;
            Grid.SetColumn(teleCard, 2);
            hero.Children.Add(teleCard);

            Grid.SetRow(hero, 0);
            g.Children.Add(hero);

            // Cooling Units section
            Grid fanSection = new Grid();
            fanSection.RowDefinitions.Add(new RowDefinition { Height = new GridLength(28) });
            fanSection.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid fanHeader = new Grid();
            TextBlock fh = CreateSectionHeader(string.Format("COOLING UNITS  ({0} DETECTED{1})", _fanCount, _demoMode ? " · PREVIEW" : (" · " + _control.BackendName)));
            fh.VerticalAlignment = VerticalAlignment.Center;
            fanHeader.Children.Add(fh);

            StackPanel syncPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            syncPanel.Children.Add(new TextBlock
            {
                Text = "Link All Fans",
                FontFamily = Theme.FontUI,
                FontSize = 11,
                Foreground = Theme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            });
            _syncToggle = new ToggleSwitch();
            _syncToggle.SetCheckedSilent(_settings.SyncAllFans);
            _syncToggle.Toggled += delegate(object s, bool on)
            {
                _settings.SyncAllFans = on;
                if (on)
                {
                    int master = _settings.ClampDuty(_settings.FanSpeed);
                    for (int i = 0; i < _fanCount; i++) _settings.PerFanSpeeds[i] = master;
                    if (_settings.Mode == "Manual") ApplyCurrentModeToHardware();
                }
                _settings.Save();
                UpdateFanCardsVisuals();
            };
            syncPanel.Children.Add(_syncToggle);
            fanHeader.Children.Add(syncPanel);

            Grid.SetRow(fanHeader, 0);
            fanSection.Children.Add(fanHeader);

            _fanCardsGrid = new Grid();
            BuildFanCards();
            Grid.SetRow(_fanCardsGrid, 1);
            fanSection.Children.Add(_fanCardsGrid);

            Grid.SetRow(fanSection, 2);
            g.Children.Add(fanSection);
            return g;
        }

        private UIElement CreateMiniStat(string label, out TextBlock valueOut, int col)
        {
            Border b = new Border
            {
                Background = Theme.BgRecessed,
                BorderBrush = Theme.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Margin = new Thickness(col == 0 ? 0 : 4, 0, col == 2 ? 0 : 4, 0),
                Padding = new Thickness(4, 3, 4, 3)
            };
            StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock
            {
                Text = label,
                FontFamily = Theme.FontUI,
                FontSize = 8.5,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.TextMuted,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            valueOut = new TextBlock
            {
                Text = "--°",
                FontFamily = Theme.FontMono,
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.TextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            sp.Children.Add(valueOut);
            b.Child = sp;
            Grid.SetColumn(b, col);
            return b;
        }

        private void BuildFanCards()
        {
            _fanCardsGrid.Children.Clear();
            _fanCardsGrid.ColumnDefinitions.Clear();
            _fanCards.Clear();

            string[] names = new string[] { "FAN 0 · CPU", "FAN 1 · GPU / SYS", "FAN 2 · AUX", "FAN 3 · AUX" };
            for (int i = 0; i < _fanCount; i++)
            {
                _fanCardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                int fanIdx = i;

                Border card = CreateCard(new Thickness(14, 0, 14, 10));
                card.Margin = new Thickness(i == 0 ? 0 : 6, 0, i == _fanCount - 1 ? 0 : 6, 0);

                Grid cg = new Grid();
                cg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) }); // Top accent bar spacer
                cg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(22) }); // Header
                cg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Gauge + RPM
                cg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) }); // Labeled slider

                // Colored top accent indicator strip
                Border topAccent = new Border
                {
                    Height = 2.5,
                    Width = 52,
                    CornerRadius = new CornerRadius(0, 0, 2, 2),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Background = Theme.Emerald
                };
                Grid.SetRow(topAccent, 0);
                cg.Children.Add(topAccent);

                // Header
                Grid ch = new Grid();
                ch.Children.Add(CreateSectionHeader(i < names.Length ? names[i] : "FAN " + i));
                Border badgeBg = new Border
                {
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(8, 2, 8, 2),
                    BorderThickness = new Thickness(1)
                };
                TextBlock badgeTxt = new TextBlock
                {
                    Text = "EC AUTO",
                    FontFamily = Theme.FontMono,
                    FontSize = 10,
                    FontWeight = FontWeights.Bold
                };
                badgeBg.Child = badgeTxt;
                ch.Children.Add(badgeBg);
                Grid.SetRow(ch, 1);
                cg.Children.Add(ch);

                // Middle: Gauge + RPM stack
                Grid mid = new Grid();
                mid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(98) });
                mid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                TurbineFanGauge gauge = new TurbineFanGauge { Width = 88, Height = 88, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(gauge, 0);
                mid.Children.Add(gauge);

                StackPanel rpmStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
                StackPanel rpmLine = new StackPanel { Orientation = Orientation.Horizontal };
                TextBlock rpmVal = new TextBlock
                {
                    Text = "--",
                    FontFamily = Theme.FontMono,
                    FontSize = 28,
                    FontWeight = FontWeights.Bold,
                    Foreground = Theme.TextPrimary
                };
                TextBlock rpmUnit = new TextBlock
                {
                    Text = "RPM",
                    FontFamily = Theme.FontUI,
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Theme.TextMuted,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(6, 0, 0, 6)
                };
                rpmLine.Children.Add(rpmVal);
                rpmLine.Children.Add(rpmUnit);
                rpmStack.Children.Add(rpmLine);

                StackPanel metaLine = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(1, 2, 0, 0) };
                TextBlock pwmSub = new TextBlock
                {
                    Text = "Firmware managed",
                    FontFamily = Theme.FontMono,
                    FontSize = 10,
                    Foreground = Theme.TextSecondary
                };
                TextBlock acousticTxt = new TextBlock
                {
                    Text = "",
                    FontFamily = Theme.FontMono,
                    FontSize = 9.0,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Theme.TextMuted,
                    Margin = new Thickness(6, 0, 0, 0)
                };
                metaLine.Children.Add(pwmSub);
                metaLine.Children.Add(acousticTxt);
                rpmStack.Children.Add(metaLine);
                Grid.SetColumn(rpmStack, 1);
                mid.Children.Add(rpmStack);

                Grid.SetRow(mid, 2);
                cg.Children.Add(mid);

                // Bottom Slider
                SleekSlider slider = new SleekSlider();
                slider.ForbidUnsafe = _settings.ForbidUnsafeSettings;
                slider.Value = _settings.PerFanSpeeds[fanIdx];
                slider.ValueChanged += delegate(object s, int val)
                {
                    int displayVal = val;
                    badgeTxt.Text = displayVal + "%";
                    pwmSub.Text = string.Format("Target {0} / 255 PWM", AsusControl.PercentToDuty(displayVal));
                    acousticTxt.Text = "· " + GetAcousticLabel(displayVal);
                    if (_settings.SyncAllFans)
                    {
                        for (int k = 0; k < _fanCards.Count; k++)
                        {
                            if (k != fanIdx)
                            {
                                _fanCards[k].Slider.Value = val;
                                _fanCards[k].DutyBadge.Text = displayVal + "%";
                                _fanCards[k].PwmSubText.Text = string.Format("Target {0} / 255 PWM", AsusControl.PercentToDuty(displayVal));
                                _fanCards[k].AcousticText.Text = "· " + GetAcousticLabel(displayVal);
                            }
                        }
                    }
                };
                slider.ValueCommitted += delegate(object s, int val)
                {
                    int clamped = _settings.ClampDuty(val);
                    if (_settings.SyncAllFans)
                    {
                        _settings.FanSpeed = clamped;
                        for (int k = 0; k < _fanCount; k++) _settings.PerFanSpeeds[k] = clamped;
                    }
                    else
                    {
                        _settings.PerFanSpeeds[fanIdx] = clamped;
                    }
                    if (_settings.Mode != "Manual")
                    {
                        _settings.Mode = "Manual";
                    }
                    _settings.Save();
                    ApplyCurrentModeToHardware();
                    RefreshModeVisuals();
                    RefreshPresetVisuals();
                    SyncMasterControlsUI();
                };
                Grid.SetRow(slider, 3);
                cg.Children.Add(slider);

                card.Child = cg;
                Grid.SetColumn(card, i);
                _fanCardsGrid.Children.Add(card);

                _fanCards.Add(new FanCardRefs
                {
                    Index = fanIdx,
                    Root = card,
                    TopAccent = topAccent,
                    Gauge = gauge,
                    RpmText = rpmVal,
                    DutyBadge = badgeTxt,
                    DutyBadgeBg = badgeBg,
                    PwmSubText = pwmSub,
                    AcousticText = acousticTxt,
                    Slider = slider
                });
            }
            UpdateFanCardsVisuals();
        }

        // ---------------------------------------------------------------------
        // Tab 2: Fan Curve
        // ---------------------------------------------------------------------
        private Grid BuildCurveTab()
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(84) });

            Border card = CreateCard(new Thickness(18, 14, 18, 14));
            Grid cg = new Grid();
            cg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(24) });
            cg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid ch = new Grid();
            ch.Children.Add(CreateSectionHeader("CUSTOM TEMPERATURE → DUTY CURVE"));
            ch.Children.Add(new TextBlock
            {
                Text = "Drag nodes  ·  Double-click to add  ·  Right-click to remove",
                FontFamily = Theme.FontUI,
                FontSize = 10.5,
                Foreground = Theme.TextMuted,
                HorizontalAlignment = HorizontalAlignment.Right
            });
            Grid.SetRow(ch, 0);
            cg.Children.Add(ch);

            _curveEditor = new FanCurveEditor();
            _curveEditor.Margin = new Thickness(0, 6, 0, 0);
            _curveEditor.ForbidUnsafe = _settings.ForbidUnsafeSettings;
            _curveEditor.Points = _settings.CurvePoints;
            _curveEditor.CurrentTemperature = _currentTemp;
            _curveEditor.CurveChanged += delegate
            {
                _settings.Save();
                _lastCurveTemp = -999;
                if (_settings.Mode == "Curve") ApplyCurrentModeToHardware();
            };
            Grid.SetRow(_curveEditor, 1);
            cg.Children.Add(_curveEditor);

            card.Child = cg;
            Grid.SetRow(card, 0);
            g.Children.Add(card);

            // Bottom strip (2 clean rows so it fits comfortably beside Itachi showcase)
            Border strip = CreateCard(new Thickness(16, 10, 16, 10));
            Grid sg = new Grid();
            sg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            sg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
            sg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Grid row1 = new Grid();
            StackPanel presets = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            presets.Children.Add(new TextBlock { Text = "PRESETS", FontFamily = Theme.FontUI, FontSize = 9, FontWeight = FontWeights.Bold, Foreground = Theme.TextMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            string[] cpNames = new string[] { "Silent", "Balanced", "Cool & Quiet", "Aggressive" };
            for (int i = 0; i < cpNames.Length; i++)
            {
                string pn = cpNames[i];
                Border b = CreateActionPill(pn, delegate
                {
                    _settings.CurvePoints = AppSettings.GetPresetCurve(pn);
                    _curveEditor.Points = _settings.CurvePoints;
                    _settings.Save();
                    _lastCurveTemp = -999;
                    if (_settings.Mode == "Curve") ApplyCurrentModeToHardware();
                });
                b.Padding = new Thickness(9, 4, 9, 4);
                b.Margin = new Thickness(0, 0, 5, 0);
                presets.Children.Add(b);
            }
            if (_control.SupportsHardwareCurves)
            {
                Border hwBtn = CreateActionPill("Read EC", delegate
                {
                    byte[] ts; byte[] ds;
                    if (_control.ReadHardwareCurve(0, out ts, out ds) && ts != null && ds != null)
                    {
                        List<CurvePoint> loaded = new List<CurvePoint>();
                        for (int k = 0; k < 8; k++)
                        {
                            double t = ts[k];
                            double d = ds[k];
                            if (t >= 30 && t <= 100)
                                loaded.Add(new CurvePoint(t, Math.Max(0, Math.Min(100, d))));
                        }
                        if (loaded.Count >= 2)
                        {
                            _settings.CurvePoints = loaded;
                            _curveEditor.Points = loaded;
                            _settings.Save();
                        }
                    }
                });
                hwBtn.Padding = new Thickness(9, 4, 9, 4);
                hwBtn.Margin = new Thickness(2, 0, 0, 0);
                presets.Children.Add(hwBtn);
            }
            row1.Children.Add(presets);

            // Hysteresis selector right-aligned on row 2, CTA right-aligned on row 2
            Grid row2 = new Grid();
            StackPanel hyst = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            hyst.Children.Add(new TextBlock { Text = "HYSTERESIS", FontFamily = Theme.FontUI, FontSize = 9, FontWeight = FontWeights.Bold, Foreground = Theme.TextMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            int[] hVals = new int[] { 0, 2, 3, 5 };
            for (int i = 0; i < hVals.Length; i++)
            {
                int hv = hVals[i];
                Border hb = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(9, 4, 9, 4),
                    Margin = new Thickness(2, 0, 2, 0),
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand
                };
                TextBlock ht = new TextBlock { Text = hv + "°", FontFamily = Theme.FontMono, FontSize = 10.5, FontWeight = FontWeights.SemiBold };
                hb.Child = ht;
                hb.MouseLeftButtonDown += delegate
                {
                    _settings.CurveHysteresisC = hv;
                    _settings.Save();
                    RefreshHysteresisVisuals();
                    UpdateFooterStatus();
                };
                _hystBtns[hv] = hb;
                hyst.Children.Add(hb);
            }
            row2.Children.Add(hyst);

            // Activate Curve CTA button
            _activateCurveBtn = new Border
            {
                CornerRadius = new CornerRadius(8, 2, 8, 2),
                Padding = new Thickness(16, 6, 16, 6),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            _activateCurveText = new TextBlock
            {
                Text = "Activate Curve Mode",
                FontFamily = Theme.FontUI,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold
            };
            _activateCurveBtn.Child = _activateCurveText;
            _activateCurveBtn.MouseLeftButtonDown += delegate
            {
                SetMode("Curve", true);
            };
            row2.Children.Add(_activateCurveBtn);

            Grid.SetRow(row1, 0);
            Grid.SetRow(row2, 2);
            sg.Children.Add(row1);
            sg.Children.Add(row2);

            strip.Child = sg;
            Grid.SetRow(strip, 2);
            g.Children.Add(strip);

            RefreshHysteresisVisuals();
            return g;
        }

        // ---------------------------------------------------------------------
        // Tab 3: Settings
        // ---------------------------------------------------------------------
        private Grid BuildSettingsTab()
        {
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left column: Safety + Monitoring
            StackPanel left = new StackPanel();

            Border safetyCard = CreateCard(new Thickness(20, 16, 20, 14));
            safetyCard.Margin = new Thickness(0, 0, 0, 14);
            StackPanel sStack = new StackPanel();
            sStack.Children.Add(CreateSectionHeader("SAFETY & PROTECTION"));
            sStack.Children.Add(new Border { Height = 10 });
            sStack.Children.Add(CreateSettingRow("Turn off control on exit",
                "Restore ASUS EC automatic control when closing app.",
                _settings.TurnOffControlOnExit, out _swTurnOffExit,
                delegate(bool v) { _settings.TurnOffControlOnExit = v; _settings.Save(); }));
            sStack.Children.Add(CreateDivider());
            sStack.Children.Add(CreateSettingRow("Forbid unsafe settings (40–99%)",
                "Prevents fan stall below 40% and 100% raw test lock.",
                _settings.ForbidUnsafeSettings, out _swForbidUnsafe,
                delegate(bool v)
                {
                    _settings.ForbidUnsafeSettings = v;
                    ApplySafetyGuardChange();
                    _settings.Save();
                }));
            safetyCard.Child = sStack;
            left.Children.Add(safetyCard);

            Border monCard = CreateCard(new Thickness(20, 16, 20, 16));
            StackPanel mStack = new StackPanel();
            mStack.Children.Add(CreateSectionHeader("MONITORING & TRAY"));
            mStack.Children.Add(new Border { Height = 10 });
            mStack.Children.Add(CreateSettingRow("Auto refresh telemetry",
                "Continuously poll CPU temperature and fan RPM.",
                _settings.AutoRefreshStats, out _swAutoRefresh,
                delegate(bool v) { _settings.AutoRefreshStats = v; _settings.Save(); RestartPollTimer(); }));
            mStack.Children.Add(CreateDivider());

            // Refresh interval row
            Grid intRow = new Grid { Margin = new Thickness(0, 8, 0, 8) };
            StackPanel intLabels = new StackPanel();
            intLabels.Children.Add(new TextBlock { Text = "Polling interval", FontFamily = Theme.FontUI, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary });
            intLabels.Children.Add(new TextBlock { Text = "Sensor refresh rate.", FontFamily = Theme.FontUI, FontSize = 10.5, Foreground = Theme.TextMuted, Margin = new Thickness(0, 2, 0, 0) });
            intRow.Children.Add(intLabels);

            StackPanel intChips = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            int[] ivs = new int[] { 1000, 2000, 5000 };
            for (int i = 0; i < ivs.Length; i++)
            {
                int ms = ivs[i];
                Border ib = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(4, 0, 0, 0), BorderThickness = new Thickness(1), Cursor = Cursors.Hand };
                ib.Child = new TextBlock { Text = (ms / 1000) + "s", FontFamily = Theme.FontMono, FontSize = 10.5, FontWeight = FontWeights.SemiBold };
                ib.MouseLeftButtonDown += delegate
                {
                    _settings.RefreshIntervalMs = ms;
                    _settings.Save();
                    RefreshIntervalVisuals();
                    RestartPollTimer();
                };
                _intervalBtns[ms] = ib;
                intChips.Children.Add(ib);
            }
            intRow.Children.Add(intChips);
            mStack.Children.Add(intRow);

            mStack.Children.Add(CreateDivider());
            mStack.Children.Add(CreateSettingRow("Minimize to tray on close",
                "Keep fan control running quietly in system tray.",
                _settings.MinimizeToTrayOnClose, out _swMinToTray,
                delegate(bool v) { _settings.MinimizeToTrayOnClose = v; _settings.Save(); }));
            monCard.Child = mStack;
            left.Children.Add(monCard);

            Grid.SetColumn(left, 0);
            g.Children.Add(left);

            // Right column: Diagnostics + Actions
            StackPanel right = new StackPanel();
            Border diagCard = CreateCard(new Thickness(20, 16, 20, 18));
            StackPanel dStack = new StackPanel();
            dStack.Children.Add(CreateSectionHeader("HARDWARE & DIAGNOSTICS"));
            dStack.Children.Add(new Border { Height = 12 });

            string account = "Unknown";
            try { account = WindowsIdentity.GetCurrent().Name; } catch { }

            dStack.Children.Add(CreateDiagRow("Hardware Backend",
                _control.IsAvailable
                    ? (_control.BackendName + (_control.IsServiceBacked ? " (Local Service)" : (_control.BackendName == "ATKACPI" ? " (Direct EC)" : " (Legacy DLL)")))
                    : "Unavailable (Preview Mode)",
                _control.IsAvailable ? Theme.Emerald : Theme.Amber));
            dStack.Children.Add(CreateDiagRow("Detected Fans", _control.IsAvailable ? _fanCount.ToString() : "2 (Simulated)", Theme.TextPrimary));
            dStack.Children.Add(CreateDiagRow("Process Account", account, Theme.TextSecondary));
            dStack.Children.Add(CreateDiagRow("Elevation / PsExec",
                _control.IsServiceBacked
                    ? "KuroKazeSvc (No PsExec)"
                    : (_control.BackendName == "ATKACPI" ? "Not needed (Direct IO)" : "SYSTEM via run.bat"),
                (_control.IsServiceBacked || _control.BackendName == "ATKACPI") ? Theme.Emerald : Theme.TextSecondary));
            dStack.Children.Add(CreateDiagRow("Settings File", "settings.json (portable)", Theme.TextSecondary));
            dStack.Children.Add(CreateDiagRow("Armoury Crate",
                _control.ArmouryCrateDetected ? "Running (blocks EC)" : "Not running (Clear)",
                _control.ArmouryCrateDetected ? Theme.Amber : Theme.Emerald));
            dStack.Children.Add(CreateDiagRow("Network Mode", "100% Offline (no telemetry)", Theme.Emerald));

            dStack.Children.Add(new Border { Height = 1, Background = Theme.Border, Margin = new Thickness(0, 14, 0, 14) });

            WrapPanel actions = new WrapPanel();
            Border openBtn = CreateActionPill("Open App Folder", delegate
            {
                try { Process.Start("explorer.exe", AppDomain.CurrentDomain.BaseDirectory); } catch { }
            });
            openBtn.Margin = new Thickness(0, 0, 8, 8);
            Border copyBtn = CreateActionPill("Copy Diagnostics", delegate
            {
                try
                {
                    string info = string.Format(
                        "KuroKaze (AsusFanControl)\r\nWinIO/ATKACPI: {0}\r\nFans: {1}\r\nAccount: {2}\r\nMode: {3}\r\nTemp: {4:0} C\r\nNetwork: Offline",
                        _control.IsAvailable ? "Connected" : "Preview",
                        _fanCount,
                        account,
                        _settings.Mode,
                        _currentTemp);
                    Clipboard.SetText(info);
                }
                catch { }
            });
            copyBtn.Margin = new Thickness(0, 0, 8, 8);
            Border resetBtn = CreateActionPill("Reset Defaults", delegate
            {
                _settings.ResetToDefaults();
                _settings.Save();
                _swTurnOffExit.SetCheckedSilent(_settings.TurnOffControlOnExit);
                _swForbidUnsafe.SetCheckedSilent(_settings.ForbidUnsafeSettings);
                _swAutoRefresh.SetCheckedSilent(_settings.AutoRefreshStats);
                _swMinToTray.SetCheckedSilent(_settings.MinimizeToTrayOnClose);
                _syncToggle.SetCheckedSilent(_settings.SyncAllFans);
                _curveEditor.Points = _settings.CurvePoints;
                ApplySafetyGuardChange();
                RefreshIntervalVisuals();
                RefreshHysteresisVisuals();
                SetMode("Auto", true);
            });
            resetBtn.Margin = new Thickness(0, 0, 8, 8);
            actions.Children.Add(openBtn);
            actions.Children.Add(copyBtn);
            actions.Children.Add(resetBtn);
            dStack.Children.Add(actions);

            if (_demoMode)
            {
                Border relaunch = new Border
                {
                    Background = Theme.BrushAlpha(Theme.AmberColor, 26),
                    BorderBrush = Theme.BrushAlpha(Theme.AmberColor, 110),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 9, 12, 9),
                    Margin = new Thickness(0, 10, 0, 0),
                    Cursor = Cursors.Hand
                };
                relaunch.Child = new TextBlock
                {
                    Text = "Launch run.bat for live control →",
                    FontFamily = Theme.FontUI,
                    FontSize = 10.8,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Theme.Amber,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                relaunch.MouseLeftButtonDown += delegate { RelaunchViaRunBat(); };
                dStack.Children.Add(relaunch);
            }

            diagCard.Child = dStack;
            right.Children.Add(diagCard);

            Border aboutCard = CreateCard(new Thickness(20, 14, 20, 14));
            aboutCard.Margin = new Thickness(0, 14, 0, 0);
            StackPanel ab = new StackPanel();
            ab.Children.Add(CreateSectionHeader("CLI COMPATIBILITY"));
            ab.Children.Add(new TextBlock
            {
                Text = "Includes drop-in AsusFanControl.exe supporting --get-fan-speeds, --set-fan-speeds=0-100, --get-fan-count, --get-fan-speed=id, --set-fan-speed=id:val, and --get-cpu-temp.",
                FontFamily = Theme.FontMono,
                FontSize = 10,
                Foreground = Theme.TextMuted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 0)
            });
            aboutCard.Child = ab;
            right.Children.Add(aboutCard);

            Grid.SetColumn(right, 2);
            g.Children.Add(right);

            RefreshIntervalVisuals();
            return g;
        }

        private UIElement CreateSettingRow(string title, string desc, bool initial, out ToggleSwitch sw, Action<bool> onChanged)
        {
            Grid r = new Grid { Margin = new Thickness(0, 8, 0, 8) };
            r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });

            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = title, FontFamily = Theme.FontUI, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary });
            sp.Children.Add(new TextBlock { Text = desc, FontFamily = Theme.FontUI, FontSize = 10.5, Foreground = Theme.TextMuted, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
            Grid.SetColumn(sp, 0);
            r.Children.Add(sp);

            sw = new ToggleSwitch();
            sw.SetCheckedSilent(initial);
            sw.HorizontalAlignment = HorizontalAlignment.Right;
            sw.VerticalAlignment = VerticalAlignment.Center;
            sw.Toggled += delegate(object s, bool v) { onChanged(v); };
            Grid.SetColumn(sw, 1);
            r.Children.Add(sw);
            return r;
        }

        private UIElement CreateDiagRow(string label, string val, Brush valBrush)
        {
            Grid r = new Grid { Margin = new Thickness(0, 5, 0, 5) };
            r.Children.Add(new TextBlock { Text = label, FontFamily = Theme.FontUI, FontSize = 11.5, Foreground = Theme.TextMuted });
            r.Children.Add(new TextBlock { Text = val, FontFamily = Theme.FontMono, FontSize = 11, Foreground = valBrush, HorizontalAlignment = HorizontalAlignment.Right, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 240 });
            return r;
        }

        private Border CreateDivider()
        {
            return new Border { Height = 1, Background = Theme.Border, Margin = new Thickness(0, 2, 0, 2) };
        }

        private Border CreateActionPill(string text, Action onClick)
        {
            Border b = new Border
            {
                Background = Theme.BgRecessed,
                BorderBrush = Theme.BorderStrong,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(12, 6, 12, 6),
                Cursor = Cursors.Hand
            };
            TextBlock tb = new TextBlock
            {
                Text = text,
                FontFamily = Theme.FontUI,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.TextSecondary
            };
            b.Child = tb;
            b.MouseEnter += delegate { b.Background = Theme.BgCardHover; tb.Foreground = Theme.TextPrimary; b.BorderBrush = Theme.BrushAlpha(Theme.CyanColor, 140); };
            b.MouseLeave += delegate { b.Background = Theme.BgRecessed; tb.Foreground = Theme.TextSecondary; b.BorderBrush = Theme.BorderStrong; };
            b.MouseLeftButtonDown += delegate { onClick(); };
            return b;
        }

        private Border BuildDemoBanner()
        {
            Border b = new Border
            {
                Background = Theme.BrushAlpha(Theme.AmberColor, 20),
                BorderBrush = Theme.BrushAlpha(Theme.AmberColor, 70),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(20, 7, 20, 7)
            };
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bool isSystem = false;
            string acct = "user";
            try
            {
                WindowsIdentity wid = WindowsIdentity.GetCurrent();
                isSystem = wid.IsSystem;
                acct = wid.Name;
            }
            catch { }

            string detail = string.IsNullOrEmpty(_control.InitError) ? "no hardware response" : _control.InitError;
            bool hasWinIoDll = !string.IsNullOrEmpty(AsusSystemAnalysis.AsusWinIO64.FindAvailableDllPath());
            string msg;
            string btnLabel;
            bool openFolderAction = false;
            bool restartSvcAction = false;
            if (_control.IsAvailable && _control.BackendName == "ATKACPI" && _control.ArmouryCrateDetected)
            {
                if (!hasWinIoDll)
                {
                    msg = "Armoury Crate active — place AsusWinIO64.dll in the app folder & restart KuroKazeSvc to override it.";
                    btnLabel = "Open App Folder";
                    openFolderAction = true;
                }
                else if (_control.IsServiceBacked)
                {
                    msg = "Armoury Crate active — AsusWinIO64.dll found; click Switch to WinIO to hot-reload service.";
                    btnLabel = "Switch to WinIO";
                    restartSvcAction = true;
                }
                else
                {
                    msg = "Armoury Crate active — click Switch to WinIO to control fans without stopping it.";
                    btnLabel = "Switch to WinIO";
                }
            }
            else if (isSystem)
            {
                msg = "Running as SYSTEM, but WinIO did not respond (" + detail + ").";
                btnLabel = "View Log";
                openFolderAction = true;
            }
            else
            {
                msg = "Preview Mode (" + acct + ") — " + detail + ". Run run.bat for live hardware control.";
                btnLabel = "Relaunch via run.bat";
            }

            TextBlock txt = new TextBlock
            {
                Text = msg,
                FontFamily = Theme.FontUI,
                FontSize = 10.5,
                Foreground = Theme.BrushAlpha(Theme.AmberColor, 235),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 14, 0)
            };
            Grid.SetColumn(txt, 0);
            g.Children.Add(txt);

            Border btn = new Border
            {
                Background = Theme.BrushAlpha(Theme.AmberColor, 40),
                BorderBrush = Theme.BrushAlpha(Theme.AmberColor, 130),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 3, 10, 3),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
            Grid.SetColumn(btn, 1);
            btn.Child = new TextBlock
            {
                Text = btnLabel,
                FontFamily = Theme.FontUI,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Amber
            };
            btn.MouseLeftButtonDown += delegate
            {
                if (openFolderAction)
                {
                    try { Process.Start("explorer.exe", AppDomain.CurrentDomain.BaseDirectory); } catch { }
                }
                else if (restartSvcAction)
                {
                    // Hot-reload KuroKazeSvc directly over persistent pipe (zero UAC, zero PsExec!)
                    if (_control.TryReloadServiceBackend() && _control.BackendName == "WinIO")
                    {
                        _demoBanner.Visibility = Visibility.Collapsed;
                        if (_liveBadgeText != null) _liveBadgeText.Text = "LIVE · " + _control.BackendName;
                        PollTelemetryOnce(false);
                        return;
                    }
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c sc stop KuroKazeSvc & ping 127.0.0.1 -n 3 >nul & sc start KuroKazeSvc");
                        psi.Verb = "runas";
                        psi.UseShellExecute = true;
                        psi.WindowStyle = ProcessWindowStyle.Hidden;
                        Process p = Process.Start(psi);
                        if (p != null) p.WaitForExit(8000);
                        RelaunchViaRunBat();
                    }
                    catch { }
                }
                else
                {
                    RelaunchViaRunBat();
                }
            };
            g.Children.Add(btn);
            b.Child = g;
            return b;
        }

        private UIElement BuildFooter()
        {
            Border bar = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(205, 11, 6, 10)),
                BorderBrush = Theme.Border,
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0),
                Padding = new Thickness(18, 0, 14, 0)
            };
            Grid g = new Grid();

            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _masterToggle = new ToggleSwitch();
            _masterToggle.Toggled += delegate(object s, bool on)
            {
                if (on)
                {
                    if (_settings.Mode == "Auto") SetMode("Manual", true);
                    else ApplyCurrentModeToHardware();
                }
                else
                {
                    SetMode("Auto", true);
                }
            };
            left.Children.Add(_masterToggle);

            left.Children.Add(new TextBlock
            {
                Text = "Fan Control",
                FontFamily = Theme.FontUI,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 12, 0)
            });

            _footerStatusText = new TextBlock
            {
                Text = "Standby · EC firmware managing fans",
                FontFamily = Theme.FontMono,
                FontSize = 10.5,
                Foreground = Theme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center
            };
            left.Children.Add(_footerStatusText);
            g.Children.Add(left);

            // Right: Safety Guard clickable badge
            _guardBadgeBorder = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                CornerRadius = new CornerRadius(7),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 4, 10, 4),
                Cursor = Cursors.Hand,
                ToolTip = "Click to toggle Safety Guard (40% – 99%)"
            };
            _guardBadgeText = new TextBlock
            {
                FontFamily = Theme.FontMono,
                FontSize = 10,
                FontWeight = FontWeights.Bold
            };
            _guardBadgeBorder.Child = _guardBadgeText;
            _guardBadgeBorder.MouseLeftButtonDown += delegate
            {
                _settings.ForbidUnsafeSettings = !_settings.ForbidUnsafeSettings;
                if (_swForbidUnsafe != null) _swForbidUnsafe.SetCheckedSilent(_settings.ForbidUnsafeSettings);
                ApplySafetyGuardChange();
                _settings.Save();
            };
            g.Children.Add(_guardBadgeBorder);

            bar.Child = g;
            return bar;
        }

        // ---------------------------------------------------------------------
        // Navigation & State Synchronization
        // ---------------------------------------------------------------------
        public void SwitchTab(string tabName)
        {
            bool changed = (_activeTab != tabName);
            _activeTab = tabName;
            _viewOverview.Visibility = tabName == "Overview" ? Visibility.Visible : Visibility.Collapsed;
            _viewCurve.Visibility = tabName == "Fan Curve" ? Visibility.Visible : Visibility.Collapsed;
            _viewSettings.Visibility = tabName == "Settings" ? Visibility.Visible : Visibility.Collapsed;

            Grid activeView = tabName == "Overview" ? _viewOverview : (tabName == "Fan Curve" ? _viewCurve : _viewSettings);
            if (changed && activeView != null && IsLoaded)
            {
                PlayTabEntrance3D(activeView);
            }
            SetFanSpinActive(tabName == "Overview" && IsVisible && WindowState != WindowState.Minimized);

            foreach (KeyValuePair<string, Border> kv in _tabButtons)
            {
                bool active = kv.Key == tabName;
                kv.Value.Background = active ? Theme.BrushAlpha(Theme.CyanColor, 34) : Brushes.Transparent;
                kv.Value.BorderBrush = active ? Theme.BrushAlpha(Theme.CyanColor, 130) : Brushes.Transparent;
                kv.Value.BorderThickness = new Thickness(1);
                _tabLabels[kv.Key].Foreground = active ? Theme.Cyan : Theme.TextMuted;
                if (_tabAccentBars.ContainsKey(kv.Key))
                    _tabAccentBars[kv.Key].Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private static void PlayTabEntrance3D(FrameworkElement view)
        {
            view.RenderTransformOrigin = new Point(0.5, 0.5);
            TransformGroup tg = new TransformGroup();
            ScaleTransform st = new ScaleTransform(0.968, 0.968);
            TranslateTransform tt = new TranslateTransform(0.0, 14.0);
            tg.Children.Add(st);
            tg.Children.Add(tt);
            view.RenderTransform = tg;

            CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            TimeSpan dur = TimeSpan.FromMilliseconds(260);
            view.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
            st.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.968, 1.0, dur) { EasingFunction = ease });
            st.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.968, 1.0, dur) { EasingFunction = ease });
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14.0, 0.0, dur) { EasingFunction = ease });
        }

        private void SetMode(string mode, bool applyHardware)
        {
            _settings.Mode = mode;
            _lastCurveTemp = -999;
            _settings.Save();
            RefreshModeVisuals();
            RefreshPresetVisuals();
            SyncMasterControlsUI();
            if (applyHardware) ApplyCurrentModeToHardware();
        }

        private void ApplyPresetSpeed(int percent)
        {
            _settings.FanSpeed = percent;
            for (int i = 0; i < _fanCount; i++)
            {
                _settings.PerFanSpeeds[i] = percent;
                _lastAppliedDuty[i] = -1; // Always force real EC write on preset click!
            }
            _settings.Mode = "Manual";
            _settings.Save();
            RefreshModeVisuals();
            RefreshPresetVisuals();
            SyncMasterControlsUI();
            ApplyCurrentModeToHardware();
        }

        private void ApplySafetyGuardChange()
        {
            if (_turboPresetLabel != null)
                _turboPresetLabel.Text = _settings.ForbidUnsafeSettings ? "Max 99%" : "Max 100%";
            if (_curveEditor != null)
                _curveEditor.ForbidUnsafe = _settings.ForbidUnsafeSettings;

            _settings.FanSpeed = _settings.ClampDuty(_settings.FanSpeed);
            for (int i = 0; i < _fanCards.Count; i++)
            {
                _settings.PerFanSpeeds[i] = _settings.ClampDuty(_settings.PerFanSpeeds[i]);
                _fanCards[i].Slider.ForbidUnsafe = _settings.ForbidUnsafeSettings;
                _fanCards[i].Slider.Value = _settings.PerFanSpeeds[i];
            }

            if (_settings.Mode == "Manual" || _settings.Mode == "Curve")
                ApplyCurrentModeToHardware();

            SyncMasterControlsUI();
            UpdateFanCardsVisuals();
        }

        private void RefreshModeVisuals()
        {
            foreach (KeyValuePair<string, Border> kv in _modeBtns)
            {
                bool active = kv.Key == _settings.Mode;
                Color accent = kv.Key == "Auto" ? Theme.EmeraldColor : (kv.Key == "Curve" ? Theme.VioletColor : Theme.CyanColor);
                kv.Value.Background = active ? Theme.BrushAlpha(accent, 42) : Brushes.Transparent;
                kv.Value.BorderBrush = active ? Theme.BrushAlpha(accent, 140) : Brushes.Transparent;
                kv.Value.BorderThickness = new Thickness(1);
                _modeLabels[kv.Key].Foreground = active ? new SolidColorBrush(accent) : Theme.TextSecondary;
            }

            if (_activateCurveBtn != null)
            {
                bool isCurve = _settings.Mode == "Curve";
                _activateCurveBtn.Background = isCurve ? Theme.BrushAlpha(Theme.EmeraldColor, 40) : Theme.BrushAlpha(Theme.CyanColor, 200);
                _activateCurveBtn.BorderBrush = isCurve ? Theme.BrushAlpha(Theme.EmeraldColor, 150) : Theme.Cyan;
                _activateCurveText.Text = isCurve ? "●  Curve Mode Active" : "Activate Curve Mode";
                _activateCurveText.Foreground = isCurve ? Theme.Emerald : Theme.BgWindow;
            }
        }

        private void RefreshPresetVisuals()
        {
            for (int i = 0; i < _presetBtns.Count; i++)
            {
                int key = _presetBtns[i].Key;
                int target = (key == 99 && !_settings.ForbidUnsafeSettings) ? 100 : key;
                bool active = _settings.Mode == "Manual" && _settings.SyncAllFans && _settings.FanSpeed == target;
                _presetBtns[i].Value.Background = active ? Theme.BrushAlpha(Theme.CyanColor, 36) : Theme.BgRecessed;
                _presetBtns[i].Value.BorderBrush = active ? Theme.BrushAlpha(Theme.CyanColor, 160) : Theme.Border;
                _presetLabels[i].Value.Foreground = active ? Theme.Cyan : Theme.TextSecondary;
            }
        }

        private void RefreshHysteresisVisuals()
        {
            foreach (KeyValuePair<int, Border> kv in _hystBtns)
            {
                bool active = kv.Key == _settings.CurveHysteresisC;
                kv.Value.Background = active ? Theme.BrushAlpha(Theme.VioletColor, 44) : Theme.BgRecessed;
                kv.Value.BorderBrush = active ? Theme.BrushAlpha(Theme.VioletColor, 160) : Theme.Border;
                ((TextBlock)kv.Value.Child).Foreground = active ? Theme.Violet : Theme.TextSecondary;
            }
        }

        private void RefreshIntervalVisuals()
        {
            foreach (KeyValuePair<int, Border> kv in _intervalBtns)
            {
                bool active = kv.Key == _settings.RefreshIntervalMs;
                kv.Value.Background = active ? Theme.BrushAlpha(Theme.CyanColor, 40) : Theme.BgRecessed;
                kv.Value.BorderBrush = active ? Theme.BrushAlpha(Theme.CyanColor, 150) : Theme.Border;
                ((TextBlock)kv.Value.Child).Foreground = active ? Theme.Cyan : Theme.TextSecondary;
            }
        }

        private void SyncMasterControlsUI()
        {
            if (_masterToggle != null)
                _masterToggle.SetCheckedSilent(_settings.Mode != "Auto");

            if (_guardBadgeText != null)
            {
                if (_settings.ForbidUnsafeSettings)
                {
                    _guardBadgeBorder.Background = Theme.BrushAlpha(Theme.EmeraldColor, 24);
                    _guardBadgeBorder.BorderBrush = Theme.BrushAlpha(Theme.EmeraldColor, 110);
                    _guardBadgeText.Foreground = Theme.Emerald;
                    _guardBadgeText.Text = "GUARD  40–99%";
                }
                else
                {
                    _guardBadgeBorder.Background = Theme.BrushAlpha(Theme.AmberColor, 24);
                    _guardBadgeBorder.BorderBrush = Theme.BrushAlpha(Theme.AmberColor, 120);
                    _guardBadgeText.Foreground = Theme.Amber;
                    _guardBadgeText.Text = "UNRESTRICTED  0–100%";
                }
            }

            UpdateFooterStatus();
            UpdateFanCardsVisuals();
            if (_itachiPanel != null)
            {
                int activeDuty = _settings.Mode == "Curve" ? _settings.EvaluateCurve(_currentTemp) : (_settings.Mode == "Manual" ? _settings.FanSpeed : 0);
                bool modeChanged = _itachiPanel.SetThermalState(_settings.Mode, _currentTemp, activeDuty);
                if (_backdrop != null) _backdrop.SetMode(_itachiPanel.CurrentMode);
                if (modeChanged) StartOneShotAnim();
            }
        }

        private void UpdateFooterStatus()
        {
            if (_footerStatusText == null) return;
            if (_settings.Mode == "Auto")
            {
                if (_control.IsAvailable && _control.BackendName == "ATKACPI")
                {
                    int pm = _control.GetPerfMode();
                    string pmName = pm == 1 ? "Turbo" : (pm == 2 ? "Silent" : (pm == 3 ? "Windows Auto" : "Balanced"));
                    _footerStatusText.Text = "EC Firmware Auto (" + pmName + ") · Direct ATKACPI · 100% Offline";
                    _footerStatusText.Foreground = Theme.Emerald;
                }
                else
                {
                    _footerStatusText.Text = "Standby · ASUS EC firmware managing fans";
                    _footerStatusText.Foreground = Theme.TextMuted;
                }
            }
            else if (_settings.Mode == "Curve")
            {
                int target = _settings.EvaluateCurve(_currentTemp);
                if (_control.IsAvailable && _control.SupportsHardwareCurves)
                {
                    _footerStatusText.Text = string.Format("Hardware EC Curve Active · {0:0}°C → {1}% (ATKACPI)", _currentTemp, target);
                }
                else
                {
                    _footerStatusText.Text = string.Format("Curve Active · {0:0}°C → {1}% ({2}/255 PWM) · Hysteresis ±{3}°C",
                        _currentTemp, target, AsusControl.PercentToDuty(target), _settings.CurveHysteresisC);
                }
                _footerStatusText.Foreground = Theme.Violet;
            }
            else
            {
                if (_settings.SyncAllFans)
                {
                    int v = _settings.ClampDuty(_settings.FanSpeed);
                    string ecTag = string.IsNullOrEmpty(_control.LastWriteStatus) ? "" : ("  ·  " + _control.LastWriteStatus);
                    _footerStatusText.Text = _control.BackendName == "ATKACPI"
                        ? string.Format("Manual (ATKACPI) · {0}%{1}", v, ecTag)
                        : string.Format("Manual · All fans locked at {0}% ({1}/255 PWM)", v, AsusControl.PercentToDuty(v));
                }
                else
                {
                    _footerStatusText.Text = "Manual · Independent per-fan duty active";
                }
                _footerStatusText.Foreground = Theme.Cyan;
            }
        }

        private static string GetAcousticLabel(int duty)
        {
            if (duty <= 0) return "Auto";
            if (duty <= 46) return "Whisper";
            if (duty <= 64) return "Quiet";
            if (duty <= 82) return "Balanced";
            if (duty <= 94) return "Performance";
            return "Turbo Max";
        }

        private void UpdateFanCardsVisuals()
        {
            bool isManual = _settings.Mode == "Manual";
            bool isCurve = _settings.Mode == "Curve";
            int curveDuty = _settings.EvaluateCurve(_currentTemp);

            for (int i = 0; i < _fanCards.Count; i++)
            {
                FanCardRefs fc = _fanCards[i];
                int duty = isCurve ? curveDuty : (isManual ? _settings.ClampDuty(_settings.SyncAllFans ? _settings.FanSpeed : _settings.PerFanSpeeds[i]) : 0);

                fc.Gauge.IsManual = isManual || isCurve;
                fc.Gauge.DutyPercent = duty;
                fc.Gauge.Rpm = _currentRpms[i];
                fc.Slider.ControlActive = true;
                if (isManual || isCurve) fc.Slider.Value = duty;
                else fc.Slider.Value = _settings.PerFanSpeeds[i];

                if (_settings.Mode == "Auto")
                {
                    fc.TopAccent.Background = Theme.Emerald;
                    fc.DutyBadge.Text = "EC AUTO";
                    fc.DutyBadge.Foreground = Theme.Emerald;
                    fc.DutyBadgeBg.Background = Theme.BrushAlpha(Theme.EmeraldColor, 26);
                    fc.DutyBadgeBg.BorderBrush = Theme.BrushAlpha(Theme.EmeraldColor, 100);
                    fc.PwmSubText.Text = "Firmware managed";
                    fc.AcousticText.Text = "· Adaptive";
                    fc.AcousticText.Foreground = Theme.TextMuted;
                }
                else if (isCurve)
                {
                    fc.TopAccent.Background = Theme.Violet;
                    fc.DutyBadge.Text = "CURVE " + duty + "%";
                    fc.DutyBadge.Foreground = Theme.Violet;
                    fc.DutyBadgeBg.Background = Theme.BrushAlpha(Theme.VioletColor, 30);
                    fc.DutyBadgeBg.BorderBrush = Theme.BrushAlpha(Theme.VioletColor, 120);
                    fc.PwmSubText.Text = string.Format("Target {0} / 255 PWM", AsusControl.PercentToDuty(duty));
                    fc.AcousticText.Text = "· " + GetAcousticLabel(duty);
                    fc.AcousticText.Foreground = Theme.BrushAlpha(Theme.VioletColor, 210);
                }
                else
                {
                    Color dc = Theme.DutyColor(duty);
                    fc.TopAccent.Background = new SolidColorBrush(dc);
                    fc.DutyBadge.Text = duty + "%";
                    fc.DutyBadge.Foreground = new SolidColorBrush(dc);
                    fc.DutyBadgeBg.Background = Theme.BrushAlpha(dc, 28);
                    fc.DutyBadgeBg.BorderBrush = Theme.BrushAlpha(dc, 120);
                    fc.PwmSubText.Text = string.Format("Target {0} / 255 PWM", AsusControl.PercentToDuty(duty));
                    fc.AcousticText.Text = "· " + GetAcousticLabel(duty);
                    fc.AcousticText.Foreground = Theme.BrushAlpha(dc, 210);
                }

                fc.RpmText.Text = _currentRpms[i] > 0 ? _currentRpms[i].ToString("N0") : "0";
            }
        }

        // ---------------------------------------------------------------------
        // Hardware Control & Telemetry Loop
        // ---------------------------------------------------------------------
        private void ApplyCurrentModeToHardware()
        {
            // Snapshot desired state & update UI IMMEDIATELY (zero UI-thread freeze on click!)
            string mode = _settings.Mode;
            bool syncAll = _settings.SyncAllFans;
            int fanSpeed = _settings.ClampDuty(_settings.FanSpeed);
            int[] perFan = new int[_fanCount];
            byte[] curveTemps = null;
            byte[] curveDuties = null;
            int curveFallbackDuty = _settings.EvaluateCurve(_currentTemp);
            for (int i = 0; i < _fanCount; i++)
                perFan[i] = _settings.ClampDuty(syncAll ? fanSpeed : _settings.PerFanSpeeds[i]);

            if (mode == "Curve" && _control.IsAvailable && _control.SupportsHardwareCurves)
            {
                curveTemps = new byte[] { 40, 50, 58, 66, 74, 82, 88, 95 };
                curveDuties = new byte[8];
                for (int k = 0; k < 8; k++) curveDuties[k] = (byte)_settings.EvaluateCurve(curveTemps[k]);
            }

            UpdateFanCardsVisuals();
            UpdateFooterStatus();

            if (!_control.IsAvailable) return;

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                lock (_hwWriteLock)
                {
                    try
                    {
                        if (mode == "Auto")
                        {
                            for (int i = 0; i < _fanCount; i++) _lastAppliedDuty[i] = 0;
                            _control.SetFanSpeeds(0);
                        }
                        else if (mode == "Manual")
                        {
                            for (int i = 0; i < _fanCount; i++)
                            {
                                int target = perFan[i];
                                if (_lastAppliedDuty[i] != target)
                                {
                                    _lastAppliedDuty[i] = target;
                                    _control.SetFanSpeed(target, (byte)i);
                                }
                            }
                        }
                        else if (mode == "Curve")
                        {
                            if (curveTemps != null && curveDuties != null)
                            {
                                for (int i = 0; i < _fanCount; i++)
                                    _control.WriteHardwareCurve(i, curveTemps, curveDuties);
                                _lastAppliedDuty[0] = curveFallbackDuty;
                            }
                            else
                            {
                                for (int i = 0; i < _fanCount; i++)
                                {
                                    if (_lastAppliedDuty[i] != curveFallbackDuty)
                                    {
                                        _lastAppliedDuty[i] = curveFallbackDuty;
                                        _control.SetFanSpeed(curveFallbackDuty, (byte)i);
                                    }
                                }
                            }
                        }
                    }
                    catch { }
                }
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(UpdateFooterStatus));
            });
        }

        private void SeedDemoHistory()
        {
            DateTime now = DateTime.Now;
            for (int i = 24; i >= 0; i--)
            {
                double t = 51.0 + Math.Sin(i * 0.45) * 4.5 + Math.Cos(i * 0.23) * 2.2;
                double d = 46.0 + Math.Sin(i * 0.45) * 6.0;
                double r = 2100.0 + d * 24.0;
                _history.Add(new TelemetrySample(now.AddSeconds(-i * 2), t, r, d));
                _tempMin = Math.Min(_tempMin, t);
                _tempMax = Math.Max(_tempMax, t);
                _tempSum += t;
                _tempCount++;
            }
            _currentTemp = _history[_history.Count - 1].TempC;
            for (int i = 0; i < _fanCount; i++)
                _currentRpms[i] = (int)(2650 + i * 180);
            UpdateTelemetryViews();
        }

        private void PollTelemetryOnce(bool isTimer)
        {
            if (_control.IsAvailable)
            {
                if (_pollInFlight) return;
                _pollInFlight = true;
                System.Threading.ThreadPool.QueueUserWorkItem(delegate
                {
                    double cpuT = 0;
                    int[] rpms = new int[_fanCount];
                    int? gpuTemp = null, board = null, gpuVram = null;
                    try
                    {
                        lock (_hwWriteLock)
                        {
                            ulong t = _control.Thermal_Read_Cpu_Temperature();
                            if (t > 0 && t < 130) cpuT = (double)t;

                            List<int> speeds = _control.GetFanSpeeds();
                            for (int i = 0; i < _fanCount; i++)
                                rpms[i] = (i < speeds.Count) ? Math.Max(0, speeds[i]) : 0;

                            gpuTemp = _control.ReadGpuTemperatureSafe();
                            board = _control.ReadBoardTemperatureSafe();
                            gpuVram = _control.ReadGpuVramTemperatureSafe();
                        }
                    }
                    catch { }

                    Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
                    {
                        _pollInFlight = false;
                        if (cpuT > 0) _currentTemp = cpuT;
                        for (int i = 0; i < _fanCount; i++) _currentRpms[i] = rpms[i];
                        FinishTelemetrySample(gpuTemp, board, gpuVram);
                    }));
                });
                return;
            }

            // Smooth realistic preview simulation
            _demoPhase += 0.28;
            int targetDuty = _settings.Mode == "Manual"
                ? _settings.ClampDuty(_settings.FanSpeed)
                : (_settings.Mode == "Curve" ? _settings.EvaluateCurve(_currentTemp) : 48);

            double coolEffect = (targetDuty - 48) * 0.14;
            _currentTemp = Math.Max(36, Math.Min(92, 54.0 + Math.Sin(_demoPhase) * 6.5 + Math.Cos(_demoPhase * 0.43) * 3.0 - coolEffect));
            for (int i = 0; i < _fanCount; i++)
            {
                int targetRpm = (int)(650 + targetDuty * 46.5 + i * 190 + Math.Sin(_demoPhase * 1.7 + i) * 65);
                _currentRpms[i] = Math.Max(0, targetRpm);
            }
            FinishTelemetrySample(null, null, null);
        }

        private void FinishTelemetrySample(int? gpuTemp, int? board, int? gpuVram)
        {
            if (_control.IsAvailable)
            {
                List<string> extra = new List<string>();
                if (gpuTemp.HasValue) extra.Add("GPU " + gpuTemp.Value + "°C");
                if (board.HasValue) extra.Add("BOARD " + board.Value + "°C");
                if (gpuVram.HasValue && !gpuTemp.HasValue) extra.Add("VRAM " + gpuVram.Value + "°C");
                if (extra.Count > 0)
                {
                    _extraSensorText.Text = string.Join("   ·   ", extra);
                    _extraSensorText.Visibility = Visibility.Visible;
                }
                else if (_control.BackendName == "ATKACPI")
                {
                    _extraSensorText.Text = "dGPU Idle  ·  ATKACPI Direct";
                    _extraSensorText.Visibility = Visibility.Visible;
                }
            }

            // Apply curve mode with hysteresis (only needed for polling backends like WinIO)
            if (_settings.Mode == "Curve" && !_control.SupportsHardwareCurves)
            {
                if (Math.Abs(_currentTemp - _lastCurveTemp) >= _settings.CurveHysteresisC || _lastCurveTemp < -100)
                {
                    _lastCurveTemp = _currentTemp;
                    ApplyCurrentModeToHardware();
                }
            }

            // WinIO keep-alive: re-assert manual PWM duty every ~6s while Armoury Crate is running (off UI thread!)
            if (_control.IsAvailable && _control.BackendName == "WinIO" && _settings.Mode == "Manual" && _control.ArmouryCrateDetected)
            {
                _winIoKeepAliveTicks++;
                if (_winIoKeepAliveTicks >= 3)
                {
                    _winIoKeepAliveTicks = 0;
                    int[] targets = new int[_fanCount];
                    for (int i = 0; i < _fanCount; i++)
                        targets[i] = _settings.ClampDuty(_settings.SyncAllFans ? _settings.FanSpeed : _settings.PerFanSpeeds[i]);
                    System.Threading.ThreadPool.QueueUserWorkItem(delegate
                    {
                        lock (_hwWriteLock)
                        {
                            try
                            {
                                for (int i = 0; i < _fanCount; i++) _control.SetFanSpeed(targets[i], (byte)i);
                            }
                            catch { }
                        }
                    });
                }
            }
            else
            {
                _winIoKeepAliveTicks = 0;
            }

            if (_currentTemp > 0)
            {
                if (_currentTemp < _tempMin) _tempMin = _currentTemp;
                if (_currentTemp > _tempMax) _tempMax = _currentTemp;
                _tempSum += _currentTemp;
                _tempCount++;
            }

            double avgRpm = 0;
            for (int i = 0; i < _fanCount; i++) avgRpm += _currentRpms[i];
            if (_fanCount > 0) avgRpm /= _fanCount;

            double chartDuty = _settings.Mode == "Auto"
                ? Math.Min(100, avgRpm / 54.0)
                : (_settings.Mode == "Curve" ? _settings.EvaluateCurve(_currentTemp) : _settings.FanSpeed);

            _history.Add(new TelemetrySample(DateTime.Now, _currentTemp, avgRpm, chartDuty));
            if (_history.Count > 48) _history.RemoveAt(0);

            UpdateTelemetryViews();
        }

        private void UpdateTelemetryViews()
        {
            _tempDial.Temperature = _currentTemp;
            if (_tempCount > 0)
            {
                _statMinText.Text = Math.Round(_tempMin) + "°";
                _statAvgText.Text = Math.Round(_tempSum / _tempCount) + "°";
                _statPeakText.Text = Math.Round(_tempMax) + "°";
            }
            _sparkline.SetSamples(_history);
            if (_curveEditor != null) _curveEditor.CurrentTemperature = _currentTemp;
            if (_itachiPanel != null)
            {
                int activeDuty = _settings.Mode == "Curve" ? _settings.EvaluateCurve(_currentTemp) : (_settings.Mode == "Manual" ? _settings.FanSpeed : 0);
                bool changed = _itachiPanel.SetThermalState(_settings.Mode, _currentTemp, activeDuty);
                if (_backdrop != null) _backdrop.SetMode(_itachiPanel.CurrentMode);
                if (changed) StartOneShotAnim();
            }
            UpdateFanCardsVisuals();
            UpdateFooterStatus();

            if (_trayIcon != null)
            {
                int r0 = _fanCount > 0 ? _currentRpms[0] : 0;
                string tip = string.Format("KuroKaze  {0:0}°C | {1:N0} RPM", _currentTemp, r0);
                if (tip.Length > 63) tip = tip.Substring(0, 63);
                _trayIcon.Text = tip;
            }
        }

        private void RestartPollTimer()
        {
            if (_pollTimer != null)
            {
                _pollTimer.Stop();
                _pollTimer = null;
            }
            if (!_settings.AutoRefreshStats) return;

            _pollTimer = new DispatcherTimer();
            _pollTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(500, _settings.RefreshIntervalMs));
            _pollTimer.Tick += delegate { PollTelemetryOnce(true); };
            _pollTimer.Start();
        }

        private double _fanBurstRemaining = 0.0;

        private void StartOneShotAnim()
        {
            _fanBurstRemaining = 0.90;
            EnsureRenderLoop();
        }

        private void SetFanSpinActive(bool active)
        {
            for (int i = 0; i < _fanCards.Count; i++)
                _fanCards[i].Gauge.SetSpinActive(active);
        }

        private void EnsureRenderLoop()
        {
            if (_renderingHooked) return;
            if (!IsVisible || WindowState == WindowState.Minimized) return;
            _animClock.Restart();
            _lastFrameSec = 0.0;
            _renderingHooked = true;
            CompositionTarget.Rendering += OnCompositionFrame;
        }

        private void StopRenderLoop()
        {
            if (!_renderingHooked) return;
            _renderingHooked = false;
            CompositionTarget.Rendering -= OnCompositionFrame;
        }

        private void OnCompositionFrame(object sender, EventArgs e)
        {
            if (!IsVisible || WindowState == WindowState.Minimized)
            {
                StopRenderLoop();
                return;
            }

            double nowSec = _animClock.Elapsed.TotalSeconds;
            double dt = nowSec - _lastFrameSec;
            // Cap software-driven transitions at ~60 FPS to save CPU & GPU power on 144 Hz panels
            if (dt < 0.0155) return;
            _lastFrameSec = nowSec;
            if (dt > 0.05) dt = 0.016;

            bool keepRunning = false;

            if (_introOverlay != null && _introOverlay.Visibility == Visibility.Visible)
            {
                _introOverlay.Step(dt);
                keepRunning = true;
            }

            if (_itachiPanel != null && _itachiPanel.Step(dt))
            {
                keepRunning = true;
            }

            if (_fanBurstRemaining > 0.0)
            {
                _fanBurstRemaining -= dt;
                if (_activeTab == "Overview")
                {
                    _tempDial.StepAnimation(dt);
                    for (int i = 0; i < _fanCards.Count; i++)
                        _fanCards[i].Gauge.StepAnimation(dt);
                }
                keepRunning = true;
            }

            if (!keepRunning)
            {
                // Detach CompositionTarget.Rendering completely once intro/burst/hover settles!
                // Fan rotors keep spinning natively on WPF's GPU render thread via AnimationClock!
                StopRenderLoop();
            }
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            if (_demoMode) SeedDemoHistory();
            else
            {
                // Defer first EC/service poll off frame 0 so the opening 3D intro starts instantly at full FPS
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
                {
                    PollTelemetryOnce(false);
                }));
            }

            RestartPollTimer();

            // Vsync-locked GPU-accelerated loop (runs ONLY during startup intro, hover tilt, or 0.90s mode switch)
            EnsureRenderLoop();
        }

        // ---------------------------------------------------------------------
        // System Tray, Relaunch & Lifecycle
        // ---------------------------------------------------------------------
        private void SetupTrayIcon()
        {
            _trayIcon = new Forms.NotifyIcon();
            try
            {
                string icoPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "app.ico");
                if (File.Exists(icoPath)) _trayIcon.Icon = new Drawing.Icon(icoPath);
                else _trayIcon.Icon = Drawing.SystemIcons.Application;
            }
            catch
            {
                _trayIcon.Icon = Drawing.SystemIcons.Application;
            }

            Forms.ContextMenu menu = new Forms.ContextMenu();
            menu.MenuItems.Add("Show", delegate { RestoreFromTray(); });
            menu.MenuItems.Add("-");
            menu.MenuItems.Add("Auto (EC)", delegate { Dispatcher.Invoke(new Action(delegate { SetMode("Auto", true); })); });
            menu.MenuItems.Add("Balanced (60%)", delegate { Dispatcher.Invoke(new Action(delegate { ApplyPresetSpeed(60); })); });
            menu.MenuItems.Add("Turbo (99%)", delegate { Dispatcher.Invoke(new Action(delegate { ApplyPresetSpeed(_settings.ForbidUnsafeSettings ? 99 : 100); })); });
            menu.MenuItems.Add("-");
            menu.MenuItems.Add("Exit", delegate
            {
                _forceExit = true;
                _trayIcon.Visible = false;
                Close();
                Application.Current.Shutdown();
            });
            _trayIcon.ContextMenu = menu;
            _trayIcon.MouseClick += delegate(object s, Forms.MouseEventArgs me)
            {
                if (me.Button == Forms.MouseButtons.Left) RestoreFromTray();
            };
        }

        private void RestoreFromTray()
        {
            _trayIcon.Visible = false;
            Show();
            WindowState = WindowState.Normal;
            Activate();
        }

        private void RelaunchViaRunBat()
        {
            try
            {
                string bat = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "run.bat");
                if (File.Exists(bat))
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = bat;
                    psi.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                    _forceExit = true;
                    Close();
                }
            }
            catch { }
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_forceExit && _settings.MinimizeToTrayOnClose && IsVisible)
            {
                e.Cancel = true;
                _trayIcon.Visible = true;
                Hide();
                return;
            }

            if (_pollTimer != null) _pollTimer.Stop();
            SetFanSpinActive(false);
            StopRenderLoop();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }

            RestoreFansIfConfigured();
            _control.Dispose();
        }

        private void OnProcessExit(object sender, EventArgs e)
        {
            RestoreFansIfConfigured();
        }

        private void RestoreFansIfConfigured()
        {
            try
            {
                if (_settings.TurnOffControlOnExit && _control.IsAvailable)
                {
                    _control.SetFanSpeeds(0);
                }
            }
            catch { }
        }

        // Visual verification helper: renders all 3 tabs to PNG files cleanly
        public void RenderAllTabsToPng(string outDir)
        {
            Directory.CreateDirectory(outDir);
            string[] tabs = new string[] { "Overview", "Fan Curve", "Settings" };
            string[] files = new string[] { "tab_overview.png", "tab_curve.png", "tab_settings.png" };

            if (_control.IsAvailable)
            {
                PollTelemetryOnce(false);
            }
            else
            {
                SeedDemoHistory();
                _settings.Mode = "Manual";
                _settings.FanSpeed = 68;
                _settings.PerFanSpeeds[0] = 68;
                if (_fanCount > 1) _settings.PerFanSpeeds[1] = 68;
                _currentTemp = 64.0;
                if (_fanCount > 0) _currentRpms[0] = 3420;
                if (_fanCount > 1) _currentRpms[1] = 3680;
            }
            RefreshModeVisuals();
            RefreshPresetVisuals();
            SyncMasterControlsUI();
            UpdateTelemetryViews();
            _tempDial.StepAnimation(1.0);
            _tempDial.StepAnimation(1.0);
            for (int i = 0; i < _fanCards.Count; i++)
            {
                _fanCards[i].Gauge.StepAnimation(0.05);
            }

            Effect origEffect = _windowFrame.Effect;
            _windowFrame.Effect = null;

            // Render intro awakening splash snapshot first
            _introOverlay.SetTimeForPreview(1.18);
            _introOverlay.Visibility = Visibility.Visible;
            Size szIntro = new Size(1088, 658);
            _windowFrame.Width = szIntro.Width;
            _windowFrame.Height = szIntro.Height;
            _windowFrame.Measure(szIntro);
            _windowFrame.Arrange(new Rect(new Point(0, 0), szIntro));
            _windowFrame.UpdateLayout();
            RenderTargetBitmap rtbIntro = new RenderTargetBitmap((int)szIntro.Width, (int)szIntro.Height, 96, 96, PixelFormats.Pbgra32);
            rtbIntro.Render(_windowFrame);
            PngBitmapEncoder encIntro = new PngBitmapEncoder();
            encIntro.Frames.Add(BitmapFrame.Create(rtbIntro));
            using (FileStream fs = File.Create(System.IO.Path.Combine(outDir, "intro_splash.png")))
            {
                encIntro.Save(fs);
            }

            // Hide intro overlay for main tab renders
            _introOverlay.Visibility = Visibility.Collapsed;

            for (int i = 0; i < tabs.Length; i++)
            {
                SwitchTab(tabs[i]);
                Size sz = new Size(1088, 658);
                _windowFrame.Width = sz.Width;
                _windowFrame.Height = sz.Height;
                _windowFrame.Measure(sz);
                _windowFrame.Arrange(new Rect(new Point(0, 0), sz));
                _windowFrame.UpdateLayout();

                RenderTargetBitmap rtb = new RenderTargetBitmap((int)sz.Width, (int)sz.Height, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(_windowFrame);
                PngBitmapEncoder enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                using (FileStream fs = File.Create(System.IO.Path.Combine(outDir, files[i])))
                {
                    enc.Save(fs);
                }
            }

            // Also render a dedicated RAGE MODE (99%) snapshot for visual check
            _settings.Mode = "Manual";
            _settings.FanSpeed = 99;
            _settings.PerFanSpeeds[0] = 99;
            if (_fanCount > 1) _settings.PerFanSpeeds[1] = 99;
            _currentTemp = 82.0;
            if (_fanCount > 0) _currentRpms[0] = 5280;
            if (_fanCount > 1) _currentRpms[1] = 5420;
            SwitchTab("Overview");
            RefreshModeVisuals();
            RefreshPresetVisuals();
            SyncMasterControlsUI();
            UpdateTelemetryViews();
            _tempDial.StepAnimation(1.0);
            _tempDial.StepAnimation(1.0);
            _itachiPanel.SetBurstPreview(0.42); // Capture mid-burst shockwave + slash flash!
            for (int i = 0; i < _fanCards.Count; i++) _fanCards[i].Gauge.StepAnimation(0.05);
            Size szRage = new Size(1088, 658);
            _windowFrame.Width = szRage.Width;
            _windowFrame.Height = szRage.Height;
            _windowFrame.Measure(szRage);
            _windowFrame.Arrange(new Rect(new Point(0, 0), szRage));
            _windowFrame.UpdateLayout();
            RenderTargetBitmap rtbRage = new RenderTargetBitmap((int)szRage.Width, (int)szRage.Height, 96, 96, PixelFormats.Pbgra32);
            rtbRage.Render(_windowFrame);
            PngBitmapEncoder encRage = new PngBitmapEncoder();
            encRage.Frames.Add(BitmapFrame.Create(rtbRage));
            using (FileStream fs = File.Create(System.IO.Path.Combine(outDir, "tab_overview_rage.png")))
            {
                encRage.Save(fs);
            }

            _windowFrame.Effect = origEffect;
        }
    }
}
