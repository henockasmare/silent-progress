using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Media;
using System.Windows.Threading;
using AmbientGoals.Models;
using AmbientGoals.Services;
using Forms = System.Windows.Forms;
using MediaBrush = System.Windows.Media.Brush;
using MediaBrushes = System.Windows.Media.Brushes;
using DrawingIcon = System.Drawing.Icon;
using WpfTextBox = System.Windows.Controls.TextBox;

namespace AmbientGoals;

public partial class MainWindow : Window, INotifyPropertyChanged, IDisposable
{
    private const int HotkeyId = 0x474F;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint VirtualKeyG = 0x47;
    private const int WmHotkey = 0x0312;

    private readonly StateStore _store = new();
    private readonly StartupManager _startup = new();
    private readonly DrawingIcon _trayIconAsset;
    private readonly Forms.NotifyIcon _trayIcon;
    private readonly AppState _state;
    private bool _isExitRequested;
    private bool _disposed;
    private bool _isStartupUpdateInProgress;
    private HwndSource? _source;
    private Forms.ToolStripMenuItem? _startupMenuItem;

    private MediaBrush _cardBackground = MediaBrushes.White;
    private MediaBrush _goalBorderBrush = MediaBrushes.LightGray;
    private MediaBrush _textBrush = MediaBrushes.Black;
    private MediaBrush _mutedBrush = MediaBrushes.Gray;
    private MediaBrush _accentBrush = MediaBrushes.Teal;
    private MediaBrush _trackBrush = MediaBrushes.LightGray;
    private MediaBrush _buttonBrush = MediaBrushes.Transparent;

    public ObservableCollection<GoalItem> Goals { get; }

    public MediaBrush CardBackground
    {
        get => _cardBackground;
        private set => SetField(ref _cardBackground, value);
    }

    public MediaBrush GoalBorderBrush
    {
        get => _goalBorderBrush;
        private set => SetField(ref _goalBorderBrush, value);
    }

    public MediaBrush TextBrush
    {
        get => _textBrush;
        private set => SetField(ref _textBrush, value);
    }

    public MediaBrush MutedBrush
    {
        get => _mutedBrush;
        private set => SetField(ref _mutedBrush, value);
    }

    public MediaBrush AccentBrush
    {
        get => _accentBrush;
        private set => SetField(ref _accentBrush, value);
    }

    public MediaBrush TrackBrush
    {
        get => _trackBrush;
        private set => SetField(ref _trackBrush, value);
    }

    public MediaBrush ButtonBrush
    {
        get => _buttonBrush;
        private set => SetField(ref _buttonBrush, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public MainWindow()
    {
        InitializeComponent();

        _state = _store.Load();
        Goals = new ObservableCollection<GoalItem>(_state.Goals);
        OpacitySlider.Value = _state.Settings.BackgroundOpacity;
        OpacitySlider.ValueChanged += OpacitySlider_ValueChanged;

        DataContext = this;
        _trayIconAsset = LoadTrayIcon();
        _trayIcon = CreateTrayIcon();

        foreach (var goal in Goals)
        {
            goal.PropertyChanged += Goal_PropertyChanged;
        }

        Goals.CollectionChanged += (_, args) =>
        {
            if (args.NewItems is not null)
            {
                foreach (GoalItem goal in args.NewItems)
                {
                    goal.PropertyChanged += Goal_PropertyChanged;
                }
            }

            if (args.OldItems is not null)
            {
                foreach (GoalItem goal in args.OldItems)
                {
                    goal.PropertyChanged -= Goal_PropertyChanged;
                }
            }

            UpdateEmptyState();
            SaveState();
        };

        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
        LocationChanged += (_, _) => SavePosition();
        SizeChanged += (_, _) => PositionSettingsPanel();

        UpdateEmptyState();
        ApplySettings();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _source?.RemoveHook(WndProc);
        _source = null;
        UnregisterHotKey(new WindowInteropHelper(this).Handle, HotkeyId);
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _trayIconAsset.Dispose();
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        RestorePosition();

        var handle = new WindowInteropHelper(this).Handle;
        _source = HwndSource.FromHwnd(handle);
        _source?.AddHook(WndProc);
        RegisterHotKey(handle, HotkeyId, ModControl | ModAlt, VirtualKeyG);
        await RefreshStartupStateAsync();
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (_isExitRequested)
        {
            SaveState();
            Dispose();
            return;
        }

        e.Cancel = true;
        Hide();
    }

    private void ApplySettings()
    {
        Topmost = _state.Settings.AlwaysOnTop;
        ApplyTheme();
        UpdateButtonText();
    }

    private void ApplyTheme()
    {
        var palette = ThemePalette.FromName(_state.Settings.Theme);

        PanelShell.Background = WithOpacity(palette.PanelBackground, _state.Settings.BackgroundOpacity);
        PanelShell.BorderBrush = palette.Border;

        CardBackground = palette.CardBackground;
        GoalBorderBrush = palette.Border;
        TextBrush = palette.Text;
        MutedBrush = palette.Muted;
        AccentBrush = palette.Accent;
        TrackBrush = palette.Track;
        ButtonBrush = WithOpacity(palette.PanelBackground, _state.Settings.BackgroundOpacity);

        Resources["ButtonBrush"] = ButtonBrush;
        Resources["TextBrush"] = palette.Text;
    }

    private void UpdateButtonText()
    {
        var isLight = string.Equals(_state.Settings.Theme, "Light", StringComparison.OrdinalIgnoreCase);
        ThemeButton.Content = isLight ? "\uE708" : "\uE706";
        ThemeButton.ToolTip = isLight ? "Switch to dark" : "Switch to light";
        TopmostButton.Opacity = _state.Settings.AlwaysOnTop ? 1 : 0.68;
        StartupButton.Opacity = _state.Settings.StartWithWindows ? 1 : 0.68;
        TopmostButton.ToolTip = _state.Settings.AlwaysOnTop ? "Always on top: on" : "Always on top: off";
        StartupButton.ToolTip = _state.Settings.StartWithWindows ? "Start with Windows: on" : "Start with Windows: off";
        TopmostIndicator.Opacity = _state.Settings.AlwaysOnTop ? 1 : 0.18;
        StartupIndicator.Opacity = _state.Settings.StartWithWindows ? 1 : 0.18;

        if (_startupMenuItem is not null)
        {
            _startupMenuItem.Checked = _state.Settings.StartWithWindows;
            _startupMenuItem.ToolTipText = _state.Settings.StartWithWindows
                ? "Start with Windows: on"
                : "Start with Windows: off";
        }
    }

    private void RestorePosition()
    {
        if (_state.Settings.Left is { } left && _state.Settings.Top is { } top)
        {
            Left = left;
            Top = top;
            return;
        }

        var area = Forms.Screen.PrimaryScreen?.WorkingArea ?? new System.Drawing.Rectangle(0, 0, 1280, 720);
        Left = area.Left + (area.Width - ActualWidth) / 2;
        Top = area.Top + 90;
    }

    private void SavePosition()
    {
        if (!IsLoaded)
        {
            return;
        }

        _state.Settings.Left = Math.Round(Left);
        _state.Settings.Top = Math.Round(Top);
        SaveState();
    }

    private void SaveState()
    {
        _state.Goals = Goals.Select(goal => goal.Clone()).ToList();
        _store.Save(_state);
    }

    private Forms.NotifyIcon CreateTrayIcon()
    {
        var contextMenu = new Forms.ContextMenuStrip();
        contextMenu.Items.Add("Show / Hide Silent Progress", null, (_, _) => Dispatcher.Invoke(ToggleVisibility));
        contextMenu.Items.Add("Add Goal", null, (_, _) => Dispatcher.Invoke(AddGoal));
        _startupMenuItem = new Forms.ToolStripMenuItem("Start with Windows");
        _startupMenuItem.Click += (_, _) => Dispatcher.Invoke(ToggleStartup);
        contextMenu.Items.Add(_startupMenuItem);
        contextMenu.Items.Add("Always on Top", null, (_, _) => Dispatcher.Invoke(ToggleTopmost));
        contextMenu.Items.Add(new Forms.ToolStripSeparator());
        contextMenu.Items.Add("Quit Silent Progress", null, (_, _) => Dispatcher.Invoke(QuitApp));
        contextMenu.Opening += (_, _) => Dispatcher.BeginInvoke(
            new Action(async () => await RefreshStartupStateAsync()));

        var icon = new Forms.NotifyIcon
        {
            Icon = _trayIconAsset,
            Text = "Silent Progress",
            ContextMenuStrip = contextMenu,
            Visible = true
        };

        icon.DoubleClick += (_, _) => Dispatcher.Invoke(ToggleVisibility);
        return icon;
    }

    private static DrawingIcon LoadTrayIcon()
    {
        var resource = System.Windows.Application.GetResourceStream(
            new Uri(
                "pack://application:,,,/Assets/Brand/AmbientGoals.Tray.ico",
                UriKind.Absolute));

        if (resource?.Stream is null)
        {
            return (DrawingIcon)System.Drawing.SystemIcons.Application.Clone();
        }

        using var stream = resource.Stream;
        using var source = new DrawingIcon(stream);
        return (DrawingIcon)source.Clone();
    }

    private void Goal_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        SaveState();
    }

    private void Panel_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        BeginDragFromBackground(e);
    }

    private void Panel_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        BeginDragFromBackground(e);
    }

    private void BeginDragFromBackground(MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed && !IsInteractiveElement(e.OriginalSource as DependencyObject))
        {
            DragMove();
            e.Handled = true;
        }
    }

    private static bool IsInteractiveElement(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is System.Windows.Controls.TextBox
                or System.Windows.Controls.Primitives.ButtonBase
                or Slider
                or Thumb)
            {
                return true;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

    private void AddGoal_Click(object sender, RoutedEventArgs e)
    {
        AddGoal();
    }

    private void AddGoal()
    {
        if (!IsVisible)
        {
            ShowAndActivate();
        }

        var goal = new GoalItem
        {
            Title = "New goal",
            StepsDone = 0,
            StepsTotal = 1,
            Progress = 0
        };

        Goals.Add(goal);
        FocusGoalTitle(goal);
    }

    private void DeleteGoal_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is GoalItem goal)
        {
            Goals.Remove(goal);
        }
    }

    private void IncreaseGoal_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is GoalItem goal)
        {
            goal.StepsDone += 1;
        }
    }

    private void DecreaseGoal_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is GoalItem goal)
        {
            goal.StepsDone -= 1;
        }
    }

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        _state.Settings.Theme = string.Equals(_state.Settings.Theme, "Light", StringComparison.OrdinalIgnoreCase)
            ? "Dark"
            : "Light";
        ApplyTheme();
        UpdateButtonText();
        SaveState();
    }

    private void Topmost_Click(object sender, RoutedEventArgs e)
    {
        ToggleTopmost();
    }

    private void Startup_Click(object sender, RoutedEventArgs e)
    {
        ToggleStartup();
    }

    private async void Settings_Click(object sender, RoutedEventArgs e)
    {
        await RefreshStartupStateAsync();
        ToggleSettingsPanel();
    }

    private void InlineTextBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter && sender is WpfTextBox textBox)
        {
            CommitInlineEdit(textBox);
            Keyboard.ClearFocus();
            e.Handled = true;
        }
    }

    private void InlineTextBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is WpfTextBox textBox)
        {
            CommitInlineEdit(textBox);
        }
    }

    private void CommitInlineEdit(WpfTextBox textBox)
    {
        textBox.GetBindingExpression(WpfTextBox.TextProperty)?.UpdateSource();

        if (textBox.DataContext is not GoalItem goal)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(goal.Title))
        {
            goal.Title = "New goal";
        }

        goal.StepsTotal = Math.Max(1, goal.StepsTotal);
        goal.StepsDone = Math.Clamp(goal.StepsDone, 0, goal.StepsTotal);
        SaveState();
    }

    private void Hide_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    private void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        _state.Settings.BackgroundOpacity = Math.Round(e.NewValue, 2);
        ApplyTheme();
        SaveState();
    }

    private void PanelShell_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        ShowChromeControls();
    }

    private void PanelShell_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        HideChromeControls();
    }

    private void Window_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (PanelShell.IsMouseOver)
        {
            ShowChromeControls();
        }
    }

    private void Window_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        HideChromeControls();
    }

    private void ShowChromeControls()
    {
        ChromeControls.IsHitTestVisible = true;
        AnimateOpacity(ChromeControls, 1, 170);
    }

    private void HideChromeControls()
    {
        if (SettingsPanel.Visibility == Visibility.Visible)
        {
            ToggleSettingsPanel();
        }

        if (Goals.Count == 0)
        {
            ShowChromeControls();
            return;
        }

        AnimateOpacity(ChromeControls, 0, 220);
    }

    private void UpdateEmptyState()
    {
        var isEmpty = Goals.Count == 0;
        EmptyState.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;

        if (isEmpty)
        {
            ShowChromeControls();
        }
        else if (!PanelShell.IsMouseOver && SettingsPanel.Visibility != Visibility.Visible)
        {
            AnimateOpacity(ChromeControls, 0, 220);
        }
    }

    private void FocusGoalTitle(GoalItem goal)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            GoalsList.UpdateLayout();

            if (GoalsList.ItemContainerGenerator.ContainerFromItem(goal) is not DependencyObject container)
            {
                return;
            }

            var titleTextBox = FindDescendant<WpfTextBox>(
                container,
                textBox => textBox.Name == "GoalTitleTextBox");

            if (titleTextBox is null)
            {
                return;
            }

            titleTextBox.Focus();
            Keyboard.Focus(titleTextBox);
            titleTextBox.SelectAll();
        }));
    }

    private static T? FindDescendant<T>(DependencyObject parent, Func<T, bool> predicate)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);

            if (child is T match && predicate(match))
            {
                return match;
            }

            var descendant = FindDescendant(child, predicate);
            if (descendant is not null)
            {
                return descendant;
            }
        }

        return null;
    }

    private void ToggleSettingsPanel()
    {
        if (SettingsPanel.Visibility == Visibility.Visible)
        {
            var animation = CreateOpacityAnimation(0, 150);
            animation.Completed += (_, _) =>
            {
                SettingsPanel.Visibility = Visibility.Collapsed;
                SettingsPanel.IsHitTestVisible = false;
            };
            SettingsPanel.BeginAnimation(OpacityProperty, animation);
            return;
        }

        PositionSettingsPanel();
        SettingsPanel.Visibility = Visibility.Visible;
        SettingsPanel.IsHitTestVisible = true;
        AnimateOpacity(SettingsPanel, 1, 190);
    }

    private void PositionSettingsPanel()
    {
        if (!IsLoaded || TopChromeGrid.ActualWidth <= 0 || SettingsButton.ActualWidth <= 0)
        {
            return;
        }

        var gearPosition = SettingsButton.TransformToAncestor(TopChromeGrid).Transform(new System.Windows.Point(0, 0));
        SettingsPanel.Margin = new Thickness(
            Math.Round(gearPosition.X + SettingsButton.ActualWidth + 6),
            Math.Round(gearPosition.Y - 1),
            0,
            0);
    }

    private static void AnimateOpacity(UIElement element, double opacity, int milliseconds)
    {
        element.BeginAnimation(OpacityProperty, CreateOpacityAnimation(opacity, milliseconds));
    }

    private static DoubleAnimation CreateOpacityAnimation(double opacity, int milliseconds)
    {
        return new DoubleAnimation
        {
            To = opacity,
            Duration = TimeSpan.FromMilliseconds(milliseconds),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
    }

    private static MediaBrush WithOpacity(MediaBrush brush, double opacity)
    {
        if (brush is not SolidColorBrush solid)
        {
            return brush;
        }

        var color = solid.Color;
        color.A = (byte)Math.Clamp((int)Math.Round(opacity * 255), 0, 255);
        var result = new SolidColorBrush(color);
        result.Freeze();
        return result;
    }

    private void ToggleTopmost()
    {
        _state.Settings.AlwaysOnTop = !_state.Settings.AlwaysOnTop;
        Topmost = _state.Settings.AlwaysOnTop;
        UpdateButtonText();
        SaveState();
    }

    private async void ToggleStartup()
    {
        if (_isStartupUpdateInProgress)
        {
            return;
        }

        _isStartupUpdateInProgress = true;
        StartupButton.IsEnabled = false;
        if (_startupMenuItem is not null)
        {
            _startupMenuItem.Enabled = false;
        }

        try
        {
            var currentState = await _startup.IsEnabledAsync();
            _state.Settings.StartWithWindows = await _startup.SetEnabledAsync(!currentState);
            UpdateButtonText();
            SaveState();
        }
        finally
        {
            StartupButton.IsEnabled = true;
            if (_startupMenuItem is not null)
            {
                _startupMenuItem.Enabled = true;
            }

            _isStartupUpdateInProgress = false;
        }
    }

    private async Task RefreshStartupStateAsync()
    {
        if (_isStartupUpdateInProgress)
        {
            return;
        }

        var startupEnabled = await _startup.IsEnabledAsync();
        if (_state.Settings.StartWithWindows == startupEnabled)
        {
            return;
        }

        _state.Settings.StartWithWindows = startupEnabled;
        UpdateButtonText();
        SaveState();
    }

    internal void ShowAndActivate()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();

        var handle = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero)
        {
            SetForegroundWindow(handle);
        }
    }

    private void ToggleVisibility()
    {
        if (IsVisible)
        {
            Hide();
        }
        else
        {
            Show();
            Activate();
        }
    }

    private void QuitApp()
    {
        _isExitRequested = true;
        Close();
        System.Windows.Application.Current.Shutdown();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            ToggleVisibility();
            handled = true;
        }

        return IntPtr.Zero;
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
