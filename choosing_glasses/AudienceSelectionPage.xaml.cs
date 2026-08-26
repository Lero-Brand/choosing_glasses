using Microsoft.Maui.Graphics;

namespace choosing_glasses;

public partial class AudienceSelectionPage : ContentPage
{
    private readonly byte[] _photoBytes;
    private readonly GlassesCategory _category;
    private AudiencePreference _selectedAudience = AudiencePreference.Women;

    public AudienceSelectionPage(byte[] photoBytes, GlassesCategory category)
    {
        InitializeComponent();
        _photoBytes = photoBytes;
        _category = category;
        UpdateSelection();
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
