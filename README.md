# LERO GAMES

.NET MAUI application with four eyewear-themed activities: guess the frame, memory, roulette, and zodiac recommendations. The zodiac screen can request real products from MoySklad; the games also include local demonstration frames.

## Build

Requires .NET 9 and the .NET MAUI Android workload.

```powershell
dotnet build choosing_glasses/choosing_glasses.csproj -f net9.0-android -c Debug
dotnet run --project logic-tests/LeroLogicTests.csproj -c Release
```

Copy `choosing_glasses/AppSecrets.cs.example` to `choosing_glasses/AppSecrets.cs` and set your own credentials before using MoySklad. `AppSecrets.cs` is ignored by Git. Do not commit credentials or generated APK files.

The `main` branch contains the face-analysis app, `zodiac-glasses` contains the standalone zodiac app, and `lero-adaptive-games` contains this game suite.
