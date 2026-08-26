using Microsoft.Extensions.Logging;

using CommunityToolkit.Maui;
using choosing_glasses.Services;

namespace choosing_glasses
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .UseMauiCommunityToolkitCamera()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

#if DEBUG
			builder.Logging.AddDebug();
#endif

            // Register Yandex AI service. The implementation reads the API key from the environment
            // variable `YANDEX_AI_STUDIO_KEY` (preferred) or `YANDAX_AI_KEY` if set.
            builder.Services.AddHttpClient<IYandexAiService, YandexAiService>();

            return builder.Build();
        }
    }
}
