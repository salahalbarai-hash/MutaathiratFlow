using System.Windows.Input;
using Microsoft.Maui.Controls.Shapes;
using TamweelFlow.Models;

namespace TamweelFlow.Controls;

/// <summary>
/// عنصر تحكم يعرض جدول التقرير اليومي متعدد الأعمدة على الشاشة بنفس تصميم الإكسل (RTL) مع دعم النقر على صف العميل.
/// </summary>
public sealed class ReportSectionGridView : ContentView
{
    public static readonly BindableProperty SectionProperty = BindableProperty.Create(
        nameof(Section),
        typeof(ReportSection),
        typeof(ReportSectionGridView),
        defaultValue: null,
        propertyChanged: OnSectionChanged);

    public static readonly BindableProperty CellTappedCommandProperty = BindableProperty.Create(
        nameof(CellTappedCommand),
        typeof(ICommand),
        typeof(ReportSectionGridView),
        defaultValue: null);

    public ReportSection? Section
    {
        get => (ReportSection?)GetValue(SectionProperty);
        set => SetValue(SectionProperty, value);
    }

    public ICommand? CellTappedCommand
    {
        get => (ICommand?)GetValue(CellTappedCommandProperty);
        set => SetValue(CellTappedCommandProperty, value);
    }

    private static void OnSectionChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is ReportSectionGridView view)
        {
            view.RebuildVisualTree();
        }
    }

    private void RebuildVisualTree()
    {
        var section = Section;
        if (section is null)
        {
            Content = null;
            return;
        }

        var container = new VerticalStackLayout
        {
            Spacing = 8,
            FlowDirection = FlowDirection.RightToLeft
        };

        // عنوان القسم باللون الأحمر، عريض، تحته خط
        var titleLabel = new Label
        {
            Text = section.Title,
            FontFamily = "CairoBold",
            FontSize = 17,
            TextColor = Color.FromArgb("#DC2626"),
            TextDecorations = TextDecorations.Underline,
            HorizontalOptions = LayoutOptions.Start,
            Margin = new Thickness(2, 0, 2, 2)
        };
        container.Children.Add(titleLabel);

        if (section.Columns.Count == 0)
        {
            container.Children.Add(new Border
            {
                BackgroundColor = Colors.White,
                Stroke = Color.FromArgb("#111827"),
                StrokeThickness = 1,
                StrokeShape = new Rectangle(),
                Padding = new Thickness(12, 14),
                Content = new Label
                {
                    Text = "لا يوجد محصّلون نشطون لعرض التقرير.",
                    HorizontalTextAlignment = TextAlignment.Center,
                    TextColor = Color.FromArgb("#64748B")
                }
            });

            Content = container;
            return;
        }

        var borderDark = Color.FromArgb("#111827");
        var headerBg = Color.FromArgb("#E5E7EB");
        var subHeaderBg = Color.FromArgb("#F3F4F6");

        bool isSingleCollector = section.Columns.Count == 1;

        var grid = new Grid
        {
            FlowDirection = FlowDirection.RightToLeft,
            BackgroundColor = borderDark,
            ColumnSpacing = 1,
            RowSpacing = 1,
            Padding = new Thickness(1),
            HorizontalOptions = isSingleCollector ? LayoutOptions.Fill : LayoutOptions.Start
        };

        // عمودان لكل محصّل: اسم العميل (يمين) ثم موعد السداد (يسار)
        const double dateColumnWidth = 86;
        for (int i = 0; i < section.Columns.Count; i++)
        {
            if (isSingleCollector)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(7, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            }
            else
            {
                var nameColumnWidth = EstimateNameColumnWidth(section.Columns[i], dateColumnWidth);
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(nameColumnWidth, GridUnitType.Absolute) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(dateColumnWidth, GridUnitType.Absolute) });
            }
        }

        // صف 0: أسماء المحصّلين
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        // صف 1: العناوين الفرعية (اسم العميل | موعد السداد)
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (int i = 0; i < section.Columns.Count; i++)
        {
            int colStart = i * 2;
            var collectorCol = section.Columns[i];

            var collectorHeader = CreateHeaderCell(collectorCol.CollectorName, headerBg, 14);
            Grid.SetRow(collectorHeader, 0);
            Grid.SetColumn(collectorHeader, colStart);
            Grid.SetColumnSpan(collectorHeader, 2);
            grid.Children.Add(collectorHeader);

            var nameSubHeader = CreateHeaderCell("اسم العميل", subHeaderBg, 12);
            Grid.SetRow(nameSubHeader, 1);
            Grid.SetColumn(nameSubHeader, colStart);
            grid.Children.Add(nameSubHeader);

            var dateSubHeader = CreateHeaderCell("موعد السداد", subHeaderBg, 12);
            Grid.SetRow(dateSubHeader, 1);
            Grid.SetColumn(dateSubHeader, colStart + 1);
            grid.Children.Add(dateSubHeader);
        }

        if (section.MaxRowCount == 0)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var emptyCell = new Grid
            {
                BackgroundColor = Colors.White,
                Padding = new Thickness(12, 12)
            };
            emptyCell.Children.Add(new Label
            {
                Text = "لا توجد مواعيد مستحقة في هذا القسم.",
                HorizontalTextAlignment = TextAlignment.Center,
                TextColor = Color.FromArgb("#6B7280"),
                FontSize = 13
            });
            Grid.SetRow(emptyCell, 2);
            Grid.SetColumn(emptyCell, 0);
            Grid.SetColumnSpan(emptyCell, section.Columns.Count * 2);
            grid.Children.Add(emptyCell);
        }
        else
        {
            for (int row = 0; row < section.MaxRowCount; row++)
            {
                int gridRow = row + 2;
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                for (int c = 0; c < section.Columns.Count; c++)
                {
                    int colStart = c * 2;
                    var col = section.Columns[c];

                    if (row < col.Entries.Count)
                    {
                        var entry = col.Entries[row];
                        var tap = new TapGestureRecognizer();
                        tap.Tapped += (_, _) =>
                        {
                            if (CellTappedCommand?.CanExecute(entry) == true)
                            {
                                CellTappedCommand.Execute(entry);
                            }
                        };

                        var nameCell = new Grid
                        {
                            BackgroundColor = Colors.White,
                            Padding = new Thickness(8, 7),
                            MinimumHeightRequest = 38
                        };
                        nameCell.GestureRecognizers.Add(tap);
                        nameCell.Children.Add(new Label
                        {
                            Text = entry.ClientName,
                            FontFamily = "CairoBold",
                            FontSize = 13,
                            TextColor = Color.FromArgb("#111827"),
                            VerticalTextAlignment = TextAlignment.Center,
                            HorizontalTextAlignment = TextAlignment.Center,
                            LineBreakMode = LineBreakMode.WordWrap
                        });

                        var dateTap = new TapGestureRecognizer();
                        dateTap.Tapped += (_, _) =>
                        {
                            if (CellTappedCommand?.CanExecute(entry) == true)
                            {
                                CellTappedCommand.Execute(entry);
                            }
                        };

                        var dateCell = new Grid
                        {
                            BackgroundColor = Colors.White,
                            Padding = new Thickness(4, 7),
                            MinimumHeightRequest = 38
                        };
                        dateCell.GestureRecognizers.Add(dateTap);
                        dateCell.Children.Add(new Label
                        {
                            Text = entry.DueDateDisplay,
                            FontFamily = "CairoBold",
                            FontSize = 13,
                            TextColor = section.IsOverdueSection ? Color.FromArgb("#B91C1C") : Color.FromArgb("#111827"),
                            VerticalTextAlignment = TextAlignment.Center,
                            HorizontalTextAlignment = TextAlignment.Center
                        });

                        Grid.SetRow(nameCell, gridRow);
                        Grid.SetColumn(nameCell, colStart);
                        grid.Children.Add(nameCell);

                        Grid.SetRow(dateCell, gridRow);
                        Grid.SetColumn(dateCell, colStart + 1);
                        grid.Children.Add(dateCell);
                    }
                    else
                    {
                        // خلايا فارغة بإطار موحد للحفاظ على تناسق شبكة الإكسل
                        var emptyName = new BoxView { Color = Colors.White, MinimumHeightRequest = 38 };
                        var emptyDate = new BoxView { Color = Colors.White, MinimumHeightRequest = 38 };

                        Grid.SetRow(emptyName, gridRow);
                        Grid.SetColumn(emptyName, colStart);
                        grid.Children.Add(emptyName);

                        Grid.SetRow(emptyDate, gridRow);
                        Grid.SetColumn(emptyDate, colStart + 1);
                        grid.Children.Add(emptyDate);
                    }
                }
            }
        }

        if (isSingleCollector)
        {
            container.Children.Add(grid);
        }
        else
        {
            var hScroll = new ScrollView
            {
                Orientation = ScrollOrientation.Horizontal,
                FlowDirection = FlowDirection.RightToLeft,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Default,
                Content = grid
            };

            container.Children.Add(hScroll);
        }

        Content = container;
    }

    private static double EstimateNameColumnWidth(ReportCollectorColumn column, double dateColumnWidth)
    {
        int maxNameChars = "اسم العميل".Length;
        foreach (var entry in column.Entries)
        {
            var len = entry.ClientName?.Trim().Length ?? 0;
            if (len > maxNameChars)
            {
                maxNameChars = len;
            }
        }

        double fromNames = (maxNameChars * 7.8) + 22;
        double fromCollectorHeader = ((column.CollectorName?.Trim().Length ?? 0) * 8.4) + 28 - dateColumnWidth;
        double needed = Math.Max(fromNames, fromCollectorHeader);
        return Math.Clamp(Math.Ceiling(needed), 96, 190);
    }

    private static Grid CreateHeaderCell(string text, Color bgColor, double fontSize)
    {
        var cell = new Grid
        {
            BackgroundColor = bgColor,
            Padding = new Thickness(6, 7)
        };
        cell.Children.Add(new Label
        {
            Text = text,
            FontFamily = "CairoBold",
            FontSize = fontSize,
            TextColor = Color.FromArgb("#111827"),
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center
        });
        return cell;
    }
}
