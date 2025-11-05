using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using StaplesPostalCode.Services;

var builder = WebApplication.CreateBuilder(args);

// Configure MVC controllers for Web API
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// Swagger for API documentation and testing
// Makes it easy to test the JWT-secured endpoints
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Staples Store Locator API",
        Version = "v1",
        Description = "Find nearby Staples stores by Canadian postal code.\n\n" +
                      "**Demo Credentials:** Username: `demo` | Password: `demo`\n\n" +
                      "**How to use:**\n" +
                      "1. Call POST /api/auth/login with demo credentials\n" +
                      "2. Copy the token from response\n" +
                      "3. Click 'Authorize' button and paste the token (no 'Bearer' prefix needed)\n" +
                      "4. Call GET /api/stores?postalCode={code} (e.g., M5G2C2)"
    });

    // Configure Swagger to work with JWT Bearer tokens
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Enter JWT token (without 'Bearer' prefix)",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

// Bonus: In-memory cache (1 hour TTL)
// Caches store results by postal code to avoid repeated API calls
builder.Services.AddMemoryCache();

// HttpClientFactory for calling external Staples API
// Provides connection pooling and timeout management
builder.Services.AddHttpClient("StaplesApi", client =>
{
    client.Timeout = TimeSpan.FromSeconds(10); // Prevent hanging on slow API responses
});

// Register our service (business logic for fetching and deduplicating stores)
builder.Services.AddScoped<IStaplesService, StaplesService>();

// Bonus: JWT Authentication for securing the /api/stores endpoint
// Token expires after 1 hour (matching cache duration)
var jwtSettings = builder.Configuration.GetSection("Jwt");
var secret = jwtSettings.GetValue<string>("Secret") ?? "ThisIsADevSecretKeyForTestingOnlyDontUseInProd";
var key = Encoding.ASCII.GetBytes(secret);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false; // Allow HTTP for local development
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ValidateIssuer = true,
        ValidIssuer = jwtSettings.GetValue<string>("Issuer"),
        ValidateAudience = true,
        ValidAudience = jwtSettings.GetValue<string>("Audience"),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(5) // Allow 5 min clock skew between servers
    };
});

builder.Services.AddAuthorization();

// Rate limiting to prevent abuse (60 requests/min per client)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429; // Too Many Requests
    options.AddFixedWindowLimiter("fixed", opt =>
    {
        opt.PermitLimit = 60;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        opt.QueueLimit = 0; // No queuing, reject immediately
    });
});

var app = builder.Build();

// Enable Swagger UI in development for easy testing
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.DocumentTitle = "Staples API - Login: demo/demo";
    });
}

app.UseHttpsRedirection();
app.UseRateLimiter(); // Apply rate limiting
app.UseAuthentication(); // Enable JWT authentication
app.UseAuthorization(); // Enable [Authorize] attribute checks
app.MapControllers().RequireRateLimiting("fixed"); // Map API endpoints with rate limiting

app.Run();
