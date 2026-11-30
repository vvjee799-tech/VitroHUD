using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI;

namespace VitroHUD.Desktop;

// Render only the structured text supplied by the probe; never interpret it as XAML or HTML.
internal static class TranscriptRenderer
{
    private static readonly FontFamily CodeFont = new("Cascadia Mono, Consolas");

    public static FrameworkElement RenderPart(MessagePart part, ResourceDictionary colors, double textSize = AppearanceSettings.DefaultTextSize, bool pure = false)
    {
        var body = part.Kind == "body";
        var reasoning = part.Kind == "reasoning";
        var scale = textSize / AppearanceSettings.DefaultTextSize;
        var size = body ? textSize : reasoning ? Math.Max(11, 14 * scale) : Math.Max(10, 12 * scale);
        var style = new TextStyle(size, Math.Max(size * 1.4, (body ? 32 : reasoning ? 23 : 19) * scale),
            (Brush)colors[body ? "MainTextBrush" : "SecondaryTextBrush"], colors, pure);

        if (part.Blocks is not { Count: > 0 }) return MakeText(part.Text, style);

        var panel = new StackPanel { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
        for (var i = 0; i < part.Blocks.Count; i++)
        {
            var block = part.Blocks[i];
            if (block.Kind == "table-row")
            {
                var rows = new List<FormattedBlock>();
                while (i < part.Blocks.Count && part.Blocks[i].Kind == "table-row") rows.Add(part.Blocks[i++]);
                i--;
                panel.Children.Add(MakeTable(rows, style));
                continue;
            }

            panel.Children.Add(block.Kind switch
            {
                "paragraph" => MakeFormattedText(block, style),
                "heading" => MakeFormattedText(block, style, heading: true),
                "code" => MakeCode(block, style, pure),
                "list-item" => MakeListItem(block, style),
                "quote" => new Border
                {
                    BorderBrush = (Brush)colors["AccentTextBrush"],
                    BorderThickness = new Thickness(2, 0, 0, 0),
                    Padding = new Thickness(12, 0, 0, 0),
                    Child = MakeFormattedText(block, style)
                },
                // A future or malformed kind is still displayed as inert text.
                _ => MakeText(block.Text, style)
            });
        }
        return panel;
    }

    private static TextBlock MakeText(string text, TextStyle style, bool wrap = true) => new()
    {
        Text = text ?? "",
        FontSize = style.FontSize,
        LineHeight = style.LineHeight,
        Foreground = style.Foreground,
        TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
        IsTextSelectionEnabled = true,
        HorizontalAlignment = HorizontalAlignment.Stretch
    };

    private static TextBlock MakeFormattedText(FormattedBlock block, TextStyle style, bool heading = false)
    {
        var text = MakeText("", style);
        if (heading) text.FontWeight = FontWeights.SemiBold;

        // If the inline representation is incomplete, show the source fallback instead of losing text.
        if (block.Inlines is not { Count: > 0 } || string.Concat(block.Inlines.Select(run => run.Text)) != (block.Text ?? ""))
        {
            text.Text = block.Text ?? "";
            return text;
        }

        foreach (var inline in block.Inlines)
        {
            var run = new Run { Text = inline.Text ?? "" };
            if (inline.Bold) run.FontWeight = FontWeights.Bold;
            if (inline.Italic) run.FontStyle = Windows.UI.Text.FontStyle.Italic;
            if (inline.Code)
            {
                run.FontFamily = CodeFont;
                run.Foreground = (Brush)style.Colors["InlineCodeBrush"];
            }

            if (Uri.TryCreate(inline.Link, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                var link = new Hyperlink { NavigateUri = uri, Foreground = (Brush)style.Colors["AccentTextBrush"] };
                link.Inlines.Add(run);
                text.Inlines.Add(link);
            }
            else text.Inlines.Add(run);
        }
        return text;
    }

    private static FrameworkElement MakeCode(FormattedBlock block, TextStyle style, bool pure)
    {
        var codeSize = Math.Max(12, Math.Round(style.FontSize * 0.8));
        var codeStyle = style with { FontSize = codeSize, LineHeight = Math.Max(codeSize * 1.45, codeSize + 5) };
        var code = MakeText(block.Text, codeStyle, wrap: false);
        code.FontFamily = CodeFont;
        var container = new StackPanel { Spacing = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        if (!pure)
        {
            var header = new Grid
            {
                Background = (Brush)style.Colors["CodeHeaderBrush"],
                BorderBrush = (Brush)style.Colors["DividerBrush"],
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(10, 5, 6, 5)
            };
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var lang = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(block.Language) ? "代码" : block.Language,
                FontSize = 11,
                FontFamily = CodeFont,
                Foreground = (Brush)style.Colors["SecondaryTextBrush"],
                VerticalAlignment = VerticalAlignment.Center
            };
            var copy = new Button
            {
                Content = "复制代码",
                FontSize = 11,
                Padding = new Thickness(7, 2, 7, 2),
                MinHeight = 20,
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Foreground = (Brush)style.Colors["SecondaryTextBrush"]
            };
            ToolTipService.SetToolTip(copy, "复制这段代码");
            copy.Click += async (_, _) =>
            {
                var package = new DataPackage();
                package.SetText(block.Text ?? "");
                Clipboard.SetContent(package);
                copy.Content = "✓ 已复制";
                copy.Foreground = (Brush)style.Colors["AccentTextBrush"];
                await Task.Delay(1200);
                copy.Content = "复制代码";
                copy.Foreground = (Brush)style.Colors["SecondaryTextBrush"];
            };
            Grid.SetColumn(copy, 1);
            header.Children.Add(lang);
            header.Children.Add(copy);
            container.Children.Add(header);
        }
        container.Children.Add(new ScrollViewer
        {
            HorizontalScrollMode = ScrollMode.Enabled,
            HorizontalScrollBarVisibility = pure ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Auto,
            VerticalScrollMode = ScrollMode.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(10, 8, 10, 8),
            Content = code
        });
        return new Border
        {
            Background = (Brush)style.Colors["CodeSurfaceBrush"],
            BorderBrush = (Brush)style.Colors["DividerBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Child = container
        };
    }

    private static FrameworkElement MakeListItem(FormattedBlock block, TextStyle style)
    {
        var row = new Grid { Margin = new Thickness(Math.Clamp(block.Level - 1, 0, 3) * 14, 0, 0, 0) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        var marker = MakeText(string.IsNullOrEmpty(block.Marker) ? "•" : block.Marker, style);
        marker.Margin = new Thickness(0, 0, 8, 0);
        row.Children.Add(marker);
        var text = MakeFormattedText(block, style);
        Grid.SetColumn(text, 1);
        row.Children.Add(text);
        return row;
    }

    private static FrameworkElement MakeTable(List<FormattedBlock> rows, TextStyle style)
    {
        var cells = rows.Select(row => (row.Text ?? "").Split('\t')).ToArray();
        var columns = cells.Max(row => row.Length);
        // A sparse or very wide untrusted table must not create a quadratic number of controls.
        if (columns > 16 || (long)columns * cells.Length > 2048)
        {
            var fallback = new StackPanel { HorizontalAlignment = HorizontalAlignment.Stretch };
            foreach (var row in rows) fallback.Children.Add(MakeText(row.Text, style));
            return fallback;
        }
        var tableFontSize = Math.Max(12, Math.Round(style.FontSize * 0.85));
        var tableStyle = style with { FontSize = tableFontSize, LineHeight = Math.Max(18, Math.Round(tableFontSize * 1.45)) };
        var table = new Grid();
        for (var column = 0; column < columns; column++)
            table.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 64, MaxWidth = 220 });
        for (var row = 0; row < cells.Length; row++)
        {
            table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (var column = 0; column < columns; column++)
            {
                var content = MakeText(column < cells[row].Length ? cells[row][column] : "", tableStyle);
                if (row == 0) content.FontWeight = FontWeights.SemiBold;
                var cell = new Border
                {
                    Background = row == 0 ? (Brush)style.Colors["TableHeaderBrush"] : new SolidColorBrush(Colors.Transparent),
                    BorderBrush = (Brush)style.Colors["TableRuleBrush"],
                    BorderThickness = new Thickness(0, 0, column < columns - 1 ? 1 : 0, row < cells.Length - 1 ? 1 : 0),
                    Padding = new Thickness(8, 5, 8, 5),
                    Child = content
                };
                Grid.SetRow(cell, row);
                Grid.SetColumn(cell, column);
                table.Children.Add(cell);
            }
        }
        return new Border
        {
            BorderBrush = (Brush)style.Colors["TableRuleBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Child = new ScrollViewer
            {
                HorizontalScrollMode = ScrollMode.Enabled,
                HorizontalScrollBarVisibility = style.Pure ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Auto,
                VerticalScrollMode = ScrollMode.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Content = table
            }
        };
    }

    private readonly record struct TextStyle(double FontSize, double LineHeight, Brush Foreground, ResourceDictionary Colors, bool Pure);
}
