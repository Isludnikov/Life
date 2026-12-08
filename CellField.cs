using System;
using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Life.Core;

namespace Life;

/// <summary>
/// Draws the whole field in one pass and turns pointer presses into cell coordinates.
/// X runs along rows (vertical axis), Y along columns (horizontal axis).
/// </summary>
public class CellField : Control
{
    private static readonly IPen GridPen = new Pen(Brushes.LightGray, 1);

    private Aerial? _aerial;

    public event Action<int, int>? CellClicked;

    public Aerial? Aerial
    {
        get => _aerial;
        set
        {
            _aerial = value;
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
                if (aerial.Get(x, y))
                {
                    context.FillRectangle(Brushes.Black,
                        new Rect(origin.X + y * cell, origin.Y + x * cell, cell, cell));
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
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (!TryGetLayout(out var aerial, out var cell, out var origin)) return;

        var position = e.GetPosition(this);
        var x = (int)Math.Floor((position.Y - origin.Y) / cell);
        var y = (int)Math.Floor((position.X - origin.X) / cell);
        if (x < 0 || x >= aerial.XDimension || y < 0 || y >= aerial.YDimension) return;

        e.Handled = true;
        CellClicked?.Invoke(x, y);
    }

    // Square cells, as large as fit, with the field centered in the control.
    private bool TryGetLayout([NotNullWhen(true)] out Aerial? aerial, out double cell, out Point origin)
    {
        aerial = _aerial;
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
