namespace TamweelFlow.Services;

/// <summary>
/// خدمة حفظ واسترجاع إعدادات التطبيق المحلية.
/// </summary>
public sealed class AppPreferencesService
{
    private const string DefaultUpcomingDaysKey = "default_upcoming_days";
    private const int FallbackUpcomingDays = 3;

    public int DefaultUpcomingDays
    {
        get
        {
            var value = Preferences.Default.Get(DefaultUpcomingDaysKey, FallbackUpcomingDays);
            return value is >= 1 and <= 60 ? value : FallbackUpcomingDays;
        }
        set
        {
            var clamped = Math.Clamp(value, 1, 60);
            Preferences.Default.Set(DefaultUpcomingDaysKey, clamped);
        }
    }
}
