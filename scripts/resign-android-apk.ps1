param(
    [Parameter(Mandatory = $true)]
    [string]$InputApk,
    [Parameter(Mandatory = $true)]
    [string]$OutputApk,
    [string]$KeystorePath = (Join-Path $env:USERPROFILE ".android\debug.keystore"),
    [string]$KeyAlias = "androiddebugkey",
    [string]$Password = "android"
)

$ErrorActionPreference = "Stop"

$projectRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$gradleSource = Join-Path $projectRoot "android\build.gradle"
$gradleVersion = [regex]::Match(
    (Get-Content $gradleSource -Raw),
    "com\.android\.tools\.build:gradle:([^'`"]+)"
).Groups[1].Value
if (-not $gradleVersion) {
    throw "Could not read the Android Gradle Plugin version from android\build.gradle."
}

$apksigDirectory = Join-Path $env:USERPROFILE `
    ".gradle\caches\modules-2\files-2.1\com.android.tools.build\apksig\$gradleVersion"
$apksigJar = Get-ChildItem -Path $apksigDirectory -Filter "apksig-$gradleVersion.jar" -Recurse `
    -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName
if (-not $apksigJar) {
    $apksigJar = Join-Path $env:TEMP "apksig-$gradleVersion.jar"
    $apksigUrl = "https://dl.google.com/dl/android/maven2/com/android/tools/build/apksig/$gradleVersion/apksig-$gradleVersion.jar"
    & curl.exe -fSL --retry 3 --retry-delay 2 -o $apksigJar $apksigUrl
    if ($LASTEXITCODE -ne 0) {
        throw "Could not download the Android signing library: exit code $LASTEXITCODE."
    }
}

$javaPath = $null
if ($env:JAVA_HOME) {
    $javaPath = Join-Path $env:JAVA_HOME "bin\java.exe"
}
if (-not $javaPath -or -not (Test-Path $javaPath)) {
    $javaPath = (Get-Command java.exe -ErrorAction Stop).Source
}

$inputPath = (Resolve-Path $InputApk).Path
$outputPath = [System.IO.Path]::GetFullPath($OutputApk)
$keystore = (Resolve-Path $KeystorePath).Path
$signerSource = Join-Path $PSScriptRoot "ResignAndroidApk.java"

& $javaPath --class-path $apksigJar $signerSource $inputPath $outputPath $keystore $KeyAlias $Password
if ($LASTEXITCODE -ne 0) {
    throw "APK signing or signature verification failed with exit code $LASTEXITCODE."
}
