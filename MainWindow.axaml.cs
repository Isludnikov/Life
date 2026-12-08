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
    private readonly Aerial _aerial;
    private readonly DispatcherTimer _timer;
    private readonly ObservableCollection<PatternChoice> _patterns = [PatternChoice.None];

    /// <summary>Set while "run N" computes in the background; the model must not be touched meanwhile.</summary>
    private CancellationTokenSource? _run;

    /// <summary>Makes the status text, so that it can be told again in another language.</summary>
    private Func<string>? _status;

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
        foreach (var preset in Presets.All) _patterns.Add(PatternChoice.Preset(preset));
        PatternInput.ItemsSource = _patterns;
        PatternInput.SelectedIndex = 0;
        ShowWorldSettings();

        LanguageInput.SelectedIndex = Equals(Loc.Instance.Culture, Loc.Russian) ? 1 : 0;
        Loc.Instance.CultureChanged += ShowLanguage;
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
        Loc.Instance.CultureChanged -= ShowLanguage;
        base.OnClosed(e);
    }

    private void Advance()
    {
        var result = _aerial.Step();
        if (result != StepResult.Normal) _timer.Stop();
        ShowStatus(result);
        Repaint();
    }

    private void ShowStatus(StepResult result)
    {
        var key = result switch
        {
            StepResult.Normal => "StatusIteration",
            StepResult.Dead => "StatusDead",
            StepResult.Cycling => "StatusCycling",
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, null),
        };
        SetStatus(key, _aerial.Iteration);
    }

    /// <summary>Shows a text of <see cref="Strings"/> filled in with the arguments, and again after the language changes.</summary>
    private void SetStatus(string key, params object?[] args) => SetStatus(() => Loc.Instance.Format(key, args));

    private void SetStatus(Func<string> text)
    {
        _status = text;
        Status.Text = text();
    }

    /// <summary>Shows a message that was made in one language, such as an error from Life.Core.</summary>
    private void SetStatusText(string text) => SetStatus(() => text);

    private PatternChoice? SelectedChoice => PatternInput.SelectedItem as PatternChoice;

    /// <summary>Tells the texts made in code again in the new language; the bound ones update themselves.</summary>
    private void ShowLanguage()
    {
        foreach (var choice in _patterns) choice.Refresh();
        // The figure in hand keeps its turn, only its name changes.
        if (SelectedChoice is { IsPreset: true } selected && Field.StampPattern is { } pattern)
        {
            Field.StampPattern = pattern.WithName(selected.Title);
        }
        Status.Text = _status?.Invoke() ?? "";
    }

    private void Language_Changed(object? sender, SelectionChangedEventArgs e) =>
        Loc.Instance.Choose(LanguageInput.SelectedIndex == 1 ? Loc.Russian : Loc.English);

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
            if (_aerial.Stamp(pattern, x, y, out var error)) SetStatus("Placed", (object?)SelectedChoice ?? pattern.Name);
            else SetStatusText(error);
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
            SetStatus("RunFailed", ex.Message);
        }
    }

    /// <summary>Computes the given number of iterations in the background, showing progress in the status.</summary>
    private async Task RunAsync()
    {
        if (IterationsInput.Value is not { } value)
        {
            SetStatus("EnterIterations");
            return;
        }

        _timer.Stop();
        var iterations = (int)value;
        var target = _aerial.Iteration + iterations;
        using var run = new CancellationTokenSource();
        var token = run.Token;
        // Iteration is an int, so reading it while the background thread steps is safe.
        var progress = new DispatcherTimer(TimeSpan.FromMilliseconds(200), DispatcherPriority.Normal,
            (_, _) => SetStatus("Computing", _aerial.Iteration, target));
        _run = run;
        SetBusy(true);
        progress.Start();
        try
        {
            var result = await Task.Run(() => _aerial.Run(iterations, token));
            if (token.IsCancellationRequested) SetStatus("StoppedAt", _aerial.Iteration);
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
            SetStatus("EnterSize");
            return;
        }

        _timer.Stop();
        _aerial.Resize((int)height, (int)width);
        SetStatus("FieldSize", _aerial.YDimension, _aerial.XDimension);
        Repaint();
    }

    private void Torus_Changed(object? sender, RoutedEventArgs e)
    {
        var toroidal = TorusInput.IsChecked == true;
        if (toroidal == _aerial.IsToroidal) return;

        _aerial.IsToroidal = toroidal;
        SetStatus(toroidal ? "EdgesWrap" : "EdgesWalls");
        Repaint();
    }

    private void Pattern_Changed(object? sender, SelectionChangedEventArgs e)
    {
        var choice = SelectedChoice;
        var pattern = choice?.Stamp;
        Field.StampPattern = pattern;
        if (pattern != null) ShowPatternReady(choice!, pattern);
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
            SetStatus("TypeDigits");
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
            choice = PatternChoice.Custom(pattern);
            _patterns.Add(choice);
        }
        // Selecting the entry that is already selected raises no change, so set the stamp directly too.
        PatternInput.SelectedItem = choice;
        Field.StampPattern = pattern;
        ShowPatternReady(choice, pattern);
    }

    // The choice, not the name, goes into the text: it names the figure in the language of the moment.
    private void ShowPatternReady(PatternChoice choice, Pattern pattern) =>
        SetStatus("PatternReady", choice, pattern.Columns, pattern.Rows);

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
            SetStatus("ImportFailed", ex.Message);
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
            SetStatus("SaveFailed", ex.Message);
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
            SetStatus("LoadFailed", ex.Message);
        }
    }

    private async Task ImportAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = [RleFiles(), FilePickerFileTypes.All],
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
            FileTypeChoices = [LifeFiles(), FilePickerFileTypes.All],
        });
        if (file == null) return;

        await using var stream = await file.OpenWriteAsync();
        stream.SetLength(0);
        await AerialStateSerializer.SaveAsync(stream, _aerial.GetState());
        SetStatus("Saved");
    }

    private async Task LoadAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = [LifeFiles(), FilePickerFileTypes.All],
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
            SetStatus("LoadFailed", error);
            return;
        }
        ShowWorldSettings();
        Repaint();
        SetStatus("Loaded", _aerial.YDimension, _aerial.XDimension, _aerial.Iteration);
    }

    private static FilePickerFileType LifeFiles() => new(Loc.Instance["LifeFiles"]) { Patterns = ["*.life"] };

    private static FilePickerFileType RleFiles() => new(Loc.Instance["RlePatterns"]) { Patterns = ["*.rle"] };
}
