using System.Globalization;

namespace FuelTracker.Controls;

/// <summary>A small line chart of efficiency over recent fill-ups or charges, with a dashed average line.</summary>
public class EfficiencyChartView : GraphicsView
{
    public static readonly BindableProperty ValuesProperty = BindableProperty.Create(
        nameof(Values), typeof(IReadOnlyList<double>), typeof(EfficiencyChartView), propertyChanged: Redraw);

    public static readonly BindableProperty LineColorProperty = BindableProperty.Create(
        nameof(LineColor), typeof(Color), typeof(EfficiencyChartView), Colors.Teal, propertyChanged: Redraw);

    public static readonly BindableProperty TextColorProperty = BindableProperty.Create(
        nameof(TextColor), typeof(Color), typeof(EfficiencyChartView), Colors.Gray, propertyChanged: Redraw);

    readonly ChartDrawable _drawable = new();

    public EfficiencyChartView()
    {
        Drawable = _drawable;
        BackgroundColor = Colors.Transparent;
        HeightRequest = 140;
    }

    public IReadOnlyList<double>? Values
    {
        get => (IReadOnlyList<double>?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public Color LineColor
    {
        get => (Color)GetValue(LineColorProperty);
        set => SetValue(LineColorProperty, value);
    }

    public Color TextColor
    {
        get => (Color)GetValue(TextColorProperty);
        set => SetValue(TextColorProperty, value);
    }

    static void Redraw(BindableObject bindable, object oldValue, object newValue)
    {
        var chart = (EfficiencyChartView)bindable;
        chart._drawable.Values = chart.Values;
        chart._drawable.LineColor = chart.LineColor;
        chart._drawable.TextColor = chart.TextColor;
        chart.Invalidate();
    }

    sealed class ChartDrawable : IDrawable
    {
        const float LabelWidth = 44;
        const float Padding = 10;

        public IReadOnlyList<double>? Values { get; set; }

        public Color LineColor { get; set; } = Colors.Teal;

        public Color TextColor { get; set; } = Colors.Gray;

        public void Draw(ICanvas canvas, RectF rect)
        {
            if (Values is not { Count: >= 2 } values)
            {
                return;
            }

            var plot = new RectF(rect.X + LabelWidth, rect.Y + Padding, rect.Width - LabelWidth - Padding, rect.Height - 2 * Padding);
            double actualMin = values.Min(), actualMax = values.Max();
            var spread = Math.Max(actualMax - actualMin, Math.Abs(actualMax) * 0.05 + 0.1);
            var min = actualMin - spread * 0.15;
            var max = actualMax + spread * 0.15;

            PointF At(int index, double value) => new(
                plot.X + plot.Width * index / (values.Count - 1),
                (float)(plot.Bottom - (value - min) / (max - min) * plot.Height));

            // Min and max labels with faint guide lines.
            canvas.FontColor = TextColor;
            canvas.FontSize = 11;
            canvas.StrokeColor = TextColor.WithAlpha(0.25f);
            canvas.StrokeSize = 1;
            foreach (var value in actualMax > actualMin ? new[] { actualMax, actualMin } : [actualMax])
            {
                var y = At(0, value).Y;
                canvas.DrawLine(plot.X, y, plot.Right, y);
                canvas.DrawString(value.ToString("N1", CultureInfo.CurrentCulture),
                    rect.X, y - 8, LabelWidth - 6, 16, HorizontalAlignment.Right, VerticalAlignment.Center);
            }

            // Average.
            var averageY = At(0, values.Average()).Y;
            canvas.StrokeColor = LineColor.WithAlpha(0.6f);
            canvas.StrokeDashPattern = [4, 4];
            canvas.DrawLine(plot.X, averageY, plot.Right, averageY);
            canvas.StrokeDashPattern = null;

            // Line and points.
            var path = new PathF();
            path.MoveTo(At(0, values[0]));
            for (var i = 1; i < values.Count; i++)
            {
                path.LineTo(At(i, values[i]));
            }

            canvas.StrokeColor = LineColor;
            canvas.StrokeSize = 2.5f;
            canvas.StrokeLineJoin = LineJoin.Round;
            canvas.DrawPath(path);

            canvas.FillColor = LineColor;
            for (var i = 0; i < values.Count; i++)
            {
                canvas.FillCircle(At(i, values[i]), i == values.Count - 1 ? 4.5f : 3f);
            }
        }
    }
}
