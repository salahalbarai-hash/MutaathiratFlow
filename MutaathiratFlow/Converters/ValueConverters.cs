using System.Globalization;
using TamweelFlow.Models;

namespace TamweelFlow.Converters;

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool b ? !b : true;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool b ? !b : false;
}

public sealed class StringNotEmptyConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is string s && !string.IsNullOrWhiteSpace(s);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class IntGreaterThanZeroConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is int i && i > 0;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class InstallmentStatusToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is InstallmentStatus status
            ? status switch
            {
                InstallmentStatus.Overdue => Color.FromArgb("#DC2626"),
                InstallmentStatus.DueToday => Color.FromArgb("#EA580C"),
                InstallmentStatus.Upcoming => Color.FromArgb("#2563EB"),
                InstallmentStatus.Paid => Color.FromArgb("#16A34A"),
                _ => Color.FromArgb("#4B5563")
            }
            : Color.FromArgb("#4B5563");
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class InstallmentStatusToBgColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is InstallmentStatus status
            ? status switch
            {
                InstallmentStatus.Overdue => Color.FromArgb("#FEE2E2"),
                InstallmentStatus.DueToday => Color.FromArgb("#FFEDD5"),
                InstallmentStatus.Upcoming => Color.FromArgb("#DBEAFE"),
                InstallmentStatus.Paid => Color.FromArgb("#DCFCE7"),
                _ => Color.FromArgb("#F3F4F6")
            }
            : Color.FromArgb("#F3F4F6");
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class BoolToPaidButtonTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? "إلغاء السداد" : "تسديد";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class BoolToPaidButtonColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? Color.FromArgb("#6B7280") : Color.FromArgb("#16A34A");

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
