using System;
using System.IO;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Life.lib;

namespace Life
{
    public partial class MainWindow : Window
    {
        // AerialStateObject exposes public fields, which System.Text.Json skips by default
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions { IncludeFields = true };

        private static readonly FilePickerFileType LifeFiles = new FilePickerFileType("life files")
        {
            Patterns = new[] { "*.life" }
        };

        private readonly Aerial _aerial;
        private readonly DispatcherTimer _timer;

        public MainWindow()
        {
            InitializeComponent();
            // DispatcherTimer ticks on the UI thread, so the model is never touched concurrently
            // by the timer and by user clicks, and ticks cannot overlap.
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Config.TimerInterval) };
            _timer.Tick += OnTimer;
            _aerial = new Aerial(Config.XDimension, Config.YDimension);
            _aerial.Sow(0.4);
            field.Aerial = _aerial;
            field.CellClicked += Cell_Click;
        }

        private void OnTimer(object sender, EventArgs e)
        {
            switch (_aerial.Step())
            {
                case StepResult.NORMAL:
                    console.Text = $"iteration {_aerial.Iteration}";
                    break;
                case StepResult.DEAD:
                    console.Text = $"no survivors at iteration {_aerial.Iteration}";
                    _timer.Stop();
                    break;
                case StepResult.CYCLING:
                    console.Text = $"deadlock at iteration {_aerial.Iteration}";
                    _timer.Stop();
                    break;
            }
            Repaint();
        }

        private void Repaint() => field.InvalidateVisual();

        private void Cell_Click(int x, int y)
        {
            _aerial.Set(x, y, !_aerial.Get(x, y));
            Repaint();
        }

        private void Start_Click(object sender, RoutedEventArgs e)
        {
            _timer.Start();
            OnTimer(sender, EventArgs.Empty);
        }

        private void Stop_Click(object sender, RoutedEventArgs e) => _timer.Stop();

        private void Clear_Click(object sender, RoutedEventArgs e)
        {
            _aerial.Clear();
            Repaint();
        }

        private void Random_Click(object sender, RoutedEventArgs e)
        {
            _aerial.Sow();
            Repaint();
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                DefaultExtension = "life",
                FileTypeChoices = new[] { LifeFiles, FilePickerFileTypes.All }
            });
            if (file == null) return;

            try
            {
                await using var stream = await file.OpenWriteAsync();
                stream.SetLength(0);
                await JsonSerializer.SerializeAsync(stream, _aerial.GetState(), JsonOptions);
                console.Text = "saved";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                console.Text = $"save failed: {ex.Message}";
            }
            finally
            {
                file.Dispose();
            }
        }

        private async void Load_Click(object sender, RoutedEventArgs e)
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                AllowMultiple = false,
                FileTypeFilter = new[] { LifeFiles, FilePickerFileTypes.All }
            });
            if (files.Count == 0) return;

            AerialStateObject state;
            try
            {
                await using var stream = await files[0].OpenReadAsync();
                state = await JsonSerializer.DeserializeAsync<AerialStateObject>(stream, JsonOptions);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
                                       || ex is JsonException || ex is NotSupportedException)
            {
                console.Text = $"load failed: {ex.Message}";
                return;
            }
            finally
            {
                files[0].Dispose();
            }

            _timer.Stop();
            if (!_aerial.LoadState(state))
            {
                console.Text = "load failed: incompatible version or corrupted field";
                return;
            }
            Repaint();
            console.Text = "loaded";
        }
    }
}
