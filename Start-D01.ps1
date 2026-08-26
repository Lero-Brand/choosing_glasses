param(
    [switch]$Rebuild
)

$ErrorActionPreference = 'Stop'

$projectRoot = $PSScriptRoot
$androidSdk = Join-Path ${env:ProgramFiles(x86)} 'Android\android-sdk'
$adbPath = Join-Path $androidSdk 'platform-tools\adb.exe'
$emulatorPath = Join-Path $env:LOCALAPPDATA 'Android\Sdk-37\emulator\emulator.exe'
$projectPath = Join-Path $projectRoot 'choosing_glasses\choosing_glasses.csproj'
$apkPath = Join-Path $projectRoot 'choosing_glasses-debug.apk'
$packageName = 'com.companyname.choosing_glasses'
$avdName = 'muveinno_tab_d-01'

foreach ($requiredPath in @($adbPath, $emulatorPath, $projectPath)) {
    if (-not (Test-Path -LiteralPath $requiredPath)) {
        throw "Required file was not found: $requiredPath"
    }
}

if ($Rebuild) {
    & dotnet build $projectPath -f net9.0-android -c Debug -p:EmbedAssembliesIntoApk=true
    if ($LASTEXITCODE -ne 0) {
        throw 'Android build failed.'
    }

    $builtApk = Get-ChildItem -LiteralPath (Join-Path $projectRoot 'choosing_glasses\bin\Debug\net9.0-android') -Filter '*-Signed.apk' -Recurse |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1

    if (-not $builtApk) {
        throw 'Signed APK was not found after the build.'
    }

    Copy-Item -LiteralPath $builtApk.FullName -Destination $apkPath -Force
}

if (-not (Test-Path -LiteralPath $apkPath)) {
    throw "APK was not found. Run .\Start-D01.ps1 -Rebuild first."
}

function Find-D01Serial {
    $serials = & $adbPath devices |
        Select-String -Pattern '^emulator-\d+\s+device$' |
        ForEach-Object { ($_.Line -split '\s+')[0] }

    foreach ($candidate in $serials) {
        $runningAvd = (& $adbPath -s $candidate emu avd name 2>$null | Select-Object -First 1).Trim()
        if ($runningAvd -eq $avdName) {
            return $candidate
        }
    }

    return $null
}

$serial = Find-D01Serial
if (-not $serial) {
    $env:ANDROID_SDK_ROOT = $androidSdk
    $env:ANDROID_HOME = $androidSdk

    Start-Process -FilePath $emulatorPath -ArgumentList @(
        '-avd', $avdName,
        '-camera-front', 'webcam0',
        '-camera-back', 'virtualscene',
        '-gpu', 'host',
        '-no-snapshot',
        '-no-boot-anim'
    )

    $deadline = (Get-Date).AddMinutes(3)
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Seconds 3
        $serial = Find-D01Serial
        if ($serial) {
            $bootCompleted = (& $adbPath -s $serial shell getprop sys.boot_completed 2>$null).Trim()
            if ($bootCompleted -eq '1') {
                break
            }
        }
    }

    if (-not $serial -or $bootCompleted -ne '1') {
        throw 'D-01 emulator did not boot within 3 minutes.'
    }
}

& $adbPath -s $serial install -r --no-incremental $apkPath
if ($LASTEXITCODE -ne 0) {
    throw 'Could not install the APK on D-01.'
}

& $adbPath -s $serial shell pm grant $packageName android.permission.CAMERA
& $adbPath -s $serial shell monkey -p $packageName -c android.intent.category.LAUNCHER 1 | Out-Null
Start-Sleep -Seconds 5

$appProcessId = (& $adbPath -s $serial shell pidof $packageName 2>$null).Trim()
if (-not $appProcessId) {
    throw 'The app was installed, but its process did not start.'
}

Write-Host "Vid is running on $serial. The laptop camera is connected as the front camera (webcam0)."
