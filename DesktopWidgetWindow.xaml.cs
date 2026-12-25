using System.Windows;
using System.Windows.Input;

namespace MawaqitAlexandria;

public sealed class DesktopPrayerRow
{
    public string ArabicName { get; init; } = string.Empty;
    public string FormattedTime { get; init; } = string.Empty;
    public bool IsNext { get; init; }
    public string RemainingText { get; init; } = string.Empty;
}

public partial class DesktopWidgetWindow : Window
{
    public event Action? OpenMainRequested;

    public DesktopWidgetWindow()
    {
        InitializeComponent();
        PositionOnDesktop();
    }

    public void PositionOnDesktop()
    {
        Left = 24;
        Top = 24;
    }

    public void ApplyAppearance(double fontScale, double opacity, string accentHex)
    {
        double scale = Math.Clamp(fontScale, 0.8, 1.35);
        HeroCountdownText.FontSize = 17 * scale;
        HeroPrayerNameText.FontSize = 22 * scale;
        HeroPrayerTimeText.FontSize = 13.5 * scale;
        Width = Math.Round(330 * scale);
        Opacity = Math.Clamp(opacity, 0.4, 1.0);

        try
        {
            var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(accentHex);
            HeroCountdownText.Foreground = new System.Windows.Media.SolidColorBrush(color);
        }
        catch
        {
        }
    }

    public void UpdateDisplay(DateTime date, IEnumerable<PrayerItem> prayers, PrayerItem nextPrayer, string countdown)
    {
        DateText.Text = date.ToString("yyyy/MM/dd");
        HeroPrayerNameText.Text = nextPrayer.ArabicName;
        HeroPrayerTimeText.Text = nextPrayer.FormattedTime;
        HeroCountdownText.Text = countdown;

        DesktopPrayersList.ItemsSource = prayers.Select(p =>
        {
            bool isNext = p.Type == nextPrayer.Type;
            return new DesktopPrayerRow
            {
                ArabicName = p.ArabicName,
                FormattedTime = isNext ? nextPrayer.FormattedTime : p.FormattedTime,
                IsNext = isNext,
                RemainingText = isNext ? countdown : string.Empty
            };
        }).ToList();
    }

    private void Widget_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1)
        {
            try
            {
                DragMove();
            }
            catch
            {
            }
        }
    }

    private void Widget_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        OpenMainRequested?.Invoke();
    }
}
