using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace NutritionTrackingApp.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/health")]
public class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult GetHealth()
    {
        return Ok(new
        {
            status = "Healthy",
            application = "NutritionTrackingApp.Api",
            framework = ".NET 10.0",
            architecture = "Clean / Onion Architecture",
            timestamp = DateTime.UtcNow
        });
    }
}

