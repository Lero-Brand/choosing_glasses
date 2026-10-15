using Microsoft.Maui.Controls.Shapes;

namespace choosing_glasses;

public sealed class AutoShowPage : ContentPage
{
    private readonly Grid _root = new();
    private readonly Grid _sceneHost = new();
    private readonly Label _gameLabel = LeroUi.Eyebrow("Автоматический показ");
    private readonly Label _titleLabel = LeroUi.Title(string.Empty);
    private readonly Label _stageLabel = LeroUi.Body(string.Empty);
    private readonly LeroGameKind? _startKind;
    private CancellationTokenSource? _cycleCts;

    public AutoShowPage(LeroGameKind? startKind = null)
    {
        _startKind = startKind;
        Shell.SetNavBarIsVisible(this, false);
        BackgroundColor = LeroUi.Paper;
        BuildLayout();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _cycleCts?.Cancel();
        _cycleCts?.Dispose();
        _cycleCts = new CancellationTokenSource();
        _ = RunCycleAsync(_cycleCts.Token);
    }

    protected override void OnDisappearing()
    {
        _cycleCts?.Cancel();
        _cycleCts?.Dispose();
        _cycleCts = null;
        base.OnDisappearing();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        _root.Padding = new Thickness(Math.Clamp(width * 0.045, 18, 72), Math.Clamp(height * 0.035, 18, 48));
        _titleLabel.FontSize = Math.Clamp(width * (width > height ? 0.04 : 0.075), 30, 54);
    }

    private void BuildLayout()
    {
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _root.RowSpacing = 12;
        var header = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        var brand = new VerticalStackLayout { Spacing = 1 };
        brand.Add(new Label { Text = "L E R O", TextColor = LeroUi.Ink, FontSize = 23, FontAttributes = FontAttributes.Bold, CharacterSpacing = 7 });
        brand.Add(_gameLabel);
        header.Add(brand);
        header.Add(LeroUi.SecondaryButton("Завершить показ", async (_, _) => await Navigation.PopToRootAsync(false)), 1, 0);
        _root.Add(header);
        var titleStack = new VerticalStackLayout { Spacing = 4 };
        titleStack.Add(_titleLabel);
        _stageLabel.HorizontalTextAlignment = TextAlignment.Center;
        titleStack.Add(_stageLabel);
        _root.Add(titleStack, 0, 1);
        _root.Add(_sceneHost, 0, 2);
        _root.Add(new Label
        {
            Text = "АВТОПОКАЗ · зритель наблюдает сценарий, результат не считается его ответом",
            TextColor = LeroUi.Muted,
            CharacterSpacing = 1.5,
            FontSize = 11,
            HorizontalTextAlignment = TextAlignment.Center
        }, 0, 3);
        Content = _root;
    }

    private async Task RunCycleAsync(CancellationToken token)
    {
        var games = LeroAppSettings.EnabledGames;
        var startIndex = _startKind is LeroGameKind kind ? Array.IndexOf(games.ToArray(), kind) : 0;
        if (startIndex < 0)
        {
            startIndex = 0;
        }

        var index = startIndex;
        try
        {
            while (!token.IsCancellationRequested)
            {
                var game = games[index % games.Count];
                await ShowGameAsync(game, token);
                index++;
                await Task.Delay(500, token);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private Task ShowGameAsync(LeroGameKind kind, CancellationToken token) => kind switch
    {
        LeroGameKind.Guess => ShowGuessAsync(token),
        LeroGameKind.Memory => ShowMemoryAsync(token),
        LeroGameKind.Roulette => ShowRouletteAsync(token),
        LeroGameKind.Zodiac => ShowZodiacAsync(token),
        _ => Task.CompletedTask
    };

    private async Task ShowGuessAsync(CancellationToken token)
    {
        _titleLabel.Text = "Угадайте, где очки";
        var round = BoxRoundEngine.Create(Random.Shared);
        var boxes = new List<Border>();
        var grid = new Grid { ColumnSpacing = 16, VerticalOptions = LayoutOptions.Center };
        for (var column = 0; column < 3; column++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var image = new Image
            {
                Source = ImageSource.FromFile(LeroCatalog.OfflineFrames[0].Image),
                Aspect = Aspect.AspectFit,
                IsVisible = column == round.WinningBoxId,
                HeightRequest = 78
            };
            var content = new VerticalStackLayout { Spacing = 10, VerticalOptions = LayoutOptions.Center };
            content.Add(image);
            content.Add(new Label { Text = "L E R O", TextColor = Colors.White, FontAttributes = FontAttributes.Bold, CharacterSpacing = 4, HorizontalTextAlignment = TextAlignment.Center });
            var box = new Border
            {
                BackgroundColor = LeroUi.Wine,
                Stroke = LeroUi.WineDark,
                StrokeThickness = 2,
                StrokeShape = new RoundRectangle { CornerRadius = 22 },
                Padding = 18,
                HeightRequest = 210,
                Content = content
            };
            boxes.Add(box);
            grid.Add(box, column, 0);
        }
        SetScene(grid);
        _stageLabel.Text = "Запомните коробку с очками";
        await Task.Delay(1500, token);
        if (boxes[round.WinningBoxId].Content is VerticalStackLayout previewContent
            && previewContent.Children[0] is Image previewImage)
        {
            previewImage.IsVisible = false;
        }
        _stageLabel.Text = "Следите за перемещениями…";
        var positions = new[] { 0, 1, 2 };
        foreach (var swap in round.Swaps)
        {
            token.ThrowIfCancellationRequested();
            var first = boxes[positions[swap.LeftPosition]];
            var second = boxes[positions[swap.RightPosition]];
            await Task.WhenAll(first.ScaleTo(0.92, 170), second.ScaleTo(0.92, 170));
            Grid.SetColumn(first, swap.RightPosition);
            Grid.SetColumn(second, swap.LeftPosition);
            await Task.WhenAll(first.ScaleTo(1, 170), second.ScaleTo(1, 170));
            (positions[swap.LeftPosition], positions[swap.RightPosition]) = (positions[swap.RightPosition], positions[swap.LeftPosition]);
        }
        _stageLabel.Text = "Мысленно выберите коробку";
        await Task.Delay(1100, token);
        var winner = boxes[round.WinningBoxId];
        if (winner.Content is VerticalStackLayout winnerContent
            && winnerContent.Children[0] is Image winnerImage)
        {
            winnerImage.IsVisible = true;
        }
        winner.Stroke = LeroUi.Success;
        winner.StrokeThickness = 6;
        _stageLabel.Text = $"Ответ: позиция {round.FinalWinningPosition + 1}";
        await Task.Delay(1500, token);
    }

    private async Task ShowMemoryAsync(CancellationToken token)
    {
        _titleLabel.Text = "Найдите пару";
        var deck = MemoryRoundEngine.Create(Random.Shared, 3);
        var fronts = new List<Grid>();
        var grid = new Grid { ColumnSpacing = 12, RowSpacing = 12, VerticalOptions = LayoutOptions.Center };
        for (var column = 0; column < 3; column++) grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (var row = 0; row < 2; row++) grid.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        for (var index = 0; index < deck.Count; index++)
        {
            var front = new Grid();
            front.Add(new Image { Source = ImageSource.FromFile(deck[index].Frame.Image), Aspect = Aspect.AspectFit, Margin = 12 });
            fronts.Add(front);
            var body = new Grid();
            body.Add(new Label { Text = "L E R O", TextColor = Colors.White, CharacterSpacing = 5, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center });
            body.Add(front);
            var card = new Border { BackgroundColor = Colors.White, Stroke = LeroUi.Line, StrokeShape = new RoundRectangle { CornerRadius = 16 }, MinimumHeightRequest = 120, Content = body };
            grid.Add(card, index % 3, index / 3);
        }
        SetScene(grid);
        _stageLabel.Text = "Запоминайте расположение оправ";
        await Task.Delay(1700, token);
        foreach (var front in fronts) front.IsVisible = false;
        foreach (var child in grid.Children.OfType<Border>()) child.BackgroundColor = LeroUi.Wine;
        _stageLabel.Text = "Где одинаковая пара?";
        await Task.Delay(1100, token);
        var pair = deck.GroupBy(card => card.PairId).First().Select(card => card.CardId).ToArray();
        foreach (var id in pair)
        {
            fronts[id].IsVisible = true;
            var card = (Border)grid.Children[id];
            card.BackgroundColor = Colors.White;
            card.Stroke = LeroUi.Success;
            card.StrokeThickness = 5;
        }
        _stageLabel.Text = "Пара найдена";
        await Task.Delay(1600, token);
    }

    private async Task ShowRouletteAsync(CancellationToken token)
    {
        _titleLabel.Text = "Рулетка оправ";
        var round = RouletteRoundEngine.Create(Random.Shared, 4);
        var wheel = new Image { Source = ImageSource.FromFile("lero_roulette_local.png"), Aspect = Aspect.AspectFit, WidthRequest = 420, HeightRequest = 420, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        var stage = new Grid();
        stage.Add(wheel);
        stage.Add(new Label { Text = "▼", TextColor = LeroUi.WineDark, FontSize = 36, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Start });
        SetScene(stage);
        _stageLabel.Text = "Колесо запускается автоматически";
        await wheel.RotateTo(round.TargetRotation, 3000, Easing.CubicOut);
        _stageLabel.Text = $"Сектор {round.SelectedIndex + 1}: {round.Frame.Name}";
        var result = LeroUi.Card(new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                new Image { Source = ImageSource.FromFile(round.Frame.Image), Aspect = Aspect.AspectFit, HeightRequest = 110 },
                new Label { Text = round.Frame.Name, TextColor = LeroUi.Ink, FontSize = 22, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center }
            }
        });
        result.WidthRequest = 320;
        result.HorizontalOptions = LayoutOptions.Center;
        result.VerticalOptions = LayoutOptions.Center;
        stage.Add(result);
        result.Opacity = 0;
        await result.FadeTo(1, 350);
        await Task.Delay(1500, token);
    }

    private async Task ShowZodiacAsync(CancellationToken token)
    {
        var profile = ZodiacProfiles.All[Random.Shared.Next(ZodiacProfiles.All.Count)];
        _titleLabel.Text = $"{profile.Symbol} {profile.Name}";
        _stageLabel.Text = profile.StyleNote;
        var grid = new Grid { ColumnSpacing = 12, RowSpacing = 12, VerticalOptions = LayoutOptions.Center };
        for (var column = 0; column < 4; column++) grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        var start = (int)profile.Sign % LeroCatalog.OfflineFrames.Count;
        for (var index = 0; index < 4; index++)
        {
            var frame = LeroCatalog.OfflineFrames[(start + index) % LeroCatalog.OfflineFrames.Count];
            var content = new VerticalStackLayout { Spacing = 8 };
            content.Add(new Image { Source = ImageSource.FromFile(frame.Image), Aspect = Aspect.AspectFit, HeightRequest = 110 });
            content.Add(new Label { Text = frame.Name, TextColor = LeroUi.Ink, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center });
            var card = LeroUi.Card(content, 18);
            card.Opacity = 0;
            grid.Add(card, index, 0);
        }
        SetScene(grid);
        foreach (var card in grid.Children.OfType<Border>())
        {
            token.ThrowIfCancellationRequested();
            await card.FadeTo(1, 240);
        }
        await Task.Delay(2200, token);
    }

    private void SetScene(View scene)
    {
        _sceneHost.Children.Clear();
        _sceneHost.Add(scene);
    }
}
