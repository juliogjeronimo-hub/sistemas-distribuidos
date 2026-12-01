# Test script for Experiment 07: Vision Processing
# Simplified version for Windows/PowerShell

param(
    [ValidateSet("start", "test", "stop")]
    [string]$Action = "test"
)

$ErrorActionPreference = "Continue"
$baseUrl = "http://localhost:8000"
$testImage = "tests/fixtures/plant-and-mug.jpg"
$startTime = Get-Date

function Write-Step {
    param([string]$Message)
    Write-Host "$(Get-Date -Format 'HH:mm:ss') | $Message" -ForegroundColor Cyan
}

function Write-Result {
    param([string]$Message)
    Write-Host "$(Get-Date -Format 'HH:mm:ss') | $Message" -ForegroundColor Green
}

function Write-Error-Custom {
    param([string]$Message)
    Write-Host "$(Get-Date -Format 'HH:mm:ss') | ERROR: $Message" -ForegroundColor Red
}

if ($Action -eq "start") {
    Write-Step "Starting Docker Compose stack..."
    Push-Location deploy
    
    # Try using compose up
    $output = & docker compose -f docker-compose.yml -f docker-compose.services.yml -f docker-compose.debug.yml up -d 2>&1
    if ($LASTEXITCODE -eq 0) {
        Write-Result "Docker Compose stack started successfully"
    }
    else {
        Write-Error-Custom "Failed to start Docker Compose: $output"
    }
    
    Pop-Location
    Write-Step "Waiting 20 seconds for services to be ready..."
    Start-Sleep -Seconds 20
}
elseif ($Action -eq "stop") {
    Write-Step "Stopping Docker Compose stack..."
    Push-Location deploy
    
    $output = & docker compose -f docker-compose.yml -f docker-compose.services.yml -f docker-compose.debug.yml down 2>&1
    if ($LASTEXITCODE -eq 0) {
        Write-Result "Docker Compose stack stopped successfully"
    }
    else {
        Write-Error-Custom "Failed to stop Docker Compose: $output"
    }
    
    Pop-Location
}
elseif ($Action -eq "test") {
    Write-Step "Running basic sanity test..."
    
    if (-not (Test-Path $testImage)) {
        Write-Error-Custom "Test image not found: $testImage"
        exit 1
    }
    
    # Try to get auth token - for testing we'll use a dummy token
    $authToken = "test-token"
    
    Write-Step "Testing image upload with curl.exe..."
    
    # Upload a test image
    Write-Step "Uploading test image: $testImage"
    
    try {
        $response = & curl.exe -s -X POST `
            -H "Authorization: Bearer $authToken" `
            -H "X-Correlation-Id: $(New-Guid)" `
            -F "file=@$testImage" `
            "$baseUrl/images/v1/images" 2>&1
        
        if ($response) {
            Write-Result "Response received:"
            Write-Host $response | ConvertFrom-Json | ConvertTo-Json -Indent 2
            
            # Try to extract image ID
            $jsonResponse = $response | ConvertFrom-Json -ErrorAction SilentlyContinue
            if ($jsonResponse.id) {
                $imageId = $jsonResponse.id
                Write-Result "Image uploaded with ID: $imageId"
                
                # Check status
                Write-Step "Checking image status..."
                $statusResponse = & curl.exe -s -H "Authorization: Bearer $authToken" `
                    "$baseUrl/images/v1/images/$imageId" 2>&1
                
                Write-Host $statusResponse | ConvertFrom-Json | ConvertTo-Json -Indent 2
            }
        }
        else {
            Write-Error-Custom "No response from server"
        }
    }
    catch {
        Write-Error-Custom "Request failed: $_"
    }
    
    Write-Result "Test completed in $([math]::Round(((Get-Date) - $startTime).TotalSeconds, 2))s"
}
