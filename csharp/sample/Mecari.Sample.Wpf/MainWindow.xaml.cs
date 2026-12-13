using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Mecari.Sample.Wpf;

public partial class MainWindow : Window
{
    private static readonly string[] Examples =
    [
        "今日は雨が降るでしょう。",
        "3人で4時間かけて5km歩いた。",
        "ベートーヴェンの交響曲第9番を聴く。",
        "橋の端で箸を使う。",
    ];

    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(120) };
    private ModelCatalog? _catalog;
    private ModelCatalog.Entry? _model;
    private List<LineResult>? _lastLines;
    private int _requestSeq;

    public MainWindow()
    {
        InitializeComponent();
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            _ = AnalyzeAsync();
        };
        foreach (string example in Examples)
        {
            var button = new Button { Content = example, Style = (Style)FindResource("ExampleButton") };
            button.Click += (_, _) =>
            {
                InputBox.Text = example;
                InputBox.Focus();
                InputBox.CaretIndex = InputBox.Text.Length;
            };
            ExamplePanel.Children.Add(button);
        }
        Loaded += (_, _) => InitModels();
    }

    // ---- Models -------------------------------------------------------------

    private void InitModels()
    {
        try
        {
            _catalog = new ModelCatalog(ModelCatalog.FindModelsDir(App.ModelsArgument));
        }
        catch (Exception e)
        {
            SetStatus(e.Message, StatusKind.Error);
            return;
        }
        foreach (ModelCatalog.Entry entry in _catalog.Available)
        {
            var radio = new RadioButton
            {
                Content = entry.Label,
                ToolTip = entry.Id,
                GroupName = "Model",
                Style = (Style)FindResource("PillToggle"),
                IsChecked = entry.Id == _catalog.DefaultModelId,
            };
            radio.Checked += (_, _) =>
            {
                _model = entry;
                _ = AnalyzeAsync();
            };
            ModelPanel.Children.Add(radio);
        }
        _model = _catalog.Find(_catalog.DefaultModelId);
        _ = AnalyzeAsync();
    }

    // ---- Analysis -----------------------------------------------------------

    private void OnInputChanged(object sender, TextChangedEventArgs e)
    {
        _debounce.Stop();
        _debounce.Start();
    }

    private void OnViewChanged(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) Render();
    }

    private async Task AnalyzeAsync()
    {
        ModelCatalog.Entry? model = _model;
        if (model is null) return;
        int seq = ++_requestSeq;
        string text = InputBox.Text;
        SetStatus(model.IsLoaded ? "解析中…" : $"{model.Label}（{model.Id}）を読み込んでいます…", StatusKind.Busy);
        try
        {
            (List<LineResult> lines, double analyzeMs, double loadMs) = await Task.Run(() =>
            {
                var loadWatch = Stopwatch.StartNew();
                bool wasLoaded = model.IsLoaded;
                var engine = model.Engine;
                double load = wasLoaded ? 0 : loadWatch.Elapsed.TotalMilliseconds;
                var watch = Stopwatch.StartNew();
                List<LineResult> result = AnalyzeService.Analyze(engine, model.Id, text);
                return (result, watch.Elapsed.TotalMilliseconds, load);
            });
            if (seq != _requestSeq) return; // a newer request is on its way
            _lastLines = lines;
            Render();
            string loadNote = loadMs > 0 ? $"（モデル読み込み {loadMs / 1000:0.0} 秒）" : "";
            SetStatus($"{model.Id} · {text.Length} 文字 · {analyzeMs:0.0} ms{loadNote}", StatusKind.Ready);
        }
        catch (Exception e)
        {
            if (seq == _requestSeq) SetStatus("エラー: " + e.Message, StatusKind.Error);
        }
    }

    private enum StatusKind { Busy, Ready, Error }

    private void SetStatus(string text, StatusKind kind)
    {
        StatusText.Text = text;
        StatusDot.Fill = new SolidColorBrush(kind switch
        {
            StatusKind.Busy => Color.FromRgb(0xF5, 0x9F, 0x00),
            StatusKind.Ready => Color.FromRgb(0x2F, 0x9E, 0x44),
            _ => Color.FromRgb(0xE0, 0x31, 0x31),
        });
    }

    // ---- Rendering ----------------------------------------------------------

    private Brush AccentBrush => (Brush)FindResource("AccentBrush");
    private Brush PitchBrush => (Brush)FindResource("PitchBrush");
    private Brush MutedBrush => (Brush)FindResource("MutedBrush");
    private Brush LineBrush => (Brush)FindResource("LineBrush");

    private void Render()
    {
        OutputPanel.Children.Clear();
        var rows = new List<TokenRow>();
        if (_lastLines is null) return;
        bool ruby = RubyViewButton.IsChecked == true;
        for (int i = 0; i < _lastLines.Count; i++)
        {
            LineResult line = _lastLines[i];
            var lineBox = new StackPanel { Margin = new Thickness(0, 6, 0, 6) };
            if (line.Error is not null)
            {
                lineBox.Children.Add(new TextBlock
                {
                    Text = $"{line.Input} — {line.Error}",
                    Foreground = Brushes.Firebrick,
                    TextWrapping = TextWrapping.Wrap,
                });
            }
            else if (line.Tokens.Count == 0)
            {
                lineBox.Margin = new Thickness(0, 2, 0, 2);
            }
            else
            {
                lineBox.Children.Add(ruby ? RubyLine(line) : AccentLine(line));
                if (line.Normalized != line.Input)
                {
                    lineBox.Children.Add(new TextBlock
                    {
                        Text = "正規化: " + line.Normalized,
                        FontSize = 11,
                        Foreground = MutedBrush,
                        Margin = new Thickness(0, 2, 0, 0),
                    });
                }
            }
            OutputPanel.Children.Add(lineBox);
            if (i + 1 < _lastLines.Count && line.Tokens.Count > 0)
            {
                OutputPanel.Children.Add(new Border
                {
                    Height = 1,
                    Background = LineBrush,
                    Margin = new Thickness(0, 2, 0, 2),
                });
            }
            rows.AddRange(line.Tokens.Select(TokenRow.From));
        }
        TokenGrid.ItemsSource = rows;
    }

    private UIElement AccentLine(LineResult line)
    {
        var panel = new WrapPanel();
        List<List<List<PitchContour.Cell>>> contour = PitchContour.ForLine(line.Tokens);
        for (int ti = 0; ti < line.Tokens.Count; ti++)
        {
            TokenResult token = line.Tokens[ti];
            if (token.Ws.Length > 0) panel.Children.Add(new TextBlock { Text = token.Ws, FontSize = 22 });

            var pron = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                MinHeight = 22,
                Margin = new Thickness(0, 0, 0, 2),
            };
            for (int pi = 0; pi < token.Prons.Count; pi++)
            {
                PronResult part = token.Prons[pi];
                if (part.Special)
                {
                    // sil-* is a pause; ∅ (no sound) and the like are not shown.
                    if (part.Pron.StartsWith("sil", StringComparison.Ordinal)) pron.Children.Add(SmallText("⏸", MutedBrush));
                    continue;
                }
                if (pron.Children.Count > 0) pron.Children.Add(SmallText("·", MutedBrush));
                foreach (PitchContour.Cell cell in contour[ti][pi])
                {
                    UIElement mora = Mora(cell, part.Foreign);
                    // A small gap marks the start of an accent phrase.
                    if (cell.PhraseStart && pron.Children.Count > 0) ((FrameworkElement)mora).Margin = new Thickness(6, 0, 0, 0);
                    pron.Children.Add(mora);
                }
            }

            var surface = new TextBlock { Text = token.Surface, FontSize = 22, HorizontalAlignment = HorizontalAlignment.Center };
            if (token.Semiotic) surface.TextDecorations = DottedUnderline();

            var box = new StackPanel { Margin = new Thickness(2, 4, 2, 4) };
            box.Children.Add(pron);
            box.Children.Add(surface);
            panel.Children.Add(new Border
            {
                Child = box,
                Padding = new Thickness(3, 0, 3, 0),
                CornerRadius = new CornerRadius(6),
                Background = Brushes.Transparent,
                ToolTip = TokenRow.From(token).ToolTip,
            });
        }
        return panel;
    }

    private UIElement Mora(PitchContour.Cell cell, bool foreign)
    {
        var text = new TextBlock
        {
            Text = cell.Mora,
            FontSize = 15,
            FontStyle = foreign ? FontStyles.Italic : FontStyles.Normal,
            Padding = new Thickness(2, 1, 2, 1),
        };
        if (cell.High is null) return text;
        bool high = cell.High.Value;
        return new Border
        {
            Child = text,
            BorderBrush = PitchBrush,
            BorderThickness = new Thickness(cell.Edge ? 2 : 0, high ? 2 : 0, 0, high ? 0 : 2),
        };
    }

    private UIElement RubyLine(LineResult line)
    {
        var panel = new WrapPanel();
        foreach (TokenResult token in line.Tokens)
        {
            if (token.Ws.Length > 0) panel.Children.Add(RubyPair(token.Ws, "", false));
            var tokenPanel = new StackPanel { Orientation = Orientation.Horizontal, ToolTip = TokenRow.From(token).ToolTip };
            if (token.Ruby is { } spans)
            {
                foreach (RubySpan span in spans)
                {
                    tokenPanel.Children.Add(RubyPair(span.Text, span.Trivial ? "" : span.Rt, token.Semiotic));
                }
            }
            else
            {
                string pron = string.Concat(token.Prons.Where(p => !p.Special).Select(p => p.Pron));
                bool show = pron.Length > 0 && pron != token.Surface && pron != "*";
                tokenPanel.Children.Add(RubyPair(token.Surface, show ? pron : "", token.Semiotic));
            }
            panel.Children.Add(tokenPanel);
        }
        return panel;
    }

    private UIElement RubyPair(string text, string rt, bool semiotic)
    {
        var pair = new StackPanel { Margin = new Thickness(0, 2, 0, 2) };
        pair.Children.Add(new TextBlock
        {
            Text = rt.Length > 0 ? rt : " ",
            FontSize = 12,
            Foreground = AccentBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        var baseText = new TextBlock { Text = text, FontSize = 24, HorizontalAlignment = HorizontalAlignment.Center };
        if (semiotic) baseText.TextDecorations = DottedUnderline();
        pair.Children.Add(baseText);
        return pair;
    }

    private static TextBlock SmallText(string text, Brush brush) => new()
    {
        Text = text,
        FontSize = 13,
        Foreground = brush,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(1, 0, 1, 0),
    };

    private TextDecorationCollection DottedUnderline()
    {
        var pen = new Pen(AccentBrush, 1.2) { DashStyle = DashStyles.Dot };
        return [new TextDecoration(TextDecorationLocation.Underline, pen, 3, TextDecorationUnit.FontRecommended,
                                   TextDecorationUnit.Pixel)];
    }
}

/// <summary>One row of the token details grid.</summary>
public sealed record TokenRow(string Surface, string Norm, string Pron, string Accent, string Semiotic, string Foreign)
{
    public static TokenRow From(TokenResult t) => new(
        t.Surface,
        t.Norm,
        string.Join(" + ", t.Prons.Select(p => p.Pron)),
        string.Join(" + ", t.Prons.Select(AccentLabel)),
        t.Semiotic ? "✓" : "",
        t.Prons.Any(p => p.Foreign) ? "✓" : "");

    public static string AccentLabel(PronResult p) => p.HasAccent ? (p.PhraseStart ? "^" : "") + p.AccentType : "";

    public string ToolTip => $"{Surface}{(Norm != Surface ? " → " + Norm : "")}\n{Pron}{(Accent.Length > 0 ? "  [" + Accent + "]" : "")}";
}
