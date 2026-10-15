using Microsoft.Maui.Controls.Shapes;

namespace choosing_glasses;

public sealed class ZodiacSelectionPage : LeroPage
{
    private readonly Grid _root = new();
    private readonly Grid _zodiacGrid = new();
    private readonly Dictionary<ZodiacSign, Border> _cards = new();
    private int _lastColumns;
    private bool _navigating;

    public ZodiacSelectionPage()
    {
        BuildLayout();
        BuildCards();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var landscape = width > height;
        var padding = Math.Clamp(width * 0.045, 16, 68);
        _root.Padding = new Thickness(padding, Math.Clamp(height * 0.025, 14, 36));
        ConfigureGrid(landscape ? 6 : width >= 720 ? 4 : 3);
    }

    private void BuildLayout()
    {
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        _root.RowSpacing = 14;
        var header = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 16 };
        header.Add(LeroUi.SecondaryButton("← Меню", async (_, _) => await ReturnHomeAsync()));
        var titles = new VerticalStackLayout { Spacing = 2 };
        titles.Add(LeroUi.Eyebrow("Игра 04"));
        titles.Add(LeroUi.Title("Знаки зодиака"));
        header.Add(titles, 1, 0);
        _root.Add(header);
        var text = LeroUi.Body("Выберите знак — покажем оправы, которые поддержат его настроение.");
        text.HorizontalTextAlignment = TextAlignment.Center;
        _root.Add(text, 0, 1);
        _zodiacGrid.ColumnSpacing = 10;
        _zodiacGrid.RowSpacing = 10;
        _root.Add(new ScrollView { Content = _zodiacGrid, VerticalScrollBarVisibility = ScrollBarVisibility.Never }, 0, 2);
        Content = _root;
    }

    private void BuildCards()
    {
        foreach (var profile in ZodiacProfiles.All)
        {
            var content = new VerticalStackLayout
            {
                Spacing = 2,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            };
            content.Add(new Label
            {
                Text = profile.Symbol,
                TextColor = Color.FromArgb(profile.DeepColor),
                FontSize = 38,
                HorizontalTextAlignment = TextAlignment.Center
            });
            content.Add(new Label
            {
                Text = profile.Name,
                TextColor = LeroUi.Ink,
                FontSize = 14,
                FontAttributes = FontAttributes.Bold,
                HorizontalTextAlignment = TextAlignment.Center
            });
            var card = new Border
            {
                BackgroundColor = Colors.White,
                Stroke = Color.FromArgb(profile.AccentColor),
                StrokeThickness = 2,
                StrokeShape = new RoundRectangle { CornerRadius = 20 },
                Padding = 8,
                MinimumHeightRequest = 92,
                Content = content
            };
            var tap = new TapGestureRecognizer { CommandParameter = profile.Sign };
            tap.Tapped += OnSignTapped;
            card.GestureRecognizers.Add(tap);
            _cards[profile.Sign] = card;
            _zodiacGrid.Add(card);
        }
        ConfigureGrid(3, true);
    }

    private async void OnSignTapped(object? sender, TappedEventArgs e)
    {
        if (_navigating || e.Parameter is not ZodiacSign sign)
        {
            return;
        }

        RegisterInteraction();
        _navigating = true;
        var profile = ZodiacProfiles.All.First(item => item.Sign == sign);
        await Navigation.PushAsync(new ZodiacLoadingPage(profile, GlassesCategory.Sun, AudiencePreference.All));
        _navigating = false;
    }

    private void ConfigureGrid(int columns, bool force = false)
    {
        if (!force && _lastColumns == columns)
        {
            return;
        }

        _lastColumns = columns;
        _zodiacGrid.ColumnDefinitions.Clear();
        _zodiacGrid.RowDefinitions.Clear();
        for (var column = 0; column < columns; column++)
        {
            _zodiacGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }
        var rows = (int)Math.Ceiling(ZodiacProfiles.All.Count / (double)columns);
        for (var row = 0; row < rows; row++)
        {
            _zodiacGrid.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        }
        for (var index = 0; index < _zodiacGrid.Children.Count; index++)
        {
            _zodiacGrid.SetColumn(_zodiacGrid.Children[index], index % columns);
            _zodiacGrid.SetRow(_zodiacGrid.Children[index], index / columns);
        }
    }
}
