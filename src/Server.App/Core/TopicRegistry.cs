using System.Collections.Concurrent;
using Server.App.Runtime;

namespace Server.App.Core;

public class TopicRegistry
{
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, ClientSession>> _topicSubscriptions = new();

    public void Subscribe(ClientSession session, string topic)
    {
        var subscribers = _topicSubscriptions.GetOrAdd(topic, _ => new ConcurrentDictionary<string, ClientSession>());
        var added = subscribers.TryAdd(session.ClientId, session);
        Console.WriteLine($"[TopicRegistry] Subscribe: Client {session.ClientId} to topic '{topic}' - Added: {added}, Total subscribers: {subscribers.Count}");
    }

    public void Unsubscribe(ClientSession session, string topic)
    {
        if (_topicSubscriptions.TryGetValue(topic, out var subscribers))
        {
            subscribers.TryRemove(session.ClientId, out _);
            
            // Clean up empty topic entries
            if (subscribers.IsEmpty)
            {
                _topicSubscriptions.TryRemove(topic, out _);
            }
        }
    }

    public void UnsubscribeAll(ClientSession session)
    {
        foreach (var topic in _topicSubscriptions.Keys.ToList())
        {
            Unsubscribe(session, topic);
        }
    }

    public IReadOnlyCollection<ClientSession> GetSubscribers(string topic)
    {
        if (_topicSubscriptions.TryGetValue(topic, out var subscribers))
        {
            // Return a snapshot to avoid locks in hot path
            return subscribers.Values.ToList();
        }
        
        return Array.Empty<ClientSession>();
    }

    public int GetSubscriberCount(string topic)
    {
        if (_topicSubscriptions.TryGetValue(topic, out var subscribers))
        {
            return subscribers.Count;
        }
        
        return 0;
    }

    public IEnumerable<string> GetAllTopics()
    {
        return _topicSubscriptions.Keys.ToList();
    }
}
