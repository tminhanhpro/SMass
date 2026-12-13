using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using TrinhChieu.Controls;
using TrinhChieu.Models;

namespace TrinhChieu.Views;

public partial class LibraryView : UserControl
{
    string _season = "Mùa Vọng";
    string _part = "Đáp ca";
    readonly Dictionary<string, string> _slots = new();

    public LibraryView()
    {
        InitializeComponent();
        Rebuild();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    void Rebuild()
    {
        BuildChips(SeasonChips, SampleData.Seasons, _season, v => _season = v);
        BuildChips(PartChips, SampleData.Parts, _part, v => _part = v);
        BuildCards();
        BuildSlots();
    }

    void BuildChips(WrapPanel panel, string[] items, string current, Action<string> set)
    {
        panel.Children.Clear();
        foreach (var it in items)
        {
            var b = new Button { Content = it };
            b.Classes.Add("chip");
            b.Classes.Set("active", it == current);
            b.Click += (_, _) => { set(it); Rebuild(); };
            panel.Children.Add(b);
        }
    }

    void BuildCards()
    {
        var list = new List<Control>();
        foreach (var c in SampleData.Cards(_part))
        {
            var preview = new Button();
            preview.Classes.Add("chip");
            preview.Content = "Xem trước";
            preview.Click += (_, _) => MainWindow.Current?.Toast($"Xem trước {c.Title}: sẽ làm ở Giai đoạn 2");
            var add = new Button();
            add.Classes.Add("chip");
            add.Content = "+ Vào lễ";
            add.Click += (_, _) => AddToOrder(c);
            var buttons = new WrapPanel();
            buttons.Children.Add(preview);
            buttons.Children.Add(add);

            var title = new TextBlock { Text = c.Title.ToUpperInvariant(), Margin = new Thickness(0, 4, 0, 0) };
            title.Classes.Add("caps");
            var info = new TextBlock { Text = $"{c.FirstLine} · {c.Part}\nHát gần nhất: {c.LastSung}" };
            info.Classes.Add("muted");

            var stack = new StackPanel { Spacing = 6 };
            stack.Children.Add(new SlidePreview { Text = "[Slide đầu]", TextSize = 64 });
            stack.Children.Add(title);
            stack.Children.Add(info);
            stack.Children.Add(buttons);

            var card = new Border { Margin = new Thickness(0, 0, 10, 10), Child = stack };
            card.Classes.Add("panel");
            list.Add(card);
        }
        Cards.ItemsSource = list;
    }

    void AddToOrder(SongCard c)
    {
        string slot = SampleData.Order.Contains(_part) ? _part
            : SampleData.Order.FirstOrDefault(o => !_slots.ContainsKey(o)) ?? SampleData.Order[0];
        _slots[slot] = c.Title;
        BuildSlots();
    }

    void BuildSlots()
    {
        Slots.Children.Clear();
        foreach (var part in SampleData.Order)
        {
            var name = new TextBlock { Text = part.ToUpperInvariant() };
            name.Classes.Add("caps");
            var content = new TextBlock { Text = _slots.TryGetValue(part, out var s) ? s : "Kéo bài vào đây" };
            if (!_slots.ContainsKey(part)) content.Classes.Add("muted");

            var dashed = new Rectangle
            {
                StrokeThickness = 1,
                StrokeDashArray = new AvaloniaList<double> { 4, 3 },
                RadiusX = 8,
                RadiusY = 8,
                IsHitTestVisible = false,
            };
            dashed.Bind(Shape.StrokeProperty, this.GetResourceObservable("MutedBrush"));

            var inner = new StackPanel { Margin = new Thickness(10, 7), Spacing = 1 };
            inner.Children.Add(name);
            inner.Children.Add(content);
            var g = new Grid();
            g.Children.Add(dashed);
            g.Children.Add(inner);
            Slots.Children.Add(g);
        }
    }

    void OnBack(object? s, RoutedEventArgs e) => MainWindow.Current?.Navigate("show");

    void OnStub(object? s, RoutedEventArgs e)
    {
        if (s is Button b) MainWindow.Current?.Toast($"{b.Content}: sẽ làm ở {b.Tag}");
    }
}
