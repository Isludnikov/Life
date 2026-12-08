using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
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

    private static readonly FilePickerFileType RleFiles = new("RLE patterns")
    {
        Patterns = ["*.rle"],
    };

    private readonly Aerial _aerial;
    private readonly DispatcherTimer _timer;
    private readonly ObservableCollection<PatternChoice> _patterns = [PatternChoice.None];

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
        Field.CellClicked += Field_CellClicked;
        Field.StampCancelled += StopStamping;

        foreach (var input in new[] { WidthInput, HeightInput })
        {
            input.Minimum = Config.MinDimension;
            input.Maximum = Config.MaxDimension;
        }
        foreach (var preset in Presets.All) _patterns.Add(new PatternChoice(preset));
        PatternInput.ItemsSource = _patterns;
        PatternInput.SelectedIndex = 0;
        ShowWorldSettings();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || Field.StampPattern is not { } pattern) return;
        // Leave the keys alone while the user types into a box.
        if (e.Source is TextBox) return;

        switch (e.Key)
        {
            case Key.Escape:
                StopStamping();
                break;
            case Key.R:
                Field.StampPattern = pattern.Rotate();
                break;
            case Key.F:
                Field.StampPattern = pattern.FlipHorizontal();
                break;
            default:
                return;
        }
        e.Handled = true;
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

    /// <summary>Puts the field's size and edges into the inputs.</summary>
    private void ShowWorldSettings()
    {
        WidthInput.Value = _aerial.YDimension;
        HeightInput.Value = _aerial.XDimension;
        TorusInput.IsChecked = _aerial.IsToroidal;
    }

    private void Field_CellClicked(int x, int y)
    {
        if (Field.StampPattern is { } pattern)
        {
            Status.Text = _aerial.Stamp(pattern, x, y, out var error) ? $"placed {pattern.Name}" : error;
        }
        else
        {
            _aerial.Set(x, y, !_aerial.Get(x, y));
        }
        Repaint();
    }

    private void StopStamping() => PatternInput.SelectedIndex = 0;

    private void Start_Click(object? sender, RoutedEventArgs e)
    {
        _timer.Start();
        Advance();
    }

    private void Stop_Click(object? sender, RoutedEventArgs e) => _timer.Stop();

    private void Step_Click(object? sender, RoutedEventArgs e)
    {
        _timer.Stop();
        Advance();
    }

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

    private void ApplySize_Click(object? sender, RoutedEventArgs e)
    {
        if (WidthInput.Value is not { } width || HeightInput.Value is not { } height)
        {
            Status.Text = "enter width and height";
            return;
        }

        _timer.Stop();
        _aerial.Resize((int)height, (int)width);
        Status.Text = $"field is {_aerial.YDimension}x{_aerial.XDimension}";
        Repaint();
    }

    private void Torus_Changed(object? sender, RoutedEventArgs e)
    {
        var toroidal = TorusInput.IsChecked == true;
        if (toroidal == _aerial.IsToroidal) return;

        _aerial.IsToroidal = toroidal;
        Status.Text = toroidal ? "edges wrap around" : "edges are walls";
        Repaint();
    }

    private void Pattern_Changed(object? sender, SelectionChangedEventArgs e)
    {
        var pattern = (PatternInput.SelectedItem as PatternChoice)?.Pattern;
        Field.StampPattern = pattern;
        if (pattern != null) Status.Text = $"{pattern.Name} ({pattern.Columns}x{pattern.Rows}): click the field to place";
    }

    private void Rotate_Click(object? sender, RoutedEventArgs e)
    {
        if (Field.StampPattern is { } pattern) Field.StampPattern = pattern.Rotate();
    }

    private void Flip_Click(object? sender, RoutedEventArgs e)
    {
        if (Field.StampPattern is { } pattern) Field.StampPattern = pattern.FlipHorizontal();
    }

    // Event handlers have to return void; every exception is caught here, so none escapes the async void.
    // ReSharper disable once AsyncVoidEventHandlerMethod
    private async void Import_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            await ImportAsync();
        }
        catch (Exception ex)
        {
            Status.Text = $"import failed: {ex.Message}";
        }
    }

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

    private async Task ImportAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = [RleFiles, FilePickerFileTypes.All],
        });
        if (files.Count == 0) return;

        Pattern pattern;
        using (var file = files[0])
        {
            await using var stream = await file.OpenReadAsync();
            using var reader = new StreamReader(stream);
            pattern = Rle.ParseFile(await reader.ReadToEndAsync(), Path.GetFileNameWithoutExtension(file.Name));
        }

        var choice = new PatternChoice(pattern);
        _patterns.Add(choice);
        PatternInput.SelectedItem = choice;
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

        AerialState state;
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
        ShowWorldSettings();
        Repaint();
        Status.Text = $"loaded {_aerial.YDimension}x{_aerial.XDimension}, iteration {_aerial.Iteration}";
    }

    /// <summary>An entry of the pattern list; <see cref="None"/> means clicks toggle single cells.</summary>
    private sealed class PatternChoice(Pattern? pattern)
    {
        public static readonly PatternChoice None = new(null);

        public Pattern? Pattern { get; } = pattern;

        public override string ToString() => Pattern?.Name ?? "— single cells —";
    }
}
