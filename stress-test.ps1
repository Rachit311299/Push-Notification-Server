# Fixed Quick Connection Test
# Usage: .\quick-test-fixed.ps1 -NumClients 500

param(
    [int]$NumClients = 100,
    [int]$DelayMs = 50  # Delay between connections in milliseconds
)

Write-Host ""
Write-Host "Quick WebSocket Connection Test" -ForegroundColor Cyan
Write-Host "================================" -ForegroundColor Cyan
Write-Host "Testing $NumClients connections" -ForegroundColor Yellow
Write-Host "Delay: ${DelayMs}ms between connections" -ForegroundColor Yellow
Write-Host ""

$successful = 0
$failed = 0
$startTime = Get-Date

Write-Host "Connecting..." -ForegroundColor Yellow

for ($i = 0; $i -lt $NumClients; $i++) {
    $ws = $null
    $cts = $null
    
    try {
        $ws = New-Object System.Net.WebSockets.ClientWebSocket
        $uri = [Uri]"ws://localhost:5197/ws"
        $cts = New-Object System.Threading.CancellationTokenSource
        
        # Try to connect
        $connectTask = $ws.ConnectAsync($uri, $cts.Token)
        if ($connectTask.Wait(5000)) {
            # Send hello
            $hello = "{`"type`":`"hello`",`"clientId`":`"quick-test-$i`"}"
            $bytes = [System.Text.Encoding]::UTF8.GetBytes($hello)
            $sendTask = $ws.SendAsync([ArraySegment[byte]]$bytes, [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token)
            
            if ($sendTask.Wait(2000)) {
                $successful++
                Write-Host "." -NoNewline -ForegroundColor Green
            } else {
                $failed++
                Write-Host "x" -NoNewline -ForegroundColor Red
            }
            
            # Close immediately
            $closeTask = $ws.CloseAsync([System.Net.WebSockets.WebSocketCloseStatus]::NormalClosure, "Test", $cts.Token)
            $closeTask.Wait(2000) | Out-Null
        } else {
            $failed++
            Write-Host "x" -NoNewline -ForegroundColor Red
        }
    }
    catch {
        $failed++
        Write-Host "x" -NoNewline -ForegroundColor Red
    }
    finally {
        if ($ws) { 
            try { $ws.Dispose() } catch { }
        }
        if ($cts) { 
            try { $cts.Dispose() } catch { }
        }
    }
    
    # Progress indicator
    if (($i + 1) % 50 -eq 0) {
        Write-Host " $($i + 1)/$NumClients" -ForegroundColor Gray
    }
    
    # Delay between connections
    Start-Sleep -Milliseconds $DelayMs
}

$elapsed = ((Get-Date) - $startTime).TotalSeconds

Write-Host ""
Write-Host ""
Write-Host "================================" -ForegroundColor Cyan
Write-Host "         Results                " -ForegroundColor Cyan
Write-Host "================================" -ForegroundColor Cyan
Write-Host ""
Write-Host "  Total:        $NumClients" -ForegroundColor White
Write-Host "  Successful:   $successful" -ForegroundColor Green
Write-Host "  Failed:       $failed" -ForegroundColor $(if ($failed -eq 0) { "Green" } else { "Red" })
Write-Host "  Success Rate: $([math]::Round(($successful / $NumClients) * 100, 1))%" -ForegroundColor Cyan
Write-Host "  Duration:     $([math]::Round($elapsed, 2)) seconds" -ForegroundColor White
Write-Host "  Rate:         $([math]::Round($NumClients / $elapsed, 1)) connections/sec" -ForegroundColor Cyan
Write-Host ""

if ($failed -eq 0) {
    Write-Host "SUCCESS: All connections established!" -ForegroundColor Green
} elseif ($successful / $NumClients -ge 0.95) {
    Write-Host "PARTIAL SUCCESS: $([math]::Round(($successful / $NumClients) * 100, 1))% succeeded" -ForegroundColor Yellow
} else {
    Write-Host "FAILURE: Only $successful/$NumClients succeeded" -ForegroundColor Red
}
Write-Host ""

