using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace CleanupAll.App.Controls;

public partial class CircularGauge : UserControl
{
    public CircularGauge() { InitializeComponent(); Loaded += (_, _) => UpdateArc(); SizeChanged += (_, _) => UpdateArc(); }

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(CircularGauge), new PropertyMetadata(0d, OnValueChanged));
    public static readonly DependencyProperty DisplayValueProperty = DependencyProperty.Register(nameof(DisplayValue), typeof(double), typeof(CircularGauge), new PropertyMetadata(0d, OnDisplayValueChanged));
    public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(nameof(Size), typeof(double), typeof(CircularGauge), new PropertyMetadata(140d, OnVisualChanged));
    public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(nameof(StrokeThickness), typeof(double), typeof(CircularGauge), new PropertyMetadata(12d, OnVisualChanged));
    public static readonly DependencyProperty ProgressBrushProperty = DependencyProperty.Register(nameof(ProgressBrush), typeof(Brush), typeof(CircularGauge), new PropertyMetadata(new SolidColorBrush(Color.FromRgb(47,124,246))));
    public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(nameof(TrackBrush), typeof(Brush), typeof(CircularGauge), new PropertyMetadata(new SolidColorBrush(Color.FromRgb(230,237,245))));
    public static readonly DependencyProperty InnerBrushProperty = DependencyProperty.Register(nameof(InnerBrush), typeof(Brush), typeof(CircularGauge), new PropertyMetadata(new SolidColorBrush(Color.FromRgb(248,251,255))));
    public static readonly DependencyProperty CenterTextProperty = DependencyProperty.Register(nameof(CenterText), typeof(string), typeof(CircularGauge), new PropertyMetadata("0%"));
    public static readonly DependencyProperty SubTextProperty = DependencyProperty.Register(nameof(SubText), typeof(string), typeof(CircularGauge), new PropertyMetadata(""));
    public static readonly DependencyProperty CenterFontSizeProperty = DependencyProperty.Register(nameof(CenterFontSize), typeof(double), typeof(CircularGauge), new PropertyMetadata(28d));

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double DisplayValue { get => (double)GetValue(DisplayValueProperty); set => SetValue(DisplayValueProperty, value); }
    public double Size { get => (double)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    public double StrokeThickness { get => (double)GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }
    public Brush ProgressBrush { get => (Brush)GetValue(ProgressBrushProperty); set => SetValue(ProgressBrushProperty, value); }
    public Brush TrackBrush { get => (Brush)GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }
    public Brush InnerBrush { get => (Brush)GetValue(InnerBrushProperty); set => SetValue(InnerBrushProperty, value); }
    public string CenterText { get => (string)GetValue(CenterTextProperty); set => SetValue(CenterTextProperty, value); }
    public string SubText { get => (string)GetValue(SubTextProperty); set => SetValue(SubTextProperty, value); }
    public double CenterFontSize { get => (double)GetValue(CenterFontSizeProperty); set => SetValue(CenterFontSizeProperty, value); }

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not CircularGauge g) return;
        var from = g.DisplayValue;
        var to = e.NewValue is double v ? Math.Clamp(v, 0, 100) : 0;
        if (Math.Abs(from - to) < 0.01) { g.DisplayValue = to; return; }
        var anim = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(350)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        g.BeginAnimation(DisplayValueProperty, anim, HandoffBehavior.SnapshotAndReplace);
    }

    private static void OnDisplayValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => (d as CircularGauge)?.UpdateArc();
    private static void OnVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => (d as CircularGauge)?.UpdateArc();

    private void UpdateArc()
    {
        if (ArcPath is null) return;
        double pct = Math.Clamp(DisplayValue, 0, 100);
        double size = Size;
        double stroke = StrokeThickness;
        double r = (size - stroke) / 2;
        var center = new Point(size / 2, size / 2);
        if (pct <= 0.001) { ArcPath.Data = Geometry.Empty; return; }
        if (pct >= 99.999) pct = 99.999;
        double angle = pct / 100.0 * 360.0;
        double start = -90;
        double end = start + angle;
        static Point Pt(Point c, double rr, double deg) { double rad = deg * Math.PI / 180.0; return new Point(c.X + rr * Math.Cos(rad), c.Y + rr * Math.Sin(rad)); }
        Point p1 = Pt(center, r, start);
        Point p2 = Pt(center, r, end);
        var fig = new PathFigure { StartPoint = p1, IsClosed = false, IsFilled = false };
        fig.Segments.Add(new ArcSegment(p2, new Size(r, r), 0, angle > 180, SweepDirection.Clockwise, true));
        var geo = new PathGeometry();
        geo.Figures.Add(fig);
        geo.Freeze();
        ArcPath.Data = geo;
    }
}
