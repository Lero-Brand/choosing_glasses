using Microsoft.Maui.Controls.Shapes;

namespace choosing_glasses;

public sealed class AutoShowPage : ContentPage
{
    private readonly Grid _root = new();
    private readonly Grid _sceneHost = new();
    private readonly Label _gameLabel = LeroUi.Eyebrow("Автоматический показ");
    private readonly Label _titleLabel = LeroUi.Title(string.Empty);
    private readonly Label _stageLabel = LeroUi.Body(string.Empty);
    private readonly Label _brandLabel = new() { Text = "L E R O", TextColor = LeroUi.Ink, FontSize = 23, FontAttributes = FontAttributes.Bold, CharacterSpacing = 7 };
    private readonly Button _finishButton;
    private readonly LeroGameKind? _startKind;
    private CancellationTokenSource? _cycleCts;
    private double _viewportWidth = 900;
    private double _viewportHeight = 700;
    private Image? _activeWheel;

    public AutoShowPage(LeroGameKind? startKind = null)
    {
        _startKind = startKind;
        _finishButton = LeroUi.SecondaryButton("Завершить показ", async (_, _) => await Navigation.PopToRootAsync(false));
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
        _viewportWidth = width;
        _viewportHeight = height;
        var compact = width < 520;
        _brandLabel.FontSize = compact ? 18 : 23;
        _brandLabel.CharacterSpacing = compact ? 4 : 7;
        _finishButton.FontSize = compact ? 13 : 16;
        _finishButton.Padding = compact ? new Thickness(12, 0) : new Thickness(22, 0);
        _finishButton.HeightRequest = compact ? 46 : 54;
        if (_activeWheel is not null)
        {
            var size = Math.Clamp(Math.Min(width * (compact ? 0.58 : 0.72), height * (compact ? 0.31 : 0.60)), 160, 420);
            _activeWheel.WidthRequest = size;
            _activeWheel.HeightRequest = size;
        }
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
        brand.Add(_brandLabel);
        brand.Add(_gameLabel);
        header.Add(brand);
        header.Add(_finishButton, 1, 0);
        _root.Add(header);
        var titleStack = new VerticalStackLayout { Spacing = 4 };
        titleStack.Add(_titleLabel);
        _stageLabel.HorizontalTextAlignment = TextAlignment.Center;
        titleStack.Add(_stageLabel);
        _root.Add(titleStack, 0, 1);
        _root.Add(_sceneHost, 0, 2);
        _root.Add(new Label
        {
            Text = "АВТОПОКАЗ · следите за игрой и проверьте себя после паузы",
            TextColor = LeroUi.Muted,
            CharacterSpacing = 1.5,
            FontSize = 11,
            HorizontalTextAlignment = TextAlignment.Center
        }, 0, 3);
        Content = _root;
    }

    private async Task RunCycleAsync(CancellationToken token)
    {
        await Task.Delay(650, token);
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
        var startedAt = DateTime.UtcNow;
        _titleLabel.Text = "Угадайте, где очки";
        var round = BoxRoundEngine.Create(Random.Shared);
        var boxes = new List<Border>();
        var images = new List<Image>();
        var lids = new List<Border>();
        var brandLabels = new List<Label>();
        var grid = new Grid
        {
            ColumnSpacing = Math.Clamp(_viewportWidth * 0.02, 8, 16),
            VerticalOptions = LayoutOptions.Fill
        };
        for (var column = 0; column < 3; column++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var image = new Image
            {
                Source = ImageSource.FromFile(LeroCatalog.OfflineFrames[0].Image),
                Aspect = Aspect.AspectFit,
                IsVisible = column == round.WinningBoxId,
                HeightRequest = 22
            };
            images.Add(image);
            var lid = new Border
            {
                HeightRequest = 6,
                BackgroundColor = LeroUi.WineDark,
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 7 }
            };
            lids.Add(lid);
            var content = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto) } };
            content.Add(lid);
            content.Add(image, 0, 1);
            var brandLabel = new Label { Text = "L E R O", TextColor = Colors.White, FontAttributes = FontAttributes.Bold, CharacterSpacing = 2, FontSize = 8, HorizontalTextAlignment = TextAlignment.Center };
            brandLabels.Add(brandLabel);
            content.Add(brandLabel, 0, 2);
            var box = new Border
            {
                BackgroundColor = LeroUi.Wine,
                Stroke = LeroUi.WineDark,
                StrokeThickness = 2,
                StrokeShape = new RoundRectangle { CornerRadius = 22 },
                Padding = 3,
                MinimumHeightRequest = 0,
                HeightRequest = 48,
                VerticalOptions = LayoutOptions.Center,
                Content = content
            };
            boxes.Add(box);
            grid.Add(box, column, 0);
        }
        SetScene(grid);
        await Task.Delay(32, token);
        var availableStageHeight = Math.Max(80d, grid.Height > 0d ? grid.Height : _sceneHost.Height);
        var columnWidth = Math.Max(1d, (Math.Max(1d, grid.Width) - grid.ColumnSpacing * 2d) / 3d);
        var boxHeight = BoxMotionGeometry.FitBoxHeight(availableStageHeight, Math.Clamp(columnWidth * 1.02d, 48d, 210d));
        for (var index = 0; index < boxes.Count; index++)
        {
            boxes[index].HeightRequest = boxHeight;
            boxes[index].Padding = Math.Clamp(boxHeight * 0.07d, 3d, 14d);
            lids[index].HeightRequest = Math.Clamp(boxHeight * 0.11d, 6d, 18d);
            images[index].HeightRequest = Math.Clamp(boxHeight * 0.38d, 22d, 64d);
            brandLabels[index].FontSize = Math.Clamp(boxHeight * 0.10d, 8d, 14d);
            brandLabels[index].CharacterSpacing = boxHeight < 75d ? 2d : 4d;
        }
        await Task.Delay(32, token);
        _stageLabel.Text = "Запомните коробку с очками";
        var lidLift = Math.Clamp(boxHeight * 0.12d, 6d, 14d);
        await Task.WhenAll(
            lids[round.WinningBoxId].TranslateTo(0, -lidLift, 220, Easing.CubicOut),
            lids[round.WinningBoxId].RotateXTo(-55, 220, Easing.CubicOut));
        await Task.Delay(1450, token);
        images[round.WinningBoxId].IsVisible = false;
        await Task.WhenAll(
            lids[round.WinningBoxId].TranslateTo(0, 0, 220, Easing.CubicIn),
            lids[round.WinningBoxId].RotateXTo(0, 220, Easing.CubicIn));
        _stageLabel.Text = "Следите за перемещениями…";
        var positions = new[] { 0, 1, 2 };
        foreach (var swap in round.Swaps)
        {
            token.ThrowIfCancellationRequested();
            var first = boxes[positions[swap.LeftPosition]];
            var second = boxes[positions[swap.RightPosition]];
            var measuredColumnWidth = Math.Max(1, (grid.Width - grid.ColumnSpacing * 2) / 3d);
            var distance = (swap.RightPosition - swap.LeftPosition) * (measuredColumnWidth + grid.ColumnSpacing);
            var thirdId = positions.First(id => id != positions[swap.LeftPosition] && id != positions[swap.RightPosition]);
            var plan = BoxMotionGeometry.CreateSafePlan(
                distance,
                first.Width,
                first.Height,
                second.Width,
                second.Height,
                boxes[thirdId].Height,
                availableStageHeight: grid.Height);
            await Task.WhenAll(
                first.TranslateTo(0, -plan.VerticalOffset, 180, Easing.CubicInOut),
                second.TranslateTo(0, plan.VerticalOffset, 180, Easing.CubicInOut));
            token.ThrowIfCancellationRequested();
            await Task.WhenAll(
                first.TranslateTo(distance, -plan.VerticalOffset, 360, Easing.CubicInOut),
                second.TranslateTo(-distance, plan.VerticalOffset, 360, Easing.CubicInOut));
            token.ThrowIfCancellationRequested();
            await Task.WhenAll(
                first.TranslateTo(distance, 0, 180, Easing.CubicInOut),
                second.TranslateTo(-distance, 0, 180, Easing.CubicInOut));
            token.ThrowIfCancellationRequested();
            Grid.SetColumn(first, swap.RightPosition);
            Grid.SetColumn(second, swap.LeftPosition);
            first.TranslationX = first.TranslationY = 0;
            second.TranslationX = second.TranslationY = 0;
            (positions[swap.LeftPosition], positions[swap.RightPosition]) = (positions[swap.RightPosition], positions[swap.LeftPosition]);
        }
        _stageLabel.Text = "Мысленно выберите коробку";
        await Task.Delay(1100, token);
        var winner = boxes[round.WinningBoxId];
        images[round.WinningBoxId].IsVisible = true;
        await Task.WhenAll(
            lids[round.WinningBoxId].TranslateTo(0, -lidLift, 220, Easing.CubicOut),
            lids[round.WinningBoxId].RotateXTo(-55, 220, Easing.CubicOut));
        winner.Stroke = LeroUi.Success;
        winner.StrokeThickness = 6;
        _stageLabel.Text = $"Ответ: позиция {round.FinalWinningPosition + 1}";
        await DelayToSceneDurationAsync(LeroGameKind.Guess, startedAt, token);
    }

    private async Task ShowMemoryAsync(CancellationToken token)
    {
        var startedAt = DateTime.UtcNow;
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
        await DelayToSceneDurationAsync(LeroGameKind.Memory, startedAt, token);
    }

    private async Task ShowRouletteAsync(CancellationToken token)
    {
        _titleLabel.Text = "Рулетка оправ";
        var round = RouletteRoundEngine.Create(Random.Shared, 4);
        var compact = _viewportWidth < 520;
        var wheelSize = Math.Clamp(Math.Min(_viewportWidth * (compact ? 0.58 : 0.72), _viewportHeight * (compact ? 0.31 : 0.60)), 160, 420);
        var wheel = new Image { Source = ImageSource.FromFile("lero_roulette_local.png"), Aspect = Aspect.AspectFit, WidthRequest = wheelSize, HeightRequest = wheelSize, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        _activeWheel = wheel;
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
        _activeWheel = null;
    }

    private async Task ShowZodiacAsync(CancellationToken token)
    {
        var profile = ZodiacProfiles.All[Random.Shared.Next(ZodiacProfiles.All.Count)];
        _titleLabel.Text = $"{profile.Symbol} {profile.Name}";
        _stageLabel.Text = profile.StyleNote;
        var grid = new Grid { ColumnSpacing = 12, RowSpacing = 12, VerticalOptions = LayoutOptions.Center };
        var columns = _viewportWidth < 520 ? 2 : 4;
        for (var column = 0; column < columns; column++) grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        var start = (int)profile.Sign % LeroCatalog.OfflineFrames.Count;
        for (var index = 0; index < 4; index++)
        {
            var frame = LeroCatalog.OfflineFrames[(start + index) % LeroCatalog.OfflineFrames.Count];
            var content = new VerticalStackLayout { Spacing = 8 };
            content.Add(new Image { Source = ImageSource.FromFile(frame.Image), Aspect = Aspect.AspectFit, HeightRequest = 110 });
            content.Add(new Label { Text = frame.Name, TextColor = LeroUi.Ink, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center });
            var card = LeroUi.Card(content, 18);
            card.Opacity = 0;
            grid.Add(card, index % columns, index / columns);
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

    private static async Task DelayToSceneDurationAsync(LeroGameKind game, DateTime startedAt, CancellationToken token)
    {
        var remaining = LeroAppSettings.GetSceneDuration(game) - (DateTime.UtcNow - startedAt);
        if (remaining > TimeSpan.Zero)
        {
            await Task.Delay(remaining, token);
        }
    }
}
