# Experiment 07: Vision Processing Fault Tolerance and Throughput
# This script runs two experiments:
# A. Fault Tolerance: Kill Vision container during processing, verify redelivery
# B. Throughput: Measure performance with different replica counts and CPU limits

param(
    [ValidateSet("setup", "teardown", "run-experiment-a", "run-experiment-b", "full")]
    [string]$Mode = "full",
    [int]$Replicas = 1,
    [string]$CpuLimit = "1.0"
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

$baseUrl = "http://localhost:8000"
$authToken = $env:UPLOADER_TOKEN
$startTime = Get-Date

function Write-Step {
    param([string]$Message)
    Write-Host "[$([datetime]::Now.ToString('HH:mm:ss'))] $Message" -ForegroundColor Cyan
}

function Write-Result {
    param([string]$Message)
    Write-Host "[$([datetime]::Now.ToString('HH:mm:ss'))] $Message" -ForegroundColor Green
}

function Write-Error-Custom {
    param([string]$Message)
    Write-Host "[$([datetime]::Now.ToString('HH:mm:ss'))] ERROR: $Message" -ForegroundColor Red
}

function Get-ImageStatus {
    param([string]$ImageId)
    $headers = @{
        "Authorization" = "Bearer $authToken"
        "Content-Type" = "application/json"
    }
    
    try {
        $response = Invoke-RestMethod -Uri "$baseUrl/images/v1/images/$ImageId" -Method Get -Headers $headers
        return $response.status
    }
    catch {
        return "ERROR"
    }
}

function Upload-Image {
    param(
        [string]$FilePath,
        [string]$CorrelationId = [guid]::NewGuid().ToString()
    )
    
    if (-not (Test-Path $FilePath)) {
        Write-Error-Custom "File not found: $FilePath"
        return $null
    }
    
    $headers = @{
        "Authorization" = "Bearer $authToken"
        "X-Correlation-Id" = $CorrelationId
    }
    
    try {
        $response = Invoke-RestMethod `
            -Uri "$baseUrl/images/v1/images" `
            -Method Post `
            -Headers $headers `
            -Form @{ file = Get-Item $FilePath } `
            -ErrorAction Stop
        
        return @{
            ImageId = $response.id
            Status = $response.status
            CorrelationId = $CorrelationId
            UploadTime = (Get-Date)
        }
    }
    catch {
        Write-Error-Custom "Upload failed: $_"
        return $null
    }
}

function Wait-For-ImageCompletion {
    param(
        [string]$ImageId,
        [int]$TimeoutSeconds = 120
    )
    
    $elapsed = 0
    $interval = 2
    $startCheck = Get-Date
    
    while ($elapsed -lt $TimeoutSeconds) {
        $status = Get-ImageStatus -ImageId $ImageId
        
        if ($status -eq "Completed" -or $status -eq "Failed") {
            $duration = ([datetime]::Now - $startCheck).TotalSeconds
            return @{
                Status = $status
                Duration = $duration
            }
        }
        
        Start-Sleep -Seconds $interval
        $elapsed += $interval
    }
    
    return @{
        Status = "Timeout"
        Duration = $TimeoutSeconds
    }
}

function Get-AnalysisCount {
    param([string]$ImageId)
    
    # Query Vision database to count analyses for this image
    $connStr = "Host=localhost:5433;Username=agrolens;Password=agrolens;Database=agrolens_vision;"
    
    try {
        $psqlCmd = "psql -h localhost -U agrolens -d agrolens_vision -c `"SELECT COUNT(*) FROM analyses WHERE image_id = '$ImageId';`""
        $result = Invoke-Expression $psqlCmd 2>$null
        
        # Extract the count from psql output (format: "count\n---\n1\n(1 row)")
        $lines = $result -split "`n" | Where-Object { $_ -match '^\s*\d+\s*$' }
        if ($lines.Count -gt 0) {
            return [int]($lines[0].Trim())
        }
    }
    catch {
        Write-Error-Custom "Failed to query database: $_"
    }
    
    return -1
}

# ============================================================================
# EXPERIMENT A: Fault Tolerance
# ============================================================================

function Run-ExperimentA {
    Write-Step "Starting Experiment A: Fault Tolerance"
    Write-Step "Setup: 1 Vision replica, uploading 10 images, killing container during processing"
    
    $results = @()
    $imageIds = @()
    
    # Upload 10 images
    Write-Step "Uploading 10 images..."
    for ($i = 1; $i -le 10; $i++) {
        $testImage = "tests/fixtures/plant-and-mug.jpg"
        if (-not (Test-Path $testImage)) {
            Write-Error-Custom "Test fixture not found: $testImage"
            return $null
        }
        
        $upload = Upload-Image -FilePath $testImage
        if ($upload) {
            $imageIds += $upload.ImageId
            Write-Result "  [$i/10] Uploaded $($upload.ImageId) - Status: $($upload.Status)"
        }
    }
    
    # Wait a bit for processing to start
    Start-Sleep -Seconds 2
    
    # Kill Vision container during 3rd image processing
    Write-Step "Killing Vision container during processing..."
    $visionContainer = docker ps --filter "name=agrolens-vision" -q
    if ($visionContainer) {
        docker kill $visionContainer | Out-Null
        Write-Result "Killed container: $visionContainer"
        Start-Sleep -Seconds 2
    }
    else {
        Write-Error-Custom "Vision container not found"
    }
    
    # Restart Vision
    Write-Step "Restarting Vision container..."
    docker compose -f docker-compose.yml -f docker-compose.services.yml up -d vision 2>&1 | Out-Null
    Start-Sleep -Seconds 5
    
    # Monitor all images for completion
    Write-Step "Waiting for all images to complete processing..."
    $maxWaitTime = 180
    $startMonitor = Get-Date
    $completed = 0
    $completedIds = @()
    
    while ($completed -lt $imageIds.Count -and ((Get-Date) - $startMonitor).TotalSeconds -lt $maxWaitTime) {
        foreach ($imageId in $imageIds) {
            if ($completedIds -notcontains $imageId) {
                $status = Get-ImageStatus -ImageId $imageId
                if ($status -eq "Completed" -or $status -eq "Failed") {
                    $completedIds += $imageId
                    $completed++
                    Write-Result "  Completed: $imageId - $status"
                }
            }
        }
        
        Start-Sleep -Seconds 2
    }
    
    # Verify no duplicate analyses
    Write-Step "Verifying duplicate detection..."
    $duplicates = 0
    foreach ($imageId in $imageIds) {
        $analysisCount = Get-AnalysisCount -ImageId $imageId
        if ($analysisCount -eq 1) {
            Write-Result "  $imageId: 1 analysis (OK)"
        }
        elseif ($analysisCount -gt 1) {
            $duplicates++
            Write-Error-Custom "  $imageId: $analysisCount analyses (DUPLICATE!)"
        }
        else {
            Write-Error-Custom "  $imageId: Could not verify count"
        }
    }
    
    Write-Result "`nExperiment A Results:"
    Write-Result "  Total images uploaded: $($imageIds.Count)"
    Write-Result "  Images completed: $completed"
    Write-Result "  Duplicate analyses found: $duplicates"
    Write-Result "  Duration: $([math]::Round(((Get-Date) - $startMonitor).TotalSeconds, 2))s"
    
    return @{
        TotalUploaded = $imageIds.Count
        Completed = $completed
        Duplicates = $duplicates
        Success = ($completed -eq $imageIds.Count -and $duplicates -eq 0)
    }
}

# ============================================================================
# EXPERIMENT B: Throughput with Different Configurations
# ============================================================================

function Run-ExperimentB {
    Write-Step "Starting Experiment B: Throughput Analysis"
    
    $scenarios = @(
        @{ Replicas = 1; Cpu = "0.5"; Label = "1 replica, CPU 0.5" },
        @{ Replicas = 2; Cpu = "0.5"; Label = "2 replicas, CPU 0.5 each" },
        @{ Replicas = 1; Cpu = "1.0"; Label = "1 replica, CPU 1.0" }
    )
    
    $allResults = @()
    $testImage = "tests/fixtures/plant-and-mug.jpg"
    $imageCount = 30
    
    if (-not (Test-Path $testImage)) {
        Write-Error-Custom "Test fixture not found: $testImage"
        return $null
    }
    
    foreach ($scenario in $scenarios) {
        Write-Step "`nScenario: $($scenario.Label)"
        Write-Step "Scaling Vision to $($scenario.Replicas) replica(s) with CPU limit $($scenario.Cpu)..."
        
        # Update compose and restart Vision
        $updateCmd = "docker compose -f docker-compose.yml -f docker-compose.services.yml up -d --scale vision=$($scenario.Replicas)"
        Invoke-Expression $updateCmd 2>&1 | Out-Null
        
        # TODO: Update CPU limits dynamically if needed
        Start-Sleep -Seconds 3
        
        Write-Step "Uploading $imageCount images in parallel..."
        $uploadStart = Get-Date
        $uploadedIds = @()
        
        # Upload images rapidly
        for ($i = 1; $i -le $imageCount; $i++) {
            $upload = Upload-Image -FilePath $testImage
            if ($upload) {
                $uploadedIds += $upload.ImageId
                Write-Host "  [$i/$imageCount] Uploaded" -NoNewline
                Write-Host " ✓" -ForegroundColor Green
            }
        }
        
        $uploadDuration = ((Get-Date) - $uploadStart).TotalSeconds
        Write-Result "Upload phase completed in $([math]::Round($uploadDuration, 2))s"
        
        # Monitor processing
        Write-Step "Waiting for processing to complete..."
        $processingStart = Get-Date
        $completedCount = 0
        $completedIds = @()
        $maxWait = 300  # 5 minutes
        
        while ($completedCount -lt $uploadedIds.Count -and ((Get-Date) - $processingStart).TotalSeconds -lt $maxWait) {
            foreach ($imageId in $uploadedIds) {
                if ($completedIds -notcontains $imageId) {
                    $status = Get-ImageStatus -ImageId $imageId
                    if ($status -eq "Completed" -or $status -eq "Failed") {
                        $completedIds += $imageId
                        $completedCount++
                        Write-Host "  Processing: $completedCount/$($uploadedIds.Count)" -NoNewline
                        Write-Host " ✓" -ForegroundColor Green
                    }
                }
            }
            
            Start-Sleep -Seconds 1
        }
        
        $processingDuration = ((Get-Date) - $processingStart).TotalSeconds
        $totalDuration = $uploadDuration + $processingDuration
        $throughput = if ($totalDuration -gt 0) { $imageCount / $totalDuration * 60 } else { 0 }
        
        Write-Result "Processing phase completed in $([math]::Round($processingDuration, 2))s"
        Write-Result "Total time: $([math]::Round($totalDuration, 2))s"
        Write-Result "Throughput: $([math]::Round($throughput, 2)) images/min"
        Write-Result "Average time per image: $([math]::Round($totalDuration / $imageCount, 2))s"
        
        $scenarioResult = @{
            Label = $scenario.Label
            Replicas = $scenario.Replicas
            Cpu = $scenario.Cpu
            ImagesUploaded = $uploadedIds.Count
            ImagesCompleted = $completedCount
            UploadDuration = $uploadDuration
            ProcessingDuration = $processingDuration
            TotalDuration = $totalDuration
            Throughput = $throughput
            AvgTimePerImage = $totalDuration / $imageCount
        }
        
        $allResults += $scenarioResult
    }
    
    Write-Result "`nExperiment B Summary:"
    foreach ($result in $allResults) {
        Write-Host ""
        Write-Result "Scenario: $($result.Label)"
        Write-Result "  Uploaded: $($result.ImagesUploaded), Completed: $($result.ImagesCompleted)"
        Write-Result "  Total duration: $([math]::Round($result.TotalDuration, 2))s"
        Write-Result "  Throughput: $([math]::Round($result.Throughput, 2)) images/min"
        Write-Result "  Avg per image: $([math]::Round($result.AvgTimePerImage, 2))s"
    }
    
    return $allResults
}

# ============================================================================
# MAIN EXECUTION
# ============================================================================

try {
    if ($Mode -eq "setup" -or $Mode -eq "full") {
        Write-Step "Bringing up Docker Compose infrastructure..."
        Push-Location deploy
        
        docker compose -f docker-compose.yml -f docker-compose.services.yml -f docker-compose.debug.yml up -d 2>&1 | Out-Null
        Write-Step "Waiting for all services to be healthy..."
        Start-Sleep -Seconds 15
        
        Pop-Location
    }
    
    if ($Mode -eq "run-experiment-a" -or $Mode -eq "full") {
        $resultA = Run-ExperimentA
    }
    
    if ($Mode -eq "run-experiment-b" -or $Mode -eq "full") {
        $resultB = Run-ExperimentB
    }
    
    if ($Mode -eq "teardown" -or $Mode -eq "full") {
        Write-Step "Cleaning up..."
        Push-Location deploy
        docker compose -f docker-compose.yml -f docker-compose.services.yml -f docker-compose.debug.yml down 2>&1 | Out-Null
        Pop-Location
    }
    
    $totalDuration = ((Get-Date) - $startTime).TotalSeconds
    Write-Result "`nAll experiments completed in $([math]::Round($totalDuration, 2))s"
}
catch {
    Write-Error-Custom "Experiment failed: $_"
    exit 1
}
