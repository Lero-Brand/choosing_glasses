namespace choosing_glasses;

public abstract class LeroPage : ContentPage
{
    private IDispatcherTimer? _inactivityTimer;
    private bool _returningHome;

    protected LeroPage()
    {
        Shell.SetNavBarIsVisible(this, false);
        BackgroundColor = LeroUi.Paper;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (LeroAppSettings.DisplayMode == LeroDisplayMode.Touch)
        {
            RestartInactivityTimer();
        }
    }

    protected override void OnDisappearing()
    {
        StopInactivityTimer();
        base.OnDisappearing();
    }

    protected void RegisterInteraction()
    {
        if (LeroAppSettings.DisplayMode == LeroDisplayMode.Touch)
        {
            RestartInactivityTimer();
        }
    }

    protected async Task ReturnHomeAsync()
    {
        if (_returningHome)
        {
            return;
        }

        _returningHome = true;
        StopInactivityTimer();
        await Navigation.PopToRootAsync(false);
    }

    private void RestartInactivityTimer()
    {
        StopInactivityTimer();
        _inactivityTimer = Dispatcher.CreateTimer();
        _inactivityTimer.Interval = LeroAppSettings.InactivityTimeout;
        _inactivityTimer.IsRepeating = false;
        _inactivityTimer.Tick += OnInactivityTick;
        _inactivityTimer.Start();
    }

    private async void OnInactivityTick(object? sender, EventArgs e)
    {
        await ReturnHomeAsync();
    }

    private void StopInactivityTimer()
    {
        if (_inactivityTimer is null)
        {
            return;
        }

        _inactivityTimer.Stop();
        _inactivityTimer.Tick -= OnInactivityTick;
        _inactivityTimer = null;
    }
}
