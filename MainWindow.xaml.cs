using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MawaqitAlexandria;

public partial class MainWindow : Window
{
    private const string StartupRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppRegistryName = "MawaqitAlexandria";

    private readonly DispatcherTimer _timer = new();
    private readonly AdhanPlayer _adhanPlayer = new();
    private readonly AppSettings _settings;
    private readonly NotifyIcon _notifyIcon;
    private readonly TaskbarWidgetWindow _widget;
    private readonly TaskbarFlyoutWindow _flyout;
    private readonly DesktopWidgetWindow _desktopWidget;
    private readonly Icon _appIcon;

    private List<PrayerItem> _todayPrayers = new();
    private DateTime _loadedDate = DateTime.MinValue;
    private readonly HashSet<string> _firedAlerts = new();
    private bool _isRealExit;

    public MainWindow()
    {
        InitializeComponent();

        _appIcon = CreateCrescentIcon();
        Icon = Imaging.CreateBitmapSourceFromHIcon(
            _appIcon.Handle,
            Int32Rect.Empty,
            BitmapSizeOptions.FromEmptyOptions());

        _settings = AppSettings.Load();
        ApplySettingsToUi();

        _flyout = new TaskbarFlyoutWindow();
        _flyout.RefreshRequested += () =>
        {
            LoadPrayerTimes(DateTime.Now.Date);
            UpdateCountdownAndAlerts();
        };
        _flyout.OpenSettingsRequested += ShowMainWindow;

        _widget = new TaskbarWidgetWindow();
        _widget.PositionOnTaskbar(_settings.TaskbarWidgetLeft);
        _widget.SetPositionLocked(_settings.LockTaskbarWidgetPosition);
        _widget.FlyoutToggleRequested += () =>
        {
            if (_flyout.IsVisible)
            {
                _flyout.Hide();
            }
            else
            {
                UpdateCountdownAndAlerts();
                _flyout.PositionAboveWidget(_widget.Left, _widget.ActualWidth);
                _flyout.Show();
                _flyout.Activate();
            }
        };
        _widget.PositionChanged += newLeft =>
        {
            _settings.TaskbarWidgetLeft = newLeft;
            _settings.Save();
        };
        _widget.OpenMainRequested += ShowMainWindow;
        if (_settings.ShowTaskbarWidget)
        {
            _widget.Show();
        }

        // Keep startup registry path updated if StartWithWindows is enabled
        if (_settings.StartWithWindows)
        {
            SetStartupEnabled(true);
        }

        _desktopWidget = new DesktopWidgetWindow();
        _desktopWidget.OpenMainRequested += ShowMainWindow;
        ApplyAppearanceToWidgets();
        if (_settings.ShowDesktopWidget)
        {
            _desktopWidget.Show();
        }

        _notifyIcon = CreateTrayIcon();

        LoadPrayerTimes(DateTime.Now.Date);
        UpdateCountdownAndAlerts();

        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += (_, _) => UpdateCountdownAndAlerts();
        _timer.Start();

        // Start silently in the taskbar + system tray only (settings open on demand)
        Loaded += (_, _) => Hide();
    }

    private static Icon CreateCrescentIcon()
    {
        const int size = 64;
        using var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using var bgBrush = new LinearGradientBrush(
            new System.Drawing.Point(0, 0),
            new System.Drawing.Point(size, size),
            Color.FromArgb(6, 95, 70),
            Color.FromArgb(15, 23, 42));
        g.FillEllipse(bgBrush, 2, 2, size - 4, size - 4);

        using var borderPen = new Pen(Color.FromArgb(16, 185, 129), 3f);
        g.DrawEllipse(borderPen, 3, 3, size - 6, size - 6);

        using var goldBrush = new SolidBrush(Color.FromArgb(251, 191, 36));
        using var outerPath = new GraphicsPath();
        outerPath.AddEllipse(15, 12, 34, 34);
        using var innerPath = new GraphicsPath();
        innerPath.AddEllipse(23, 10, 30, 30);

        using var crescentRegion = new Region(outerPath);
        crescentRegion.Exclude(innerPath);
        g.FillRegion(goldBrush, crescentRegion);

        g.FillEllipse(goldBrush, 39, 17, 7, 7);

        return System.Drawing.Icon.FromHandle(bmp.GetHicon());
    }

    private NotifyIcon CreateTrayIcon()
    {
        var icon = new NotifyIcon
        {
            Icon = _appIcon,
            Visible = true,
            Text = "مواقيت الصلاة - الإسكندرية"
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add("إظهار البرنامج", null, (_, _) => ShowMainWindow());
        menu.Items.Add("إعادة ضبط مكان المؤقت على شريط المهام", null, (_, _) =>
        {
            _widget.PositionOnTaskbar();
            _widget.Show();
            _settings.ShowTaskbarWidget = true;
            _settings.Save();
            ShowWidgetCheck.IsChecked = true;
        });
        menu.Items.Add("إيقاف صوت الأذان", null, (_, _) => _adhanPlayer.Stop());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("خروج", null, (_, _) =>
        {
            _isRealExit = true;
            _flyout.Close();
            _widget.Close();
            _desktopWidget.Close();
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            System.Windows.Application.Current.Shutdown();
        });

        icon.ContextMenuStrip = menu;
        icon.DoubleClick += (_, _) => ShowMainWindow();
        icon.Click += (_, e) =>
        {
            if (e is MouseEventArgs me && me.Button == MouseButtons.Left)
                ShowMainWindow();
        };

        return icon;
    }

    private void ShowMainWindow()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void ApplySettingsToUi()
    {
        BeforeFiveCheck.IsChecked = _settings.NotifyBeforeFiveMinutes;
        AtTimeCheck.IsChecked = _settings.NotifyAtPrayerTime;
        ShowWidgetCheck.IsChecked = _settings.ShowTaskbarWidget;
        LockTaskbarWidgetCheck.IsChecked = _settings.LockTaskbarWidgetPosition;
        ShowDesktopWidgetCheck.IsChecked = _settings.ShowDesktopWidget;
        StartWithWindowsCheck.IsChecked = IsStartupEnabled() || _settings.StartWithWindows;
        VolumeSlider.Value = _settings.Volume;
        FontScaleSlider.Value = _settings.WidgetFontScale;
        OpacitySlider.Value = _settings.WidgetOpacity;

        if (!string.IsNullOrWhiteSpace(_settings.AdhanFilePath) && File.Exists(_settings.AdhanFilePath))
        {
            AdhanFileText.Text = Path.GetFileName(_settings.AdhanFilePath);
        }
        else
        {
            AdhanFileText.Text = "لم يتم اختيار ملف أذان (صوت افتراضي)";
        }
    }

    private static bool IsStartupEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRegistryPath, writable: false);
            return key?.GetValue(AppRegistryName) is not null;
        }
        catch
        {
            return false;
        }
    }

    private static void SetStartupEnabled(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRegistryPath, writable: true);
            if (key is null) return;

            if (enable)
            {
                string? exePath = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exePath))
                {
                    // Use the published .exe directly; if launched via dotnet.exe, pass the project DLL safely
                    if (exePath.EndsWith("dotnet.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        string dllPath = System.IO.Path.Combine(AppContext.BaseDirectory, "MawaqitAlexandria.dll");
                        key.SetValue(AppRegistryName, $"\"{exePath}\" \"{dllPath}\"");
                    }
                    else
                    {
                        key.SetValue(AppRegistryName, $"\"{exePath}\"");
                    }
                }
            }
            else
            {
                key.DeleteValue(AppRegistryName, throwOnMissingValue: false);
            }
        }
        catch
        {
        }
    }

    private void LoadPrayerTimes(DateTime date)
    {
        _loadedDate = date;
        _todayPrayers = PrayerTimesCalculator.CalculateForDate(date);
        _firedAlerts.Clear();
        DateText.Text = date.ToString("yyyy/MM/dd");
    }

    private void UpdateCountdownAndAlerts()
    {
        DateTime now = DateTime.Now;
        if (now.Date != _loadedDate)
        {
            LoadPrayerTimes(now.Date);
        }

        foreach (var prayer in _todayPrayers)
        {
            double secondsUntil = (prayer.Time - now).TotalSeconds;

            if (_settings.NotifyBeforeFiveMinutes && secondsUntil <= 300 && secondsUntil > 240)
            {
                string key = $"{prayer.Type}-5min-{now:yyyyMMdd}";
                if (_firedAlerts.Add(key))
                {
                    string body = prayer.HasAdhan
                        ? $"متبقي 5 دقائق على صلاة {prayer.ArabicName} ({prayer.FormattedTime})"
                        : $"متبقي 5 دقائق على موعد {prayer.ArabicName} ({prayer.FormattedTime})";
                    ShowNotification($"اقترب موعد {prayer.ArabicName}", body, timeoutMinutes: 7);
                }
            }

            if (_settings.NotifyAtPrayerTime && secondsUntil <= 0 && secondsUntil > -60)
            {
                string key = $"{prayer.Type}-now-{now:yyyyMMdd}";
                if (_firedAlerts.Add(key))
                {
                    if (prayer.HasAdhan)
                    {
                        ShowNotification($"حان الآن موعد أذان {prayer.ArabicName}",
                            $"حسب توقيت هيئة المساحة المصرية - الإسكندرية ({prayer.FormattedTime})");
                        if (_settings.PlayAdhanAudio)
                        {
                            _adhanPlayer.Play(_settings.AdhanFilePath, _settings.Volume);
                        }
                    }
                    else
                    {
                        ShowNotification($"موعد {prayer.ArabicName}",
                            $"حان الآن وقت {prayer.ArabicName} ({prayer.FormattedTime}) - بدون أذان");
                    }
                }
            }
        }

        foreach (var p in _todayPrayers) p.IsNext = false;

        PrayerItem? next = _todayPrayers.FirstOrDefault(p => p.Time > now);
        TimeSpan remaining;

        if (next is not null)
        {
            next.IsNext = true;
            remaining = next.Time - now;
        }
        else
        {
            var tomorrowPrayers = PrayerTimesCalculator.CalculateForDate(now.Date.AddDays(1));
            next = tomorrowPrayers[0];
            remaining = next.Time - now;
        }

        string countdown = remaining.ToString(@"hh\:mm\:ss");
        NextPrayerNameText.Text = next.ArabicName;
        NextPrayerTimeText.Text = next.FormattedTime;
        NextPrayerNoteText.Text = next.HasAdhan
            ? "سيصلك تنبيه قبل الموعد بـ 5 دقائق وعند الأذان"
            : "الشروق بدون أذان — مؤقت وتنبيه للموعد فقط";
        CountdownText.Text = countdown;

        _widget.UpdateDisplay(next.ArabicName, next.FormattedTime, countdown);
        _desktopWidget.UpdateDisplay(now.Date, _todayPrayers, next, countdown);
        if (_flyout.IsVisible)
        {
            _flyout.UpdateDisplay(now, _todayPrayers, next, countdown);
        }

        Title = $"{next.ArabicName} بعد {countdown} | مواقيت الصلاة";
        string trayText = $"{next.ArabicName} بعد {countdown}";
        _notifyIcon.Text = trayText.Length > 63 ? trayText[..63] : trayText;

        PrayersList.ItemsSource = null;
        PrayersList.ItemsSource = _todayPrayers;
    }

    private void ShowNotification(string title, string message, int timeoutMinutes = 5)
    {
        NotificationToastWindow.ShowToast(title, message, Icon, timeoutMinutes);
    }

    private void ChooseAdhan_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "اختر ملف صوت الأذان",
            Filter = "ملفات الصوت (*.mp3;*.wav;*.m4a)|*.mp3;*.wav;*.m4a|كل الملفات (*.*)|*.*"
        };

        if (dialog.ShowDialog() == true)
        {
            _settings.AdhanFilePath = dialog.FileName;
            _settings.Save();
            ApplySettingsToUi();
        }
    }

    private void TestAdhan_Click(object sender, RoutedEventArgs e)
    {
        _adhanPlayer.Play(_settings.AdhanFilePath, _settings.Volume);
    }

    private void StopAdhan_Click(object sender, RoutedEventArgs e)
    {
        _adhanPlayer.Stop();
    }

    private void TestNotification_Click(object sender, RoutedEventArgs e)
    {
        ShowNotification("تجربة التنبيه - مواقيت الصلاة", "هذا شكل الإشعار الذي سيظهر قبل الصلاة بـ 5 دقائق وعند الأذان.");
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        var btn = sender as System.Windows.Controls.Button;
        if (btn is not null)
        {
            btn.IsEnabled = false;
            btn.Content = "جاري الفحص...";
        }

        try
        {
            using var http = new System.Net.Http.HttpClient();
            http.DefaultRequestHeaders.UserAgent.ParseAdd("MawaqitAlexandria/1.0");
            string json = await http.GetStringAsync("https://api.github.com/repos/Moustafa-ai/Mawaqit/releases/latest");
            using var doc = System.Text.Json.JsonDocument.Parse(json);

            string tag = doc.RootElement.GetProperty("tag_name").GetString() ?? "";
            string latestStr = tag.TrimStart('v', 'V');
            var currentVer = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);

            if (!Version.TryParse(latestStr, out var latestVer) || latestVer <= currentVer)
            {
                System.Windows.MessageBox.Show(
                    $"أنت تستخدم أحدث إصدار بالفعل (v{currentVer.Major}.{currentVer.Minor}.{currentVer.Build}).",
                    "تحديث البرنامج",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            // Find MawaqitAlexandria.exe direct download URL
            string? downloadUrl = null;
            if (doc.RootElement.TryGetProperty("assets", out var assets))
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    string name = asset.GetProperty("name").GetString() ?? "";
                    if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        downloadUrl = asset.GetProperty("browser_download_url").GetString();
                        break;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(downloadUrl))
            {
                System.Windows.MessageBox.Show("لم يتم العثور على ملف التحديث (.exe) في آخر إصدار.", "تحديث البرنامج");
                return;
            }

            if (btn is not null) btn.Content = "جاري التحميل...";

            string currentExe = Environment.ProcessPath ?? string.Empty;
            string tempExe = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MawaqitAlexandria_update.exe");

            byte[] bytes = await http.GetByteArrayAsync(downloadUrl);
            await File.WriteAllBytesAsync(tempExe, bytes);

            if (!string.IsNullOrWhiteSpace(currentExe) && currentExe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !currentExe.EndsWith("dotnet.exe", StringComparison.OrdinalIgnoreCase))
            {
                // Replace the running .exe right after exit and restart automatically
                string batPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mawaqit_update.bat");
                string bat = $"""
                    @echo off
                    timeout /t 1 /nobreak >nul
                    move /y "{tempExe}" "{currentExe}" >nul
                    start "" "{currentExe}"
                    del "%~f0"
                    """;
                await File.WriteAllTextAsync(batPath, bat);

                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = batPath,
                    CreateNoWindow = true,
                    UseShellExecute = false
                });

                _isRealExit = true;
                _flyout.Close();
                _widget.Close();
                _desktopWidget.Close();
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
                System.Windows.Application.Current.Shutdown();
            }
            else
            {
                // If running via `dotnet run`, save to Downloads and launch it directly
                string downloadsPath = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "Downloads",
                    "MawaqitAlexandria.exe");
                File.Copy(tempExe, downloadsPath, overwrite: true);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = downloadsPath,
                    UseShellExecute = true
                });
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"تعذر التحديث التلقائي الآن.\n{ex.Message}",
                "خطأ في الاتصال",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            if (btn is not null)
            {
                btn.IsEnabled = true;
                btn.Content = "تحديث البرنامج";
            }
        }
    }

    private void HideToTray_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        ShowNotification("البرنامج يعمل في الخلفية", "مؤقت الصلاة القادمة موجود على شريط المهام وبجانب الساعة.");
    }

    private void SettingChanged(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        _settings.NotifyBeforeFiveMinutes = BeforeFiveCheck.IsChecked == true;
        _settings.NotifyAtPrayerTime = AtTimeCheck.IsChecked == true;
        _settings.Save();
    }

    private void ShowWidget_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        _settings.ShowTaskbarWidget = ShowWidgetCheck.IsChecked == true;
        _settings.Save();

        if (_settings.ShowTaskbarWidget)
        {
            _widget.Show();
        }
        else
        {
            _widget.Hide();
        }
    }

    private void LockTaskbarWidget_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        _settings.LockTaskbarWidgetPosition = LockTaskbarWidgetCheck.IsChecked == true;
        _settings.Save();
        _widget.SetPositionLocked(_settings.LockTaskbarWidgetPosition);
    }

    private void ShowDesktopWidget_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        _settings.ShowDesktopWidget = ShowDesktopWidgetCheck.IsChecked == true;
        _settings.Save();

        if (_settings.ShowDesktopWidget)
        {
            _desktopWidget.Show();
        }
        else
        {
            _desktopWidget.Hide();
        }
    }

    private void StartWithWindows_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        bool enable = StartWithWindowsCheck.IsChecked == true;
        _settings.StartWithWindows = enable;
        _settings.Save();
        SetStartupEnabled(enable);
    }

    private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded) return;
        _settings.Volume = VolumeSlider.Value;
        _adhanPlayer.SetVolume(_settings.Volume);
        _settings.Save();
    }

    private void ApplyAppearanceToWidgets()
    {
        _widget.ApplyAppearance(_settings.WidgetFontScale, _settings.WidgetOpacity, _settings.AccentColorHex);
        _desktopWidget.ApplyAppearance(_settings.WidgetFontScale, _settings.WidgetOpacity, _settings.AccentColorHex);
        _flyout.SetAccentColor(_settings.AccentColorHex);
    }

    private void AppearanceSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded) return;
        _settings.WidgetFontScale = FontScaleSlider.Value;
        _settings.WidgetOpacity = OpacitySlider.Value;
        _settings.Save();
        ApplyAppearanceToWidgets();
    }

    private void AccentColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string hex)
        {
            _settings.AccentColorHex = hex;
            _settings.Save();
            ApplyAppearanceToWidgets();
        }
    }

    private void Window_Closing(object sender, CancelEventArgs e)
    {
        if (!_isRealExit)
        {
            e.Cancel = true;
            Hide();
            ShowNotification("تم التصغير بجانب الساعة", "سيستمر البرنامج في حساب المواقيت وإرسال التنبيهات.");
        }
    }
}
