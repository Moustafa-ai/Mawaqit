namespace MawaqitAlexandria;

public enum PrayerType
{
    Fajr,
    Sunrise,
    Dhuhr,
    Asr,
    Maghrib,
    Isha
}

public sealed class PrayerItem
{
    public PrayerType Type { get; init; }
    public string ArabicName { get; init; } = string.Empty;
    public DateTime Time { get; init; }
    public bool HasAdhan { get; init; }
    public bool IsNext { get; set; }

    public string FormattedTime => Time.ToString("hh:mm tt")
        .Replace("AM", "ص")
        .Replace("PM", "م");
}

public static class PrayerTimesCalculator
{
    public const double AlexandriaLatitude = 31.2001;
    public const double AlexandriaLongitude = 29.9187;

    private const double FajrAngle = 19.5;
    private const double IshaAngle = 17.5;

    public static List<PrayerItem> CalculateForDate(
        DateTime date,
        double latitude = AlexandriaLatitude,
        double longitude = AlexandriaLongitude)
    {
        double timeZoneOffsetHours = TimeZoneInfo.Local.GetUtcOffset(date).TotalHours;
        double jd = ToJulianDate(date.Year, date.Month, date.Day) - longitude / (15.0 * 24.0);

        double fajrHours = ComputeAngleTime(jd, latitude, 180.0 - FajrAngle, 5.0 / 24.0);
        double sunriseHours = ComputeAngleTime(jd, latitude, 180.0 - 0.833, 6.0 / 24.0);
        double dhuhrHours = ComputeMidDay(jd, 12.0 / 24.0);
        double asrHours = ComputeAsr(jd, latitude, 1, 13.0 / 24.0);
        double sunsetHours = ComputeAngleTime(jd, latitude, 0.833, 18.0 / 24.0);
        double ishaHours = ComputeAngleTime(jd, latitude, IshaAngle, 18.0 / 24.0);

        double shift = timeZoneOffsetHours - longitude / 15.0;

        DateTime baseDate = date.Date;
        return new List<PrayerItem>
        {
            CreateItem(PrayerType.Fajr, "الفجر", baseDate, fajrHours + shift, hasAdhan: true),
            CreateItem(PrayerType.Sunrise, "الشروق", baseDate, sunriseHours + shift, hasAdhan: false),
            CreateItem(PrayerType.Dhuhr, "الظهر", baseDate, dhuhrHours + shift, hasAdhan: true),
            CreateItem(PrayerType.Asr, "العصر", baseDate, asrHours + shift, hasAdhan: true),
            CreateItem(PrayerType.Maghrib, "المغرب", baseDate, sunsetHours + shift, hasAdhan: true),
            CreateItem(PrayerType.Isha, "العشاء", baseDate, ishaHours + shift, hasAdhan: true)
        };
    }

    private static PrayerItem CreateItem(PrayerType type, string name, DateTime baseDate, double hours, bool hasAdhan)
    {
        hours = FixHour(hours);
        int h = (int)Math.Floor(hours);
        int m = (int)Math.Round((hours - h) * 60.0);
        if (m == 60)
        {
            m = 0;
            h = (h + 1) % 24;
        }
        return new PrayerItem
        {
            Type = type,
            ArabicName = name,
            Time = baseDate.AddHours(h).AddMinutes(m),
            HasAdhan = hasAdhan
        };
    }

    private static double ComputeMidDay(double jd, double timeFraction)
    {
        double eqt = SunPosition(jd + timeFraction).EquationOfTime;
        return FixHour(12.0 - eqt);
    }

    private static double ComputeAngleTime(double jd, double latitude, double angle, double timeFraction)
    {
        double decl = SunPosition(jd + timeFraction).Declination;
        double noon = ComputeMidDay(jd, timeFraction);

        double numerator = -SinDeg(angle) - SinDeg(decl) * SinDeg(latitude);
        double denominator = CosDeg(decl) * CosDeg(latitude);
        double value = Math.Clamp(numerator / denominator, -1.0, 1.0);
        double t = AcosDeg(value) / 15.0;

        return noon + (angle > 90.0 ? -t : t);
    }

    private static double ComputeAsr(double jd, double latitude, int shadowFactor, double timeFraction)
    {
        double decl = SunPosition(jd + timeFraction).Declination;
        double angle = -ArccotDeg(shadowFactor + TanDeg(Math.Abs(latitude - decl)));
        return ComputeAngleTime(jd, latitude, angle, timeFraction);
    }

    private static (double Declination, double EquationOfTime) SunPosition(double jd)
    {
        double d = jd - 2451545.0;
        double g = FixAngle(357.529 + 0.98560028 * d);
        double q = FixAngle(280.459 + 0.98564736 * d);
        double l = FixAngle(q + 1.915 * SinDeg(g) + 0.020 * SinDeg(2 * g));
        double e = 23.439 - 0.00000036 * d;

        double ra = Atan2Deg(CosDeg(e) * SinDeg(l), CosDeg(l)) / 15.0;
        double eqt = q / 15.0 - FixHour(ra);
        double decl = AsinDeg(SinDeg(e) * SinDeg(l));

        return (decl, eqt);
    }

    private static double ToJulianDate(int year, int month, int day)
    {
        if (month <= 2)
        {
            year -= 1;
            month += 12;
        }
        int a = year / 100;
        int b = 2 - a + a / 4;
        return Math.Floor(365.25 * (year + 4716)) + Math.Floor(30.6001 * (month + 1)) + day + b - 1524.5;
    }

    private static double SinDeg(double d) => Math.Sin(d * Math.PI / 180.0);
    private static double CosDeg(double d) => Math.Cos(d * Math.PI / 180.0);
    private static double TanDeg(double d) => Math.Tan(d * Math.PI / 180.0);
    private static double AsinDeg(double x) => Math.Asin(x) * 180.0 / Math.PI;
    private static double AcosDeg(double x) => Math.Acos(x) * 180.0 / Math.PI;
    private static double Atan2Deg(double y, double x) => Math.Atan2(y, x) * 180.0 / Math.PI;
    private static double ArccotDeg(double x) => Math.Atan(1.0 / x) * 180.0 / Math.PI;

    private static double FixAngle(double a)
    {
        a -= 360.0 * Math.Floor(a / 360.0);
        return a < 0 ? a + 360.0 : a;
    }

    private static double FixHour(double h)
    {
        h -= 24.0 * Math.Floor(h / 24.0);
        return h < 0 ? h + 24.0 : h;
    }
}
