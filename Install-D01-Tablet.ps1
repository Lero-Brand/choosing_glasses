param(
    [string]$ApkPath = (Join-Path $PSScriptRoot 'choosing_glasses-D01.apk')
)

$ErrorActionPreference = 'Stop'

$androidSdk = Join-Path ${env:ProgramFiles(x86)} 'Android\android-sdk'
$adbPath = Join-Path $androidSdk 'platform-tools\adb.exe'
$packageName = 'com.companyname.choosing_glasses'

foreach ($requiredPath in @($adbPath, $ApkPath)) {
    if (-not (Test-Path -LiteralPath $requiredPath)) {
        throw "Required file was not found: $requiredPath"
    }
}

& $adbPath start-server | Out-Null

$physicalDevices = & $adbPath devices |
    Select-String -Pattern '^\S+\s+device$' |
    ForEach-Object { ($_.Line -split '\s+')[0] } |
    Where-Object { $_ -notlike 'emulator-*' }

if (-not $physicalDevices) {
    throw 'D-01 is not connected. Enable USB debugging, connect the USB cable, and accept the authorization prompt on the tablet.'
}

if (@($physicalDevices).Count -gt 1) {
    throw 'More than one physical Android device is connected. Disconnect the other devices and try again.'
}

$serial = @($physicalDevices)[0]
$model = (& $adbPath -s $serial shell getprop ro.product.model).Trim()
$androidVersion = (& $adbPath -s $serial shell getprop ro.build.version.release).Trim()
$architectures = (& $adbPath -s $serial shell getprop ro.product.cpu.abilist).Trim()

if ($architectures -notmatch 'arm64-v8a') {
    throw "The connected device does not report arm64-v8a support: $architectures"
}

Write-Host "Installing Vid on $model (Android $androidVersion, $serial)..."
& $adbPath -s $serial install -r --no-incremental $ApkPath
if ($LASTEXITCODE -ne 0) {
    throw 'APK installation failed.'
}

& $adbPath -s $serial shell pm grant $packageName android.permission.CAMERA
& $adbPath -s $serial shell monkey -p $packageName -c android.intent.category.LAUNCHER 1 | Out-Null
Start-Sleep -Seconds 5

$appProcessId = (& $adbPath -s $serial shell pidof $packageName 2>$null).Trim()
if (-not $appProcessId) {
    throw 'The app was installed, but its process did not start.'
}

Write-Host "Vid is running on $model. Verify the live camera preview on the tablet screen."
