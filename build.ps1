# Build-only: compiles Sandevistan.dll without installing or packaging it.
# Copy the DLL and four WAV files manually, or use package.sh on Linux/WSL.

param(
    [string]$GameManagedDirectory = (Join-Path $PSScriptRoot "reference/Managed"),
    [Parameter(Mandatory = $true)]
    [string]$BepInExCoreDirectory,
    [string]$ThornCoreDirectory = ""
)

$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "source/Sandevistan.csproj"

if (-not (Test-Path -LiteralPath $project -PathType Leaf)) {
    throw "Sandevistan project file not found: $project"
}

if (-not (Test-Path -LiteralPath $GameManagedDirectory -PathType Container)) {
    throw "Game Managed directory not found: $GameManagedDirectory"
}

if (-not (Test-Path -LiteralPath $BepInExCoreDirectory -PathType Container)) {
    throw "BepInEx core directory not found: $BepInExCoreDirectory"
}

# Resolve both inputs before passing them to MSBuild. HintPath values in the
# project are evaluated relative to the .csproj directory, not the caller's
# current working directory. Absolute paths avoid source/reference/... lookups
# when the user supplies .\reference\Managed from the package root.
$resolvedGameManagedDirectory = (Resolve-Path -LiteralPath $GameManagedDirectory).Path
$resolvedBepInExCoreDirectory = (Resolve-Path -LiteralPath $BepInExCoreDirectory).Path

if ([string]::IsNullOrWhiteSpace($ThornCoreDirectory)) {
    $bepInExRoot = Split-Path -Parent $resolvedBepInExCoreDirectory
    $pluginsDirectory = Join-Path $bepInExRoot "plugins"
    if (Test-Path -LiteralPath $pluginsDirectory -PathType Container) {
        $thornDll = Get-ChildItem -LiteralPath $pluginsDirectory -Filter "ThornClient.dll" -File -Recurse -ErrorAction SilentlyContinue |
            Select-Object -First 1
        if ($thornDll) {
            $ThornCoreDirectory = $thornDll.DirectoryName
        }
    }
}

if ([string]::IsNullOrWhiteSpace($ThornCoreDirectory) -or -not (Test-Path -LiteralPath $ThornCoreDirectory -PathType Container)) {
    throw "Thorn Core directory not found. Install end_4-Thorn_Core-0.5.0 in this ULTRAKILL profile or pass -ThornCoreDirectory explicitly."
}
$resolvedThornCoreDirectory = (Resolve-Path -LiteralPath $ThornCoreDirectory).Path

$requiredGameAssemblies = @(
    "Assembly-CSharp.dll",
    "UnityEngine.dll",
    "UnityEngine.CoreModule.dll",
    "UnityEngine.AIModule.dll",
    "UnityEngine.PhysicsModule.dll",
    "UnityEngine.AnimationModule.dll",
    "UnityEngine.AudioModule.dll",
    "UnityEngine.InputLegacyModule.dll",
    "UnityEngine.IMGUIModule.dll",
    "UnityEngine.ParticleSystemModule.dll",
    "UnityEngine.TextRenderingModule.dll"
)

foreach ($assembly in $requiredGameAssemblies) {
    $path = Join-Path $resolvedGameManagedDirectory $assembly
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Missing game reference: $path"
    }
}

foreach ($assembly in @("BepInEx.dll", "0Harmony.dll")) {
    $path = Join-Path $resolvedBepInExCoreDirectory $assembly
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Missing BepInEx reference: $path"
    }
}

$thornClientAssembly = Join-Path $resolvedThornCoreDirectory "ThornClient.dll"
if (-not (Test-Path -LiteralPath $thornClientAssembly -PathType Leaf)) {
    throw "Missing Thorn Core reference: $thornClientAssembly"
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw "The .NET SDK is not installed or dotnet is not on PATH. Install the .NET 10 SDK."
}

Write-Host "Game Managed: $resolvedGameManagedDirectory"
Write-Host "BepInEx core:  $resolvedBepInExCoreDirectory"
Write-Host "Thorn Core:    $resolvedThornCoreDirectory"
Write-Host "Project:       $project"

& dotnet build $project -c Release `
    "-p:GameManagedDirectory=$resolvedGameManagedDirectory" `
    "-p:BepInExCoreDirectory=$resolvedBepInExCoreDirectory" `
    "-p:ThornCoreDirectory=$resolvedThornCoreDirectory"

if ($LASTEXITCODE -ne 0) {
    throw "Sandevistan build failed with exit code $LASTEXITCODE."
}

$output = Join-Path $PSScriptRoot "source/bin/Release/netstandard2.1"
Write-Host "Build succeeded. Output: $output"
Write-Host "Copy Sandevistan.dll and the four WAV files from assets/ into BepInEx/plugins/Sandevistan/."
Write-Host "This build requires Thorn Core at runtime; keep ThornClient.dll installed in its own Thorn_Core folder."
