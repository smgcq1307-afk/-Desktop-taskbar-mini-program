using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace DailyTaskBar;

public partial class MainWindow : Window
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _statePath;
    private readonly DispatcherTimer _saveTimer;
    private Forms.NotifyIcon? _trayIcon;
    private IntPtr _windowHandle;
    private bool _isLoaded;
    private bool _isPositionLocked;
    private bool _isClickThrough;
    private bool _startWithWindows = true;

    public ObservableCollection<TaskItem> Tasks { get; } = new();

    public MainWindow()
    {
        InitializeComponent();

        DataContext = this;
        _statePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DailyTaskBar",
            "state.json");

        _saveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(350)
        };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            SaveState();
        };

        Tasks.CollectionChanged += Tasks_CollectionChanged;

        DateText.Text = DateTime.Now.ToString("M月d日 dddd", CultureInfo.GetCultureInfo("zh-CN"));
        LoadState();
        BuildTrayIcon();
        UpdateUiState();
    }

    private void Window_SourceInitialized(object? sender, EventArgs e)
    {
        _windowHandle = new WindowInteropHelper(this).Handle;
        ApplyWindowExStyle();
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        MaxHeight = SystemParameters.WorkArea.Height - 28;
        PlaceInsideWorkArea();
        SyncStartupRegistration();
        _isLoaded = true;
        QueueSave();
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        SaveState();
        _trayIcon?.Dispose();
    }

    private void Window_LocationChanged(object? sender, EventArgs e)
    {
        if (_isLoaded)
        {
            QueueSave();
        }
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_isPositionLocked || e.ButtonState != MouseButtonState.Pressed)
        {
            return;
        }

        DragMove();
        PlaceInsideWorkArea();
        QueueSave();
    }

    private void TaskInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            AddTask();
            e.Handled = true;
        }
    }

    private void TaskInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        InputHint.Visibility = string.IsNullOrWhiteSpace(TaskInput.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void AddTaskButton_Click(object sender, RoutedEventArgs e)
    {
        AddTask();
    }

    private void DeleteTaskButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not TaskItem task)
        {
            return;
        }

        task.PropertyChanged -= Task_PropertyChanged;
        Tasks.Remove(task);
        UpdateUiState();
        QueueSave();
    }

    private void TaskCheckChanged(object sender, RoutedEventArgs e)
    {
        UpdateUiState();
        QueueSave();
    }

    private void ClearDoneButton_Click(object sender, RoutedEventArgs e)
    {
        var completed = Tasks.Where(task => task.IsDone).ToList();
        foreach (var task in completed)
        {
            task.PropertyChanged -= Task_PropertyChanged;
            Tasks.Remove(task);
        }

        UpdateUiState();
        QueueSave();
    }

    private void TopmostButton_Click(object sender, RoutedEventArgs e)
    {
        Topmost = !Topmost;
        UpdateUiState();
        QueueSave();
    }

    private void LockButton_Click(object sender, RoutedEventArgs e)
    {
        _isPositionLocked = !_isPositionLocked;
        UpdateUiState();
        QueueSave();
    }

    private void HideButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    private void AddTask()
    {
        var text = TaskInput.Text.Trim();
        if (text.Length == 0)
        {
            TaskInput.Focus();
            return;
        }

        var task = new TaskItem
        {
            Text = text,
            CreatedAt = DateTime.Now
        };
        Tasks.Add(task);

        TaskInput.Clear();
        TaskInput.Focus();
        UpdateUiState();
        QueueSave();
    }

    private void Tasks_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
        {
            foreach (TaskItem task in e.NewItems)
            {
                task.PropertyChanged += Task_PropertyChanged;
            }
        }

        if (e.OldItems is not null)
        {
            foreach (TaskItem task in e.OldItems)
            {
                task.PropertyChanged -= Task_PropertyChanged;
            }
        }

        UpdateUiState();
        QueueSave();
    }

    private void Task_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        UpdateUiState();
        QueueSave();
    }

    private void UpdateUiState()
    {
        var total = Tasks.Count;
        var done = Tasks.Count(task => task.IsDone);
        var percent = total == 0 ? 0 : done * 100d / total;

        EmptyState.Visibility = total == 0 ? Visibility.Visible : Visibility.Collapsed;
        ClearDoneButton.IsEnabled = done > 0;
        ProgressBar.Value = percent;
        ProgressText.Text = total == 0 ? "0 / 0 完成" : $"{done} / {total} 完成";

        TopmostButton.Background = Topmost
            ? (System.Windows.Media.Brush)FindResource("PanelHoverBrush")
            : (System.Windows.Media.Brush)FindResource("PanelSoftBrush");
        TopmostButton.ToolTip = Topmost ? "取消置顶" : "置顶";

        LockButton.Content = _isPositionLocked ? "\uE785" : "\uE72E";
        LockButton.ToolTip = _isPositionLocked ? "解除锁定" : "锁定位置";
        LockButton.Background = _isPositionLocked
            ? (System.Windows.Media.Brush)FindResource("PanelHoverBrush")
            : (System.Windows.Media.Brush)FindResource("PanelSoftBrush");

        if (_trayIcon is not null)
        {
            _trayIcon.Text = $"DailyTaskBar - {done}/{total} 完成";
        }
    }

    private void LoadState()
    {
        if (!File.Exists(_statePath))
        {
            return;
        }

        try
        {
            var json = File.ReadAllText(_statePath);
            var state = JsonSerializer.Deserialize<SavedState>(json, JsonOptions);
            if (state is null)
            {
                return;
            }

            Left = state.Left;
            Top = state.Top;
            Topmost = state.IsTopmost;
            _isPositionLocked = state.IsPositionLocked;
            _isClickThrough = state.IsClickThrough;
            _startWithWindows = state.IsStartWithWindows;

            Tasks.Clear();
            foreach (var task in state.Tasks.Where(task => !string.IsNullOrWhiteSpace(task.Text)))
            {
                Tasks.Add(task);
            }
        }
        catch
        {
            Tasks.Clear();
        }
    }

    private void SaveState()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_statePath)!);
            var state = new SavedState
            {
                Left = Left,
                Top = Top,
                IsTopmost = Topmost,
                IsPositionLocked = _isPositionLocked,
                IsClickThrough = _isClickThrough,
                IsStartWithWindows = _startWithWindows,
                Tasks = Tasks.ToList()
            };

            var json = JsonSerializer.Serialize(state, JsonOptions);
            File.WriteAllText(_statePath, json);
        }
        catch
        {
            // A task bar should never crash because its preference file is unavailable.
        }
    }

    private void QueueSave()
    {
        if (!_isLoaded)
        {
            return;
        }

        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void PlaceInsideWorkArea()
    {
        var workArea = SystemParameters.WorkArea;
        var width = ActualWidth > 0 ? ActualWidth : Width;
        var height = ActualHeight > 0 ? ActualHeight : Height;

        if (double.IsNaN(Left) || double.IsInfinity(Left) || Left <= -1000)
        {
            Left = workArea.Right - width - 22;
        }

        if (double.IsNaN(Top) || double.IsInfinity(Top) || Top <= -1000)
        {
            Top = workArea.Top + 72;
        }

        Left = Math.Min(Math.Max(Left, workArea.Left + 8), workArea.Right - width - 8);
        Top = Math.Min(Math.Max(Top, workArea.Top + 8), workArea.Bottom - height - 8);
    }

    private void BuildTrayIcon()
    {
        var menu = new Forms.ContextMenuStrip();
        var showItem = new Forms.ToolStripMenuItem("显示 / 隐藏");
        var topmostItem = new Forms.ToolStripMenuItem("保持置顶");
        var lockItem = new Forms.ToolStripMenuItem("锁定位置");
        var clickThroughItem = new Forms.ToolStripMenuItem("鼠标穿透");
        var startupItem = new Forms.ToolStripMenuItem("开机自启");
        var exitItem = new Forms.ToolStripMenuItem("退出");

        showItem.Click += (_, _) => Dispatcher.Invoke(ToggleVisibility);
        topmostItem.Click += (_, _) => Dispatcher.Invoke(() =>
        {
            Topmost = !Topmost;
            UpdateUiState();
            QueueSave();
        });
        lockItem.Click += (_, _) => Dispatcher.Invoke(() =>
        {
            _isPositionLocked = !_isPositionLocked;
            UpdateUiState();
            QueueSave();
        });
        clickThroughItem.Click += (_, _) => Dispatcher.Invoke(() =>
        {
            _isClickThrough = !_isClickThrough;
            ApplyWindowExStyle();
            QueueSave();
        });
        startupItem.Click += (_, _) => Dispatcher.Invoke(() =>
        {
            _startWithWindows = !_startWithWindows;
            SyncStartupRegistration();
            QueueSave();
        });
        exitItem.Click += (_, _) => Dispatcher.Invoke(Close);

        menu.Items.Add(showItem);
        menu.Items.Add(topmostItem);
        menu.Items.Add(lockItem);
        menu.Items.Add(clickThroughItem);
        menu.Items.Add(startupItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(exitItem);
        menu.Opening += (_, _) =>
        {
            showItem.Text = IsVisible ? "隐藏" : "显示";
            topmostItem.Checked = Topmost;
            lockItem.Checked = _isPositionLocked;
            clickThroughItem.Checked = _isClickThrough;
            startupItem.Checked = StartupService.IsEnabledForCurrentProcess();
        };

        _trayIcon = new Forms.NotifyIcon
        {
            Icon = GetTrayIcon(),
            Text = "DailyTaskBar",
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => Dispatcher.Invoke(ShowAndFocus);
    }

    private void ToggleVisibility()
    {
        if (IsVisible)
        {
            Hide();
            return;
        }

        ShowAndFocus();
    }

    private void ShowAndFocus()
    {
        Show();
        PlaceInsideWorkArea();
        Activate();
        TaskInput.Focus();
    }

    private void ApplyWindowExStyle()
    {
        if (_windowHandle == IntPtr.Zero)
        {
            return;
        }

        var style = GetWindowLong(_windowHandle, GwlExStyle);
        style |= WsExToolWindow;
        style = _isClickThrough
            ? style | WsExTransparent
            : style & ~WsExTransparent;

        SetWindowLong(_windowHandle, GwlExStyle, style);
    }

    private void SyncStartupRegistration()
    {
        StartupService.SetEnabled(_startWithWindows);
    }

    private static Drawing.Icon GetTrayIcon()
    {
        var executablePath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(executablePath) && File.Exists(executablePath))
        {
            return Drawing.Icon.ExtractAssociatedIcon(executablePath) ?? Drawing.SystemIcons.Application;
        }

        return Drawing.SystemIcons.Application;
    }

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
}
