using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

class Program
{
    static async Task<int> Main(string[] args)
    {
        int total = GetIntArg(args, "--n", 1000);
        int concurrent = GetIntArg(args, "--c", 50);
        string url = GetStringArg(args, "--url", "http://localhost:5197/Publisher/publish");

        Console.WriteLine();
        Console.WriteLine("HTTP Load Tester (HttpClient)");
        Console.WriteLine("============================");
        Console.WriteLine($"Total:      {total}");
        Console.WriteLine($"Concurrent: {concurrent}");
        Console.WriteLine($"URL:        {url}");
        Console.WriteLine();

        using var http = new HttpClient(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(1),
            MaxConnectionsPerServer = int.MaxValue
        })
        {
            Timeout = TimeSpan.FromSeconds(10)
        };

        var latencies = new long[total];
        int succeeded = 0;
        int failed = 0;

        var swAll = Stopwatch.StartNew();

        var throttler = new SemaphoreSlim(concurrent);
        var tasks = new List<Task>();
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        for (int i = 0; i < total; i++)
        {
            await throttler.WaitAsync();
            int idx = i;
            tasks.Add(Task.Run(async () =>
            {
                var payload = new
                {
                    topic = "load.test",
                    data = new { id = idx, ts = DateTimeOffset.UtcNow }
                };
                var content = new StringContent(JsonSerializer.Serialize(payload, options), Encoding.UTF8, "application/json");
                var sw = Stopwatch.StartNew();
                try
                {
                    using var resp = await http.PostAsync(url, content);
                    resp.EnsureSuccessStatusCode();
                    Interlocked.Increment(ref succeeded);
                }
                catch
                {
                    Interlocked.Increment(ref failed);
                }
                finally
                {
                    sw.Stop();
                    latencies[idx] = sw.ElapsedMilliseconds;
                    throttler.Release();
                }
            }));
        }

        await Task.WhenAll(tasks);
        swAll.Stop();

        var duration = swAll.Elapsed.TotalSeconds;
        var throughput = total / duration;
        Array.Sort(latencies);
        double Avg(long[] arr) => arr.Length == 0 ? 0 : arr.Average();
        long Pct(long[] arr, double p) => arr.Length == 0 ? 0 : arr[(int)Math.Clamp(Math.Ceiling(p * arr.Length) - 1, 0, arr.Length - 1)];

        Console.WriteLine();
        Console.WriteLine("Results");
        Console.WriteLine("=======");
        Console.WriteLine($"Succeeded:  {succeeded}");
        Console.WriteLine($"Failed:     {failed}");
        Console.WriteLine($"Duration:   {duration:F2} s");
        Console.WriteLine($"Throughput: {throughput:F2} req/s");
        if (latencies.Length > 0)
        {
            Console.WriteLine($"Latency ms: avg {Avg(latencies):F2}, p50 {Pct(latencies, 0.50)}, p90 {Pct(latencies, 0.90)}, p99 {Pct(latencies, 0.99)}, max {latencies[^1]}");
        }

        return failed == 0 ? 0 : 1;
    }

    static int GetIntArg(string[] args, string name, int def)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out var v) ? v : def;
    }

    static string GetStringArg(string[] args, string name, string def)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : def;
    }
}


