# Debug Connection Test - Shows exactly what's failing
# Usage: .\test-connections-debug.ps1 -NumClients 5

param(
    [int]$NumClients = 5
)

Write-Host ""
Write-Host "Debug WebSocket Connection Test" -ForegroundColor Cyan
Write-Host "================================" -ForegroundColor Cyan
Write-Host "Testing $NumClients connections with detailed output" -ForegroundColor Yellow
Write-Host ""

$successful = 0
$failed = 0
$errors = @{}

for ($i = 0; $i -lt $NumClients; $i++) {
    Write-Host "[$($i + 1)/$NumClients] " -NoNewline -ForegroundColor Gray
    
    $ws = $null
    $cts = $null
    
    try {
        $ws = New-Object System.Net.WebSockets.ClientWebSocket
        $uri = [Uri]"ws://localhost:5197/ws"
        $cts = New-Object System.Threading.CancellationTokenSource
        
        # Try to connect
        Write-Host "Connecting..." -NoNewline -ForegroundColor Yellow
        $connectTask = $ws.ConnectAsync($uri, $cts.Token)
        
        if ($connectTask.Wait(5000)) {
            Write-Host " OK" -NoNewline -ForegroundColor Green
            
            # Send hello
            Write-Host " | Sending..." -NoNewline -ForegroundColor Yellow
            $hello = "{`"type`":`"hello`",`"clientId`":`"debug-$i`"}"
            $bytes = [System.Text.Encoding]::UTF8.GetBytes($hello)
            $sendTask = $ws.SendAsync([ArraySegment[byte]]$bytes, [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token)
            
            if ($sendTask.Wait(2000)) {
                Write-Host " OK" -NoNewline -ForegroundColor Green
                
                # Close
                Write-Host " | Closing..." -NoNewline -ForegroundColor Yellow
                $closeTask = $ws.CloseAsync([System.Net.WebSockets.WebSocketCloseStatus]::NormalClosure, "Test", $cts.Token)
                $closeTask.Wait(2000) | Out-Null
                Write-Host " OK" -ForegroundColor Green
                
                $successful++
            } else {
                Write-Host " TIMEOUT" -ForegroundColor Red
                $failed++
                $errorKey = "Send Timeout"
                if (-not $errors.ContainsKey($errorKey)) { $errors[$errorKey] = 0 }
                $errors[$errorKey] = $errors[$errorKey] + 1
            }
        } else {
            Write-Host " TIMEOUT" -ForegroundColor Red
            $failed++
            $errorKey = "Connection Timeout"
            if (-not $errors.ContainsKey($errorKey)) { $errors[$errorKey] = 0 }
            $errors[$errorKey] = $errors[$errorKey] + 1
            
            if ($connectTask.Exception) {
                $innerMsg = $connectTask.Exception.InnerException.Message
                Write-Host "    Error: $innerMsg" -ForegroundColor DarkRed
                if (-not $errors.ContainsKey($innerMsg)) { $errors[$innerMsg] = 0 }
                $errors[$innerMsg] = $errors[$innerMsg] + 1
            }
        }
    }
    catch {
        Write-Host " EXCEPTION" -ForegroundColor Red
        $errorMsg = $_.Exception.Message
        Write-Host "    Error: $errorMsg" -ForegroundColor DarkRed
        $failed++
        if (-not $errors.ContainsKey($errorMsg)) { $errors[$errorMsg] = 0 }
        $errors[$errorMsg] = $errors[$errorMsg] + 1
    }
    finally {
        if ($ws) { 
            try { $ws.Dispose() } catch { }
        }
        if ($cts) { 
            try { $cts.Dispose() } catch { }
        }
    }
    
    # Delay between connections
    Start-Sleep -Milliseconds 100
}

Write-Host ""
Write-Host "================================" -ForegroundColor Cyan
Write-Host "         Results                " -ForegroundColor Cyan
Write-Host "================================" -ForegroundColor Cyan
Write-Host ""
Write-Host "  Successful:   $successful" -ForegroundColor Green
Write-Host "  Failed:       $failed" -ForegroundColor Red
Write-Host "  Success Rate: $([math]::Round(($successful / $NumClients) * 100, 1))%" -ForegroundColor Cyan
Write-Host ""

if ($errors.Count -gt 0) {
    Write-Host "Error Summary:" -ForegroundColor Yellow
    $errors.GetEnumerator() | Sort-Object Value -Descending | ForEach-Object {
        Write-Host "  $($_.Value)x - $($_.Key)" -ForegroundColor Red
    }
    Write-Host ""
}

if ($successful -eq $NumClients) {
    Write-Host "SUCCESS: All connections worked!" -ForegroundColor Green
} else {
    Write-Host "FAILURE: $failed connections failed" -ForegroundColor Red
}
Write-Host ""

