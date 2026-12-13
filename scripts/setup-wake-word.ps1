param(
    [string]$Destination = (Join-Path $env:LOCALAPPDATA "Fenrir\models"),
    [string]$Model = "vosk-model-small-ru-0.22"
)

$ErrorActionPreference = "Stop"

$target = Join-Path $Destination $Model

if (Test-Path (Join-Path $target "am")) {
    Write-Host "Vosk model already installed: $target"
    return
}

$archive = Join-Path $env:TEMP "$Model.zip"
$url = "https://alphacephei.com/vosk/models/$Model.zip"

Write-Host "Downloading $Model ..."
Invoke-WebRequest -Uri $url -OutFile $archive -UseBasicParsing

New-Item -ItemType Directory -Force -Path $Destination | Out-Null

Write-Host "Extracting to $Destination ..."
Expand-Archive -Path $archive -DestinationPath $Destination -Force
Remove-Item $archive -Force

Write-Host "Installed: $target"
