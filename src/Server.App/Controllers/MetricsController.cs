using Microsoft.AspNetCore.Mvc;
using Server.App.Core;

namespace Server.App.Controllers;

[ApiController]
[Route("[controller]")]
public class MetricsController : ControllerBase
{
    private readonly Metrics _metrics;

    public MetricsController(Metrics metrics)
    {
        _metrics = metrics;
    }

    [HttpGet("metrics.json")]
    public IActionResult GetMetrics()
    {
        var snapshot = _metrics.GetSnapshot();
        return Ok(snapshot);
    }
}
