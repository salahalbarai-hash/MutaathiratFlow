using CommunityToolkit.Maui.Views;
using Microsoft.Maui.Controls.Shapes;

namespace TamweelFlow.Views;

public enum DialogTone
{
    Primary,
    Success,
    Warning,
    Danger
}

/// <summary>
/// نافذة منبثقة احترافية باللغة العربية واتجاه RTL للتنبيهات والتأكيدات وقوائم الخيارات وإدخال النصوص.
/// </summary>
public sealed class AppDialogPopup : Popup<string>
{
    public const string CancelResultToken = "__DIALOG_CANCEL__";
    public const string AcceptResultToken = "__DIALOG_ACCEPT__";

    private readonly Entry? _promptEntry;

    public AppDialogPopup(
        string title,
        string message,
        DialogTone tone,
        string? acceptText,
        string? cancelText,
        string? destructiveOption = null,
        IReadOnlyList<string>? options = null,
        bool isPrompt = false,
        string initialPromptValue = "",
        string? selectedOption = null)
    {
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Colors.Transparent;
        Padding = 0;

        var density = DeviceDisplay.Current.MainDisplayInfo.Density;
        var screenWidthDp = density > 0
            ? DeviceDisplay.Current.MainDisplayInfo.Width / density
            : 380d;
        double popupWidth = Math.Clamp(screenWidthDp - 44d, 280d, 400d);

        var (accentColor, badgeBg, badgeSymbol) = tone switch
        {
            DialogTone.Success => (Color.FromArgb("#16A34A"), Color.FromArgb("#DCFCE7"), "✓"),
            DialogTone.Danger => (Color.FromArgb("#D22F2F"), Color.FromArgb("#FEE2E2"), "!"),
            DialogTone.Warning => (Color.FromArgb("#EA580C"), Color.FromArgb("#FFEDD5"), "!"),
            _ => (Color.FromArgb("#1E293B"), Color.FromArgb("#E2E8F0"), options is { Count: > 0 } ? "⋮" : "ℹ")
        };

        var rootBorder = new Border
        {
            WidthRequest = popupWidth,
            BackgroundColor = Colors.White,
            Stroke = Color.FromArgb("#E2E8F0"),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(20) },
            Padding = 0
        };

        var outerStack = new VerticalStackLayout { Spacing = 0 };

        // شريط علوي رفيع بلون الحالة
        outerStack.Children.Add(new BoxView
        {
            HeightRequest = 5,
            Color = accentColor
        });

        var bodyStack = new VerticalStackLayout
        {
            Padding = new Thickness(20, 18, 20, 18),
            Spacing = 14
        };

        // الرأس: شارة + العنوان
        var headerGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = GridLength.Star }
            },
            ColumnSpacing = 12
        };

        var badge = new Border
        {
            WidthRequest = 38,
            HeightRequest = 38,
            BackgroundColor = badgeBg,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(12) },
            VerticalOptions = LayoutOptions.Start,
            Content = new Label
            {
                Text = badgeSymbol,
                FontFamily = "CairoBold",
                FontSize = 18,
                TextColor = accentColor,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center
            }
        };

        var titleLabel = new Label
        {
            Text = title,
            FontFamily = "CairoBold",
            FontSize = 16,
            TextColor = Color.FromArgb("#0F172A"),
            VerticalTextAlignment = TextAlignment.Center,
            LineBreakMode = LineBreakMode.WordWrap
        };

        Grid.SetColumn(badge, 0);
        Grid.SetColumn(titleLabel, 1);
        headerGrid.Children.Add(badge);
        headerGrid.Children.Add(titleLabel);
        bodyStack.Children.Add(headerGrid);

        // نص الرسالة
        if (!string.IsNullOrWhiteSpace(message))
        {
            bodyStack.Children.Add(new Label
            {
                Text = message,
                FontFamily = "CairoRegular",
                FontSize = 14,
                TextColor = Color.FromArgb("#475569"),
                LineBreakMode = LineBreakMode.WordWrap
            });
        }

        // حقل إدخال نصي في وضع التعديل/الإدخال
        if (isPrompt)
        {
            _promptEntry = new Entry
            {
                Text = initialPromptValue,
                FontFamily = "CairoRegular",
                FontSize = 15,
                TextColor = Color.FromArgb("#0F172A"),
                BackgroundColor = Colors.Transparent
            };

            bodyStack.Children.Add(new Border
            {
                BackgroundColor = Color.FromArgb("#F8FAFC"),
                Stroke = Color.FromArgb("#CBD5E1"),
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(10) },
                Padding = new Thickness(12, 2),
                Content = _promptEntry
            });
        }

        // قائمة الخيارات المتعددة (ActionSheet)
        if (options is { Count: > 0 })
        {
            var optionsStack = new VerticalStackLayout { Spacing = 8 };

            foreach (var option in options)
            {
                bool isPaymentAction = option.Contains("تم السداد", StringComparison.Ordinal) ||
                                       option.StartsWith("تسديد", StringComparison.Ordinal);
                bool isDestructive = !string.IsNullOrEmpty(destructiveOption) && option == destructiveOption;
                bool isSelected = !string.IsNullOrEmpty(selectedOption) && option == selectedOption;

                Color btnBg;
                Color btnText;
                if (isDestructive)
                {
                    btnBg = Color.FromArgb("#FEE2E2");
                    btnText = Color.FromArgb("#D22F2F");
                }
                else if (isPaymentAction)
                {
                    btnBg = Color.FromArgb("#16A34A");
                    btnText = Colors.White;
                }
                else if (isSelected)
                {
                    btnBg = Color.FromArgb("#1E293B");
                    btnText = Colors.White;
                }
                else
                {
                    btnBg = Color.FromArgb("#F1F5F9");
                    btnText = Color.FromArgb("#0F172A");
                }

                var optionText = option;
                var displayLabel = isSelected ? $"✓  {optionText}" : optionText;
                var optionBtn = new Button
                {
                    Text = displayLabel,
                    FontFamily = "CairoBold",
                    FontSize = 14,
                    BackgroundColor = btnBg,
                    TextColor = btnText,
                    CornerRadius = 12,
                    HeightRequest = 46,
                    MinimumHeightRequest = 46,
                    Padding = new Thickness(12, 0)
                };
                optionBtn.Clicked += async (_, _) => await CloseAsync(optionText);
                optionsStack.Children.Add(optionBtn);
            }

            bodyStack.Children.Add(new ScrollView
            {
                MaximumHeightRequest = 260,
                Content = optionsStack
            });
        }

        // أزرار الإجراءات السفلية
        if (!string.IsNullOrEmpty(acceptText) && !string.IsNullOrEmpty(cancelText))
        {
            var footerGrid = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition { Width = GridLength.Star },
                    new ColumnDefinition { Width = GridLength.Star }
                },
                ColumnSpacing = 10,
                Margin = new Thickness(0, 4, 0, 0)
            };

            var acceptBtn = new Button
            {
                Text = acceptText,
                FontFamily = "CairoBold",
                FontSize = 14,
                BackgroundColor = tone == DialogTone.Danger ? Color.FromArgb("#D22F2F") : Color.FromArgb("#1E293B"),
                TextColor = Colors.White,
                CornerRadius = 12,
                HeightRequest = 44,
                MinimumHeightRequest = 44
            };
            acceptBtn.Clicked += async (_, _) =>
            {
                var result = isPrompt ? (_promptEntry?.Text ?? string.Empty) : AcceptResultToken;
                await CloseAsync(result);
            };

            var cancelBtn = new Button
            {
                Text = cancelText,
                FontFamily = "CairoBold",
                FontSize = 14,
                BackgroundColor = Color.FromArgb("#E2E8F0"),
                TextColor = Color.FromArgb("#1E293B"),
                CornerRadius = 12,
                HeightRequest = 44,
                MinimumHeightRequest = 44
            };
            cancelBtn.Clicked += async (_, _) => await CloseAsync(CancelResultToken);

            Grid.SetColumn(acceptBtn, 0);
            Grid.SetColumn(cancelBtn, 1);
            footerGrid.Children.Add(acceptBtn);
            footerGrid.Children.Add(cancelBtn);
            bodyStack.Children.Add(footerGrid);
        }
        else if (!string.IsNullOrEmpty(cancelText))
        {
            bool isSingleConfirm = options is null || options.Count == 0;
            var closeBtn = new Button
            {
                Text = cancelText,
                FontFamily = "CairoBold",
                FontSize = 14,
                BackgroundColor = isSingleConfirm ? accentColor : Color.FromArgb("#E2E8F0"),
                TextColor = isSingleConfirm ? Colors.White : Color.FromArgb("#1E293B"),
                CornerRadius = 12,
                HeightRequest = 44,
                MinimumHeightRequest = 44,
                Margin = new Thickness(0, 4, 0, 0)
            };
            closeBtn.Clicked += async (_, _) => await CloseAsync(CancelResultToken);
            bodyStack.Children.Add(closeBtn);
        }

        outerStack.Children.Add(bodyStack);
        rootBorder.Content = outerStack;
        Content = rootBorder;
    }
}
