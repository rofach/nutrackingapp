using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using NutritionTrackingApp.Api.Configuration;
using NutritionTrackingApp.Api.Services;
using NutritionTrackingApp.Application;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Infrastructure;
using NutritionTrackingApp.Infrastructure.Data;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment())
{
    DotEnvLoader.AddDotEnvFile(builder.Configuration, builder.Environment.ContentRootPath);
}

// Add Onion/Clean Architecture Layers
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, HttpContextCurrentUserService>();

// Configure JWT Authentication & Role/Policy-based Authorization
var authOptions = new AuthOptions();
builder.Configuration.GetSection(AuthOptions.SectionName).Bind(authOptions);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = authOptions.Jwt.Issuer,
            ValidAudience = authOptions.Jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(
                    string.IsNullOrWhiteSpace(authOptions.Jwt.SecretKey)
                        ? "DEVELOPMENT_ONLY_FALLBACK_KEY_CHANGE_IN_USER_SECRETS_32BYTES"
                        : authOptions.Jwt.SecretKey)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthPolicies.ModeratorOnly, policy =>
        policy.RequireRole(nameof(UserRole.Moderator)))
    .AddPolicy(AuthPolicies.AdminOnly, policy =>
        policy.RequireRole(nameof(UserRole.Admin)));

// Add Controllers with String Enum converter for cleaner Angular SPA integration
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

// OpenAPI support
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

// Configure CORS for Angular frontend
const string angularCorsPolicy = "AngularCorsPolicy";
var configuredCorsOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>()
    ?.Where(origin => !string.IsNullOrWhiteSpace(origin))
    .ToArray();

var allowedCorsOrigins = configuredCorsOrigins is { Length: > 0 }
    ? configuredCorsOrigins
    : ["http://localhost:4200", "https://localhost:4200"];

builder.Services.AddCors(options =>
{
    options.AddPolicy(angularCorsPolicy, policy =>
    {
        policy.WithOrigins(allowedCorsOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

var app = builder.Build();

// Apply migrations and seed initial database products
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<NutritionDbContext>();
    if (dbContext.Database.IsRelational())
    {
        await dbContext.Database.MigrateAsync();
    }
    await DataSeeder.SeedAsync(dbContext);
}

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

var httpsRedirectionEnabled = app.Configuration.GetValue("HttpsRedirection:Enabled", true);
if (!app.Environment.IsDevelopment() && httpsRedirectionEnabled)
{
    app.UseHttpsRedirection();
}

app.UseCors(angularCorsPolicy);

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapControllers();

app.Run();

public partial class Program;
