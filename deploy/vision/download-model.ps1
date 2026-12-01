[CmdletBinding()]
param(
    [string]$Destination
)

$ErrorActionPreference = 'Stop'

# Source: inference4j/yolov8n mirror of Ultralytics YOLOv8n (COCO, 80 classes), AGPL-3.0.
$ModelUrl = 'https://huggingface.co/inference4j/yolov8n/resolve/main/model.onnx'
$ExpectedSha256 = '65158DAD735BE799C2466FA15E260C09558080BD530B42A8D0C3D1B419AFD8B5'
$ExpectedSize = 12834838

if (-not $Destination) {
    $Destination = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) 'models\yolov8n.onnx'
}

$destinationDir = Split-Path -Parent $Destination
New-Item -ItemType Directory -Force -Path $destinationDir | Out-Null

if (Test-Path $Destination) {
    $hash = (Get-FileHash -Algorithm SHA256 -Path $Destination).Hash
    if ($hash -eq $ExpectedSha256) {
        Write-Host "Model already present and verified: $Destination"
        return
    }
    Remove-Item -Force $Destination
}

$tempFile = "$Destination.partial"
Invoke-WebRequest -Uri $ModelUrl -OutFile $tempFile -UseBasicParsing

$size = (Get-Item $tempFile).Length
$hash = (Get-FileHash -Algorithm SHA256 -Path $tempFile).Hash
if ($size -ne $ExpectedSize -or $hash -ne $ExpectedSha256) {
    Remove-Item -Force $tempFile
    throw "Model integrity check failed (size=$size, sha256=$hash)."
}

Move-Item -Force $tempFile $Destination
Write-Host "Model downloaded and verified: $Destination"
