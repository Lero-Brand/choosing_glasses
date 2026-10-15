using Microsoft.Maui.Controls.Shapes;

namespace choosing_glasses;

public sealed class MemoryGamePage : LeroPage
{
    private readonly Grid _root = new();
    private readonly Grid _cardsGrid = new();
    private readonly Label _statusLabel = LeroUi.Body("Запомните пары, затем открывайте по две карточки.");
    private readonly Button _repeatButton;
    private readonly Dictionary<int, Border> _cards = new();
    private readonly Dictionary<int, Grid> _fronts = new();
    private readonly HashSet<int> _matched = [];
    private IReadOnlyList<MemoryCardState> _deck = [];
    private int? _firstOpen;
    private bool _busy;
    private int _lastColumns;
    private CancellationTokenSource? _roundCts;

    public MemoryGamePage()
    {
        _repeatButton = LeroUi.SecondaryButton("Новая раскладка", async (_, _) => await StartRoundAsync());
        BuildLayout();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_deck.Count == 0)
        {
            await StartRoundAsync();
        }
    }

    protected override void OnDisappearing()
    {
        _roundCts?.Cancel();
        _roundCts?.Dispose();
        _roundCts = null;
        base.OnDisappearing();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var landscape = width > height;
        var padding = Math.Clamp(width * 0.045, 16, 64);
        _root.Padding = new Thickness(padding, Math.Clamp(height * 0.025, 14, 36));
        ConfigureGrid(landscape || width >= 760 ? 4 : 2);
    }

    private void BuildLayout()
    {
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _root.RowSpacing = 14;
        var header = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 16 };
        header.Add(LeroUi.SecondaryButton("← Меню", async (_, _) => await ReturnHomeAsync()));
        var titles = new VerticalStackLayout { Spacing = 2 };
        titles.Add(LeroUi.Eyebrow("Игра 02"));
        titles.Add(LeroUi.Title("Найди пару"));
        header.Add(titles, 1, 0);
        _root.Add(header);
        _statusLabel.HorizontalTextAlignment = TextAlignment.Center;
        _root.Add(_statusLabel, 0, 1);
        _cardsGrid.ColumnSpacing = 12;
        _cardsGrid.RowSpacing = 12;
        _root.Add(_cardsGrid, 0, 2);
        _repeatButton.HorizontalOptions = LayoutOptions.Center;
        _root.Add(_repeatButton, 0, 3);
        Content = _root;
    }

    private async Task StartRoundAsync()
    {
        RegisterInteraction();
        _roundCts?.Cancel();
        _roundCts?.Dispose();
        _roundCts = new CancellationTokenSource();
        var token = _roundCts.Token;
        _busy = true;
        _matched.Clear();
        _firstOpen = null;
        _deck = MemoryRoundEngine.Create(Random.Shared, 4);
        BuildCards();
        _statusLabel.Text = "Запоминайте расположение";
        SetAllFronts(true);
        try
        {
            await Task.Delay(1700, token);
            SetAllFronts(false);
            _statusLabel.Text = "Открывайте карточки по две";
            _busy = false;
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void BuildCards()
    {
        _cards.Clear();
        _fronts.Clear();
        _cardsGrid.Children.Clear();
        foreach (var state in _deck)
        {
            var frameImage = new Image { Source = ImageSource.FromFile(state.Frame.Image), Aspect = Aspect.AspectFit, Margin = 8 };
            var front = new Grid { IsVisible = true };
            front.Add(frameImage);
            front.Add(new Label
            {
                Text = state.Frame.Name,
                TextColor = LeroUi.Ink,
                FontSize = 12,
                FontAttributes = FontAttributes.Bold,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalOptions = LayoutOptions.End,
                Margin = new Thickness(6)
            });
            var back = new Grid();
            back.Add(new Label
            {
                Text = "L\nE\nR\nO",
                TextColor = Colors.White,
                FontSize = 19,
                CharacterSpacing = 3,
                FontAttributes = FontAttributes.Bold,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center
            });
            var cardBody = new Grid();
            cardBody.Add(back);
            cardBody.Add(front);
            var card = new Border
            {
                BackgroundColor = LeroUi.Wine,
                Stroke = LeroUi.WineDark,
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = 18 },
                MinimumHeightRequest = 118,
                Content = cardBody
            };
            var tap = new TapGestureRecognizer { CommandParameter = state.CardId };
            tap.Tapped += OnCardTapped;
            card.GestureRecognizers.Add(tap);
            _cards[state.CardId] = card;
            _fronts[state.CardId] = front;
            _cardsGrid.Add(card);
        }

        ConfigureGrid(_lastColumns == 0 ? 2 : _lastColumns, true);
    }

    private async void OnCardTapped(object? sender, TappedEventArgs e)
    {
        if (_busy || e.Parameter is not int cardId || _matched.Contains(cardId) || _fronts[cardId].IsVisible)
        {
            return;
        }

        RegisterInteraction();
        await RevealAsync(cardId, true);
        if (_firstOpen is null)
        {
            _firstOpen = cardId;
            return;
        }

        _busy = true;
        var first = _firstOpen.Value;
        _firstOpen = null;
        if (_deck[first].PairId == _deck[cardId].PairId)
        {
            _matched.Add(first);
            _matched.Add(cardId);
            _cards[first].Stroke = _cards[cardId].Stroke = LeroUi.Success;
            _cards[first].StrokeThickness = _cards[cardId].StrokeThickness = 4;
            _statusLabel.Text = $"Пара найдена: {_deck[cardId].Frame.Name}";
            _busy = false;
            if (_matched.Count == _deck.Count)
            {
                _statusLabel.Text = "Все пары найдены — отличная память";
            }
            return;
        }

        _statusLabel.Text = "Не совпало — запомните эти оправы";
        await Task.Delay(650);
        await Task.WhenAll(RevealAsync(first, false), RevealAsync(cardId, false));
        _statusLabel.Text = "Продолжайте искать пары";
        _busy = false;
    }

    private async Task RevealAsync(int cardId, bool show)
    {
        var card = _cards[cardId];
        await card.ScaleXTo(0.05, 120, Easing.CubicIn);
        _fronts[cardId].IsVisible = show;
        card.BackgroundColor = show ? Colors.White : LeroUi.Wine;
        await card.ScaleXTo(1, 140, Easing.CubicOut);
    }

    private void SetAllFronts(bool show)
    {
        foreach (var pair in _fronts)
        {
            pair.Value.IsVisible = show;
            _cards[pair.Key].BackgroundColor = show ? Colors.White : LeroUi.Wine;
            _cards[pair.Key].Stroke = LeroUi.WineDark;
            _cards[pair.Key].StrokeThickness = 1;
        }
    }

    private void ConfigureGrid(int columns, bool force = false)
    {
        if (!force && _lastColumns == columns)
        {
            return;
        }

        _lastColumns = columns;
        _cardsGrid.ColumnDefinitions.Clear();
        _cardsGrid.RowDefinitions.Clear();
        for (var column = 0; column < columns; column++)
        {
            _cardsGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }

        var rows = (int)Math.Ceiling(Math.Max(1, _cardsGrid.Children.Count) / (double)columns);
        for (var row = 0; row < rows; row++)
        {
            _cardsGrid.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        }

        for (var index = 0; index < _cardsGrid.Children.Count; index++)
        {
            _cardsGrid.SetColumn(_cardsGrid.Children[index], index % columns);
            _cardsGrid.SetRow(_cardsGrid.Children[index], index / columns);
        }
    }
}
