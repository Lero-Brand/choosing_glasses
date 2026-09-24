using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;

namespace choosing_glasses;

public partial class AudienceSelectionPage : ContentPage
{
    private readonly byte[] _photoBytes;
    private readonly GlassesCategory _category;
    private AudiencePreference _selectedAudience = AudiencePreference.Women;
    private double _lastLayoutWidth;
    private double _lastLayoutHeight;

    public AudienceSelectionPage(byte[] photoBytes, GlassesCategory category)
    {
        InitializeComponent();
        _photoBytes = photoBytes;
        _category = category;
        UpdateSelection();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);

        if (width <= 0 || height <= 0)
        {
            return;
        }

        if (Math.Abs(width - _lastLayoutWidth) < 1d && Math.Abs(height - _lastLayoutHeight) < 1d)
        {
            return;
        }

        _lastLayoutWidth = width;
        _lastLayoutHeight = height;
        ApplyLayoutScale(width, height);
    }

    private void ApplyLayoutScale(double width, double height)
    {
        var isTabletPortrait = height > width && width >= 700;
        var scale = isTabletPortrait
            ? Math.Clamp(width / 780d, 1d, 1.35d)
            : Math.Clamp(Math.Min(width / 390d, height / 844d), 1d, 1.8d);
        var sidePadding = isTabletPortrait ? Math.Clamp(width * 0.12d, 78d, 170d) : 14d * scale;

        RootGrid.Padding = new Thickness(sidePadding, (isTabletPortrait ? 34d : 16d) * scale, sidePadding, (isTabletPortrait ? 38d : 16d) * scale);
        RootGrid.RowSpacing = (isTabletPortrait ? 26d : 20d) * scale;
        HeaderGrid.ColumnDefinitions[0].Width = new GridLength((isTabletPortrait ? 66d : 52d) * scale);
        BackButton.WidthRequest = (isTabletPortrait ? 66d : 52d) * scale;
        BackButton.HeightRequest = (isTabletPortrait ? 66d : 52d) * scale;
        BackButton.Padding = (isTabletPortrait ? 14d : 10d) * scale;
        BackButton.CornerRadius = (int)Math.Round((isTabletPortrait ? 20d : 16d) * scale);
        TitleLabel.FontSize = (isTabletPortrait ? 30d : 22d) * scale;
        TitleLabel.Margin = new Thickness(-BackButton.WidthRequest, 0, 0, 0);
        OptionsStack.Spacing = (isTabletPortrait ? 18d : 12d) * scale;
        WomenOptionBorder.Padding = (isTabletPortrait ? 24d : 14d) * scale;
        MenOptionBorder.Padding = (isTabletPortrait ? 24d : 14d) * scale;
        WomenOptionBorder.StrokeShape = new RoundRectangle { CornerRadius = (isTabletPortrait ? 24 : 18) * scale };
        MenOptionBorder.StrokeShape = new RoundRectangle { CornerRadius = (isTabletPortrait ? 24 : 18) * scale };
        WomenLabel.FontSize = (isTabletPortrait ? 25d : 18d) * scale;
        MenLabel.FontSize = (isTabletPortrait ? 25d : 18d) * scale;
        WomenRadioGrid.WidthRequest = (isTabletPortrait ? 34d : 24d) * scale;
        WomenRadioGrid.HeightRequest = (isTabletPortrait ? 34d : 24d) * scale;
        MenRadioGrid.WidthRequest = (isTabletPortrait ? 34d : 24d) * scale;
        MenRadioGrid.HeightRequest = (isTabletPortrait ? 34d : 24d) * scale;
        WomenRadioDot.WidthRequest = (isTabletPortrait ? 14d : 10d) * scale;
        WomenRadioDot.HeightRequest = (isTabletPortrait ? 14d : 10d) * scale;
        MenRadioDot.WidthRequest = (isTabletPortrait ? 14d : 10d) * scale;
        MenRadioDot.HeightRequest = (isTabletPortrait ? 14d : 10d) * scale;
        ContinueButton.HeightRequest = (isTabletPortrait ? 76d : 54d) * scale;
        ContinueButton.FontSize = (isTabletPortrait ? 26d : 20d) * scale;
        ContinueButton.CornerRadius = (int)Math.Round((isTabletPortrait ? 24d : 18d) * scale);
    }

    private async void OnBackClicked(object? sender, EventArgs e)
    {
        await Navigation.PopAsync();
    }

    private void OnWomenTapped(object? sender, TappedEventArgs e)
    {
        _selectedAudience = AudiencePreference.Women;
        UpdateSelection();
    }

    private void OnMenTapped(object? sender, TappedEventArgs e)
    {
        _selectedAudience = AudiencePreference.Men;
        UpdateSelection();
    }

    private async void OnContinueClicked(object? sender, EventArgs e)
    {
        ContinueButton.IsEnabled = false;

        try
        {
            await Navigation.PushAsync(new LoadingPage(_photoBytes, _category, _selectedAudience));
        }
        finally
        {
            ContinueButton.IsEnabled = true;
        }
    }

    private void UpdateSelection()
    {
        ApplySelection(WomenOptionBorder, WomenRadio, WomenRadioDot, _selectedAudience == AudiencePreference.Women);
        ApplySelection(MenOptionBorder, MenRadio, MenRadioDot, _selectedAudience == AudiencePreference.Men);
    }

    private static void ApplySelection(Border optionBorder, Border radioBorder, Border radioDot, bool isSelected)
    {
        optionBorder.Stroke = Color.FromArgb(isSelected ? "#5B64FF" : "#E1E6F2");
        radioBorder.Stroke = Color.FromArgb(isSelected ? "#5B64FF" : "#C9D0E2");
        radioDot.IsVisible = isSelected;
    }
}
