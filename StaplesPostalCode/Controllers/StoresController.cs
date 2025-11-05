using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StaplesPostalCode.Services;

namespace StaplesPostalCode.Controllers;

/// <summary>
/// Controller for finding nearby Staples stores
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class StoresController : ControllerBase
{
    private readonly IStaplesService _staplesService;
    private readonly ILogger<StoresController> _logger;

    public StoresController(IStaplesService staplesService, ILogger<StoresController> logger)
    {
        _staplesService = staplesService;
        _logger = logger;
    }

    /// <summary>
    /// Get up to 5 nearest Staples stores by Canadian postal code
    /// </summary>
    /// <param name="postalCode">Canadian postal code (e.g., M5G2C2)</param>
    /// <returns>List of up to 5 nearby stores</returns>
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Get([FromQuery] string postalCode, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _staplesService.GetNearbyStoresAsync(postalCode, cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            // Bad input (invalid postal code format)
            _logger.LogWarning(ex, "Invalid postal code: {PostalCode}", postalCode);
            return BadRequest(new { error = ex.Message });
        }
        catch (HttpRequestException ex)
        {
            // External API error
            _logger.LogError(ex, "Staples API error for postal code: {PostalCode}", postalCode);
            return StatusCode(502, new { error = "External service error" });
        }
        catch (Exception ex)
        {
            // Unexpected error
            _logger.LogError(ex, "Unexpected error for postal code: {PostalCode}", postalCode);
            return StatusCode(500, new { error = "Internal server error" });
        }
    }
}
