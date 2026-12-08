using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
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

    /// <summary>Set while "run N" computes in the background; the model must not be touched meanwhile.</summary>
    private CancellationTokenSource? _run;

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
        IterationsInput.Minimum = 1;
        IterationsInput.Maximum = Config.MaxRunIterations;
        foreach (var preset in Presets.All) _patterns.Add(new PatternChoice(preset));
        PatternInput.ItemsSource = _patterns;
        PatternInput.SelectedIndex = 0;
        ShowWorldSettings();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || _run != null || Field.StampPattern is not { } pattern) return;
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

    protected override void OnClosed(EventArgs e)
    {
        _run?.Cancel();
        base.OnClosed(e);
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

    private void Stop_Click(object? sender, RoutedEventArgs e)
    {
        _timer.Stop();
        _run?.Cancel();
    }

    private void Step_Click(object? sender, RoutedEventArgs e)
    {
        _timer.Stop();
        Advance();
    }

    // ReSharper disable once AsyncVoidEventHandlerMethod
    private async void Run_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            await RunAsync();
        }
        catch (Exception ex)
        {
            Status.Text = $"run failed: {ex.Message}";
        }
    }

    /// <summary>Computes the given number of iterations in the background, showing progress in the status.</summary>
    private async Task RunAsync()
    {
        if (IterationsInput.Value is not { } value)
        {
            Status.Text = "enter the number of iterations";
            return;
        }

        _timer.Stop();
        var iterations = (int)value;
        var target = _aerial.Iteration + iterations;
        using var run = new CancellationTokenSource();
        var token = run.Token;
        // Iteration is an int, so reading it while the background thread steps is safe.
        var progress = new DispatcherTimer(TimeSpan.FromMilliseconds(200), DispatcherPriority.Normal,
            (_, _) => Status.Text = $"computing: iteration {_aerial.Iteration} of {target}");
        _run = run;
        SetBusy(true);
        progress.Start();
        try
        {
            var result = await Task.Run(() => _aerial.Run(iterations, token));
            if (token.IsCancellationRequested) Status.Text = $"stopped at iteration {_aerial.Iteration}";
            else ShowStatus(result);
        }
        finally
        {
            progress.Stop();
            _run = null;
            SetBusy(false);
            Repaint();
        }
    }

    /// <summary>While a run computes, only stop stays enabled, so the model is touched by one thread at a time.</summary>
    private void SetBusy(bool busy)
    {
        Field.IsEnabled = !busy;
        foreach (var control in Sidebar.Children)
        {
            if (control != SimulationButtons && control != Status) control.IsEnabled = !busy;
        }
        StartButton.IsEnabled = !busy;
        StepButton.IsEnabled = !busy;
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

    private void Digits_Click(object? sender, RoutedEventArgs e) => WriteDigits();

    private void Digits_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        WriteDigits();
        e.Handled = true;
    }

    /// <summary>Turns the typed number into a figure in a 5x7 font and picks it for stamping.</summary>
    private void WriteDigits()
    {
        var digits = DigitsInput.Text?.Trim() ?? "";
        if (digits.Length == 0 || !digits.All(char.IsAsciiDigit))
        {
            Status.Text = "type digits 0-9 to write them on the field";
            return;
        }
        AddPattern(DigitFont.ToPattern(digits));
        // Leave the box, so that R, F and Esc turn and drop the figure.
        Field.Focus();
    }

    /// <summary>Puts a figure into the pattern list, or picks the one of that name already there, ready to stamp.</summary>
    private void AddPattern(Pattern pattern)
    {
        var choice = _patterns.FirstOrDefault(c => c.Pattern?.Name == pattern.Name && SameCells(c.Pattern, pattern));
        if (choice == null)
        {
            choice = new PatternChoice(pattern);
            _patterns.Add(choice);
        }
        // Selecting the entry that is already selected raises no change, so set the stamp directly too.
        PatternInput.SelectedItem = choice;
        Field.StampPattern = pattern;
        Status.Text = $"{pattern.Name} ({pattern.Columns}x{pattern.Rows}): click the field to place";
    }

    private static bool SameCells(Pattern a, Pattern b) =>
        a.Rows == b.Rows && a.Columns == b.Columns && a.AliveCells().SequenceEqual(b.AliveCells());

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

        AddPattern(pattern);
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
