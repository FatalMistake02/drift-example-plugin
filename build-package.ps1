[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$DotnetPath
)

$ErrorActionPreference = "Stop"

$repoRoot = [System.IO.Path]::GetFullPath($PSScriptRoot)
$pluginProject = Join-Path $repoRoot "plugin\ExamplePlugin.csproj"
$pluginDirectory = Join-Path $repoRoot "plugin"
$packageRoot = Join-Path $repoRoot "package"
$packageDirectory = Join-Path $packageRoot "ExamplePlugin"
$zipPath = Join-Path $repoRoot "ExamplePlugin.zip"
$buildDirectory = Join-Path $pluginDirectory "bin\$Configuration\net8.0"
$stagingDirectory = Join-Path $packageRoot (".ExamplePlugin-staging-" + [Guid]::NewGuid().ToString("N"))
$stagingZip = Join-Path $repoRoot ("ExamplePlugin-" + [Guid]::NewGuid().ToString("N") + ".zip")
$dotnet = $DotnetPath
if ([string]::IsNullOrWhiteSpace($dotnet)) {
    $dotnetCommand = Get-Command dotnet -ErrorAction SilentlyContinue
    $dotnet = if ($dotnetCommand) {
        $dotnetCommand.Source
    } else {
        "C:\Program Files\dotnet\dotnet.exe"
    }
}

if (-not (Test-Path -LiteralPath $dotnet -PathType Leaf)) {
    throw "The .NET SDK could not be found."
}

try {
    & $dotnet build $pluginProject -c $Configuration
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build failed with exit code $LASTEXITCODE."
    }

    $packageFiles = @(
        "ExamplePlugin.dll",
        "ExamplePlugin.deps.json",
        "plugin.json",
        "settings.html",
        "settings.json",
        "LICENSE"
    )

    foreach ($fileName in $packageFiles) {
        $sourcePath = Join-Path $buildDirectory $fileName
        if (-not (Test-Path -LiteralPath $sourcePath -PathType Leaf)) {
            throw "The build did not produce required package file '$fileName'."
        }
    }

    New-Item -ItemType Directory -Path $stagingDirectory -Force | Out-Null
    foreach ($fileName in $packageFiles) {
        Copy-Item -LiteralPath (Join-Path $buildDirectory $fileName) -Destination $stagingDirectory
    }

    Compress-Archive -Path (Join-Path $stagingDirectory "*") -DestinationPath $stagingZip -Force

    if (Test-Path -LiteralPath $packageDirectory) {
        Remove-Item -LiteralPath $packageDirectory -Recurse -Force
    }

    Move-Item -LiteralPath $stagingDirectory -Destination $packageDirectory
    Move-Item -LiteralPath $stagingZip -Destination $zipPath -Force
    Write-Host "Created $zipPath"
}
finally {
    if (Test-Path -LiteralPath $stagingDirectory) {
        Remove-Item -LiteralPath $stagingDirectory -Recurse -Force
    }

    if (Test-Path -LiteralPath $stagingZip) {
        Remove-Item -LiteralPath $stagingZip -Force
    }
}
