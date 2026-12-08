using System;
using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Life.Core;

namespace Life;

/// <summary>
/// Draws the whole field in one pass and turns pointer presses into cell coordinates.
/// X runs along rows (vertical axis), Y along columns (horizontal axis).
/// While a <see cref="StampPattern"/> is set, a preview of it follows the pointer.
/// </summary>
public class CellField : Control
{
    private static readonly IPen GridPen = new Pen(Brushes.LightGray);
    private static readonly IPen EdgePen = new Pen(Brushes.DimGray, 3);
    private static readonly IBrush PreviewBrush = new ImmutableSolidColorBrush(Color.FromArgb(0x90, 0x1E, 0x90, 0xFF));

    private (int x, int y)? _hover;

    public event Action<int, int>? CellClicked;

    /// <summary>Raised on a right click while a pattern is being stamped.</summary>
    public event Action? StampCancelled;

    public Aerial? Aerial
    {
        get;
        set
        {
            field = value;
            InvalidateVisual();
        }
    }

    public Pattern? StampPattern
    {
        get;
        set
        {
            field = value;
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.White, new Rect(Bounds.Size));
        if (!TryGetLayout(out var aerial, out var cell, out var origin)) return;

        var rows = aerial.XDimension;
        var columns = aerial.YDimension;

        for (var x = 0; x < rows; x++)
        {
            for (var y = 0; y < columns; y++)
            {
                if (aerial.Get(x, y)) context.FillRectangle(Brushes.Black, CellRect(origin, cell, x, y));
            }
        }

        if (StampPattern is { } pattern && _hover is var (hx, hy))
        {
            var (ox, oy) = pattern.Origin(hx, hy);
            foreach (var (px, py) in pattern.AliveCells())
            {
                if (aerial.TryPlace(ox + px, oy + py, out var x, out var y))
                {
                    context.FillRectangle(PreviewBrush, CellRect(origin, cell, x, y));
                }
            }
        }

        var width = columns * cell;
        var height = rows * cell;
        for (var x = 0; x <= rows; x++)
        {
            var py = origin.Y + x * cell;
            context.DrawLine(GridPen, new Point(origin.X, py), new Point(origin.X + width, py));
        }
        for (var y = 0; y <= columns; y++)
        {
            var px = origin.X + y * cell;
            context.DrawLine(GridPen, new Point(px, origin.Y), new Point(px, origin.Y + height));
        }

        // A plane ends at a hard wall; a torus has no edges to mark.
        if (!aerial.IsToroidal) context.DrawRectangle(null, EdgePen, new Rect(origin, new Size(width, height)));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var properties = e.GetCurrentPoint(this).Properties;
        if (properties.IsRightButtonPressed && StampPattern != null)
        {
            e.Handled = true;
            StampCancelled?.Invoke();
            return;
        }
        if (!properties.IsLeftButtonPressed) return;
        if (!TryGetCell(e.GetPosition(this), out var x, out var y)) return;

        e.Handled = true;
        CellClicked?.Invoke(x, y);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        (int x, int y)? hover = TryGetCell(e.GetPosition(this), out var x, out var y) ? (x, y) : null;
        if (hover == _hover) return;

        _hover = hover;
        if (StampPattern != null) InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _hover = null;
        if (StampPattern != null) InvalidateVisual();
    }

    private static Rect CellRect(Point origin, double cell, int x, int y) =>
        new(origin.X + y * cell, origin.Y + x * cell, cell, cell);

    private bool TryGetCell(Point position, out int x, out int y)
    {
        x = y = 0;
        if (!TryGetLayout(out var aerial, out var cell, out var origin)) return false;

        x = (int)Math.Floor((position.Y - origin.Y) / cell);
        y = (int)Math.Floor((position.X - origin.X) / cell);
        return x >= 0 && x < aerial.XDimension && y >= 0 && y < aerial.YDimension;
    }

    // Square cells, as large as fit, with the field centered in the control.
    private bool TryGetLayout([NotNullWhen(true)] out Aerial? aerial, out double cell, out Point origin)
    {
        aerial = Aerial;
        cell = 0;
        origin = default;
        if (aerial == null) return false;

        cell = Math.Min(Bounds.Width / aerial.YDimension, Bounds.Height / aerial.XDimension);
        if (cell <= 0) return false;

        origin = new Point((Bounds.Width - cell * aerial.YDimension) / 2,
                           (Bounds.Height - cell * aerial.XDimension) / 2);
        return true;
    }
}
