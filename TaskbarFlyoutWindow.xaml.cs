using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace MawaqitAlexandria;

public sealed class FlyoutPrayerRow
{
    public string ArabicName { get; init; } = string.Empty;
    public string FormattedTime { get; init; } = string.Empty;
    public bool IsPast { get; init; }
    public bool IsNext { get; init; }
    public string RemainingText { get; init; } = string.Empty;
    public string StatusIcon { get; init; } = string.Empty;
    public System.Windows.Media.Brush AccentBrush { get; init; } = System.Windows.Media.Brushes.Gold;
}

public partial class TaskbarFlyoutWindow : Window
{
    public event Action? RefreshRequested;
    public event Action? OpenSettingsRequested;

    private string _accentHex = "#FBBF24";

    private static readonly string[] ArabicDays =
    [
        "الأحد", "الإثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت"
    ];

    private static readonly string[] HijriMonths =
    [
        "محرم", "صفر", "ربيع الأول", "ربيع الآخر", "جمادى الأولى", "جمادى الآخرة",
        "رجب", "شعبان", "رمضان", "شوال", "ذو القعدة", "ذو الحجة"
    ];

    public TaskbarFlyoutWindow()
    {
        InitializeComponent();
    }

    public void SetAccentColor(string accentHex)
    {
        _accentHex = accentHex;
    }

    public void PositionAboveWidget(double widgetLeft, double widgetWidth)
    {
        UpdateLayout();
        double maxLeft = Math.Max(0, SystemParameters.PrimaryScreenWidth - Width - 8);
        Left = Math.Clamp(widgetLeft + (widgetWidth - Width) / 2.0, 8, maxLeft);
        Top = Math.Max(8, SystemParameters.WorkArea.Height - ActualHeight - 8);
    }

    public void UpdateDisplay(DateTime now, IEnumerable<PrayerItem> prayers, PrayerItem nextPrayer, string countdown)
    {
        DayNameText.Text = ArabicDays[(int)now.DayOfWeek];

        var hijri = new UmAlQuraCalendar();
        int hDay = hijri.GetDayOfMonth(now);
        int hMonth = hijri.GetMonth(now);
        int hYear = hijri.GetYear(now);
        HijriDateText.Text = $"{hDay} {HijriMonths[hMonth - 1]} {hYear} هـ";
        GregorianDateText.Text = $"الإسكندرية — مصر ({now:yyyy/MM/dd})";

        System.Windows.Media.Brush accentBrush;
        try
        {
            var c = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(_accentHex);
            accentBrush = new SolidColorBrush(c);
        }
        catch
        {
            accentBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(251, 191, 36));
        }

        var prayerList = prayers.ToList();
        int nextIndex = prayerList.FindIndex(p => p.Type == nextPrayer.Type);
        bool afterIsha = nextPrayer.Time.Date > now.Date;

        FlyoutPrayersList.ItemsSource = prayerList.Select((p, idx) =>
        {
            bool isNext = p.Type == nextPrayer.Type;
            bool isPast = afterIsha ? false : (nextIndex >= 0 && idx < nextIndex);
            string statusIcon = isNext ? "↵" : (isPast ? "✓" : "◷");

            return new FlyoutPrayerRow
            {
                ArabicName = p.ArabicName,
                FormattedTime = isNext ? nextPrayer.FormattedTime : p.FormattedTime,
                IsPast = isPast,
                IsNext = isNext,
                RemainingText = isNext ? countdown : string.Empty,
                StatusIcon = statusIcon,
                AccentBrush = accentBrush
            };
        }).ToList();
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        RefreshRequested?.Invoke();
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        OpenSettingsRequested?.Invoke();
    }

    private void Window_Deactivated(object sender, EventArgs e)
    {
        Hide();
    }
}
