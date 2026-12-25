using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MawaqitAlexandria;

public partial class NotificationToastWindow : Window
{
    private static readonly List<NotificationToastWindow> ActiveToasts = new();
    private const double MarginRight = 14;
    private const double MarginBottom = 14;
    private const double GapBetweenToasts = 8;

    private readonly DispatcherTimer _timeoutTimer = new();

    public NotificationToastWindow(string title, string message, ImageSource logo, int timeoutMinutes = 5)
    {
        InitializeComponent();
        TitleText.Text = title;
        MessageText.Text = message;
        LogoImage.Source = logo;

        _timeoutTimer.Interval = TimeSpan.FromMinutes(timeoutMinutes);
        _timeoutTimer.Tick += (_, _) => Dismiss();

        Loaded += (_, _) =>
        {
            ActiveToasts.Add(this);
            PositionAndAnimateIn();
            _timeoutTimer.Start();
        };

        Closed += (_, _) =>
        {
            _timeoutTimer.Stop();
            ActiveToasts.Remove(this);
            RepositionAllToasts();
        };
    }

    private void PositionAndAnimateIn()
    {
        UpdateLayout();
        double workWidth = SystemParameters.WorkArea.Width;
        double workHeight = SystemParameters.WorkArea.Height;

        Left = workWidth - Width - MarginRight;
        double targetTop = CalculateTargetTop(this, workHeight);

        // Slide smoothly UP from below the taskbar
        Top = workHeight + 20;
        var slideUp = new DoubleAnimation
        {
            From = Top,
            To = targetTop,
            Duration = TimeSpan.FromMilliseconds(260),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        BeginAnimation(TopProperty, slideUp);
    }

    private static double CalculateTargetTop(NotificationToastWindow toast, double workHeight)
    {
        double bottom = workHeight - MarginBottom;
        foreach (var existing in ActiveToasts)
        {
            if (ReferenceEquals(existing, toast)) break;
            double h = existing.ActualHeight > 0 ? existing.ActualHeight : 76;
            bottom -= h + GapBetweenToasts;
        }
        double toastHeight = toast.ActualHeight > 0 ? toast.ActualHeight : 76;
        return Math.Max(12, bottom - toastHeight);
    }

    private static void RepositionAllToasts()
    {
        double workHeight = SystemParameters.WorkArea.Height;
        foreach (var toast in ActiveToasts.ToList())
        {
            double targetTop = CalculateTargetTop(toast, workHeight);
            var moveAnim = new DoubleAnimation
            {
                To = targetTop,
                Duration = TimeSpan.FromMilliseconds(200),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            toast.BeginAnimation(TopProperty, moveAnim);
        }
    }

    private void Dismiss()
    {
        _timeoutTimer.Stop();
        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Dismiss();
    }

    public static void ShowToast(string title, string message, ImageSource logo, int timeoutMinutes = 5)
    {
        var toast = new NotificationToastWindow(title, message, logo, timeoutMinutes);
        toast.Show();
    }
}
