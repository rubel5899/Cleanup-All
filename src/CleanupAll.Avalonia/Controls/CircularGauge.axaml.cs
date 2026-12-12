using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace CleanupAll.App.Controls;

public sealed partial class CircularGauge : UserControl
{
    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<CircularGauge, double>(nameof(Value));
    public static readonly StyledProperty<double> DisplayValueProperty = AvaloniaProperty.Register<CircularGauge, double>(nameof(DisplayValue));
    public static readonly StyledProperty<double> SizeProperty = AvaloniaProperty.Register<CircularGauge, double>(nameof(Size), 140);
    public static readonly StyledProperty<double> StrokeThicknessProperty = AvaloniaProperty.Register<CircularGauge, double>(nameof(StrokeThickness), 12);
    public static readonly StyledProperty<IBrush> ProgressBrushProperty = AvaloniaProperty.Register<CircularGauge, IBrush>(nameof(ProgressBrush), new SolidColorBrush(Color.Parse("#2F7CF6")));
    public static readonly StyledProperty<IBrush> TrackBrushProperty = AvaloniaProperty.Register<CircularGauge, IBrush>(nameof(TrackBrush), new SolidColorBrush(Color.Parse("#E6EDF5")));
    public static readonly StyledProperty<IBrush> InnerBrushProperty = AvaloniaProperty.Register<CircularGauge, IBrush>(nameof(InnerBrush), new SolidColorBrush(Color.Parse("#F8FBFF")));
    public static readonly StyledProperty<string> CenterTextProperty = AvaloniaProperty.Register<CircularGauge, string>(nameof(CenterText), "0%");
    public static readonly StyledProperty<string> SubTextProperty = AvaloniaProperty.Register<CircularGauge, string>(nameof(SubText), "");
    public static readonly StyledProperty<double> CenterFontSizeProperty = AvaloniaProperty.Register<CircularGauge, double>(nameof(CenterFontSize), 28);

    private readonly DispatcherTimer _anim;
    private double _animFrom;
    private double _animTo;
    private long _animStart;

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double DisplayValue { get => GetValue(DisplayValueProperty); set => SetValue(DisplayValueProperty, value); }
    public double Size { get => GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    public double StrokeThickness { get => GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }
    public IBrush ProgressBrush { get => GetValue(ProgressBrushProperty); set => SetValue(ProgressBrushProperty, value); }
    public IBrush TrackBrush { get => GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }
    public IBrush InnerBrush { get => GetValue(InnerBrushProperty); set => SetValue(InnerBrushProperty, value); }
    public string CenterText { get => GetValue(CenterTextProperty); set => SetValue(CenterTextProperty, value); }
    public string SubText { get => GetValue(SubTextProperty); set => SetValue(SubTextProperty, value); }
    public double CenterFontSize { get => GetValue(CenterFontSizeProperty); set => SetValue(CenterFontSizeProperty, value); }

    public CircularGauge()
    {
        InitializeComponent();
        _anim = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Normal, OnAnimTick);
        UpdateVisuals();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValueProperty)
        {
            _animFrom = DisplayValue;
            _animTo = Math.Clamp(Value, 0, 100);
            _animStart = Environment.TickCount64;
            _anim.Start();
        }
        else if (change.Property == DisplayValueProperty || change.Property == SizeProperty || change.Property == StrokeThicknessProperty
            || change.Property == ProgressBrushProperty || change.Property == TrackBrushProperty || change.Property == InnerBrushProperty
            || change.Property == CenterTextProperty || change.Property == SubTextProperty || change.Property == CenterFontSizeProperty)
        {
            UpdateVisuals();
        }
    }

    private void OnAnimTick(object? sender, EventArgs e)
    {
        double t = (Environment.TickCount64 - _animStart) / 350.0;
        if (t >= 1)
        {
            DisplayValue = _animTo;
            _anim.Stop();
            return;
        }
        double eased = 1.0 - Math.Pow(1.0 - t, 3);
        DisplayValue = _animFrom + (_animTo - _animFrom) * eased;
    }

    private void UpdateVisuals()
    {
        double size = Size;
        double stroke = StrokeThickness;
        double diameter = Math.Max(1, size - stroke);
        Track.Width = diameter;
        Track.Height = diameter;
        Track.Stroke = TrackBrush;
        Track.StrokeThickness = stroke;
        ArcPath.Width = size;
        ArcPath.Height = size;
        ArcPath.Stroke = ProgressBrush;
        ArcPath.StrokeThickness = stroke;
        ArcPath.StrokeLineCap = PenLineCap.Round;
        ArcPath.Data = BuildArc(size, stroke, DisplayValue);
        Inner.Width = Math.Max(1, size - 36);
        Inner.Height = Math.Max(1, size - 36);
        Inner.Fill = InnerBrush;
        CenterTextBlock.Text = CenterText;
        CenterTextBlock.FontSize = CenterFontSize;
        SubTextBlock.Text = SubText;
    }

    private static StreamGeometry BuildArc(double size, double stroke, double pctValue)
    {
        double pct = Math.Clamp(pctValue, 0, 100);
        if (pct <= 0.001) return new StreamGeometry();
        if (pct >= 99.999) pct = 99.999;
        double r = (size - stroke) / 2;
        var center = new Point(size / 2, size / 2);
        double angle = pct / 100.0 * 360.0;
        double start = -90;
        double end = start + angle;
        Point p1 = PointAt(center, r, start);
        Point p2 = PointAt(center, r, end);
        bool large = angle > 180;
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(p1, false);
            ctx.ArcTo(p2, new Size(r, r), 0, large, SweepDirection.Clockwise, true);
            ctx.EndFigure(false);
        }
        return geo;
    }

    private static Point PointAt(Point c, double r, double deg)
    {
        double rad = deg * Math.PI / 180.0;
        return new Point(c.X + r * Math.Cos(rad), c.Y + r * Math.Sin(rad));
    }
}
