using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Extensions;
using Microsoft.Maui.Controls.Shapes;
using TamweelFlow.Views;

namespace TamweelFlow.Services;

/// <summary>
/// خدمة عرض النوافذ المنبثقة الاحترافية باللغة العربية واتجاه RTL للتنبيهات والتأكيدات والخيارات.
/// </summary>
public sealed class DialogService
{
    private static Page? CurrentPage =>
        Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page;

    private static PopupOptions CreateOptions(bool canDismissOutside) => new()
    {
        CanBeDismissedByTappingOutsideOfPopup = canDismissOutside,
        PageOverlayColor = Color.FromArgb("#800F172A"),
        Shape = new RoundRectangle { CornerRadius = new CornerRadius(20) }
    };

    private static DialogTone InferTone(string title)
    {
        if (title.Contains("تم", StringComparison.Ordinal))
        {
            return DialogTone.Success;
        }
        if (title.Contains("خطأ", StringComparison.Ordinal) ||
            title.Contains("حذف", StringComparison.Ordinal) ||
            title.Contains("تعذر", StringComparison.Ordinal))
        {
            return DialogTone.Danger;
        }
        if (title.Contains("تنبيه", StringComparison.Ordinal) ||
            title.Contains("ملف غير صالح", StringComparison.Ordinal))
        {
            return DialogTone.Warning;
        }
        return DialogTone.Primary;
    }

    public Task ShowAlertAsync(string title, string message, string cancel = "حسناً")
    {
        return MainThread.InvokeOnMainThreadAsync(async () =>
        {
            var page = CurrentPage;
            if (page is null)
            {
                return;
            }

            var popup = new AppDialogPopup(
                title: title,
                message: message,
                tone: InferTone(title),
                acceptText: null,
                cancelText: cancel);

            await page.ShowPopupAsync<string>(popup, CreateOptions(canDismissOutside: true));
        });
    }

    public Task<bool> ShowConfirmAsync(string title, string message, string accept = "نعم", string cancel = "إلغاء")
    {
        return MainThread.InvokeOnMainThreadAsync(async () =>
        {
            var page = CurrentPage;
            if (page is null)
            {
                return false;
            }

            var popup = new AppDialogPopup(
                title: title,
                message: message,
                tone: InferTone(title),
                acceptText: accept,
                cancelText: cancel);

            var response = await page.ShowPopupAsync<string>(popup, CreateOptions(canDismissOutside: false));
            return !response.WasDismissedByTappingOutsideOfPopup &&
                   response.Result == AppDialogPopup.AcceptResultToken;
        });
    }

    public Task<string?> ShowActionSheetAsync(string title, string cancel, string? destruction, params string[] buttons)
    {
        return MainThread.InvokeOnMainThreadAsync(async () =>
        {
            var page = CurrentPage;
            if (page is null)
            {
                return null;
            }

            var optionList = new List<string>();
            if (buttons is not null)
            {
                optionList.AddRange(buttons.Where(b => !string.IsNullOrWhiteSpace(b)));
            }
            if (!string.IsNullOrWhiteSpace(destruction) && !optionList.Contains(destruction))
            {
                optionList.Add(destruction);
            }

            // فصل السطر الأول كعنوان والباقي كرسالة توضيحية إذا كان النص متعدد الأسطر
            var lines = (title ?? string.Empty).Split('\n', 2, StringSplitOptions.TrimEntries);
            var dialogTitle = lines.Length > 0 ? lines[0] : "خيارات";
            var dialogMessage = lines.Length > 1 ? lines[1] : string.Empty;

            var popup = new AppDialogPopup(
                title: dialogTitle,
                message: dialogMessage,
                tone: DialogTone.Primary,
                acceptText: null,
                cancelText: cancel,
                destructiveOption: destruction,
                options: optionList);

            var response = await page.ShowPopupAsync<string>(popup, CreateOptions(canDismissOutside: true));
            if (response.WasDismissedByTappingOutsideOfPopup ||
                string.IsNullOrEmpty(response.Result) ||
                response.Result == AppDialogPopup.CancelResultToken)
            {
                return null;
            }

            return response.Result;
        });
    }

    public Task<string?> ShowPromptAsync(
        string title,
        string message,
        string initialValue = "",
        string accept = "حفظ",
        string cancel = "إلغاء")
    {
        return MainThread.InvokeOnMainThreadAsync(async () =>
        {
            var page = CurrentPage;
            if (page is null)
            {
                return null;
            }

            var popup = new AppDialogPopup(
                title: title,
                message: message,
                tone: DialogTone.Primary,
                acceptText: accept,
                cancelText: cancel,
                isPrompt: true,
                initialPromptValue: initialValue);

            var response = await page.ShowPopupAsync<string>(popup, CreateOptions(canDismissOutside: false));
            if (response.WasDismissedByTappingOutsideOfPopup ||
                response.Result == AppDialogPopup.CancelResultToken)
            {
                return null;
            }

            return response.Result;
        });
    }

    public Task<int?> ShowPickerPopupAsync(
        string title,
        string subtitle,
        IReadOnlyList<string> items,
        int selectedIndex = -1,
        string cancel = "إلغاء")
    {
        return MainThread.InvokeOnMainThreadAsync(async () =>
        {
            var page = CurrentPage;
            if (page is null || items.Count == 0)
            {
                return (int?)null;
            }

            var selectedText = selectedIndex >= 0 && selectedIndex < items.Count
                ? items[selectedIndex]
                : null;

            var popup = new AppDialogPopup(
                title: title,
                message: subtitle,
                tone: DialogTone.Primary,
                acceptText: null,
                cancelText: cancel,
                options: items,
                selectedOption: selectedText);

            var response = await page.ShowPopupAsync<string>(popup, CreateOptions(canDismissOutside: true));
            if (response.WasDismissedByTappingOutsideOfPopup ||
                string.IsNullOrEmpty(response.Result) ||
                response.Result == AppDialogPopup.CancelResultToken)
            {
                return (int?)null;
            }

            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] == response.Result)
                {
                    return (int?)i;
                }
            }

            return (int?)null;
        });
    }
}
