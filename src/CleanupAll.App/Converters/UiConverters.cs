using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using CleanupAll.Core.Models;

namespace CleanupAll.App.Converters;

public sealed class ActionStatusToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var status = value is ActionStatus a ? a : ActionStatus.Pending;
        var key = parameter as string ?? "Foreground";
        var (fg, bg, border) = status switch
        {
            ActionStatus.Success => ("#1E7A39", "#EAF7EE", "#CFE7D6"),
            ActionStatus.Partial => ("#1E5FCC", "#EDF4FF", "#D7E7FF"),
            ActionStatus.Running => ("#1E5FCC", "#EDF4FF", "#D7E7FF"),
            ActionStatus.NeedsAdmin => ("#8A5600", "#FFF7E8", "#F0DFC7"),
            ActionStatus.Failed => ("#B3261E", "#FDECEC", "#F2CACA"),
            ActionStatus.Skipped => ("#5D6D7E", "#F3F6FA", "#E0E7EF"),
            _ => ("#5D6D7E", "#F3F6FA", "#E0E7EF")
        };
        var hex = key switch { "Background" => bg, "Border" => border, _ => fg };
        return (SolidColorBrush)(new BrushConverter().ConvertFrom(hex)!);
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var b = value is bool v && v;
        if (Invert) b = !b;
        return b ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => string.IsNullOrWhiteSpace(value as string) ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class PercentToDashConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        double pct = 0;
        if (value is double d) pct = d;
        else if (value is int i) pct = i;
        else if (value is float f) pct = f;
        pct = Math.Clamp(pct, 0, 100);
        var circumference = parameter is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var c) ? c : 264.0; // 2*pi*42
        var dash = circumference * pct / 100.0;
        return new DoubleCollection { dash, Math.Max(0.001, circumference - dash) };
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class ProgressToArcGeometryConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        double pct = value switch { double d => d, int i => i, float f => f, _ => 0 };
        pct = Math.Clamp(pct, 0, 100);
        double size = 120;
        double stroke = 12;
        if (parameter is string p)
        {
            var parts = p.Split(',');
            if (parts.Length > 0) double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out size);
            if (parts.Length > 1) double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out stroke);
        }
        double r = (size - stroke) / 2;
        var center = new Point(size / 2, size / 2);
        if (pct <= 0.001)
            return Geometry.Empty;
        if (pct >= 99.999)
            pct = 99.999;
        double angle = pct / 100.0 * 360.0;
        double start = -90;
        double end = start + angle;
        Point p1 = PointAt(center, r, start);
        Point p2 = PointAt(center, r, end);
        bool large = angle > 180;
        var fig = new PathFigure { StartPoint = p1, IsClosed = false, IsFilled = false };
        fig.Segments.Add(new ArcSegment(p2, new Size(r, r), 0, large, SweepDirection.Clockwise, true));
        var geo = new PathGeometry();
        geo.Figures.Add(fig);
        geo.Freeze();
        return geo;
    }
    static Point PointAt(Point c, double r, double deg)
    {
        double rad = deg * Math.PI / 180.0;
        return new Point(c.X + r * Math.Cos(rad), c.Y + r * Math.Sin(rad));
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class ZeroToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        int count = value switch { int i => i, long l => (int)l, double d => (int)d, _ => 0 };
        var show = Invert ? count == 0 : count > 0;
        return show ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class IntEqualsToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var v = value is int i ? i : -1;
        var p = parameter is string s && int.TryParse(s, out var pi) ? pi : -999;
        return v == p ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
