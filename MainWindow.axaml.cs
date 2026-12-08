using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Life.Core;

namespace Life;

public partial class MainWindow : Window
{
    private static readonly FilePickerFileType LifeFiles = new("life files")
    {
        Patterns = ["*.life"],
    };

    private readonly Aerial _aerial;
    private readonly DispatcherTimer _timer;

    public MainWindow()
    {
        InitializeComponent();
        // DispatcherTimer ticks on the UI thread, so the model is never touched concurrently
        // by the timer and by user clicks, and ticks cannot overlap.
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Config.TimerInterval) };
        _timer.Tick += (_, _) => Advance();
        _aerial = new Aerial(Config.XDimension, Config.YDimension);
        _aerial.Sow(0.4);
        Field.Aerial = _aerial;
        Field.CellClicked += ToggleCell;
    }

    private void Advance()
    {
        var result = _aerial.Step();
        if (result != StepResult.Normal) _timer.Stop();
        ShowStatus(result);
        Repaint();
    }

    private void ShowStatus(StepResult result) => Status.Text = result switch
    {
        StepResult.Normal => $"iteration {_aerial.Iteration}",
        StepResult.Dead => $"no survivors at iteration {_aerial.Iteration}",
        StepResult.Cycling => $"deadlock at iteration {_aerial.Iteration}",
        _ => throw new ArgumentOutOfRangeException(nameof(result), result, null),
    };

    private void Repaint() => Field.InvalidateVisual();

    private void ToggleCell(int x, int y)
    {
        _aerial.Set(x, y, !_aerial.Get(x, y));
        Repaint();
    }

    private void Start_Click(object? sender, RoutedEventArgs e)
    {
        _timer.Start();
        Advance();
    }

    private void Stop_Click(object? sender, RoutedEventArgs e) => _timer.Stop();

    private void Clear_Click(object? sender, RoutedEventArgs e)
    {
        _aerial.Clear();
        Repaint();
    }

    private void Random_Click(object? sender, RoutedEventArgs e)
    {
        _aerial.Sow();
        Repaint();
    }

    // Event handlers have to return void; every exception is caught here, so none escapes the async void.
    // ReSharper disable once AsyncVoidEventHandlerMethod
    private async void Save_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            await SaveAsync();
        }
        catch (Exception ex)
        {
            Status.Text = $"save failed: {ex.Message}";
        }
    }

    // ReSharper disable once AsyncVoidEventHandlerMethod
    private async void Load_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            await LoadAsync();
        }
        catch (Exception ex)
        {
            Status.Text = $"load failed: {ex.Message}";
        }
    }

    private async Task SaveAsync()
    {
        using var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            DefaultExtension = "life",
            FileTypeChoices = [LifeFiles, FilePickerFileTypes.All],
        });
        if (file == null) return;

        await using var stream = await file.OpenWriteAsync();
        stream.SetLength(0);
        await AerialStateSerializer.SaveAsync(stream, _aerial.GetState());
        Status.Text = "saved";
    }

    private async Task LoadAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = [LifeFiles, FilePickerFileTypes.All],
        });
        if (files.Count == 0) return;

        AerialState? state;
        using (var file = files[0])
        {
            await using var stream = await file.OpenReadAsync();
            state = await AerialStateSerializer.LoadAsync(stream);
        }

        _timer.Stop();
        if (!_aerial.LoadState(state, out var error))
        {
            Status.Text = $"load failed: {error}";
            return;
        }
        Repaint();
        Status.Text = "loaded";
    }
}
