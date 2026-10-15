using Microsoft.Maui.Controls.Shapes;

namespace choosing_glasses;

public sealed class MemoryGamePage : LeroPage
{
    private readonly Grid _root = new();
    private readonly Grid _cardsGrid = new();
    private readonly Label _statusLabel = LeroUi.Body("Запомните пары, затем открывайте по две карточки.");
    private readonly Button _repeatButton;
    private readonly Button _backButton;
    private readonly Label _titleLabel = LeroUi.Title("Найди пару");
    private readonly Dictionary<int, Border> _cards = new();
    private readonly Dictionary<int, Grid> _fronts = new();
    private readonly Dictionary<int, Label> _backs = new();
    private readonly Dictionary<int, MemoryCardState> _states = new();
    private readonly MemoryTurnCoordinator _turns = new();
    private IReadOnlyList<MemoryCardState> _deck = [];
    private int _lastColumns;
    private bool _compactLandscape;
    private CancellationTokenSource? _roundCts;

    public MemoryGamePage()
    {
        _repeatButton = LeroUi.SecondaryButton("Новая раскладка", async (_, _) => await StartRoundAsync());
        _backButton = LeroUi.SecondaryButton("← Меню", async (_, _) => await ReturnHomeAsync());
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
        _turns.CancelRound();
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
        var compactLandscape = landscape && height < 460;
        _compactLandscape = compactLandscape;
        _root.Padding = new Thickness(padding, compactLandscape ? 6 : Math.Clamp(height * 0.025, 14, 36));
        _root.RowSpacing = compactLandscape ? 6 : 14;
        _cardsGrid.RowSpacing = compactLandscape ? 8 : 12;
        _repeatButton.HeightRequest = compactLandscape ? 44 : 54;
        _backButton.HeightRequest = compactLandscape ? 44 : 54;
        _titleLabel.FontSize = compactLandscape ? 28 : 32;
        _statusLabel.FontSize = compactLandscape ? 14 : 16;
        foreach (var card in _cards.Values)
        {
            card.MinimumHeightRequest = compactLandscape ? 64 : 118;
        }
        foreach (var back in _backs.Values)
        {
            back.Text = compactLandscape ? "L E R O" : "L\nE\nR\nO";
            back.FontSize = compactLandscape ? 16 : 19;
        }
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
        header.Add(_backButton);
        var titles = new VerticalStackLayout { Spacing = 2 };
        titles.Add(LeroUi.Eyebrow("Игра 02"));
        titles.Add(_titleLabel);
        header.Add(titles, 1, 0);
        _root.Add(header);
        _statusLabel.HorizontalTextAlignment = TextAlignment.Center;
        _root.Add(_statusLabel, 0, 1);
        _cardsGrid.ColumnSpacing = 12;
        _cardsGrid.RowSpacing = 12;
        var cardsScroll = new ScrollView { Content = _cardsGrid, VerticalScrollBarVisibility = ScrollBarVisibility.Never };
        _root.Add(cardsScroll, 0, 2);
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
        var generation = _turns.BeginNewRound();
        _repeatButton.IsEnabled = false;
        _deck = MemoryRoundEngine.Create(Random.Shared, 4);
        BuildCards();
        _statusLabel.Text = "Запоминайте расположение";
        SetAllFronts(true);
        try
        {
            await Task.Delay(1700, token);
            if (token.IsCancellationRequested || generation != _turns.Generation)
            {
                return;
            }

            SetAllFronts(false);
            _statusLabel.Text = "Открывайте карточки по две";
            _turns.FinishPreview(generation);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (generation == _turns.Generation)
            {
                _repeatButton.IsEnabled = true;
            }
        }
    }

    private void BuildCards()
    {
        _cards.Clear();
        _fronts.Clear();
        _backs.Clear();
        _states.Clear();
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
            var backLabel = new Label
            {
                Text = _compactLandscape ? "L E R O" : "L\nE\nR\nO",
                TextColor = Colors.White,
                FontSize = _compactLandscape ? 16 : 19,
                CharacterSpacing = 3,
                FontAttributes = FontAttributes.Bold,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center
            };
            back.Add(backLabel);
            var cardBody = new Grid();
            cardBody.Add(back);
            cardBody.Add(front);
            var card = new Border
            {
                BackgroundColor = LeroUi.Wine,
                Stroke = LeroUi.WineDark,
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = 18 },
                MinimumHeightRequest = _compactLandscape ? 64 : 118,
                Content = cardBody
            };
            var tap = new TapGestureRecognizer { CommandParameter = state.CardId };
            tap.Tapped += OnCardTapped;
            card.GestureRecognizers.Add(tap);
            _cards[state.CardId] = card;
            _fronts[state.CardId] = front;
            _backs[state.CardId] = backLabel;
            _states[state.CardId] = state;
            _cardsGrid.Add(card);
        }

        ConfigureGrid(_lastColumns == 0 ? 2 : _lastColumns, true);
    }

    private async void OnCardTapped(object? sender, TappedEventArgs e)
    {
        if (e.Parameter is not int cardId
            || !_cards.TryGetValue(cardId, out var card)
            || !_fronts.TryGetValue(cardId, out var front)
            || front.IsVisible
            || !_turns.TryBeginTap(cardId, out var ticket))
        {
            return;
        }

        RegisterInteraction();
        var token = _roundCts?.Token ?? CancellationToken.None;
        if (!await RevealAsync(card, front, true, ticket, token) || !_turns.CompleteReveal(ticket))
        {
            return;
        }

        if (ticket.FirstOpenCardId is null)
        {
            return;
        }

        var firstId = ticket.FirstOpenCardId.Value;
        if (!_cards.TryGetValue(firstId, out var firstCard)
            || !_fronts.TryGetValue(firstId, out var firstFront)
            || !_states.TryGetValue(firstId, out var firstState)
            || !_states.TryGetValue(cardId, out var currentState))
        {
            return;
        }

        var matched = firstState.PairId == currentState.PairId;
        if (matched)
        {
            if (!_turns.CompletePair(ticket, true))
            {
                return;
            }

            firstCard.Stroke = card.Stroke = LeroUi.Success;
            firstCard.StrokeThickness = card.StrokeThickness = 4;
            _statusLabel.Text = $"Пара найдена: {currentState.Frame.Name}";
            if (_turns.Matched.Count == _deck.Count)
            {
                _statusLabel.Text = "Все пары найдены — отличная память";
            }

            return;
        }

        _statusLabel.Text = "Не совпало — запомните эти оправы";
        try
        {
            await Task.Delay(650, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (!_turns.IsCurrent(ticket))
        {
            return;
        }

        await Task.WhenAll(
            RevealAsync(firstCard, firstFront, false, ticket, token),
            RevealAsync(card, front, false, ticket, token));
        if (!_turns.CompletePair(ticket, false))
        {
            return;
        }

        _statusLabel.Text = "Продолжайте искать пары";
    }

    private async Task<bool> RevealAsync(
        Border card,
        Grid front,
        bool show,
        MemoryTurnTicket ticket,
        CancellationToken token)
    {
        try
        {
            await card.ScaleXTo(0.05, 120, Easing.CubicIn);
            if (token.IsCancellationRequested || !_turns.IsCurrent(ticket))
            {
                return false;
            }

            front.IsVisible = show;
            card.BackgroundColor = show ? Colors.White : LeroUi.Wine;
            await card.ScaleXTo(1, 140, Easing.CubicOut);
            return !token.IsCancellationRequested && _turns.IsCurrent(ticket);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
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
