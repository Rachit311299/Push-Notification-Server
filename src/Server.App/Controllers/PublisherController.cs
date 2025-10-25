using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using Server.App.Core;
using Server.App.Models;
using Server.App.Runtime;

namespace Server.App.Controllers;

[ApiController]
[Route("[controller]")]
public class PublisherController : ControllerBase
{
    private readonly TopicRegistry _topicRegistry;
    private readonly Metrics _metrics;
    private readonly ILogger<PublisherController> _logger;

    public PublisherController(
        TopicRegistry topicRegistry,
        Metrics metrics,
        ILogger<PublisherController> logger)
    {
        _topicRegistry = topicRegistry;
        _metrics = metrics;
        _logger = logger;
    }

    [HttpPost("publish")]
    public Task<IActionResult> Publish([FromBody] PublishRequest request)
    {
        try
        {
            if (string.IsNullOrEmpty(request.Topic))
            {
                return Task.FromResult<IActionResult>(BadRequest("Topic is required"));
            }

            var subscribers = _topicRegistry.GetSubscribers(request.Topic);
            
            _logger.LogInformation("Publishing to topic {Topic}, found {Count} subscribers", request.Topic, subscribers.Count);
            
            var notification = new Notification(
                Topic: request.Topic,
                Data: request.Data,
                Timestamp: DateTimeOffset.UtcNow
            );

            var enqueuedCount = 0;
            var droppedCount = 0;

            foreach (var subscriber in subscribers)
            {
                if (subscriber.TryEnqueue(notification))
                {
                    enqueuedCount++;
                    _metrics.IncrementEnqueued();
                    _metrics.IncrementTopicEnqueued(request.Topic);
                }
                else
                {
                    droppedCount++;
                    _metrics.IncrementDroppedByBackpressure();
                    _metrics.IncrementTopicDropped(request.Topic);
                }
            }

            _metrics.IncrementPublishes();
            
            // Update subscriber count for metrics
            _metrics.SetTopicSubscribers(request.Topic, subscribers.Count);

            _logger.LogInformation(
                "Published to topic {Topic}: {EnqueuedCount} enqueued, {DroppedCount} dropped",
                request.Topic, enqueuedCount, droppedCount);

            return Task.FromResult<IActionResult>(Ok(new
            {
                topic = request.Topic,
                subscribers = subscribers.Count,
                enqueued = enqueuedCount,
                dropped = droppedCount
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error publishing message to topic {Topic}", request.Topic);
            return Task.FromResult<IActionResult>(StatusCode(500, "Internal server error"));
        }
    }
}
