using Server.App.Core;
using Server.App.Controllers;
using Server.App;
using System.Net.WebSockets;

var builder = WebApplication.CreateBuilder(args);

// Add services
builder.Services.AddSingleton<ClientDirectory>();
builder.Services.AddSingleton<TopicRegistry>();
builder.Services.AddSingleton<Metrics>();
builder.Services.AddSingleton<WebSocketHub>();

// Add controllers
builder.Services.AddControllers();

// Add CORS for demo client
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

// Configure pipeline
app.UseCors();
app.UseStaticFiles(); // For serving wwwroot files

// Enable WebSocket support
app.UseWebSockets();

// Map WebSocket endpoint using MapGet
app.MapGet("/ws", async (HttpContext context, WebSocketHub hub) =>
{
    await hub.HandleWebSocketAsync(context);
});

// Map controllers
app.MapControllers();

// Root endpoint
app.MapGet("/", () => "Push Notification Server - Visit /demo.html for the demo client");

// Graceful shutdown handling
var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
lifetime.ApplicationStopping.Register(() =>
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("Application is shutting down gracefully...");
    
    // Cancel all client sessions
    var clientDirectory = app.Services.GetRequiredService<ClientDirectory>();
    foreach (var client in clientDirectory.GetAllClients())
    {
        client.Cancel();
    }
});

app.Run();
