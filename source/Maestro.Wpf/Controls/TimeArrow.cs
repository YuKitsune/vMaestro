using System.Windows;
using System.Windows.Media;
using VatSysExtensions.Controls;

namespace Maestro.Wpf.Controls;

/// <summary>
/// The arrow of a <see cref="TimeControl"/> button: an outlined triangle, or two outlined triangles for the buttons
/// that change the time by 5 minutes.
/// </summary>
public class TimeArrow : FrameworkElement
{
    const double ArrowWidth = 9;
    const double ArrowHeight = 9;
    const double StrokeThickness = 1;

    public static readonly DependencyProperty DirectionProperty =
        DependencyProperty.Register(
            nameof(Direction),
            typeof(Direction),
            typeof(TimeArrow),
            new FrameworkPropertyMetadata(Direction.Up, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsDoubleProperty =
        DependencyProperty.Register(
            nameof(IsDouble),
            typeof(bool),
            typeof(TimeArrow),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Brush),
            typeof(TimeArrow),
            new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// <see cref="VatSysExtensions.Controls.Direction.Up"/> or <see cref="VatSysExtensions.Controls.Direction.Down"/>.
    /// </summary>
    public Direction Direction
    {
        get => (Direction)GetValue(DirectionProperty);
        set => SetValue(DirectionProperty, value);
    }

    /// <summary>
    /// <c>true</c> to draw two triangles.
    /// </summary>
    public bool IsDouble
    {
        get => (bool)GetValue(IsDoubleProperty);
        set => SetValue(IsDoubleProperty, value);
    }

    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => new(ArrowWidth, ArrowHeight);

    protected override void OnRender(DrawingContext drawingContext)
    {
        var pen = new Pen(Foreground, StrokeThickness);

        // Draw the arrow that points down. For an arrow that points up, flip it.
        if (Direction == Direction.Up)
            drawingContext.PushTransform(new ScaleTransform(1, -1, ArrowWidth / 2, ArrowHeight / 2));

        if (IsDouble)
        {
            DrawTriangle(drawingContext, pen, top: 0, height: ArrowHeight / 2);
            DrawTriangle(drawingContext, pen, top: ArrowHeight / 2, height: ArrowHeight / 2);
        }
        else
        {
            // The single triangle is as high as one of the double triangles, at the vertical center
            DrawTriangle(drawingContext, pen, top: ArrowHeight / 4, height: ArrowHeight / 2);
        }

        if (Direction == Direction.Up)
            drawingContext.Pop();
    }

    // Draws a triangle that points down. The base is at the top. The half pixel offsets put the 1 pixel lines on whole
    // pixels.
    static void DrawTriangle(DrawingContext drawingContext, Pen pen, double top, double height)
    {
        var halfStroke = StrokeThickness / 2;
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(new Point(halfStroke, top + halfStroke), isFilled: false, isClosed: true);
            context.LineTo(new Point(ArrowWidth - halfStroke, top + halfStroke), isStroked: true, isSmoothJoin: false);
            context.LineTo(new Point(ArrowWidth / 2, top + height - halfStroke), isStroked: true, isSmoothJoin: false);
        }

        geometry.Freeze();
        drawingContext.DrawGeometry(null, pen, geometry);
    }
}
