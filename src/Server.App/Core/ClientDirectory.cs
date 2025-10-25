using System.Collections.Concurrent;
using Server.App.Runtime;

namespace Server.App.Core;

public class ClientDirectory
{
    private readonly ConcurrentDictionary<string, ClientSession> _clients = new();

    public bool TryAdd(ClientSession session)
    {
        return _clients.TryAdd(session.ClientId, session);
    }

    public bool TryRemove(string clientId, out ClientSession? session)
    {
        return _clients.TryRemove(clientId, out session);
    }

    public bool TryGet(string clientId, out ClientSession? session)
    {
        return _clients.TryGetValue(clientId, out session);
    }

    public IReadOnlyCollection<ClientSession> GetAllClients()
    {
        return _clients.Values.ToList();
    }

    public int Count => _clients.Count;

    public void Clear()
    {
        _clients.Clear();
    }
}
