# Push Notification Server

A production-grade-feeling, real-time push notification broker built with C# and .NET 8. This MVP demonstrates pub/sub patterns, async I/O, per-client queueing with backpressure, and clean shutdown—without durability or clustering.

## 🚀 Features

### Core Functionality
- **WebSocket Transport**: Real-time bidirectional communication via `/ws` endpoint
- **Topic-based Pub/Sub**: Clients subscribe to specific topics for targeted messaging
- **Per-client Queueing**: Bounded channels with `DropOldest` backpressure policy
- **Graceful Shutdown**: Clean cancellation and resource cleanup
- **Heartbeat System**: 15-second heartbeats with 60-second idle timeout

### Technical Highlights
- **Async I/O**: Non-blocking WebSocket operations with `System.Threading.Channels`
- **Thread-safe Operations**: `ConcurrentDictionary` for subscription management
- **Metrics & Monitoring**: Real-time statistics via `/metrics.json` endpoint
- **Demo Client**: Single-page HTML application for testing

## 📋 Requirements

- .NET 8 SDK
- Modern web browser (for demo client)

## 🏗️ Architecture

```
┌─────────────────┐    ┌─────────────────┐    ┌─────────────────┐
│   WebSocket     │    │   Publisher     │    │    Metrics      │
│     Hub         │    │  Controller     │    │   Controller    │
└─────────────────┘    └─────────────────┘    └─────────────────┘
         │                       │                       │
         └───────────────────────┼───────────────────────┘
                                 │
         ┌─────────────────────────────────────────────────┐
         │                Core Services                    │
         │  ┌─────────────┐ ┌─────────────┐ ┌─────────────┐ │
         │  │   Topic     │ │   Client    │ │   Metrics   │ │
         │  │  Registry   │ │ Directory   │ │             │ │
         │  └─────────────┘ └─────────────┘ └─────────────┘ │
         └─────────────────────────────────────────────────┘
                                 │
         ┌─────────────────────────────────────────────────┐
         │              Client Sessions                    │
         │  ┌─────────────┐ ┌─────────────┐ ┌─────────────┐ │
         │  │ WebSocket + │ │ WebSocket +  │ │ WebSocket + │ │
         │  │ Channel<    │ │ Channel<     │ │ Channel<    │ │
         │  │Notification>│ │Notification>│ │Notification>│ │
         │  └─────────────┘ └─────────────┘ └─────────────┘ │
         └─────────────────────────────────────────────────┘
```

## 🚀 Quick Start

### 1. Clone and Build
```bash
git clone <repository-url>
cd "MQ Broker"
dotnet build
```

### 2. Run the Server
```bash
dotnet run --project src/Server.App
```

The server will start on `http://localhost:5197`

### 3. Test with Demo Client
Open `http://localhost:5197/demo.html` in your browser to access the interactive demo client.

### 4. Run Tests
```bash
dotnet test
```

## 📡 API Reference

### WebSocket Endpoint (`/ws`)

#### Client Messages

**Hello Message**
```json
{
  "type": "hello",
  "clientId": "unique-client-id"
}
```

**Subscribe Message**
```json
{
  "type": "subscribe",
  "topics": ["news.sports", "news.politics"]
}
```

#### Server Messages

**Notification Message**
```json
{
  "type": "notification",
  "topic": "news.sports",
  "ts": "2024-01-15T10:30:00Z",
  "data": {
    "headline": "Breaking News",
    "content": "Details here..."
  }
}
```

**Heartbeat Message**
```json
{
  "type": "heartbeat"
}
```

### HTTP Endpoints

#### Publish Message
```http
POST /Publisher/publish
Content-Type: application/json

{
  "topic": "news.sports",
  "data": {
    "headline": "Breaking News",
    "content": "Details here..."
  }
}
```

**Response:**
```json
{
  "topic": "news.sports",
  "subscribers": 5,
  "enqueued": 5,
  "dropped": 0
}
```

#### Metrics
```http
GET /Metrics/metrics.json
```

**Response:**
```json
{
  "connections": 42,
  "publishes": 12034,
  "enqueued": 10020,
  "droppedByBackpressure": 14,
  "perTopic": {
    "news.sports": {
      "enqueued": 5000,
      "dropped": 5,
      "subscribers": 200
    }
  }
}
```

## 🧪 Testing

### Quick Start
```powershell
# Complete test suite (30 seconds)
.\run-all-tests.ps1

# Stress test (500 connections)
.\stress-test.ps1 -NumClients 500

# Load test (recommended)
dotnet run --project src/LoadTester -- --n 1000 --c 200
```

### Test Coverage
- ✅ **Unit Tests:** 7/7 passing
- ✅ **Integration Tests:** HTTP + WebSocket
- ✅ **Stress Tests:** 500+ concurrent connections
- ✅ **Load Tests:** 1000+ requests/min
- ✅ **Manual Tests:** Browser demo client

### Manual Testing
1. Start server: `dotnet run --project src/Server.App`
2. Open: `http://localhost:5197/demo.html`
3. Click "Connect" → "Publish" → See message delivered

📖 **Full Guide:** See [TESTING.md](TESTING.md) for detailed testing documentation.

## 🔧 Configuration

### Channel Capacity
Default per-client outbox capacity is 500 messages. Modify in `ClientSession` constructor:

```csharp
var session = new ClientSession(clientId, socket, outboxCapacity: 1000);
```

### Heartbeat Intervals
- Heartbeat frequency: 15 seconds
- Idle timeout: 60 seconds

Modify in `WebSocketHub.HeartbeatLoopAsync()`.

## 📊 Performance Targets

- **Latency**: Median fan-out < 80ms with ~200 clients
- **Throughput**: ~10k messages/minute sustained to 200 clients
- **Memory**: Stable memory usage with bounded channels

## 🏛️ Project Structure

```
MQ Broker/
├── src/
│   ├── Server.App/                 # Main application
│   │   ├── Controllers/           # HTTP controllers
│   │   ├── Core/                  # Business logic
│   │   ├── Models/                # DTOs and messages
│   │   ├── Runtime/               # Client session management
│   │   ├── wwwroot/               # Static files
│   │   └── Program.cs             # Application entry point
│   └── Server.Tests/               # Unit tests
└── PushServer.sln                 # Solution file
```

## 🔍 Key Components

### ClientSession
- Manages WebSocket connection and message queue
- Implements bounded channel with `DropOldest` policy
- Handles heartbeat and idle timeout

### TopicRegistry
- Thread-safe subscription management
- Efficient topic-to-clients mapping
- Snapshot-based subscriber retrieval

### Metrics
- Thread-safe counters for monitoring
- Per-topic statistics
- Real-time snapshot generation

## 🚀 Usage Examples

### Publish via cURL
```bash
curl -X POST http://localhost:5197/Publisher/publish \
     -H "Content-Type: application/json" \
     -d '{"topic":"news.sports","data":{"headline":"Hello World"}}'
```

### JavaScript Client
```javascript
const ws = new WebSocket('ws://localhost:5197/ws');

ws.onopen = () => {
  // Send hello
  ws.send(JSON.stringify({
    type: 'hello',
    clientId: 'my-client'
  }));
  
  // Subscribe to topics
  ws.send(JSON.stringify({
    type: 'subscribe',
    topics: ['news.sports']
  }));
};

ws.onmessage = (event) => {
  const message = JSON.parse(event.data);
  if (message.type === 'notification') {
    console.log('Received:', message.data);
  }
};
```

## 🎯 MVP Scope

### ✅ Included
- WebSocket transport with async I/O
- Topic-based pub/sub with exact matching
- Per-client bounded queues with backpressure
- Heartbeat and idle timeout
- Metrics endpoint
- HTML demo client
- Comprehensive tests
- Graceful shutdown

### ❌ Out of Scope (Future)
- JWT authentication
- Wildcard topic matching
- Message durability/persistence
- Multi-node clustering
- ACK/NACK patterns
- Retry mechanisms
- Admin dashboard
- Prometheus integration

## 🤝 Contributing

1. Fork the repository
2. Create a feature branch
3. Add tests for new functionality
4. Ensure all tests pass
5. Submit a pull request

## 📄 License

This project is licensed under the MIT License - see the LICENSE file for details.

---

**Built with ❤️ using C# and .NET 8**
