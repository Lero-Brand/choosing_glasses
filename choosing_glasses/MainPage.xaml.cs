namespace choosing_glasses;

public partial class MainPage : ContentPage
{
    private readonly List<GameMenuItem> _games =
    [
        new(LeroGameKind.Guess, "01", "Угадай, где очки", "Следите за коробкой и выберите финальную позицию.", "12–15 сек"),
        new(LeroGameKind.Memory, "02", "Найди пару", "Запомните расположение и откройте одинаковые оправы.", "6–8 карточек"),
        new(LeroGameKind.Roulette, "03", "Рулетка оправ", "Запустите колесо и узнайте выпавшую линию.", "8 секторов"),
        new(LeroGameKind.Zodiac, "04", "Знаки зодиака", "Выберите знак и получите стилистическую подборку.", "12 знаков")
    ];

    private int _lastColumns;
    private IReadOnlyList<GameMenuItem> _visibleGames = [];

    public MainPage()
    {
        InitializeComponent();
        BuildCards();
        ApplyMode();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        ApplyMode();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var landscape = width > height;
        var wide = width >= 920;
        var padding = Math.Clamp(width * 0.045, 20, 72);
        RootGrid.Padding = new Thickness(padding, Math.Clamp(height * 0.035, 20, 48));
        HeroTitle.FontSize = Math.Clamp(width * (landscape ? 0.043 : 0.082), 31, 56);
        HeroSubtitle.FontSize = Math.Clamp(width * 0.025, 15, 20);
        HeaderGrid.ColumnSpacing = wide ? 28 : 14;
        ConfigureHeader(width < 600);
        ConfigureGrid(width < 460 ? 1 : wide || landscape ? 4 : 2);
    }

    private void BuildCards()
    {
        _visibleGames = _games.Where(game => LeroAppSettings.EnabledGames.Contains(game.Kind)).ToArray();
        foreach (var item in _visibleGames)
        {
            var content = new Grid
            {
                RowDefinitions =
                {
                    new RowDefinition(GridLength.Auto),
                    new RowDefinition(GridLength.Star),
                    new RowDefinition(GridLength.Auto)
                },
                RowSpacing = 12
            };
            content.Add(new Label
            {
                Text = item.Number,
                TextColor = LeroUi.Wine,
                FontSize = 13,
                CharacterSpacing = 3,
                FontAttributes = FontAttributes.Bold
            });
            var titleBlock = new VerticalStackLayout { Spacing = 6 };
            titleBlock.Add(new Label
            {
                Text = item.Title,
                TextColor = LeroUi.Ink,
                FontSize = 23,
                FontAttributes = FontAttributes.Bold,
                LineBreakMode = LineBreakMode.WordWrap
            });
            titleBlock.Add(new Label
            {
                Text = item.Description,
                TextColor = LeroUi.Muted,
                FontSize = 14,
                LineHeight = 1.2
            });
            content.Add(titleBlock, 0, 1);
            content.Add(new Label
            {
                Text = item.Meta + "   →",
                TextColor = LeroUi.Wine,
                FontSize = 13,
                FontAttributes = FontAttributes.Bold
            }, 0, 2);

            var card = LeroUi.Card(content);
            card.MinimumHeightRequest = 200;
            var tap = new TapGestureRecognizer { CommandParameter = item.Kind };
            tap.Tapped += OnGameTapped;
            card.GestureRecognizers.Add(tap);
            GamesGrid.Add(card);
        }
    }

    private void ConfigureGrid(int columns)
    {
        if (_lastColumns == columns)
        {
            return;
        }

        _lastColumns = columns;
        GamesGrid.ColumnDefinitions.Clear();
        GamesGrid.RowDefinitions.Clear();
        for (var column = 0; column < columns; column++)
        {
            GamesGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }

        var rows = (int)Math.Ceiling(Math.Max(1, GamesGrid.Children.Count) / (double)columns);
        for (var row = 0; row < rows; row++)
        {
            GamesGrid.RowDefinitions.Add(new RowDefinition(new GridLength(1, GridUnitType.Star)));
        }

        for (var index = 0; index < GamesGrid.Children.Count; index++)
        {
            GamesGrid.SetColumn(GamesGrid.Children[index], index % columns);
            GamesGrid.SetRow(GamesGrid.Children[index], index / columns);
        }
    }

    private void ConfigureHeader(bool compact)
    {
        HeaderGrid.RowDefinitions.Clear();
        HeaderGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        HeaderGrid.ColumnDefinitions.Clear();
        HeaderGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        if (compact)
        {
            HeaderGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetColumn(ModePanel, 0);
            Grid.SetRow(ModePanel, 1);
            ModePanel.HorizontalOptions = LayoutOptions.Start;
            ModePanel.Margin = new Thickness(0, 10, 0, 0);
        }
        else
        {
            HeaderGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            Grid.SetColumn(ModePanel, 1);
            Grid.SetRow(ModePanel, 0);
            ModePanel.HorizontalOptions = LayoutOptions.End;
            ModePanel.Margin = 0;
        }
    }

    private async void OnGameTapped(object? sender, TappedEventArgs e)
    {
        if (e.Parameter is not LeroGameKind kind)
        {
            return;
        }

        if (LeroAppSettings.DisplayMode == LeroDisplayMode.Automatic)
        {
            await Navigation.PushAsync(new AutoShowPage(kind));
            return;
        }

        await Navigation.PushAsync(CreateInteractivePage(kind));
    }

    private static Page CreateInteractivePage(LeroGameKind kind) => kind switch
    {
        LeroGameKind.Guess => new GuessGlassesPage(),
        LeroGameKind.Memory => new MemoryGamePage(),
        LeroGameKind.Roulette => new RoulettePage(),
        LeroGameKind.Zodiac => new ZodiacSelectionPage(),
        _ => new GuessGlassesPage()
    };

    private void OnTouchModeClicked(object? sender, EventArgs e)
    {
        LeroAppSettings.DisplayMode = LeroDisplayMode.Touch;
        ApplyMode();
    }

    private void OnAutoModeClicked(object? sender, EventArgs e)
    {
        LeroAppSettings.DisplayMode = LeroDisplayMode.Automatic;
        ApplyMode();
    }

    private async void OnAutoStartClicked(object? sender, EventArgs e)
    {
        LeroAppSettings.DisplayMode = LeroDisplayMode.Automatic;
        ApplyMode();
        await Navigation.PushAsync(new AutoShowPage());
    }

    private void ApplyMode()
    {
        var automatic = LeroAppSettings.DisplayMode == LeroDisplayMode.Automatic;
        StyleModeButton(TouchModeButton, !automatic);
        StyleModeButton(AutoModeButton, automatic);
        AutoStartButton.IsVisible = automatic;
        ModeHintLabel.Text = automatic
            ? "Цикл идёт без касаний и показывает зрителю паузы и ответы."
            : "После 60 секунд бездействия приложение вернётся в меню.";
    }

    private static void StyleModeButton(Button button, bool selected)
    {
        button.BackgroundColor = selected ? LeroUi.Wine : Colors.Transparent;
        button.TextColor = selected ? Colors.White : LeroUi.Muted;
        button.CornerRadius = 20;
        button.HeightRequest = 40;
        button.Padding = new Thickness(14, 0);
        button.FontSize = 13;
    }

    private sealed record GameMenuItem(
        LeroGameKind Kind,
        string Number,
        string Title,
        string Description,
        string Meta);
}
