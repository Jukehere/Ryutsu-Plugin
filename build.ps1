# Builds the Ryutsu dev plugin against the local Dalamud install.
$ErrorActionPreference = 'Stop'

if (-not $env:DALAMUD_HOME) {
    $dev = Join-Path $env:APPDATA 'XIVLauncher\addon\Hooks\dev'
    if (-not (Test-Path (Join-Path $dev 'Dalamud.dll'))) {
        throw "Dalamud dev assemblies not found at $dev"
    }
    $env:DALAMUD_HOME = $dev
}

dotnet build "$PSScriptRoot\RyutsuPlugin.csproj" -c Release --nologo
