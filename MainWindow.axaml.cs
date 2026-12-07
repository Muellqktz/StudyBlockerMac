using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace StudyBlockerMac;

public partial class MainWindow : Window
{
    private int _freeTimeDuration = 5400;
    private int _studyTimeDuration = 9000;
    private int _secondsLeft;
    private bool _isStudyMode;
    private bool _allowClose = false;

    private DispatcherTimer _timer = null!;
    private Random _random = new Random();

    private readonly string[] _catPhrases =
    {
        "Мяу! Отдыхай с умом — скоро снова штурмуем РИКЗ! 🐾",
        "Я поправил очки и слежу за временем. Наслаждайся перерывом!",
        "100 баллов на ЦТ и ЦЭ сами себя не наберут, но перерыв — это святое.",
        "Не забудь попить водички и размять спину перед тестами!",
        "Погладила кота — плюс 5 баллов к удаче на экзамене! 🧡",
        "Кликай сколько угодно, часики всё равно тикают 😉",
        "Не забудь записать новый результат пробника в трекер баллов! 📊"
    };

    private readonly string[] _blockedMac =
    {
        "Safari", "Google Chrome", "Firefox", "Opera", "Brave Browser", "Yandex",
        "Telegram", "Discord", "Steam", "RobloxPlayer", "Activity Monitor", "Terminal"
    };

    private readonly string _savePath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StudyBlockerMacState.txt");

    private readonly string _scoresPath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StudyBlockerScores.txt");

    private readonly Hashtable _targets = new Hashtable
    {
        { "Русский язык", 85 },
        { "Математика", 85 },
        { "Физика", 80 },
        { "Белорусский язык", 85 },
        { "Английский язык", 85 }
    };

    private Border _setupScreen = null!;
    private Grid _freeTimeScreen = null!;
    private Grid _scoresScreen = null!;
    private Grid _studyScreen = null!;

    private NumericUpDown _numStudyHours = null!;
    private NumericUpDown _numStudyMins = null!;
    private NumericUpDown _numFreeHours = null!;
    private NumericUpDown _numFreeMins = null!;
    private CheckBox _chkStartWithStudy = null!;

    private TextBlock _freeTimerText = null!;
    private ProgressBar _freeProgressBar = null!;
    private TextBlock _catSpeechText = null!;
    private TextBlock _studyStatusText = null!;
    private MacWebView _macBrowser = null!;

    private Window _overlayWindow = null!;
    private TextBlock _overlayTimerText = null!;
    private bool _overlayHiddenByUser = false;

    private ComboBox _cmbSubject = null!;
    private NumericUpDown _numScore = null!;
    private NumericUpDown _numTarget = null!;
    private TextBlock _trackerStatsText = null!;
    private Canvas _chartCanvas = null!;

    public MainWindow()
    {
        this.Title = "StudyBlocker • Твой напарник по ЦТ/ЦЭ";
        this.Width = 840;
        this.Height = 500;
        this.WindowStartupLocation = WindowStartupLocation.CenterScreen;

        try
        {
            this.FontFamily = new FontFamily("avares://StudyBlockerMac/Assets/font.ttf#Roboto Slab");
        }
        catch { }

        this.Background = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.Parse("#FCA67A"), 0.0),
                new GradientStop(Color.Parse("#9E7387"), 1.0)
            }
        };

        this.Styles.Add(new Style(x => x.OfType(typeof(TextBox)))
        {
            Setters =
            {
                new Setter(TextBox.ForegroundProperty, Brush.Parse("#261622")),
                new Setter(TextBox.CaretBrushProperty, Brush.Parse("#261622")),
                new Setter(TextBox.SelectionBrushProperty, Brush.Parse("#FCA67A"))
            }
        });

        this.Styles.Add(new Style(x => x.OfType(typeof(ComboBox)))
        {
            Setters =
            {
                new Setter(ComboBox.ForegroundProperty, Brush.Parse("#261622"))
            }
        });

        this.Closing += (s, e) =>
        {
            if (e.CloseReason == WindowCloseReason.OSShutdown)
                return;

            if (!_allowClose && !_setupScreen.IsVisible)
                e.Cancel = true;
        };


        this.KeyDown += (s, e) =>
        {
            bool mods = e.KeyModifiers.HasFlag(KeyModifiers.Meta) && e.KeyModifiers.HasFlag(KeyModifiers.Alt);
            if ((mods && e.Key == Key.Back) || (mods && e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.X))
                EmergencyExit();
        };

        BuildUI();
        SetupOverlayWidget();
        LoadOrShowSetup();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += Timer_Tick;
        _timer.Start();
    }

    private Button CreatePlumButton(string text, double width = double.NaN, double height = 42)
    {
        var btn = new Button
        {
            Content = text,
            Background = Brush.Parse("#5C2E48"),
            Foreground = Brush.Parse("#FFF8F3"),
            FontWeight = FontWeight.Bold,
            CornerRadius = new CornerRadius(8),
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Height = height
        };
        if (!double.IsNaN(width)) btn.Width = width;
        return btn;
    }

    private void BuildUI()
    {
        var root = new Grid();

        // 1. ЭКРАН НАСТРОЙКИ
        _numStudyHours = new NumericUpDown { Minimum = 0, Maximum = 12, Value = 2, Width = 115, Background = Brush.Parse("#FFF8F3"), Foreground = Brush.Parse("#261622"), FontWeight = FontWeight.Bold };
        _numStudyMins = new NumericUpDown { Minimum = 0, Maximum = 59, Value = 30, Width = 115, Background = Brush.Parse("#FFF8F3"), Foreground = Brush.Parse("#261622"), FontWeight = FontWeight.Bold };
        _numFreeHours = new NumericUpDown { Minimum = 0, Maximum = 12, Value = 1, Width = 115, Background = Brush.Parse("#FFF8F3"), Foreground = Brush.Parse("#261622"), FontWeight = FontWeight.Bold };
        _numFreeMins = new NumericUpDown { Minimum = 0, Maximum = 59, Value = 30, Width = 115, Background = Brush.Parse("#FFF8F3"), Foreground = Brush.Parse("#261622"), FontWeight = FontWeight.Bold };
        _chkStartWithStudy = new CheckBox { Content = "Начать сразу с подготовки к ЦТ/ЦЭ", IsChecked = true, FontWeight = FontWeight.Bold, Foreground = Brush.Parse("#261622") };

        var btnStart = CreatePlumButton("Начинаем подготовку! 🚀", 420, 48);
        btnStart.FontSize = 16;
        btnStart.Click += (s, e) =>
        {
            _studyTimeDuration = Math.Max(10, (int)(_numStudyHours.Value ?? 2) * 3600 + (int)(_numStudyMins.Value ?? 30) * 60);
            _freeTimeDuration = Math.Max(10, (int)(_numFreeHours.Value ?? 1) * 3600 + (int)(_numFreeMins.Value ?? 30) * 60);
            SetAutoStart(true);
            if (_chkStartWithStudy.IsChecked == true) SwitchToStudyMode();
            else SwitchToFreeMode();
        };

        _setupScreen = new Border
        {
            Padding = new Thickness(35),
            Child = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Width = 430,
                Spacing = 12,
                Children =
                {
                    new TextBlock { Text = "НАСТРОЙКА РАСПИСАНИЯ", FontSize = 22, FontWeight = FontWeight.Bold, Foreground = Brush.Parse("#261622") },
                    new TextBlock { Text = "Задай время подготовки к ЦТ/ЦЭ и перерыва:", FontSize = 13, Foreground = Brush.Parse("#3C2634") },
                    new TextBlock { Text = "📚 Время подготовки:", FontSize = 15, FontWeight = FontWeight.Bold, Foreground = Brush.Parse("#4A2A3E") },
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { _numStudyHours, new TextBlock { Text = "ч.", VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#261622"), FontWeight = FontWeight.Bold }, _numStudyMins, new TextBlock { Text = "мин.", VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#261622"), FontWeight = FontWeight.Bold } } },
                    new TextBlock { Text = "🎮 Свободное время (отдых):", FontSize = 15, FontWeight = FontWeight.Bold, Foreground = Brush.Parse("#4A2A3E") },
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { _numFreeHours, new TextBlock { Text = "ч.", VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#261622"), FontWeight = FontWeight.Bold }, _numFreeMins, new TextBlock { Text = "мин.", VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#261622"), FontWeight = FontWeight.Bold } } },
                    _chkStartWithStudy,
                    btnStart
                }
            }
        };

        // 2. ЭКРАН СВОБОДНОГО ВРЕМЕНИ + КОТ
        _freeTimeScreen = new Grid { Margin = new Thickness(40, 35), IsVisible = false };
        _freeTimeScreen.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        _freeTimeScreen.ColumnDefinitions.Add(new ColumnDefinition(340, GridUnitType.Pixel));

        _freeTimerText = new TextBlock { Text = "01:30:00", FontSize = 60, FontWeight = FontWeight.Bold, Foreground = Brush.Parse("#261622") };
_freeProgressBar = new ProgressBar { Minimum = 0, Maximum = 100, Value = 100, Height = 14, Width = 360, HorizontalAlignment = HorizontalAlignment.Left, Foreground = Brush.Parse("#5C2E48"), Background = Brush.Parse("#DCB9B4") };
var btnTracker = CreatePlumButton("📊 Мои баллы и график до цели", 360, 46);
btnTracker.HorizontalAlignment = HorizontalAlignment.Left;
btnTracker.Click += (s, e) => { _freeTimeScreen.IsVisible = false; _scoresScreen.IsVisible = true; RefreshTracker(); };
var leftCol = new StackPanel
{
VerticalAlignment = VerticalAlignment.Center,
Spacing = 12,
Children =
{
new TextBlock { Text = "СВОБОДНОЕ ВРЕМЯ", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = Brush.Parse("#4A2A3E") },
_freeTimerText,
_freeProgressBar,
new TextBlock { Text = "💡 Нажми на кота, чтобы получить совет", FontSize = 13, FontStyle = FontStyle.Italic, Foreground = Brush.Parse("#3C2634") },
btnTracker
}
};
Grid.SetColumn(leftCol, 0);
_catSpeechText = new TextBlock { Text = _catPhrases[0], TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontSize = 14, Foreground = Brush.Parse("#261622") };
var mascotImg = new Image { Width = 220, Height = 220, Cursor = new Cursor(StandardCursorType.Hand) };
try
{
using var stream = AssetLoader.Open(new Uri("avares://StudyBlockerMac/Assets/mascot.png"));
mascotImg.Source = new Bitmap(stream);
}
catch { }
mascotImg.PointerPressed += (s, e) =>
{
string next;
do { next = _catPhrases[_random.Next(_catPhrases.Length)]; }
while (next == _catSpeechText.Text && _catPhrases.Length > 1);
_catSpeechText.Text = next;
};
var rightCol = new StackPanel
{
VerticalAlignment = VerticalAlignment.Center,
HorizontalAlignment = HorizontalAlignment.Center,
Spacing = 12,
Children =
{
new Border { Background = Brush.Parse("#FFF8F3"), BorderBrush = Brush.Parse("#5C2E48"), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(14), Padding = new Thickness(14), Width = 310, MinHeight = 90, Child = _catSpeechText },
mascotImg
}
};
Grid.SetColumn(rightCol, 1);
_freeTimeScreen.Children.Add(leftCol);
_freeTimeScreen.Children.Add(rightCol);
// 3. ЭКРАН ТРЕКЕРА БАЛЛОВ
_scoresScreen = new Grid { Margin = new Thickness(30, 22), IsVisible = false };
_scoresScreen.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
_scoresScreen.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
_scoresScreen.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
_scoresScreen.RowDefinitions.Add(new RowDefinition(GridLength.Star));
var btnBack = CreatePlumButton("← Назад к отдыху", 160, 36);
btnBack.HorizontalAlignment = HorizontalAlignment.Right;
btnBack.Click += (s, e) => { _scoresScreen.IsVisible = false; _freeTimeScreen.IsVisible = true; };
var headerGrid = new Grid();
headerGrid.Children.Add(new TextBlock { Text = "ПРОГРЕСС ПРОБНЫХ ТЕСТОВ (ЦТ / ЦЭ)", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = Brush.Parse("#261622"), VerticalAlignment = VerticalAlignment.Center });
headerGrid.Children.Add(btnBack);
Grid.SetRow(headerGrid, 0);
_cmbSubject = new ComboBox { Width = 180, Background = Brush.Parse("#FFF8F3"), Foreground = Brush.Parse("#261622"), FontWeight = FontWeight.Bold };
_cmbSubject.Items.Add("Русский язык");
_cmbSubject.Items.Add("Математика");
_cmbSubject.Items.Add("Физика");
_cmbSubject.Items.Add("Белорусский язык");
_cmbSubject.Items.Add("Английский язык");
_cmbSubject.SelectedIndex = 0;
_numScore = new NumericUpDown { Minimum = 0, Maximum = 100, Value = 75, Width = 105, Background = Brush.Parse("#FFF8F3"), Foreground = Brush.Parse("#261622"), FontWeight = FontWeight.Bold };
_numTarget = new NumericUpDown { Minimum = 1, Maximum = 100, Value = 85, Width = 105, Background = Brush.Parse("#FFF8F3"), Foreground = Brush.Parse("#261622"), FontWeight = FontWeight.Bold };
var btnAdd = CreatePlumButton("+ Добавить", 110, 34);
btnAdd.Click += (s, e) =>
{
var list = LoadScores();
list.Add(new ScoreItem(_cmbSubject.SelectedItem?.ToString() ?? "Русский язык", (int)(_numScore.Value ?? 70), DateTime.Now.ToString("dd.MM")));
SaveScores(list);
RefreshTracker();
};
var btnClear = CreatePlumButton("Сброс", 80, 34);
btnClear.Background = Brush.Parse("#784B5F");
btnClear.Click += (s, e) =>
{
var list = LoadScores();
string subj = _cmbSubject.SelectedItem?.ToString() ?? "Русский язык";
var filtered = new ArrayList();
foreach (ScoreItem item in list)
{
if (item.Subject != subj) filtered.Add(item);
}
SaveScores(filtered);
RefreshTracker();
};
_cmbSubject.SelectionChanged += (s, e) =>
{
string subj = _cmbSubject.SelectedItem?.ToString() ?? "Русский язык";
if (_targets.ContainsKey(subj) && _targets[subj] is int t) _numTarget.Value = t;
RefreshTracker();
};
_numTarget.ValueChanged += (s, e) =>
{
string subj = _cmbSubject.SelectedItem?.ToString() ?? "Русский язык";
_targets[subj] = (int)(_numTarget.Value ?? 85);
RefreshTracker();
};
var controlsRow = new StackPanel
{
Orientation = Orientation.Horizontal,
Spacing = 8,
Margin = new Thickness(0, 12, 0, 8),
Children =
{
_cmbSubject,
new TextBlock { Text = "Балл:", VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#261622"), FontWeight = FontWeight.Bold },
_numScore,
new TextBlock { Text = "Цель:", VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#261622"), FontWeight = FontWeight.Bold },
_numTarget,
btnAdd,
btnClear
}
};
Grid.SetRow(controlsRow, 1);
_trackerStatsText = new TextBlock { FontSize = 14, FontWeight = FontWeight.Bold, Foreground = Brush.Parse("#361C2C"), Margin = new Thickness(0, 0, 0, 8) };
Grid.SetRow(_trackerStatsText, 2);
_chartCanvas = new Canvas();
_chartCanvas.SizeChanged += (s, e) => RefreshTracker();
var chartBorder = new Border { Background = Brush.Parse("#FFF8F3"), BorderBrush = Brush.Parse("#5C2E48"), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(10), Padding = new Thickness(15), Child = _chartCanvas };
Grid.SetRow(chartBorder, 3);
_scoresScreen.Children.Add(headerGrid);
_scoresScreen.Children.Add(controlsRow);
_scoresScreen.Children.Add(_trackerStatsText);
_scoresScreen.Children.Add(chartBorder);
// 4. ЭКРАН ПОДГОТОВКИ
_studyScreen = new Grid { IsVisible = false };
_studyScreen.RowDefinitions.Add(new RowDefinition(58, GridUnitType.Pixel));
_studyScreen.RowDefinitions.Add(new RowDefinition(GridLength.Star));
_studyStatusText = new TextBlock { Text = "📚 Подготовка к ЦТ/ЦЭ • Осталось: 02:30:00", Foreground = Brush.Parse("#FFF8F3"), FontSize = 15, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center };
_macBrowser = new MacWebView();
var btnRikz = CreatePlumButton("РИКЗ", 120, 38);
btnRikz.Click += (s, e) => _macBrowser.Navigate("https://rikc.by");
var btnTurbo = CreatePlumButton("Турбо ЦТ", 120, 38);
btnTurbo.Click += (s, e) => _macBrowser.Navigate("https://turboct.by");
var btnSdam = CreatePlumButton("Решу ЦТ", 120, 38);
btnSdam.Click += (s, e) => _macBrowser.Navigate("https://rus_ct.sdamgia.ru");
var topBar = new Border
{
Background = Brush.Parse("#361C2C"),
Padding = new Thickness(20, 0),
Child = new DockPanel
{
Children =
{
new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, [DockPanel.DockProperty] = Dock.Right, Children = { btnRikz, btnTurbo, btnSdam } },
_studyStatusText
}
}
};
Grid.SetRow(topBar, 0);
Grid.SetRow(_macBrowser, 1);
_studyScreen.Children.Add(topBar);
_studyScreen.Children.Add(_macBrowser);
root.Children.Add(_setupScreen);
root.Children.Add(_freeTimeScreen);
root.Children.Add(_scoresScreen);
root.Children.Add(_studyScreen);
this.Content = root;
}
private void SetupOverlayWidget()
{
_overlayWindow = new Window
{
Width = 195,
Height = 38,
Topmost = true,
CanResize = false,
ShowInTaskbar = false,
ExtendClientAreaToDecorationsHint = true,
Background = Brush.Parse("#361C2C"),
WindowStartupLocation = WindowStartupLocation.Manual
};
if (Screens.Primary != null)
{
var area = Screens.Primary.WorkingArea;
double scale = Screens.Primary.Scaling;
int x = (int)((area.Width / scale - _overlayWindow.Width) / 2);
_overlayWindow.Position = new PixelPoint(x, (int)(area.Y / scale) + 8);
}
_overlayTimerText = new TextBlock
{
Text = "🐾 01:30:00",
Foreground = Brush.Parse("#FFF8F3"),
FontWeight = FontWeight.Bold,
FontSize = 14,
VerticalAlignment = VerticalAlignment.Center,
HorizontalAlignment = HorizontalAlignment.Center,
Cursor = new Cursor(StandardCursorType.Hand)
};
_overlayTimerText.PointerPressed += (s, e) =>
{
this.WindowState = WindowState.Normal;
this.Activate();
};
var btnCloseOverlay = new Button
{
Content = "✕",
Width = 26,
Height = 26,
Background = Brushes.Transparent,
Foreground = Brush.Parse("#FCA67A"),
FontWeight = FontWeight.Bold,
Padding = new Thickness(0),
HorizontalContentAlignment = HorizontalAlignment.Center,
VerticalContentAlignment = VerticalAlignment.Center,
Cursor = new Cursor(StandardCursorType.Hand)
};
btnCloseOverlay.Click += (s, e) =>
{
_overlayHiddenByUser = true;
_overlayWindow.Hide();
};
var panel = new DockPanel { LastChildFill = true, Margin = new Thickness(10, 0, 6, 0) };
DockPanel.SetDock(btnCloseOverlay, Dock.Right);
panel.Children.Add(btnCloseOverlay);
panel.Children.Add(_overlayTimerText);
_overlayWindow.Content = panel;
}
private void LoadOrShowSetup()
{
try
{
if (File.Exists(_savePath))
{
var p = File.ReadAllText(_savePath).Split('|');
if (p.Length >= 2 && bool.TryParse(p[0], out bool mode) && int.TryParse(p[1], out int sec))
{
if (p.Length == 4 && int.TryParse(p[2], out int st) && int.TryParse(p[3], out int fr))
{
_studyTimeDuration = st;
_freeTimeDuration = fr;
}
_isStudyMode = mode;
_secondsLeft = sec;
SetAutoStart(true);
ApplyModeUI();
return;
}
}
}
catch { }
_setupScreen.IsVisible = true;
}
private void Timer_Tick(object? sender, EventArgs e)
{
if (_setupScreen.IsVisible) return;
_secondsLeft--;
try { File.WriteAllText(_savePath, $"{_isStudyMode}|{_secondsLeft}|{_studyTimeDuration}|{_freeTimeDuration}"); } catch { }
if (_isStudyMode)
{
KillDistractions();
if (this.WindowState != WindowState.FullScreen)
this.WindowState = WindowState.FullScreen;
if (OperatingSystem.IsMacOS() && !this.IsActive)
this.Activate();
if (_overlayWindow != null && _overlayWindow.IsVisible)
_overlayWindow.Hide();
}
else if (_overlayWindow != null)
{
bool isMinimizedOrInactive = (this.WindowState == WindowState.Minimized) || !this.IsActive;
if (!isMinimizedOrInactive)
{
_overlayHiddenByUser = false;
if (_overlayWindow.IsVisible) _overlayWindow.Hide();
}
else if (!_overlayHiddenByUser && !_overlayWindow.IsVisible)
{
_overlayWindow.Show();
}
}
if (_secondsLeft <= 0)
{
if (_isStudyMode) SwitchToFreeMode();
else SwitchToStudyMode();
}
UpdateUIValues();
}
private void KillDistractions()
    {
        if (!OperatingSystem.IsMacOS()) return;
        foreach (var appName in _blockedMac)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "pkill",
                    Arguments = $"-p \"{appName}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
            }
            catch { }
        }
    }

    private void SetAutoStart(bool enable)
    {
        if (!OperatingSystem.IsMacOS()) return;
        try
        {
            string agentsDir = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Library", "LaunchAgents");
            Directory.CreateDirectory(agentsDir);
            string plistPath = System.IO.Path.Combine(agentsDir, "com.studyblocker.mac.plist");

            if (enable)
            {
                string installedBin = "/Applications/StudyBlocker.app/Contents/MacOS/StudyBlockerMac";
                string targetPath = File.Exists(installedBin) ? installedBin : (Environment.ProcessPath ?? installedBin);
                var doc = new System.Xml.Linq.XDocument(
                    new System.Xml.Linq.XElement("plist",
                        new System.Xml.Linq.XElement("dict",
                            new System.Xml.Linq.XElement("key", "Label"),
                            new System.Xml.Linq.XElement("string", "com.studyblocker.mac"),
                            new System.Xml.Linq.XElement("key", "ProgramArguments"),
                            new System.Xml.Linq.XElement("array",
                                new System.Xml.Linq.XElement("string", targetPath)
                            ),
                            new System.Xml.Linq.XElement("key", "RunAtLoad"),
                            new System.Xml.Linq.XElement("true")
                        )
                    )
                );
                doc.Save(plistPath);
            }
            else if (File.Exists(plistPath))
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "launchctl",
                        Arguments = "unload " + plistPath,
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                }
                catch { }
                File.Delete(plistPath);
            }
        }
        catch { }
    }

    private void SwitchToFreeMode()
    {
        _isStudyMode = false;
        _secondsLeft = _freeTimeDuration;
        ApplyModeUI();
    }

    private void SwitchToStudyMode()
    {
        _isStudyMode = true;
        _secondsLeft = _studyTimeDuration;
        ApplyModeUI();
    }

    private void ApplyModeUI()
    {
        _setupScreen.IsVisible = false;
        _scoresScreen.IsVisible = false;

        if (_isStudyMode)
        {
            _freeTimeScreen.IsVisible = false;
            _studyScreen.IsVisible = true;
            this.Topmost = true;
            this.WindowState = WindowState.FullScreen;
            _macBrowser.Navigate("https://rikc.by");
        }
        else
        {
            _studyScreen.IsVisible = false;
            _freeTimeScreen.IsVisible = true;
            this.Topmost = false;
            this.WindowState = WindowState.Normal;
            this.Width = 840;
            this.Height = 500;
        }
        UpdateUIValues();
    }

    private void UpdateUIValues()
    {
        TimeSpan t = TimeSpan.FromSeconds(Math.Max(0, _secondsLeft));
        string timeStr = $"{t.Hours:D2}:{t.Minutes:D2}:{t.Seconds:D2}";

        if (_isStudyMode)
            _studyStatusText.Text = $"📚 Подготовка к ЦТ/ЦЭ • Осталось: {timeStr}";
        else
        {
            _freeTimerText.Text = timeStr;
            _freeProgressBar.Value = Math.Max(0, Math.Min(100.0, (_secondsLeft / (double)_freeTimeDuration) * 100.0));
            if (_overlayTimerText != null) _overlayTimerText.Text = $"🐾 {timeStr}";
        }
    }

    private void EmergencyExit()
    {
        _timer?.Stop();
        SetAutoStart(false);
        try { if (File.Exists(_savePath)) File.Delete(_savePath); } catch { }
        try { _overlayWindow?.Close(); } catch { }
        _allowClose = true;
        Environment.Exit(0);
    }

    private record ScoreItem(string Subject, int Score, string Date);

    private ArrayList LoadScores()
    {
        var list = new ArrayList();
        try
        {
            if (File.Exists(_scoresPath))
            {
                foreach (var line in File.ReadAllLines(_scoresPath))
                {
                    var p = line.Split('|');
                    if (p.Length == 3 && int.TryParse(p[1], out int sc))
                        list.Add(new ScoreItem(p[0], sc, p[2]));
                }
            }
        }
        catch { }
        return list;
    }

    private void SaveScores(ArrayList items)
    {
        try
        {
            var lines = new string[items.Count];
            for (int i = 0; i < items.Count; i++)
            {
                var x = (ScoreItem)items[i]!;
                lines[i] = $"{x.Subject}|{x.Score}|{x.Date}";
            }
            File.WriteAllLines(_scoresPath, lines);
        }
        catch { }
    }

    private void RefreshTracker()
    {
        if (_chartCanvas == null || _trackerStatsText == null) return;
        string subj = _cmbSubject.SelectedItem?.ToString() ?? "Русский язык";

        var all = LoadScores();
        var scores = new ArrayList();
        foreach (ScoreItem x in all)
        {
            if (x.Subject == subj) scores.Add(x);
        }

        int target = (int)(_numTarget.Value ?? 85);

        if (scores.Count == 0)
            _trackerStatsText.Text = $"По предмету «{subj}» пока нет записей. Введи первый пробник!";
        else
        {
            int last = ((ScoreItem)scores[scores.Count - 1]!).Score;
            int best = 0;
            foreach (ScoreItem item in scores)
            {
                if (item.Score > best) best = item.Score;
            }
            int diff = target - last;
            _trackerStatsText.Text = $"Последний: {last} б.  |  Лучший: {best} б.  |  " + (diff <= 0 ? "🎉 Цель достигнута!" : $"До цели ({target} б.) осталось: {diff} б.");
        }

        _chartCanvas.Children.Clear();
        double width = _chartCanvas.Bounds.Width > 0 ? _chartCanvas.Bounds.Width : 720;
        double height = _chartCanvas.Bounds.Height > 0 ? _chartCanvas.Bounds.Height : 260;
        double padL = 40, padR = 25, padT = 20, padB = 30;
        double w = Math.Max(100, width - padL - padR);
        double h = Math.Max(80, height - padT - padB);

        for (int v = 0; v <= 100; v += 25)
        {
            double y = padT + h - (v / 100.0) * h;
            _chartCanvas.Children.Add(new Line { StartPoint = new Point(padL, y), EndPoint = new Point(padL + w, y), Stroke = Brush.Parse("#E6D7D2"), StrokeThickness = 1 });
            var lbl = new TextBlock { Text = v.ToString(), FontSize = 11, Foreground = Brush.Parse("#644655") };
            Canvas.SetLeft(lbl, 8);
            Canvas.SetTop(lbl, y - 8);
            _chartCanvas.Children.Add(lbl);
        }

        double targetY = padT + h - (target / 100.0) * h;
        var targetLine = new Line
        {
            StartPoint = new Point(padL, targetY),
            EndPoint = new Point(padL + w, targetY),
            Stroke = Brush.Parse("#D75F41"),
            StrokeThickness = 2
        };
        if (Activator.CreateInstance(typeof(Shape).GetProperty("StrokeDashArray")!.PropertyType) is IList dash)
        {
            dash.Add(4.0);
            dash.Add(4.0);
            targetLine.StrokeDashArray = (Avalonia.Collections.AvaloniaList<double>)dash;
        }
        _chartCanvas.Children.Add(targetLine);

        if (scores.Count == 0) return;

        var pts = new Point[scores.Count];
        for (int i = 0; i < scores.Count; i++)
        {
            var item = (ScoreItem)scores[i]!;
            double x = scores.Count == 1 ? padL + w / 2.0 : padL + (i / (double)(scores.Count - 1)) * w;
            double y = padT + h - (item.Score / 100.0) * h;
            pts[i] = new Point(x, y);
        }

        if (pts.Length > 1)
            _chartCanvas.Children.Add(new Polyline { Points = pts, Stroke = Brush.Parse("#5C2E48"), StrokeThickness = 3 });

        for (int i = 0; i < pts.Length; i++)
        {
            var item = (ScoreItem)scores[i]!;
            var dot = new Ellipse { Width = 10, Height = 10, Fill = Brush.Parse("#5C2E48") };
            Canvas.SetLeft(dot, pts[i].X - 5);
            Canvas.SetTop(dot, pts[i].Y - 5);
            _chartCanvas.Children.Add(dot);

            var valLbl = new TextBlock { Text = item.Score.ToString(), FontSize = 12, FontWeight = FontWeight.Bold, Foreground = Brush.Parse("#261622") };
            Canvas.SetLeft(valLbl, pts[i].X - 10);
            Canvas.SetTop(valLbl, pts[i].Y - 22);
            _chartCanvas.Children.Add(valLbl);

            var dateLbl = new TextBlock { Text = item.Date, FontSize = 11, Foreground = Brush.Parse("#644655") };
            Canvas.SetLeft(dateLbl, pts[i].X - 16);
            Canvas.SetTop(dateLbl, padT + h + 6);
            _chartCanvas.Children.Add(dateLbl);
        }
    }
}

public class MacWebView : NativeControlHost
{
    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_getClass")]
    private static extern IntPtr objc_getClass(string name);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "sel_registerName")]
    private static extern IntPtr sel_registerName(string name);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern IntPtr objc_msgSend(IntPtr receiver, IntPtr selector);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern IntPtr objc_msgSend_IntPtr(IntPtr receiver, IntPtr selector, IntPtr arg1);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern IntPtr objc_msgSend_Rect(IntPtr receiver, IntPtr selector, CGRect rect);
[DllImport("/System/Library/Frameworks/WebKit.framework/WebKit")]
private static extern void NSApplicationLoad();
[StructLayout(LayoutKind.Sequential)]
private struct CGRect { public double X, Y, Width, Height; }
private IntPtr _wkWebView = IntPtr.Zero;
private string _initialUrl = "https://rikc.by";
public void Navigate(string url)
{
_initialUrl = url;
if (_wkWebView == IntPtr.Zero) return;
IntPtr nsStringCls = objc_getClass("NSString");
IntPtr strWithUtf8 = sel_registerName("stringWithUTF8String:");
IntPtr nsUrlStr = objc_msgSend_IntPtr(nsStringCls, strWithUtf8, Marshal.StringToCoTaskMemUTF8(url));
IntPtr nsUrlCls = objc_getClass("NSURL");
IntPtr urlWithString = sel_registerName("URLWithString:");
IntPtr nsUrl = objc_msgSend_IntPtr(nsUrlCls, urlWithString, nsUrlStr);
IntPtr reqCls = objc_getClass("NSURLRequest");
IntPtr reqWithUrl = sel_registerName("requestWithURL:");
IntPtr request = objc_msgSend_IntPtr(reqCls, reqWithUrl, nsUrl);
IntPtr loadReq = sel_registerName("loadRequest:");
objc_msgSend_IntPtr(_wkWebView, loadReq, request);
}
protected override IPlatformHandle CreateNativeControlCore(IPlatformHandle parent)
{
if (!OperatingSystem.IsMacOS())
return base.CreateNativeControlCore(parent);
NSApplicationLoad();
IntPtr wkCls = objc_getClass("WKWebView");
IntPtr alloc = objc_msgSend(wkCls, sel_registerName("alloc"));
_wkWebView = objc_msgSend_Rect(alloc, sel_registerName("initWithFrame:"), new CGRect { X = 0, Y = 0, Width = 800, Height = 600 });
Navigate(_initialUrl);
return new PlatformHandle(_wkWebView, "WKWebView");
}
protected override void DestroyNativeControlCore(IPlatformHandle control)
{
if (_wkWebView != IntPtr.Zero)
{
objc_msgSend(_wkWebView, sel_registerName("release"));
_wkWebView = IntPtr.Zero;
}
}
}
