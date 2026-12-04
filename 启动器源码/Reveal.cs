using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace CodexOpening
{
    /// <summary>
    /// Second-stage overlay. A per-pixel transparent layered window: everything outside
    /// the expanding central hexagon of the OpenAI Blossom is dark midnight (#05050D),
    /// and the central hexagon itself is a real transparent hole that zooms toward the
    /// viewer, flying straight through the logo into the live Codex window.
    /// All coordinates are in the 1644x1030 space of the intro video and are stretched
    /// with the window exactly like MediaElement.Stretch.Fill.
    /// </summary>
    internal sealed class RevealWindow : Window
    {
        private const double VW = RevealGeometry.VideoW;
        private const double VH = RevealGeometry.VideoH;
        private const double CX = VW / 2.0;
        private const double CY = VH / 2.0;

        // Matches the exact final frame (f=653, t=10.8833s, zoom=2.3822, dz/dt=3.8576/s) of codex-opening.mp4
        private const double LogoRH = 58.0;
        private const double HoleR = 51.5;
        private const double DUR = 0.88;
        private const double S0 = 2.3822;
        private const double S1 = 25.0;
        // s(u) = S0 * exp(B1*u + B2*u^2), where B1 = 3.8576 * DUR / S0 = 1.4250, B2 = ln(S1/S0) - B1
        private const double B1 = 1.4250;
        private const double B2 = 0.9258;

        private readonly Canvas _root;
        private readonly ScaleTransform _zoomScale;
        private readonly Path _backdrop;
        private readonly Path _veil;
        private readonly Path _hexRim;
        private readonly Path _logoGlowOuter;
        private readonly Path _logoGlowInner;
        private readonly Path _logoCore;
        private readonly Stopwatch _sw = new Stopwatch();
        private IntPtr _hwnd;
        private int _px, _py, _pw, _ph;
        private bool _running;
        private bool _warmed;
        private bool _clockStarted;
        private int _warmupFrames;

        public Action Done;
        public Action FirstFrame;
        public double TimeScale = 1.0;

        public RevealWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = 0; Top = 0; Width = 640; Height = 400;
            Opacity = 0;
            Title = "Codex";

            _root = new Canvas { Width = VW, Height = VH, Background = Brushes.Transparent };

            TransformGroup logoTf = new TransformGroup();
            _zoomScale = new ScaleTransform(S0, S0, 0, 0);
            logoTf.Children.Add(_zoomScale);
            logoTf.Children.Add(new TranslateTransform(CX, CY));

            // Central regular hexagon (pointy top, matching inner hole of OpenAI Blossom)
            PathGeometry hexHole = BuildHexagon(HoleR);
            hexHole.Transform = logoTf;

            // Backdrop outside the central hexagon: pure uniform #05050D (no radial halo)
            GeometryGroup backdropGeom = new GeometryGroup { FillRule = FillRule.EvenOdd };
            backdropGeom.Children.Add(new RectangleGeometry(new Rect(-40000, -40000, 80000, 80000)));
            backdropGeom.Children.Add(hexHole);

            _backdrop = new Path
            {
                Data = backdropGeom,
                Fill = new SolidColorBrush(Color.FromRgb(5, 5, 13)),
                IsHitTestVisible = false
            };
            _root.Children.Add(_backdrop);

            // Logo & interior portal layer: centered at (CX, CY) and scaled uniformly by _zoomScale
            // so nothing ever clips to t=0 layout bounds.
            Canvas logoCanvas = new Canvas { Width = 0, Height = 0, RenderTransform = _zoomScale, IsHitTestVisible = false };
            Canvas.SetLeft(logoCanvas, CX);
            Canvas.SetTop(logoCanvas, CY);
            _root.Children.Add(logoCanvas);

            // Interior dark veil inside the central hex: starts opaque at t=0 (pixel-matched to video end),
            // then melts away smoothly as the portal opens onto the live Codex window.
            _veil = new Path
            {
                Data = BuildHexagon(HoleR + 0.5),
                Fill = new SolidColorBrush(Color.FromRgb(5, 5, 13)),
                IsHitTestVisible = false,
                Opacity = 1.0
            };
            logoCanvas.Children.Add(_veil);

            _hexRim = new Path
            {
                Data = BuildHexagon(HoleR + 1.2),
                Stroke = new SolidColorBrush(Color.FromArgb(140, 210, 225, 255)),
                StrokeThickness = 1.6,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false,
                Opacity = 0.0
            };
            logoCanvas.Children.Add(_hexRim);

            // Exact 6-fold OpenAI Blossom geometry with matching 15-degree rainbow gradient
            PathGeometry blossomGeom = BuildOpenAIBlossom(LogoRH);
            LinearGradientBrush rainbow = MakeLogoRainbowBrush();

            _logoGlowOuter = new Path
            {
                Data = blossomGeom,
                Stroke = rainbow,
                StrokeThickness = 28.0,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false,
                Opacity = 0.06
            };
            _logoGlowInner = new Path
            {
                Data = blossomGeom,
                Stroke = rainbow,
                StrokeThickness = 20.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false,
                Opacity = 0.12
            };
            _logoCore = new Path
            {
                Data = blossomGeom,
                Stroke = rainbow,
                StrokeThickness = 15.6,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false,
                Opacity = 1.0
            };

            logoCanvas.Children.Add(_logoGlowOuter);
            logoCanvas.Children.Add(_logoGlowInner);
            logoCanvas.Children.Add(_logoCore);

            Viewbox vb = new Viewbox { Stretch = Stretch.Fill, Child = _root };
            Content = vb;
        }

        private static Point Rot2D(Point p, double deg)
        {
            double a = deg * Math.PI / 180.0;
            double ca = Math.Cos(a), sa = Math.Sin(a);
            return new Point(p.X * ca - p.Y * sa, p.X * sa + p.Y * ca);
        }

        private static PathGeometry BuildHexagon(double radius)
        {
            PathGeometry pg = new PathGeometry { FillRule = FillRule.Nonzero };
            PathFigure pf = new PathFigure { IsClosed = true, IsFilled = true };
            for (int k = 0; k < 6; k++)
            {
                double a = (-90.0 + k * 60.0) * Math.PI / 180.0;
                Point pt = new Point(radius * Math.Cos(a), radius * Math.Sin(a));
                if (k == 0) pf.StartPoint = pt;
                else pf.Segments.Add(new LineSegment(pt, true));
            }
            pg.Figures.Add(pf);
            return pg;
        }

        private static PathGeometry BuildOpenAIBlossom(double rH)
        {
            // Exact closed-form 6-fold OpenAI Blossom matching render_opening.py
            double a4 = 150.0 * Math.PI / 180.0;
            double a5 = -150.0 * Math.PI / 180.0;
            double a0 = -90.0 * Math.PI / 180.0;

            Point v4 = new Point(Math.Cos(a4), Math.Sin(a4));
            Point v5 = new Point(Math.Cos(a5), Math.Sin(a5));
            Point v0 = new Point(Math.Cos(a0), Math.Sin(a0));

            Vector u1 = v5 - v4; u1.Normalize();
            Vector u2 = v0 - v5; u2.Normalize();

            Point O0 = new Point(-0.528, -1.584);
            const double R = 1.300;
            Point O1 = Rot2D(O0, 60.0);
            Vector dVec = O1 - O0;
            double d = dVec.Length;
            double half = d / 2.0;
            double h = Math.Sqrt(R * R - half * half);
            Point mid = new Point((O0.X + O1.X) * 0.5, (O0.Y + O1.Y) * 0.5);
            Vector u = dVec / d;
            Vector perp = new Vector(-u.Y, u.X);
            Point pa = mid + perp * h;
            Point pb = mid - perp * h;
            Point pOut = (pa.X * pa.X + pa.Y * pa.Y) > (pb.X * pb.X + pb.Y * pb.Y) ? pa : pb;

            // Solve u1 * L + u2 * t = pOut - v5
            Vector rhs = pOut - v5;
            double det = u1.X * u2.Y - u1.Y * u2.X;
            double L = (rhs.X * u2.Y - rhs.Y * u2.X) / det;

            Point b0 = v5 + u1 * L;
            Point pPrev = Rot2D(pOut, -60.0);

            PathGeometry pg = new PathGeometry();
            for (int k = 0; k < 6; k++)
            {
                double ang = k * 60.0;
                Point sv0 = Rot2D(v4, ang);
                Point sb = Rot2D(b0, ang);
                Point sc = Rot2D(pOut, ang);
                Point spPrev = Rot2D(pPrev, ang);

                sv0 = new Point(sv0.X * rH, sv0.Y * rH);
                sb = new Point(sb.X * rH, sb.Y * rH);
                sc = new Point(sc.X * rH, sc.Y * rH);
                spPrev = new Point(spPrev.X * rH, spPrev.Y * rH);

                // Inner hex + tangent leg
                PathFigure legFig = new PathFigure { StartPoint = sv0, IsClosed = false, IsFilled = false };
                legFig.Segments.Add(new LineSegment(sb, true));
                legFig.Segments.Add(new LineSegment(sc, true));
                pg.Figures.Add(legFig);

                // Outer circular arc (clockwise from spPrev to sc, ~140 deg < 180 deg)
                PathFigure arcFig = new PathFigure { StartPoint = spPrev, IsClosed = false, IsFilled = false };
                arcFig.Segments.Add(new ArcSegment(sc, new Size(R * rH, R * rH), 0.0, false, SweepDirection.Clockwise, true));
                pg.Figures.Add(arcFig);
            }
            return pg;
        }

        private static LinearGradientBrush MakeLogoRainbowBrush()
        {
            // Matches render_opening.py logo_colors_for_pts:
            // proj = (x*0.96 + y*0.28) / (3.1 * 58), u = clamp(0.45 + 0.50*proj, 0, 0.96)
            LinearGradientBrush lgb = new LinearGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                StartPoint = new Point(-155.35, -45.31),
                EndPoint = new Point(176.06, 51.35)
            };
            lgb.GradientStops.Add(new GradientStop(Color.FromRgb( 78, 108, 240), 0.00));
            lgb.GradientStops.Add(new GradientStop(Color.FromRgb(130,  78, 228), 0.16));
            lgb.GradientStops.Add(new GradientStop(Color.FromRgb(206,  80, 168), 0.34));
            lgb.GradientStops.Add(new GradientStop(Color.FromRgb(232,  94, 132), 0.48));
            lgb.GradientStops.Add(new GradientStop(Color.FromRgb(244, 158,  82), 0.64));
            lgb.GradientStops.Add(new GradientStop(Color.FromRgb(174, 210, 102), 0.78));
            lgb.GradientStops.Add(new GradientStop(Color.FromRgb( 92, 220, 172), 0.90));
            lgb.GradientStops.Add(new GradientStop(Color.FromRgb( 78, 208, 232), 1.00));
            lgb.Freeze();
            return lgb;
        }

        private static double Smooth(double x)
        {
            x = x < 0 ? 0 : (x > 1 ? 1 : x);
            return x * x * (3 - 2 * x);
        }

        private static double Clamp01(double x) { return x < 0 ? 0 : (x > 1 ? 1 : x); }

        public void PlacePixels(int x, int y, int w, int h)
        {
            _px = x; _py = y; _pw = w; _ph = h;
        }

        private double DpiScale()
        {
            try
            {
                uint dpi = Native.GetDpiForWindow(_hwnd);
                if (dpi > 0) return dpi / 96.0;
            }
            catch { }
            return 1.0;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            int ex = Native.GetWindowLong(_hwnd, Native.GWL_EXSTYLE);
            ex |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TRANSPARENT;
            Native.SetWindowLong(_hwnd, Native.GWL_EXSTYLE, ex);
        }

        /// <summary>
        /// Pre-creates and composes the layered window at Opacity=0 while the intro
        /// video is still playing so the hand-off has zero allocation or GPU stall.
        /// </summary>
        public void Prewarm()
        {
            if (_warmed || _running) return;
            _warmed = true;
            Apply(0);
            Opacity = 0;
            double sc = DpiScale();
            Left = _px / sc; Top = _py / sc; Width = _pw / sc; Height = _ph / sc;
            Show();
            if (_hwnd != IntPtr.Zero)
            {
                Native.SetWindowPos(_hwnd, new IntPtr(-1), _px, _py, _pw, _ph, Native.SWP_NOACTIVATE);
            }
        }

        public void Start()
        {
            if (_running) return;
            _running = true;
            double sc = DpiScale();
            Left = _px / sc; Top = _py / sc; Width = _pw / sc; Height = _ph / sc;
            if (!IsVisible) Show();
            Native.SetWindowPos(_hwnd, new IntPtr(-1), _px, _py, _pw, _ph, Native.SWP_NOACTIVATE);
            Apply(0);
            Opacity = 1;
            _warmupFrames = _warmed ? 1 : 2;
            _clockStarted = false;
            CompositionTarget.Rendering += OnRenderFrame;
        }

        private void OnRenderFrame(object sender, EventArgs e)
        {
            if (_warmupFrames > 0)
            {
                _warmupFrames--;
                return;
            }
            if (!_clockStarted)
            {
                _clockStarted = true;
                _sw.Restart();
                if (FirstFrame != null) FirstFrame();
            }
            double t = _sw.Elapsed.TotalSeconds * TimeScale;
            Apply(t);
            if (t >= DUR)
            {
                CompositionTarget.Rendering -= OnRenderFrame;
                Opacity = 0;
                if (Done != null) Done();
            }
        }

        private void Apply(double t)
        {
            double u = Clamp01(t / DUR);
            double s = S0 * Math.Exp(B1 * u + B2 * u * u);
            _zoomScale.ScaleX = s;
            _zoomScale.ScaleY = s;

            // Central hexagon interior opens smoothly from opaque dark (#0B0D1A) to fully clear live UI
            _veil.Opacity = 1.0 - Smooth(t / 0.24);

            // Subtle bright edge shimmer along the expanding hex doorway
            double rimA = Smooth(t / 0.10) * (1.0 - Smooth((u - 0.30) / 0.45));
            _hexRim.Opacity = 0.55 * rimA;

            // Gentle fade on the outer edges right as the logo leaves the screen
            double tailFade = 1.0 - Smooth((u - 0.80) / 0.20);
            _backdrop.Opacity = tailFade;
            _logoCore.Opacity = tailFade;
            _logoGlowInner.Opacity = 0.12 * tailFade;
            _logoGlowOuter.Opacity = 0.06 * tailFade;
        }
    }
}
