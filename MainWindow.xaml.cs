using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Life.lib;
using Microsoft.Win32;

namespace Life
{
    /// <summary>
    /// Логика взаимодействия для MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        // AerialStateObject exposes public fields, which System.Text.Json skips by default
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions { IncludeFields = true };

        private readonly Aerial _aerial;
        private readonly DispatcherTimer _timer;
        private Button[,] _buttonArray;
        public MainWindow()
        {
            InitializeComponent();
            // DispatcherTimer ticks on the UI thread, so the model is never touched concurrently
            // by the timer and by user clicks, and ticks cannot overlap.
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Config.TimerInterval) };
            _timer.Tick += OnTimer;
            _aerial = new Aerial(Config.XDimension, Config.YDimension);
            CreateEnvironment();
            _aerial.Sow(0.4);
            Repaint();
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
        private void Repaint()
        {
            for (var k = 0; k < _aerial.XDimension; k++)
            {
                for (var j = 0; j < _aerial.YDimension; j++)
                {
                    RepaintCell(k, j);
                }
            }
        }
        private void RepaintCell(int x, int y)
        {
            _buttonArray[x, y].Background = _aerial.Get(x, y) ? Brushes.Black : Brushes.White;
        }
        private void CreateEnvironment()
        {
            _buttonArray = new Button[_aerial.XDimension, _aerial.YDimension];

            cells.Children.Clear();
            cells.RowDefinitions.Clear();
            cells.ColumnDefinitions.Clear();

            // X runs along rows, Y along columns.
            for (var i = 0; i < _aerial.XDimension; i++)
            {
                cells.RowDefinitions.Add(new RowDefinition());
            }

            for (var i = 0; i < _aerial.YDimension; i++)
            {
                cells.ColumnDefinitions.Add(new ColumnDefinition());
            }

            for (var i = 0; i < _aerial.XDimension; i++)
            {
                for (var j = 0; j < _aerial.YDimension; j++)
                {
                    var button = new Button
                    {
                        Tag = new Locator(i, j)
                    };
                    button.Click += Slave_Click;
                    cells.Children.Add(button);
                    Grid.SetRow(button, i);
                    Grid.SetColumn(button, j);
                    _buttonArray[i, j] = button;
                }
            }
        }

        private void Slave_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button btn) || !(btn.Tag is Locator locator)) return;

            _aerial.Set(locator.X, locator.Y, !_aerial.Get(locator.X, locator.Y));
            RepaintCell(locator.X, locator.Y);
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
        private void Save_Click(object sender, RoutedEventArgs e)
        {
            var saveFileDialog1 = new SaveFileDialog
            {
                DefaultExt = "life",
                Filter = "life files (*.life)|*.life|All files (*.*)|*.*",
                FilterIndex = 1,
                RestoreDirectory = true
            };

            if (saveFileDialog1.ShowDialog() != true) return;

            try
            {
                var json = JsonSerializer.Serialize(_aerial.GetState(), JsonOptions);
                File.WriteAllText(saveFileDialog1.FileName, json);
                console.Text = "saved";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                console.Text = $"save failed: {ex.Message}";
            }
        }
        private void Load_Click(object sender, RoutedEventArgs e)
        {
            var openFileDialog1 = new OpenFileDialog
            {
                CheckFileExists = true,
                CheckPathExists = true,
                DefaultExt = "life",
                Filter = "life files (*.life)|*.life|All files (*.*)|*.*",
                FilterIndex = 1,
                RestoreDirectory = true
            };

            if (openFileDialog1.ShowDialog() != true) return;

            AerialStateObject state;
            try
            {
                var text = File.ReadAllText(openFileDialog1.FileName);
                state = JsonSerializer.Deserialize<AerialStateObject>(text, JsonOptions);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
                                       || ex is JsonException || ex is NotSupportedException)
            {
                console.Text = $"load failed: {ex.Message}";
                return;
            }

            _timer.Stop();
            if (!_aerial.LoadState(state))
            {
                console.Text = "load failed: incompatible version or corrupted field";
                return;
            }
            CreateEnvironment();
            Repaint();
            console.Text = "loaded";
        }
    }
}
