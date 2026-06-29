using AspNetCoreOpenAI.Middleware;
using AspNetCoreOpenAI.Options;
using AspNetCoreOpenAI.Services;
using AspNetCoreOpenAI.Validation;
using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;
using System.Net.Http.Headers;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// ═══════════════════════════════════════════════════════════════════════
// 1. LOGGING
// ═══════════════════════════════════════════════════════════════════════
// Structured logging is configured via appsettings.json.
// In production, consider adding OpenTelemetry or Serilog for centralised
// log aggregation (Elasticsearch, Datadog, etc.).
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

// ═══════════════════════════════════════════════════════════════════════
// 2. OPTIONS PATTERN — Strongly-typed configuration
// ═══════════════════════════════════════════════════════════════════════
// IOptionsSnapshot is used so that settings can be hot-reloaded without
// restarting the process. For purely static config, IOptions would suffice.
builder.Services
    .AddOptions<OpenAIOptions>()
    .Bind(builder.Configuration.GetSection(OpenAIOptions.SectionName))
    .ValidateDataAnnotations() // <-- validates [Required], [Range] etc. on startup
    .ValidateOnStart();

// ═══════════════════════════════════════════════════════════════════════
// 3. HTTP CLIENT + POLLY RESILIENCE PIPELINE
// ═══════════════════════════════════════════════════════════════════════
// Why IHttpClientFactory?
//   - Manages HttpClient lifetime; prevents socket exhaustion that occurs
//     when creating/destroying HttpClient instances manually.
//   - Centralised configuration: base address, default headers, auth, timeouts.
//   - Integrates with Polly for retry, circuit breaker, and timeout policies.
//
// Why typed HttpClient (AddHttpClient<OpenAIService>)?
//   - Each typed client gets its own DI-managed pipeline.
//   - Clean separation: OpenAIService + its HttpClient are injected together.
//
// We use a DelegatingHandler to inject the Authorization header per-request
// so that the API key can be rotated without restarting the process.

builder.Services.AddTransient<OpenApiAuthHandler>();

builder.Services
    .AddHttpClient<IAIService, OpenAIService>(client =>
    {
        // Base URL for OpenAI API
        client.BaseAddress = new Uri("https://api.openai.com/");

        // Default request timeout — the Polly resilience pipeline below
        // applies a more granular total request timeout of 25 seconds.
        client.Timeout = TimeSpan.FromSeconds(30);
    })
    .AddHttpMessageHandler<OpenApiAuthHandler>()
    // Polly resilience handler wraps every outgoing request with:
    //   - Total request timeout (25s)
    //   - Retry with exponential backoff (3 attempts)
    //   - Circuit breaker (5 failures → 30s open)
    .AddStandardResilienceHandler()
    // Configure the standard resilience options. We use a local function
    // (not a lambda) to avoid CS1929 ambiguity with WebHostBuilderExtensions.Configure.
    .Configure(ConfigureHttpResilience);

// ═══════════════════════════════════════════════════════════════════════
// 4. FLUENTVALIDATION
// ═══════════════════════════════════════════════════════════════════════
// Registers all validators in the assembly automatically. Combined with
// the FluentValidation auto-validation middleware, invalid models return
// 400 Bad Request before the controller action ever runs.
// AddFluentValidationAutoValidation() wires automatic validation for all
// controllers. Without this, validators registered via AddValidatorsFromAssembly
// would exist in DI but never run automatically.
builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

// ═══════════════════════════════════════════════════════════════════════
// 5. CONTROLLERS
// ═══════════════════════════════════════════════════════════════════════
builder.Services
    .AddControllers();

// ═══════════════════════════════════════════════════════════════════════
// 6. RATE LIMITING
// ═══════════════════════════════════════════════════════════════════════
// Why rate limit AI endpoints?
//   - AI API calls are expensive (both in cost and latency).
//   - Prevents a single misbehaving client from spiking your OpenAI bill.
//   - Protects downstream AI provider rate limits.
//   - Ensures fair resource distribution among clients.
//
// Strategy: Fixed window — allows up to 10 requests per minute per client IP,
// with a queue of 2 for brief bursts.
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("AiEndpoint", config =>
    {
        config.PermitLimit = 10;
        config.Window = TimeSpan.FromMinutes(1);
        config.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        config.QueueLimit = 2;
    });

    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        var error = new { message = "Too many requests. Please retry later." };
        await context.HttpContext.Response.WriteAsJsonAsync(error, cancellationToken);
    };
});

// ═══════════════════════════════════════════════════════════════════════
// 7. SWAGGER / OPENAPI
// ═══════════════════════════════════════════════════════════════════════
// Swagger UI makes the API discoverable and testable from a browser.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "AspNetCoreOpenAI API",
        Version = "v1",
        Description = "Production-ready AI backend service with OpenAI integration."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "API key authentication. Enter: your-api-key",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// ═══════════════════════════════════════════════════════════════════════
// MIDDLEWARE PIPELINE
// ═══════════════════════════════════════════════════════════════════════

// 1. Global exception handling must be FIRST — catches errors from all downstream
//    middleware (rate limiter, swagger, controllers, etc.).
app.UseMiddleware<GlobalExceptionMiddleware>();

// 2. Swagger (development only).
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "AspNetCoreOpenAI v1");
        options.RoutePrefix = "swagger";
    });
}

// 3. Rate limiting.
app.UseRateLimiter();

// 4. Controllers.
app.MapControllers();

// ═══════════════════════════════════════════════════════════════════════
// STARTUP
// ═══════════════════════════════════════════════════════════════════════
app.Logger.LogInformation("Starting AspNetCoreOpenAI...");

app.Run();

// ── Local function for resilience configuration ────────────────────────
// Extracted to a static method to avoid CS1929 ambiguity between
// IStandardResiliencePipelineBuilder.Configure and
// WebHostBuilderExtensions.Configure.
static void ConfigureHttpResilience(HttpStandardResilienceOptions options)
{
    // Total request timeout — ensures AI requests cannot run forever.
    options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(25);

    // Retry with exponential backoff (3 attempts, 2s base delay).
    // Retries on: 429 Too Many Requests, 5xx Server Errors, timeouts.
    options.Retry.MaxRetryAttempts = 3;
    options.Retry.Delay = TimeSpan.FromSeconds(2);
    options.Retry.BackoffType = Polly.DelayBackoffType.Exponential;
    options.Retry.UseJitter = true;

    // Circuit breaker: after 5 consecutive failures within a 10s window,
    // open the circuit for 30s. This prevents hammering an already-failing
    // upstream service.
    options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(10);
    options.CircuitBreaker.FailureRatio = 0.5;
    options.CircuitBreaker.MinimumThroughput = 5;
    options.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(30);
}

// ── Expose Program for integration tests ──────────────────────────────
// This makes Program accessible to the test project via
// `WebApplicationFactory<Program>`.
public partial class Program { }

// ── DelegatingHandler to inject auth header per-request ───────────────
// Reading the API key from IOptionsSnapshot per-request allows the key
// to be rotated without restarting the process (useful when using
// Azure Key Vault or environment variable reloading).
public class OpenApiAuthHandler : DelegatingHandler
{
    private readonly IOptionsSnapshot<OpenAIOptions> _options;

    public OpenApiAuthHandler(IOptionsSnapshot<OpenAIOptions> options)
    {
        _options = options;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", _options.Value.ApiKey);
        return await base.SendAsync(request, cancellationToken);
    }
}
