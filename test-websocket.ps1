# WebSocket Test Script for Push Notification Server
# Usage: .\test-websocket.ps1

Write-Host "=== WebSocket Client Test ===" -ForegroundColor Cyan

$ws = New-Object System.Net.WebSockets.ClientWebSocket
$uri = [Uri]"ws://localhost:5197/ws"
$cts = New-Object System.Threading.CancellationTokenSource

try {
    # Connect
    Write-Host "`nConnecting to $uri..." -ForegroundColor Yellow
    $ws.ConnectAsync($uri, $cts.Token).Wait()
    Write-Host "✅ Connected! State: $($ws.State)" -ForegroundColor Green

    # Send Hello
    $hello = '{"type":"hello","clientId":"test-client-ps"}'
    $helloBytes = [System.Text.Encoding]::UTF8.GetBytes($hello)
    $ws.SendAsync([ArraySegment[byte]]$helloBytes, [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token).Wait()
    Write-Host "📤 Sent: $hello" -ForegroundColor Cyan

    # Send Subscribe
    $subscribe = '{"type":"subscribe","topics":["test.topic"]}'
    $subBytes = [System.Text.Encoding]::UTF8.GetBytes($subscribe)
    $ws.SendAsync([ArraySegment[byte]]$subBytes, [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token).Wait()
    Write-Host "📤 Sent: $subscribe" -ForegroundColor Cyan

    # Receive messages
    $buffer = New-Object byte[] 4096
    Write-Host ""
    Write-Host "📡 Listening for messages (Ctrl+C to stop)..." -ForegroundColor Yellow
    Write-Host ""
    
    $timeout = 30 # seconds
    $startTime = Get-Date
    
    while ($ws.State -eq [System.Net.WebSockets.WebSocketState]::Open) {
        try {
            $receiveTask = $ws.ReceiveAsync([ArraySegment[byte]]$buffer, $cts.Token)
            
            # Wait with timeout
            if ($receiveTask.Wait(1000)) {
                $result = $receiveTask.Result
                
                if ($result.MessageType -eq [System.Net.WebSockets.WebSocketMessageType]::Text) {
                    $message = [System.Text.Encoding]::UTF8.GetString($buffer, 0, $result.Count)
                    $json = $message | ConvertFrom-Json
                    
                    if ($json.type -eq "heartbeat") {
                        Write-Host "[$(Get-Date -Format 'HH:mm:ss')] 💓 Heartbeat received" -ForegroundColor Gray
                    } else {
                        Write-Host "[$(Get-Date -Format 'HH:mm:ss')] 📨 Received: $message" -ForegroundColor Green
                    }
                }
                elseif ($result.MessageType -eq [System.Net.WebSockets.WebSocketMessageType]::Close) {
                    Write-Host "`n⚠️  Server closed connection" -ForegroundColor Yellow
                    break
                }
            }
            
            # Check timeout
            if (((Get-Date) - $startTime).TotalSeconds -gt $timeout) {
                Write-Host "`n⏱️  Timeout reached ($timeout seconds)" -ForegroundColor Yellow
                break
            }
        }
        catch [System.OperationCanceledException] {
            break
        }
    }
}
catch {
    Write-Host "`n❌ Error: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host $_.Exception.StackTrace -ForegroundColor DarkRed
}
finally {
    if ($ws.State -eq [System.Net.WebSockets.WebSocketState]::Open) {
        Write-Host "`nClosing connection..." -ForegroundColor Yellow
        $ws.CloseAsync([System.Net.WebSockets.WebSocketCloseStatus]::NormalClosure, "Test complete", $cts.Token).Wait(2000) | Out-Null
    }
    $ws.Dispose()
    $cts.Dispose()
    Write-Host "✅ Disconnected" -ForegroundColor Green
    Write-Host ""
}

