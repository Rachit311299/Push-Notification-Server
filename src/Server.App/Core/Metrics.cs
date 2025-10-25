using System.Collections.Concurrent;

namespace Server.App.Core;

public class Metrics
{
    private long _connections;
    private long _publishes;
    private long _enqueued;
    private long _droppedByBackpressure;
    
    private readonly ConcurrentDictionary<string, TopicMetrics> _perTopicMetrics = new();

    public long Connections => Interlocked.Read(ref _connections);
    public long Publishes => Interlocked.Read(ref _publishes);
    public long Enqueued => Interlocked.Read(ref _enqueued);
    public long DroppedByBackpressure => Interlocked.Read(ref _droppedByBackpressure);

    public void IncrementConnections() => Interlocked.Increment(ref _connections);
    public void DecrementConnections() => Interlocked.Decrement(ref _connections);
    public void IncrementPublishes() => Interlocked.Increment(ref _publishes);
    public void IncrementEnqueued() => Interlocked.Increment(ref _enqueued);
    public void IncrementDroppedByBackpressure() => Interlocked.Increment(ref _droppedByBackpressure);

    public void IncrementTopicEnqueued(string topic)
    {
        var topicMetrics = _perTopicMetrics.GetOrAdd(topic, _ => new TopicMetrics());
        topicMetrics.IncrementEnqueued();
    }

    public void IncrementTopicDropped(string topic)
    {
        var topicMetrics = _perTopicMetrics.GetOrAdd(topic, _ => new TopicMetrics());
        topicMetrics.IncrementDropped();
    }

    public void SetTopicSubscribers(string topic, int count)
    {
        var topicMetrics = _perTopicMetrics.GetOrAdd(topic, _ => new TopicMetrics());
        topicMetrics.SetSubscribers(count);
    }

    public MetricsSnapshot GetSnapshot()
    {
        var perTopic = _perTopicMetrics.ToDictionary(
            kvp => kvp.Key,
            kvp => new TopicSnapshot
            {
                Enqueued = kvp.Value.Enqueued,
                Dropped = kvp.Value.Dropped,
                Subscribers = kvp.Value.Subscribers
            }
        );

        return new MetricsSnapshot
        {
            Connections = Connections,
            Publishes = Publishes,
            Enqueued = Enqueued,
            DroppedByBackpressure = DroppedByBackpressure,
            PerTopic = perTopic
        };
    }
}

public class TopicMetrics
{
    private long _enqueued;
    private long _dropped;
    private int _subscribers;

    public long Enqueued => Interlocked.Read(ref _enqueued);
    public long Dropped => Interlocked.Read(ref _dropped);
    public int Subscribers => _subscribers;

    public void IncrementEnqueued() => Interlocked.Increment(ref _enqueued);
    public void IncrementDropped() => Interlocked.Increment(ref _dropped);
    public void SetSubscribers(int count) => Interlocked.Exchange(ref _subscribers, count);
}

public record MetricsSnapshot
{
    public long Connections { get; init; }
    public long Publishes { get; init; }
    public long Enqueued { get; init; }
    public long DroppedByBackpressure { get; init; }
    public Dictionary<string, TopicSnapshot> PerTopic { get; init; } = new();
}

public record TopicSnapshot
{
    public long Enqueued { get; init; }
    public long Dropped { get; init; }
    public int Subscribers { get; init; }
}
