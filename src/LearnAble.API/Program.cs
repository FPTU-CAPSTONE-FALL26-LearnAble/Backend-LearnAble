using Asp.Versioning;
using Microsoft.AspNetCore.DataProtection;
using LearnAble.BE.API.Security;
using LearnAble.BE.API.Realtime;
using DotNetEnv;
using FluentValidation;
using FluentValidation.AspNetCore;
using LearnAble.BE.API.Extensions;
using LearnAble.BE.API.Middleware;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Validators;
using LearnAble.BE.Services.Security;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

// ---------- Services ----------
// Load a local .env from the current directory or a parent, preserving deployed environment variables.
var environmentDirectory = new DirectoryInfo(Directory.GetCurrentDirectory());
while (environmentDirectory is not null)
{
    var environmentFile = Path.Combine(environmentDirectory.FullName, ".env");
    if (File.Exists(environmentFile))
    {
        Env.NoClobber().Load(environmentFile);
        break;
    }

    environmentDirectory = environmentDirectory.Parent;
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<LoginFailureLimiter>();
builder.Services.AddAuthentication().AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions,
    LearnAble.BE.API.Authentication.TtsAgentAuthenticationHandler>("TtsAgent", _ => { });
builder.Services.AddRateLimiter(options =>
{
    var assistantUnlimited = builder.Configuration.GetValue<bool>("LearningAssistant:DisableRateLimits");
    var faceWeb = builder.Configuration.GetSection("FaceSignIn:Web").Get<FaceWebSettings>() ?? new FaceWebSettings();
    options.AddPolicy("password-recovery", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("password-login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("university-contact", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
    options.AddPolicy("google-auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("face-auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 200, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("face-consent", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("face-web-auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = faceWeb.RequestsPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("local-tts", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("desktop-download", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.OnRejected = async (context, ct) =>
    {
        if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>()?.PolicyName
            is "face-auth" or "face-consent" or "face-web-auth")
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            await context.HttpContext.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail("Face sign-in rate limit reached. Please retry later.", new() { "FACE_RATE_LIMITED" }), ct);
            return;
        }
        await context.HttpContext.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(
            context.HttpContext.Request.Path.StartsWithSegments("/api/v1/auth/login") || context.HttpContext.Request.Path.StartsWithSegments("/api/v1/auth/forgot-password")
                ? "Authentication rate limit reached. Please retry later."
                : context.HttpContext.Request.Path.StartsWithSegments("/api/v1/auth/google")
                ? "Google sign-in rate limit reached. Please retry later."
                : context.HttpContext.Request.Path.StartsWithSegments("/api/v1/university-contact-requests")
                    ? "Contact request rate limit reached. Please retry later."
                    : context.HttpContext.Request.Path.StartsWithSegments("/api/v1/desktop-releases")
                    ? "Desktop download rate limit reached. Please retry later."
                    : "Assistant rate limit reached. Please retry later."), ct);
    };
    options.AddPolicy("learning-assistant", context => assistantUnlimited
        ? RateLimitPartition.GetNoLimiter("assistant-demo")
        : RateLimitPartition.GetConcurrencyLimiter(
            context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
            _ => new ConcurrencyLimiterOptions { PermitLimit = 10, QueueLimit = 0 }));
    options.AddPolicy("learning-assistant-realtime", context => assistantUnlimited
        ? RateLimitPartition.GetNoLimiter("assistant-realtime-demo")
        : RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        context.Request.Path.Value?.EndsWith("/auth/face/web/match", StringComparison.OrdinalIgnoreCase) == true
            ? RateLimitPartition.GetConcurrencyLimiter("face-web-inference", _ => new ConcurrencyLimiterOptions
                { PermitLimit = 1, QueueLimit = faceWeb.QueueLimit, QueueProcessingOrder = QueueProcessingOrder.OldestFirst })
            : context.Request.Path.Value?.EndsWith("/auth/face/match", StringComparison.OrdinalIgnoreCase) == true
            ? RateLimitPartition.GetConcurrencyLimiter("face-inference", _ => new ConcurrencyLimiterOptions
                { PermitLimit = 2, QueueLimit = 30, QueueProcessingOrder = QueueProcessingOrder.OldestFirst })
            : !assistantUnlimited && context.Request.Path.StartsWithSegments("/api/v1/me/learning-assistant")
            ? RateLimitPartition.GetFixedWindowLimiter(context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 1000, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })
            : RateLimitPartition.GetNoLimiter("other"));
});
// Only explicitly configured peers may supply the client IP used by rate limits.
builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(options =>
{
    var peers = (builder.Configuration.GetSection("ReverseProxy:KnownProxies").Get<string[]>() ?? Array.Empty<string>())
        .Where(peer => !string.IsNullOrWhiteSpace(peer)).ToArray();
    if (peers.Length > 0)
    {
        options.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        options.KnownNetworks.Clear(); options.KnownProxies.Clear();
        foreach (var address in peers.Select(System.Net.IPAddress.Parse)) { options.KnownProxies.Add(address); }
    }
});
// Override config Jwt from .env
if (Environment.GetEnvironmentVariable("JWT_SECRET")is { } JWT_SECRET)
{
    builder.Configuration["Jwt:Secret"] = JWT_SECRET;
}

if (Environment.GetEnvironmentVariable("JWT_ISSUER")is { } JWT_ISSUER)
{
    builder.Configuration["Jwt:Issuer"] = JWT_ISSUER;
}

if (Environment.GetEnvironmentVariable("JWT_AUDIENCE")is { } JWT_AUDIENCE)
{
    builder.Configuration["Jwt:Audience"] = JWT_AUDIENCE;
}

if (Environment.GetEnvironmentVariable("JWT_ACCESS_TOKEN_EXPIRY_MINUTES")is { } JWT_ACCESS_TOKEN_EXPIRY_MINUTES)
{
    builder.Configuration["Jwt:AccessTokenExpiryMinutes"] = JWT_ACCESS_TOKEN_EXPIRY_MINUTES;
}

if (Environment.GetEnvironmentVariable("JWT_REFRESH_TOKEN_EXPIRY_DAYS")is { } JWT_REFRESH_TOKEN_EXPIRY_DAYS)
{
    builder.Configuration["Jwt:RefreshTokenExpiryDays"] = JWT_REFRESH_TOKEN_EXPIRY_DAYS;
}

// Controllers - enums travel over JSON as their names ("Single"), not their numeric values.
builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
}).ConfigureApiBehaviorOptions(options =>
{
    // Model-binding and FluentValidation failures come back in the same ApiResponse
    // envelope as every other endpoint, instead of the framework's ProblemDetails shape.
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState.Where(entry => entry.Value?.Errors.Count > 0).SelectMany(entry => entry.Value!.Errors.Select(error => string.IsNullOrWhiteSpace(entry.Key) ? error.ErrorMessage : $"{entry.Key}: {error.ErrorMessage}")).ToList();
        if (context.ActionDescriptor.EndpointMetadata.OfType<StableErrorCodesAttribute>().Any())
        {
            errors.Insert(0, StableErrorCodesAttribute.ValidationFailed);
        }

        return new BadRequestObjectResult(ApiResponse<object?>.Fail("Validation failed", errors));
    };
});
// API versioning - version is carried in the URL segment: /api/v1/...
builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0);
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true;
    options.ApiVersionReader = new UrlSegmentApiVersionReader();
}).AddApiExplorer(options =>
{
    options.GroupNameFormat = "'v'VVV";
    options.SubstituteApiVersionInUrl = true;
});
// Swagger / OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "LearnAble API", Version = "v1", Description = "AI-Powered Accessible Learning & Examination System - Backend API" });
    // Allow input of a JWT access token in Swagger UI for endpoints with [Authorize].
    c.AddSecurityDefinition("TtsAgent", new OpenApiSecurityScheme { Name = "Authorization", Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header, Description = "Device endpoints only: TtsAgent followed by a space and the paired device token." });
    c.OperationFilter<LearnAble.BE.API.Authentication.TtsAgentOperationFilter>();
    c.AddSecurityDefinition(
        "Bearer",
        new OpenApiSecurityScheme { Name = "Authorization", Type = SecuritySchemeType.Http, Scheme = "Bearer", BearerFormat = "JWT", In = ParameterLocation.Header, Description = "Enter the access token; do not type 'Bearer' before it." }
    );
    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        c.IncludeXmlComments(xmlPath);
    }

    c.AddSecurityRequirement(new OpenApiSecurityRequirement { { new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }, Array.Empty<string>() } });
});
builder.Services.AddLearnAbleServices(builder.Configuration);
var accountImportProtection = builder.Services.AddDataProtection().SetApplicationName("LearnAble.AccountImports.v1");
if (builder.Configuration.GetValue<bool>("Email:Enabled") && string.IsNullOrWhiteSpace(builder.Configuration["AccountImports:KeyRingPath"]))
{
    throw new InvalidOperationException("AccountImports:KeyRingPath must point to a persistent key ring when email delivery is enabled.");
}
if (builder.Configuration["AccountImports:KeyRingPath"] is { Length: > 0 } importKeyRingPath)
{
    accountImportProtection.PersistKeysToFileSystem(new DirectoryInfo(importKeyRingPath));
}
builder.Services.AddSingleton<IAccountImportProtector, AccountImportProtector>();
builder.Services.AddSingleton<IEmailPayloadProtector, EmailPayloadProtector>();
builder.Services.AddSingleton<IFaceVectorProtector, FaceVectorProtector>();
builder.Services.AddSignalR(options =>
{
    options.MaximumReceiveMessageSize = 4096;
    options.MaximumParallelInvocationsPerClient = 1;
});
builder.Services.AddSingleton<ExamRoomSubscriptions>();
builder.Services.AddSingleton<ExamRoomRealtimeDispatcher>();
builder.Services.AddSingleton<IExamRoomChangePublisher>(services => services.GetRequiredService<ExamRoomRealtimeDispatcher>());
builder.Services.AddHostedService(services => services.GetRequiredService<ExamRoomRealtimeDispatcher>());
var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();
// JWT Authentication
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(options =>
{
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            if (context.Request.Path.StartsWithSegments(ExamRoomsHub.Path) &&
                string.IsNullOrEmpty(context.Request.Headers.Authorization))
            {
                context.Token = context.Request.Query["access_token"];
            }
            return Task.CompletedTask;
        },
        OnTokenValidated = async context =>
        {
            var principal = context.Principal!;
            var role = principal.FindFirstValue(ClaimTypes.Role);
            var universityClaim = principal.FindFirstValue("university_id");
            Guid? universityId = Guid.TryParse(universityClaim, out var parsedUniversityId) && parsedUniversityId != Guid.Empty
                ? parsedUniversityId : null;
            if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ||
                (role == "Admin" ? universityClaim is not null && universityId is null : universityId is null) ||
                principal.FindFirstValue(UniversityPrivileges.AccessVersionClaim) != UniversityPrivileges.AccessVersion)
            {
                context.Fail("Sign in again to obtain a university-scoped token.");
                return;
            }

            // Re-check current membership and role, so changed accounts cannot reuse stale claims.
            var validator = context.HttpContext.RequestServices.GetRequiredService<IUserSessionValidator>();
            var rawVersion = principal.FindFirstValue("security_version");
            if (rawVersion is not null && (!long.TryParse(rawVersion, out var parsedVersion) || parsedVersion < 0))
            {
                context.Fail("Invalid session version.");
                return;
            }
            var version = rawVersion is null ? 0 : long.Parse(rawVersion, System.Globalization.CultureInfo.InvariantCulture);
            var rawSessionId = principal.FindFirstValue("session_id");
            Guid? sessionId = null;
            if (rawSessionId is not null)
            {
                if (!Guid.TryParse(rawSessionId, out var parsedSessionId) || parsedSessionId == Guid.Empty)
                {
                    context.Fail("Invalid session.");
                    return;
                }
                sessionId = parsedSessionId;
            }
            var mustChangePassword = await validator.ValidateAsync(userId, universityId, role, version, sessionId);
            if (!mustChangePassword.HasValue)
            {
                context.Fail("The account or session has changed. Sign in again.");
                return;
            }
            var identity = (ClaimsIdentity)principal.Identity!;
            foreach (var claim in identity.FindAll("must_change_password").ToList()) identity.RemoveClaim(claim);
            identity.AddClaim(new Claim("must_change_password", mustChangePassword.Value ? "true" : "false"));
        }
    };
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = jwtSettings.Issuer,
        ValidateAudience = true,
        ValidAudience = jwtSettings.Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Secret)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };
});
builder.Services.AddAuthorization(options =>
{
    var universityPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireAssertion(context =>
        context.User.IsInRole("Admin") ||
        Guid.TryParse(context.User.FindFirstValue("university_id"), out var id) && id != Guid.Empty).Build();
    options.AddPolicy(
        UniversityPrivileges.SystemAdministrationPolicy,
        new AuthorizationPolicyBuilder().Combine(universityPolicy).RequireRole("Admin").Build()
    );
    options.DefaultPolicy = universityPolicy;
    options.FallbackPolicy = universityPolicy;
});
// FluentValidation
builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssemblyContaining<CreateUserRequestModelValidator>();
// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("ExamRoomRealtime", policy =>
    {
        var origins = builder.Configuration.GetSection("Realtime:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
        policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
    });
    options.AddPolicy("DevCors", policy =>
    {
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader().WithExposedHeaders("ETag", "Location");
    });
});
var app = builder.Build();
app.UseForwardedHeaders();
app.UseStaticFiles();
// ---------- Middleware pipeline ----------
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseMiddleware<RequestMetricsMiddleware>();
// Development enables Swagger automatically. Other environments (for example an
// EC2 test deployment) can opt in with Swagger__Enabled=true.
var swaggerEnabled = app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled");
if (swaggerEnabled)
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "LearnAble API v1");
        options.RoutePrefix = "swagger";
        options.DocumentTitle = "LearnAble API Documentation";
        options.DisplayRequestDuration();
        options.EnablePersistAuthorization();
    });
}

app.UseMiddleware<ExamRoomOriginMiddleware>();
app.UseCors("DevCors");
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseMiddleware<LearnAble.BE.API.Middleware.PasswordChangeRequiredMiddleware>();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();
app.MapHub<ExamRoomsHub>(ExamRoomsHub.Path, options => options.CloseOnAuthenticationExpiration = true)
    .RequireCors("ExamRoomRealtime");
// Health check endpoint CI/CD smoke test
app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTime.UtcNow })).AllowAnonymous();
app.MapGet("/health/ready", async (IMonitoringService monitoring, CancellationToken cancellationToken) =>
{
    var ready = await monitoring.IsReadyAsync(cancellationToken);
    return Results.Json(new { status = ready ? "healthy" : "unhealthy", timestamp = DateTime.UtcNow },
        statusCode: ready ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
}).AllowAnonymous();
app.Run();
public partial class Program
{
}
