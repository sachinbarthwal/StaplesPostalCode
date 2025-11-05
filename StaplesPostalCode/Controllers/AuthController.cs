using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using StaplesPostalCode.Models;

namespace StaplesPostalCode.Controllers;

/// <summary>
/// Controller for JWT authentication
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IConfiguration _configuration;

    public AuthController(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    /// <summary>
    /// Login endpoint - returns JWT token for demo user
    /// </summary>
    /// <param name="request">Login credentials (demo/demo)</param>
    /// <returns>JWT token for API authorization</returns>
    [HttpPost("login")]
    public IActionResult Login([FromBody] LoginRequest request)
    {
        // Validate credentials against configured demo user
        var username = _configuration["DemoUser:Username"] ?? "demo";
        var password = _configuration["DemoUser:Password"] ?? "demo";

        if (request.Username != username || request.Password != password)
            return Unauthorized(new { error = "Invalid credentials" });

        // Generate JWT token
        var jwtSettings = _configuration.GetSection("Jwt");
        var secret = jwtSettings.GetValue<string>("Secret") ?? "ThisIsADevSecretKeyForTestingOnlyDontUseInProd";
        var key = new SymmetricSecurityKey(Encoding.ASCII.GetBytes(secret));

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, request.Username) }),
            Expires = DateTime.UtcNow.AddHours(1),
            Issuer = jwtSettings.GetValue<string>("Issuer"),
            Audience = jwtSettings.GetValue<string>("Audience"),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256Signature)
        };

        var tokenHandler = new JwtSecurityTokenHandler();
        var token = tokenHandler.CreateToken(tokenDescriptor);

        return Ok(new { token = tokenHandler.WriteToken(token) });
    }
}
