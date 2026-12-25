using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace MawaqitAlexandria;

public partial class TaskbarWidgetWindow : Window
{
    private const int GWL_STYLE = -16;
    private const int WS_CHILD = 0x40000000;
    private const int WS_POPUP = unchecked((int)0x80000000);
    private static readonly IntPtr HWND_TOP = new(0);
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(
        IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    public event Action? OpenMainRequested;
    public event Action? FlyoutToggleRequested;
    public event Action<double>? PositionChanged;

    private bool _isDragging;
    private bool _didMoveDuringDrag;
    private bool _isPositionLocked;
    private bool _isEmbedded;
    private IntPtr _taskbarHwnd = IntPtr.Zero;
    private double _dragStartCursorX;
    private double _dragStartWindowLeft;

    public TaskbarWidgetWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => EmbedIntoTaskbar();
        PositionOnTaskbar();
        MouseMove += Widget_MouseMove;
        MouseLeftButtonUp += Widget_MouseLeftButtonUp;
    }

    private void EmbedIntoTaskbar()
    {
        try
        {
            _taskbarHwnd = FindWindow("Shell_TrayWnd", null);
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (_taskbarHwnd == IntPtr.Zero || hwnd == IntPtr.Zero) return;

            // Convert window to a true child of the Windows taskbar (never goes behind it or flickers)
            int style = GetWindowLong(hwnd, GWL_STYLE);
            style = (style & ~WS_POPUP) | WS_CHILD;
            SetWindowLong(hwnd, GWL_STYLE, style);
            SetParent(hwnd, _taskbarHwnd);
            _isEmbedded = true;

            PlaceInsideTaskbar(Left);
        }
        catch
        {
            _isEmbedded = false;
        }
    }

    private void PlaceInsideTaskbar(double desiredLeft)
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (_isEmbedded && _taskbarHwnd != IntPtr.Zero && hwnd != IntPtr.Zero)
        {
            if (GetWindowRect(_taskbarHwnd, out RECT tbRect))
            {
                int tbWidth = tbRect.Right - tbRect.Left;
                int tbHeight = tbRect.Bottom - tbRect.Top;
                int w = (int)Math.Max(110, Math.Round(ActualWidth > 0 ? ActualWidth : 150));
                int h = (int)Math.Max(32, Math.Round(ActualHeight > 0 ? ActualHeight : Height));

                int x = (int)Math.Clamp(desiredLeft, 0, Math.Max(0, tbWidth - w));
                int y = Math.Max(0, (tbHeight - h) / 2);

                SetWindowPos(hwnd, HWND_TOP, x, y, w, h, SWP_NOACTIVATE | SWP_SHOWWINDOW);
                return;
            }
        }

        // Fallback if not embedded
        var screenHeight = SystemParameters.PrimaryScreenHeight;
        var workHeight = SystemParameters.WorkArea.Height;
        double taskbarHeight = Math.Max(40, screenHeight - workHeight);
        Left = desiredLeft;
        Top = workHeight + (taskbarHeight - Height) / 2.0;
    }

    public void SetPositionLocked(bool locked)
    {
        _isPositionLocked = locked;
        ToolTip = locked
            ? "المكان مقفول • كليك لعرض المواقيت"
            : "اسحب يمين/شمال لتحديد المكان • كليك لعرض المواقيت";
    }

    public void EnsureAlwaysOnTop()
    {
        if (!IsVisible) return;
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;

        if (_isEmbedded)
        {
            // Keep above sibling taskbar elements without any flicker
            SetWindowPos(hwnd, HWND_TOP, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }
        else
        {
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }
    }

    public void ApplyAppearance(double fontScale, double opacity, string accentHex)
    {
        double scale = Math.Clamp(fontScale, 0.8, 1.35);
        WidgetAfterLabelText.FontSize = 11 * scale;
        WidgetPrayerNameText.FontSize = 11 * scale;
        WidgetCountdownText.FontSize = 11.5 * scale;
        WidgetPrayerTimeText.FontSize = 11.5 * scale;
        Opacity = Math.Clamp(opacity, 0.4, 1.0);

        try
        {
            var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(accentHex);
            WidgetCountdownText.Foreground = new SolidColorBrush(color);
        }
        catch
        {
        }
    }

    public void PositionOnTaskbar(double? savedLeft = null)
    {
        var screenWidth = SystemParameters.PrimaryScreenWidth;
        double defaultLeft = Math.Max(180, (screenWidth / 2.0) - 360);
        double targetLeft = Math.Clamp(savedLeft ?? defaultLeft, 0, Math.Max(0, screenWidth - 150));
        Left = targetLeft;
        PlaceInsideTaskbar(targetLeft);
    }

    public void UpdateDisplay(string prayerName, string formattedTime, string countdown)
    {
        WidgetPrayerNameText.Text = prayerName;
        WidgetPrayerTimeText.Text = formattedTime;
        WidgetCountdownText.Text = countdown;
        EnsureAlwaysOnTop();
    }

    private void Widget_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1)
        {
            if (_isPositionLocked)
            {
                FlyoutToggleRequested?.Invoke();
                return;
            }
            _isDragging = true;
            _didMoveDuringDrag = false;
            _dragStartCursorX = PointToScreen(e.GetPosition(this)).X;
            _dragStartWindowLeft = Left;
            CaptureMouse();
        }
    }

    private void Widget_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDragging) return;

        double currentCursorX = PointToScreen(e.GetPosition(this)).X;
        double deltaX = currentCursorX - _dragStartCursorX;
        if (Math.Abs(deltaX) > 3) _didMoveDuringDrag = true;

        double newLeft = Math.Clamp(_dragStartWindowLeft + deltaX, 0, Math.Max(0, SystemParameters.PrimaryScreenWidth - ActualWidth));
        Left = newLeft;
        PlaceInsideTaskbar(newLeft);
    }

    private void Widget_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        ReleaseMouseCapture();
        if (_didMoveDuringDrag)
        {
            PositionChanged?.Invoke(Left);
        }
        else
        {
            FlyoutToggleRequested?.Invoke();
        }
    }

    private void Widget_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        OpenMainRequested?.Invoke();
    }
}
