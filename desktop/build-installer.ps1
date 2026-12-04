$ErrorActionPreference = "Stop"

$project = Join-Path $PSScriptRoot "KingLegacyStock.Desktop.csproj"
$publishDir = Join-Path $PSScriptRoot "publish"
$stagingDir = Join-Path $PSScriptRoot "installer-staging"
$distDir = Join-Path $PSScriptRoot "dist"
$setupPath = Join-Path $distDir "KingLegacyStock-Setup.exe"
$payloadPath = Join-Path $stagingDir "KingLegacyStock.Desktop.zip"
$installerSource = Join-Path $PSScriptRoot "Installer.cs"
$compiler = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path $compiler)) {
    throw ".NET Framework compiler is required to create the Windows setup executable."
}

& dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $publishDir
if ($LASTEXITCODE -ne 0) {
    throw "The desktop application publish failed with exit code $LASTEXITCODE."
}

$appPath = Join-Path $publishDir "KingLegacyStock.Desktop.exe"
if (-not (Test-Path $appPath)) {
    throw "The published desktop executable was not found."
}
$websitePath = Join-Path $publishDir "wwwroot\index.html"
if (-not (Test-Path $websitePath)) {
    throw "The packaged website entry page was not found."
}

if (Test-Path $stagingDir) {
    Remove-Item -LiteralPath $stagingDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $stagingDir, $distDir | Out-Null
Copy-Item -LiteralPath $appPath -Destination $stagingDir
Copy-Item -LiteralPath (Join-Path $publishDir "wwwroot") -Destination $stagingDir -Recurse
$null = Compress-Archive -Path (Join-Path $stagingDir "*") -DestinationPath $payloadPath -CompressionLevel Optimal -Force
if (-not (Test-Path $payloadPath)) {
    throw "The desktop application package was not created."
}

& $compiler /nologo /target:winexe "/out:$setupPath" "/resource:$payloadPath,KingLegacyStock.Desktop.zip" `
    /reference:System.Windows.Forms.dll /reference:System.Drawing.dll `
    /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll `
    /reference:Microsoft.CSharp.dll $installerSource
if ($LASTEXITCODE -ne 0) {
    throw "The setup executable compilation failed with exit code $LASTEXITCODE."
}
if (-not (Test-Path $setupPath)) {
    throw "The setup executable was not created."
}

Remove-Item -Recurse -Force $stagingDir
Write-Output "Installer created: $setupPath"
