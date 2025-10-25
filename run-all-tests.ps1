# Complete Test Suite for Push Notification Server
# Usage: .\run-all-tests.ps1

Write-Host ""
Write-Host "Push Notification Server - Complete Test Suite" -ForegroundColor Cyan
Write-Host "================================================" -ForegroundColor Cyan
Write-Host ""

$ErrorActionPreference = "Continue"
$testsPassed = 0
$testsFailed = 0

# Test 1: Unit Tests
Write-Host "[1/5] Running Unit Tests..." -ForegroundColor Yellow
Write-Host "----------------------------------------------" -ForegroundColor DarkGray

dotnet test --logger "console;verbosity=minimal" --nologo
if ($LASTEXITCODE -eq 0) {
    Write-Host "PASSED: Unit tests" -ForegroundColor Green
    Write-Host ""
    $testsPassed++
} else {
    Write-Host "FAILED: Unit tests" -ForegroundColor Red
    Write-Host ""
    $testsFailed++
}

# Test 2: Build Check
Write-Host "[2/5] Building Project..." -ForegroundColor Yellow
Write-Host "----------------------------------------------" -ForegroundColor DarkGray

dotnet build --nologo --verbosity quiet
if ($LASTEXITCODE -eq 0) {
    Write-Host "PASSED: Build" -ForegroundColor Green
    Write-Host ""
    $testsPassed++
} else {
    Write-Host "FAILED: Build" -ForegroundColor Red
    Write-Host ""
    $testsFailed++
    exit 1
}

# Test 3: Start Server
Write-Host "[3/5] Starting Server..." -ForegroundColor Yellow
Write-Host "----------------------------------------------" -ForegroundColor DarkGray

$serverJob = Start-Job -ScriptBlock {
    Set-Location $using:PWD
    dotnet run --project src/Server.App --no-build 2>&1 | Out-Null
}

Write-Host "Waiting for server to start..." -ForegroundColor Gray
Start-Sleep -Seconds 5

# Check if server is running
$serverRunning = $false
for ($i = 0; $i -lt 10; $i++) {
    try {
        $response = Invoke-WebRequest -Uri "http://localhost:5197/" -TimeoutSec 2 -ErrorAction SilentlyContinue
        if ($response.StatusCode -eq 200) {
            $serverRunning = $true
            break
        }
    }
    catch {
        Start-Sleep -Seconds 1
    }
}

if ($serverRunning) {
    Write-Host "PASSED: Server started successfully" -ForegroundColor Green
    Write-Host ""
    $testsPassed++
} else {
    Write-Host "FAILED: Server failed to start" -ForegroundColor Red
    Write-Host ""
    $testsFailed++
    Stop-Job $serverJob -ErrorAction SilentlyContinue
    Remove-Job $serverJob -ErrorAction SilentlyContinue
    exit 1
}

# Test 4: HTTP Endpoints
Write-Host "[4/5] Testing HTTP Endpoints..." -ForegroundColor Yellow
Write-Host "----------------------------------------------" -ForegroundColor DarkGray

$httpTestsPassed = 0
$httpTestsFailed = 0

# Test Root Endpoint
try {
    $response = Invoke-WebRequest -Uri "http://localhost:5197/" -TimeoutSec 5
    if ($response.StatusCode -eq 200) {
        Write-Host "  PASSED: Root endpoint (/)" -ForegroundColor Green
        $httpTestsPassed++
    }
}
catch {
    Write-Host "  FAILED: Root endpoint (/) - $($_.Exception.Message)" -ForegroundColor Red
    $httpTestsFailed++
}

# Test Publish Endpoint
try {
    $body = @{
        topic = "test.integration"
        data = @{
            test = $true
            timestamp = (Get-Date).ToString("o")
        }
    } | ConvertTo-Json

    $response = Invoke-WebRequest -Uri "http://localhost:5197/Publisher/publish" `
        -Method POST `
        -ContentType "application/json" `
        -Body $body `
        -TimeoutSec 5

    if ($response.StatusCode -eq 200) {
        $result = $response.Content | ConvertFrom-Json
        Write-Host "  PASSED: Publish endpoint (subscribers: $($result.subscribers))" -ForegroundColor Green
        $httpTestsPassed++
    }
}
catch {
    Write-Host "  FAILED: Publish endpoint - $($_.Exception.Message)" -ForegroundColor Red
    $httpTestsFailed++
}

# Test Metrics Endpoint
try {
    $response = Invoke-WebRequest -Uri "http://localhost:5197/Metrics/metrics.json" -TimeoutSec 5
    if ($response.StatusCode -eq 200) {
        $metrics = $response.Content | ConvertFrom-Json
        Write-Host "  PASSED: Metrics endpoint" -ForegroundColor Green
        Write-Host "     Connections: $($metrics.connections) | Publishes: $($metrics.publishes)" -ForegroundColor Gray
        $httpTestsPassed++
    }
}
catch {
    Write-Host "  FAILED: Metrics endpoint - $($_.Exception.Message)" -ForegroundColor Red
    $httpTestsFailed++
}

# Test Demo Page
try {
    $response = Invoke-WebRequest -Uri "http://localhost:5197/demo.html" -TimeoutSec 5
    if ($response.StatusCode -eq 200 -and $response.Content -like "*Push Notification*") {
        Write-Host "  PASSED: Demo page accessible" -ForegroundColor Green
        $httpTestsPassed++
    }
}
catch {
    Write-Host "  FAILED: Demo page - $($_.Exception.Message)" -ForegroundColor Red
    $httpTestsFailed++
}

if ($httpTestsFailed -eq 0) {
    Write-Host ""
    Write-Host "PASSED: All HTTP endpoint tests ($httpTestsPassed/4)" -ForegroundColor Green
    Write-Host ""
    $testsPassed++
} else {
    Write-Host ""
    Write-Host "FAILED: Some HTTP endpoint tests ($httpTestsPassed/$($httpTestsPassed + $httpTestsFailed))" -ForegroundColor Red
    Write-Host ""
    $testsFailed++
}

# Test 5: WebSocket Connection
Write-Host "[5/5] Testing WebSocket Connection..." -ForegroundColor Yellow
Write-Host "----------------------------------------------" -ForegroundColor DarkGray

try {
    $ws = New-Object System.Net.WebSockets.ClientWebSocket
    $uri = [Uri]"ws://localhost:5197/ws"
    $cts = New-Object System.Threading.CancellationTokenSource
    
    # Connect
    $connectTask = $ws.ConnectAsync($uri, $cts.Token)
    if ($connectTask.Wait(5000)) {
        Write-Host "  PASSED: WebSocket connection established" -ForegroundColor Green
        
        # Send hello
        $hello = '{"type":"hello","clientId":"test-client"}'
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($hello)
        $sendTask = $ws.SendAsync([ArraySegment[byte]]$bytes, [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token)
        
        if ($sendTask.Wait(2000)) {
            Write-Host "  PASSED: Message sent successfully" -ForegroundColor Green
            $testsPassed++
        } else {
            Write-Host "  FAILED: Failed to send message" -ForegroundColor Red
            $testsFailed++
        }
        
        # Close
        $ws.CloseAsync([System.Net.WebSockets.WebSocketCloseStatus]::NormalClosure, "Test", $cts.Token).Wait(2000) | Out-Null
    } else {
        Write-Host "  FAILED: WebSocket connection timeout" -ForegroundColor Red
        $testsFailed++
    }
    
    $ws.Dispose()
    $cts.Dispose()
}
catch {
    Write-Host "  FAILED: WebSocket test - $($_.Exception.Message)" -ForegroundColor Red
    $testsFailed++
}

Write-Host ""

# Cleanup
Write-Host "Cleaning up..." -ForegroundColor Yellow
Stop-Job $serverJob -ErrorAction SilentlyContinue
Remove-Job $serverJob -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1

# Summary
Write-Host ""
Write-Host "================================================" -ForegroundColor Cyan
Write-Host "                 Test Summary                   " -ForegroundColor Cyan
Write-Host "================================================" -ForegroundColor Cyan
Write-Host ""

Write-Host "  Tests Passed: $testsPassed" -ForegroundColor Green
Write-Host "  Tests Failed: $testsFailed" -ForegroundColor $(if ($testsFailed -eq 0) { "Green" } else { "Red" })
Write-Host "  Success Rate: $([math]::Round(($testsPassed / ($testsPassed + $testsFailed)) * 100, 1))%" -ForegroundColor Cyan
Write-Host ""

if ($testsFailed -eq 0) {
    Write-Host "SUCCESS: All tests passed! Server is ready for production." -ForegroundColor Green
    Write-Host ""
    exit 0
} else {
    Write-Host "FAILURE: Some tests failed. Please review the errors above." -ForegroundColor Yellow
    Write-Host ""
    exit 1
}

