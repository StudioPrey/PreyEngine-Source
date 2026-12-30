# Builds a folder layout that works anywhere:
#   <Output>/PreyEditor/PreyEditor.exe
#   <Output>/PreyEditor/Core/MyEngine.{Core,Runtime,UI.MonoGame}   (needed to build games)
#   <Output>/Launcher/
param([string]$Output = "dist")
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$editor = Join-Path $Output "PreyEditor"

dotnet publish (Join-Path $root "MyEngine.Editor/MyEngine.Editor.csproj") -c Release -o $editor
if ($LASTEXITCODE -ne 0) { throw "Editor publish failed" }

dotnet publish (Join-Path $root "MyEngine.Launcher/MyEngine.Launcher.csproj") -c Release -o (Join-Path $Output "Launcher")
if ($LASTEXITCODE -ne 0) { throw "Launcher publish failed" }

foreach ($project in "MyEngine.Core", "MyEngine.Runtime", "MyEngine.UI.MonoGame") {
    robocopy (Join-Path $root $project) (Join-Path $editor "Core/$project") /E /XD bin obj | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Copying $project failed" }
}

Write-Host "Done: $Output"
exit 0
