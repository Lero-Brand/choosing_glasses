namespace choosing_glasses
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();
            LeroAppSettings.ReloadFromEnvironment();
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
#if DEBUG
            var captureDirectory = Environment.GetEnvironmentVariable("LERO_CAPTURE_DIR");
            var captureScene = Environment.GetEnvironmentVariable("LERO_CAPTURE_SCENE");
            if (!string.IsNullOrWhiteSpace(captureDirectory)
                && !string.IsNullOrWhiteSpace(captureScene))
            {
                var scenePage = UiCaptureRunner.CreateScene(captureScene);
                NavigationPage.SetHasNavigationBar(scenePage, false);
                var captureWindow = new Window(new NavigationPage(scenePage));
                captureWindow.Created += (_, _) =>
                    captureWindow.Dispatcher.Dispatch(async () =>
                        await UiCaptureRunner.RunSingleAsync(captureWindow, captureDirectory, captureScene));
                return captureWindow;
            }
#endif
            if (LeroAppSettings.AutoStart)
            {
                LeroAppSettings.DisplayMode = LeroDisplayMode.Automatic;
                var autoPage = new AutoShowPage();
                NavigationPage.SetHasNavigationBar(autoPage, false);
                return new Window(new NavigationPage(autoPage));
            }

            var window = new Window(new AppShell());
#if DEBUG
            if (!string.IsNullOrWhiteSpace(captureDirectory))
            {
                window.Created += (_, _) =>
                    window.Dispatcher.Dispatch(async () => await UiCaptureRunner.RunAsync(window, captureDirectory));
            }
#endif
            return window;
        }
    }
}
