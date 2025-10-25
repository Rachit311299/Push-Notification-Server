using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Server.App.Core;
using Server.App.Models;
using Server.App.Runtime;

namespace Server.App;

public class WebSocketHub
{
    private readonly ClientDirectory _clientDirectory;
    private readonly TopicRegistry _topicRegistry;
    private readonly Metrics _metrics;
    private readonly ILogger<WebSocketHub> _logger;

    public WebSocketHub(
        ClientDirectory clientDirectory,
        TopicRegistry topicRegistry,
        Metrics metrics,
        ILogger<WebSocketHub> logger)
    {
        _clientDirectory = clientDirectory;
        _topicRegistry = topicRegistry;
        _metrics = metrics;
        _logger = logger;
    }

    public async Task HandleWebSocketAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = 400;
            return;
        }

        var webSocket = await context.WebSockets.AcceptWebSocketAsync();
        var clientId = Guid.NewGuid().ToString();
        var session = new ClientSession(clientId, webSocket);
        
        _clientDirectory.TryAdd(session);
        _metrics.IncrementConnections();
        
        _logger.LogInformation("Client {ClientId} connected", clientId);

        try
        {
            // Start the send loop
            var sendTask = session.SendLoopAsync();
            
            // Start the receive loop
            var receiveTask = ReceiveLoopAsync(session);
            
            // Start heartbeat task
            var heartbeatTask = HeartbeatLoopAsync(session);

            // Wait for any task to complete (usually receive loop when client disconnects)
            await Task.WhenAny(sendTask, receiveTask, heartbeatTask);
            
            // Cancel remaining tasks
            session.Cancel();
            
            // Wait for all tasks to complete gracefully
            await Task.WhenAll(sendTask, receiveTask, heartbeatTask);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling WebSocket for client {ClientId}", clientId);
        }
        finally
        {
            // Cleanup
            session.Cancel();
            session.Dispose();
            
            if (_clientDirectory.TryRemove(clientId, out _))
            {
                _topicRegistry.UnsubscribeAll(session);
                _metrics.DecrementConnections();
                _logger.LogInformation("Client {ClientId} disconnected", clientId);
            }
        }
    }

    private async Task ReceiveLoopAsync(ClientSession session)
    {
        var buffer = new byte[1024 * 4];
        var messageBuilder = new StringBuilder();
        
        try
        {
            while (session.Socket.State == WebSocketState.Open)
            {
                var result = await session.Socket.ReceiveAsync(
                    new ArraySegment<byte>(buffer),
                    session.CancellationToken
                );

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    try
                    {
                        await session.Socket.CloseAsync(
                            WebSocketCloseStatus.NormalClosure,
                            "Client closed connection",
                            session.CancellationToken
                        );
                    }
                    catch (OperationCanceledException)
                    {
                        // Expected during shutdown
                    }
                    break;
                }

                if (result.MessageType == WebSocketMessageType.Text)
                {
                    // Accumulate message fragments
                    messageBuilder.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                    
                    // Only process when we have the complete message
                    if (result.EndOfMessage)
                    {
                        var message = messageBuilder.ToString();
                        messageBuilder.Clear();
                        await ProcessMessageAsync(session, message);
                    }
                }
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
    }

    private async Task ProcessMessageAsync(ClientSession session, string message)
    {
        try
        {
            _logger.LogInformation("Processing message from client {ClientId}: {Message}", session.ClientId, message);
            
            using var document = JsonDocument.Parse(message);
            var type = document.RootElement.GetProperty("type").GetString();

            switch (type)
            {
                case "hello":
                    await HandleHelloAsync(session, document.RootElement);
                    break;
                case "subscribe":
                    await HandleSubscribeAsync(session, document.RootElement);
                    break;
                case "unsubscribe":
                    await HandleUnsubscribeAsync(session, document.RootElement);
                    break;
                default:
                    _logger.LogWarning("Unknown message type: {Type} from client {ClientId}", type, session.ClientId);
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing message from client {ClientId}: {Message}", session.ClientId, message);
        }
    }

    private async Task HandleHelloAsync(ClientSession session, JsonElement element)
    {
        try
        {
            var helloMsg = JsonSerializer.Deserialize<HelloMsg>(element.GetRawText());
            if (helloMsg != null && !string.IsNullOrEmpty(helloMsg.ClientId))
            {
                // Update client ID if provided
                session.Touch();
                _logger.LogInformation("Client {ClientId} sent hello", session.ClientId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling hello message from client {ClientId}", session.ClientId);
        }
        
        await Task.CompletedTask; // Remove async warning
    }

    private async Task HandleSubscribeAsync(ClientSession session, JsonElement element)
    {
        try
        {
            _logger.LogInformation("HandleSubscribeAsync called for client {ClientId}", session.ClientId);
            var json = element.GetRawText();
            _logger.LogInformation("Deserializing subscribe message: {Json}", json);
            
            var subscribeMsg = JsonSerializer.Deserialize<SubscribeMsg>(json);
            
            _logger.LogInformation("Deserialized: Type={Type}, Topics={Topics}", 
                subscribeMsg?.Type, 
                subscribeMsg?.Topics != null ? string.Join(", ", subscribeMsg.Topics) : "null");
            
            if (subscribeMsg?.Topics != null)
            {
                _logger.LogInformation("Processing {Count} topics", subscribeMsg.Topics.Length);
                foreach (var topic in subscribeMsg.Topics)
                {
                    _logger.LogInformation("Subscribing client {ClientId} to topic {Topic}", session.ClientId, topic);
                    _topicRegistry.Subscribe(session, topic);
                    _logger.LogInformation("Client {ClientId} subscribed to topic {Topic}", session.ClientId, topic);
                }
                
                session.Touch();
            }
            else
            {
                _logger.LogWarning("Topics is null or subscribeMsg is null");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling subscribe message from client {ClientId}", session.ClientId);
        }
        
        await Task.CompletedTask; // Remove async warning
    }

    private async Task HandleUnsubscribeAsync(ClientSession session, JsonElement element)
    {
        try
        {
            _logger.LogInformation("HandleUnsubscribeAsync called for client {ClientId}", session.ClientId);
            var json = element.GetRawText();
            _logger.LogInformation("Deserializing unsubscribe message: {Json}", json);
            
            var unsubscribeMsg = JsonSerializer.Deserialize<SubscribeMsg>(json); // Reuse SubscribeMsg since it has the same structure
            
            _logger.LogInformation("Deserialized: Type={Type}, Topics={Topics}", 
                unsubscribeMsg?.Type, 
                unsubscribeMsg?.Topics != null ? string.Join(", ", unsubscribeMsg.Topics) : "null");
            
            if (unsubscribeMsg?.Topics != null)
            {
                _logger.LogInformation("Unsubscribing from {Count} topics", unsubscribeMsg.Topics.Length);
                foreach (var topic in unsubscribeMsg.Topics)
                {
                    _logger.LogInformation("Unsubscribing client {ClientId} from topic {Topic}", session.ClientId, topic);
                    _topicRegistry.Unsubscribe(session, topic);
                    _logger.LogInformation("Client {ClientId} unsubscribed from topic {Topic}", session.ClientId, topic);
                }
                
                session.Touch();
            }
            else
            {
                _logger.LogWarning("Topics is null or unsubscribeMsg is null");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling unsubscribe message from client {ClientId}", session.ClientId);
        }
        
        await Task.CompletedTask; // Remove async warning
    }

    private async Task HeartbeatLoopAsync(ClientSession session)
    {
        try
        {
            while (!session.CancellationToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(15), session.CancellationToken);
                
                if (session.Socket.State == WebSocketState.Open)
                {
                    await session.SendHeartbeatAsync();
                }
                
                // Check if client is idle (no activity for 60 seconds)
                if (DateTime.UtcNow - session.LastSeenUtc > TimeSpan.FromSeconds(60))
                {
                    _logger.LogInformation("Disconnecting idle client {ClientId}", session.ClientId);
                    session.Cancel();
                    break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when cancellation is requested
        }
    }
}
