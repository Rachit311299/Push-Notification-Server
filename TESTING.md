# Testing Guide

Quick reference for testing the Push Notification Server.

## Test Scripts

### 1. Complete Test Suite
```powershell
.\run-all-tests.ps1
```
Runs all automated tests:
- Unit tests
- Build verification
- Server startup
- HTTP endpoints
- WebSocket connection

**Use this for:** CI/CD, pre-deployment verification

---

### 2. Stress Test
```powershell
.\stress-test.ps1 -NumClients 500 -DelayMs 50
```
Tests multiple concurrent WebSocket connections.

**Parameters:**
- `NumClients`: Number of connections (default: 100)
- `DelayMs`: Delay between connections in ms (default: 50)

**Use this for:** Load testing, capacity planning

---

### 3. Load Test (recommended)
```powershell
dotnet run --project src/LoadTester -- --n 1000 --c 200
```
High-accuracy HTTP load test using a .NET HttpClient load generator (avoids PowerShell job overhead).

**Parameters:**
- `--n`: Total requests (default: 1000)
- `--c`: Concurrent requests (default: 50)
- `--url`: Target URL (default: `http://localhost:5197/Publisher/publish`)

**Use this for:** Accurate latency/throughput benchmarking of the HTTP publish path.

---

### 4. Debug Connections
```powershell
.\debug-connections.ps1 -NumClients 10
```
Tests connections with detailed output for troubleshooting.

**Use this for:** Debugging connection issues

---

### 5. WebSocket Client Test
```powershell
.\test-websocket.ps1
```
Interactive WebSocket client that connects and listens for messages.

**Use this for:** Manual testing, message verification

---

## Quick Start

```powershell
# 1. Start server
dotnet run --project src/Server.App

# 2. Run tests (in another terminal)
.\run-all-tests.ps1

# 3. Stress test
.\stress-test.ps1 -NumClients 200

# 4. Load test (recommended)
dotnet run --project src/LoadTester -- --n 1000 --c 200
```

---

## Expected Results

| Test | Target | Status |
|------|--------|--------|
| Unit Tests | 7/7 pass | ✅ |
| HTTP Endpoints | 4/4 pass | ✅ |
| WebSocket | Connect + send | ✅ |
| Connections | 500 concurrent | ✅ |
| Throughput | ~10k msgs/min | ✅ |
| Success Rate | >99% | ✅ |

---

## Troubleshooting

**Server not responding:**
```powershell
Get-Process -Name "Server.App" | Stop-Process -Force
dotnet run --project src/Server.App
```

**Tests failing:**
```powershell
# Clean and rebuild
dotnet clean
dotnet build
dotnet test
```

**Connection timeouts:**
- Increase `-DelayMs` parameter in stress test
- Check firewall settings
- Verify server is running

---

## Files

- `run-all-tests.ps1` - Complete automated test suite
- `stress-test.ps1` - WebSocket connection stress test
- `src/LoadTester` - .NET HttpClient-based load tester (recommended)
- `debug-connections.ps1` - Detailed connection debugging
- `test-websocket.ps1` - Interactive WebSocket client
- `TEST_GUIDE.md` - Comprehensive testing documentation
- `QUICK_TEST.md` - Quick reference card

---

**For detailed testing scenarios, see [TEST_GUIDE.md](TEST_GUIDE.md)**

