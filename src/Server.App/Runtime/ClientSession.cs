using System.Net.WebSockets;
using System.Threading.Channels;
using System.Text.Json;
using Server.App.Models;

namespace Server.App.Runtime;

public class ClientSession : IDisposable
{
    private readonly Channel<Notification> _outbox;
    private readonly ChannelWriter<Notification> _writer;
    private readonly ChannelReader<Notification> _reader;
    private readonly CancellationTokenSource _cancellationTokenSource;
    private bool _disposed;

    public string ClientId { get; }
    public WebSocket Socket { get; }
    public DateTime LastSeenUtc { get; private set; }
    public CancellationToken CancellationToken => _cancellationTokenSource.Token;

    public ClientSession(string clientId, WebSocket socket, int outboxCapacity = 500)
    {
        ClientId = clientId;
        Socket = socket;
        LastSeenUtc = DateTime.UtcNow;
        _cancellationTokenSource = new CancellationTokenSource();

        var options = new BoundedChannelOptions(outboxCapacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        };

        _outbox = Channel.CreateBounded<Notification>(options);
        _writer = _outbox.Writer;
        _reader = _outbox.Reader;
    }

    public void Touch()
    {
        LastSeenUtc = DateTime.UtcNow;
    }

    public bool TryEnqueue(Notification notification)
    {
        return _writer.TryWrite(notification);
    }

    public async Task SendLoopAsync()
    {
        try
        {
            await foreach (var notification in _reader.ReadAllAsync(_cancellationTokenSource.Token))
            {
                var message = new ServerNotification(
                    Type: "notification",
                    Topic: notification.Topic,
                    Ts: notification.Timestamp,
                    Data: notification.Data
                );

                var json = JsonSerializer.Serialize(message);
                var buffer = System.Text.Encoding.UTF8.GetBytes(json);
                
                await Socket.SendAsync(
                    new ArraySegment<byte>(buffer),
                    WebSocketMessageType.Text,
                    endOfMessage: true,
                    _cancellationTokenSource.Token
                );

                Touch();
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when cancellation is requested
        }
        catch (WebSocketException)
        {
            // Client disconnected
        }
        finally
        {
            _writer.Complete();
        }
    }

    public async Task SendHeartbeatAsync()
    {
        try
        {
            var heartbeat = new HeartbeatMsg("heartbeat");
            var json = JsonSerializer.Serialize(heartbeat);
            var buffer = System.Text.Encoding.UTF8.GetBytes(json);
            
            await Socket.SendAsync(
                new ArraySegment<byte>(buffer),
                WebSocketMessageType.Text,
                endOfMessage: true,
                _cancellationTokenSource.Token
            );

            Touch();
        }
        catch (OperationCanceledException)
        {
            // Expected when cancellation is requested
        }
        catch (WebSocketException)
        {
            // Client disconnected
        }
    }

    public void Cancel()
    {
        _cancellationTokenSource.Cancel();
    }

    public void Dispose()
    {
        if (_disposed) return;
        
        _cancellationTokenSource.Cancel();
        _writer.Complete();
        
        // Close WebSocket if still open
        if (Socket.State == WebSocketState.Open || Socket.State == WebSocketState.CloseReceived)
        {
            try
            {
                Socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Session disposed", CancellationToken.None)
                    .GetAwaiter()
                    .GetResult();
            }
            catch
            {
                // Ignore errors during disposal
            }
        }
        
        Socket.Dispose();
        _cancellationTokenSource.Dispose();
        _disposed = true;
    }
}
