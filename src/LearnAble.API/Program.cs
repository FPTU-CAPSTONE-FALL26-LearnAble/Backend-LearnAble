using LearnAble.BE.Services.Exams;
using LearnAble.BE.Services.Materials;
using LearnAble.BE.Services.Audio;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.API.Tenancy;
using LearnAble.BE.Services.Exceptions;
using Asp.Versioning;
using FluentValidation;
using FluentValidation.AspNetCore;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Validators;
using Microsoft.AspNetCore.Mvc;
using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using DotNetEnv;

// ---------- Services ----------

// Load file .env from root solution 
Env.Load(Path.Combine(Directory.GetCurrentDirectory(), "..", "..", ".env"));

var builder = WebApplication.CreateBuilder(args);

// Build connection string 
var dbHost = Environment.GetEnvironmentVariable("DB_HOST");
var dbPort = Environment.GetEnvironmentVariable("DB_PORT");
var dbName = Environment.GetEnvironmentVariable("DB_NAME");
var dbUser = Environment.GetEnvironmentVariable("DB_USER");
var dbPassword = Environment.GetEnvironmentVariable("DB_PASSWORD");

var connectionString = $"Host={dbHost};Port={dbPort};Database={dbName};Username={dbUser};Password={dbPassword};SSL Mode=Require;Trust Server Certificate=true";
builder.Configuration["ConnectionStrings:DefaultConnection"] = connectionString;

// Override config Jwt from .env
builder.Configuration["Jwt:Secret"] = Environment.GetEnvironmentVariable("JWT_SECRET");
builder.Configuration["Jwt:Issuer"] = Environment.GetEnvironmentVariable("JWT_ISSUER");
builder.Configuration["Jwt:Audience"] = Environment.GetEnvironmentVariable("JWT_AUDIENCE");
builder.Configuration["Jwt:AccessTokenExpiryMinutes"] = Environment.GetEnvironmentVariable("JWT_ACCESS_TOKEN_EXPIRY_MINUTES");
builder.Configuration["Jwt:RefreshTokenExpiryDays"] = Environment.GetEnvironmentVariable("JWT_REFRESH_TOKEN_EXPIRY_DAYS");

// Controllers - enums travel over JSON as their names ("Single"), not their numeric values.
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        // Model-binding and FluentValidation failures come back in the same ApiResponse
        // envelope as every other endpoint, instead of the framework's ProblemDetails shape.
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState
                .Where(entry => entry.Value?.Errors.Count > 0)
                .SelectMany(entry => entry.Value!.Errors.Select(error =>
                    string.IsNullOrWhiteSpace(entry.Key)
                        ? error.ErrorMessage
                        : $"{entry.Key}: {error.ErrorMessage}"))
                .ToList();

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
})
.AddApiExplorer(options =>
{
    options.GroupNameFormat = "'v'VVV";
    options.SubstituteApiVersionInUrl = true;
});

// Swagger / OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "LearnAble API",
        Version = "v1",
        Description = "AI-Powered Accessible Learning & Examination System - Backend API"
    });

    // Allow input of a JWT access token in Swagger UI for endpoints with [Authorize].
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter the access token; do not type 'Bearer' before it."
    });
    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        c.IncludeXmlComments(xmlPath);
    }

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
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

// EF Core - SQL Server, connection string read from appsettings / user-secrets / env var
builder.Services.AddDbContext<LearnAbleDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUniversityContext, HttpUniversityContext>();
builder.Services.AddScoped(typeof(IAuthenticationRepository<>), typeof(AuthenticationRepository<>));

builder.Services.Configure<S3AudioSettings>(options =>
{
    options.BucketName = builder.Configuration["AWS_S3_BUCKET"] ?? "learnanble";
    options.Region = builder.Configuration["AWS_REGION"] ?? "ap-southeast-2";
    options.KeyPrefix = builder.Configuration["AWS_S3_AUDIO_PREFIX"] ?? "audio";
});
builder.Services.AddSingleton<S3AudioObjectStorage>();
builder.Services.AddSingleton<IAudioObjectStorage>(sp => sp.GetRequiredService<S3AudioObjectStorage>());
builder.Services.AddSingleton<IMaterialObjectStorage>(sp => sp.GetRequiredService<S3AudioObjectStorage>());
builder.Services.Configure<S3MaterialSettings>(options =>
{
    options.BucketName = builder.Configuration["AWS_S3_BUCKET"] ?? "learnanble";
    options.KeyPrefix = builder.Configuration["AWS_S3_MATERIAL_PREFIX"] ?? "material";
});
builder.Services.AddScoped<IMaterialAccessContext, HttpMaterialAccessContext>();
builder.Services.AddScoped<IQuestionAudioService, QuestionAudioService>();
builder.Services.AddSingleton<IExamObjectStorage>(sp => sp.GetRequiredService<S3AudioObjectStorage>());
builder.Services.Configure<S3ExamSettings>(options =>
{
    options.BucketName = builder.Configuration["AWS_S3_BUCKET"] ?? "learnanble";
    options.KeyPrefix = builder.Configuration["AWS_S3_EXAM_PREFIX"] ?? "exam";
});
builder.Services.AddScoped<IExamAuthoringRepository, ExamAuthoringRepository>();
builder.Services.AddScoped<IExamAuthoringService, ExamAuthoringService>();

// Repository & Service DI (pattern 3-layer)
builder.Services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IUniversityService, UniversityService>();
builder.Services.AddScoped<IQuestionService, QuestionService>();
builder.Services.AddScoped<IQuestionAccessContext, HttpQuestionAccessContext>();
builder.Services.AddScoped<IQuestionOptionService, QuestionOptionService>();
builder.Services.AddScoped<IDepartmentService, DepartmentService>();
builder.Services.AddScoped<IMajorService, MajorService>();
builder.Services.AddScoped<ICurriculumService, CurriculumService>();
builder.Services.AddScoped<ISubjectService, SubjectService>();
builder.Services.AddScoped<ITopicService, TopicService>();
builder.Services.AddScoped<ISemesterService, SemesterService>();
builder.Services.AddScoped<ILearningMaterialService, LearningMaterialService>();
builder.Services.AddScoped<ILecturerProfileService, LecturerProfileService>();
builder.Services.AddScoped<IStudentProfileService, StudentProfileService>();

// Bind config Jwt from appsettings to JwtSettings
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("Jwt"));
var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();

// Auth service DI
builder.Services.AddScoped<IJwtService, JwtService>();
builder.Services.AddScoped<IAuthService, AuthService>();

// JWT Authentication
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var principal = context.Principal!;
            if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                || !Guid.TryParse(principal.FindFirstValue("university_id"), out var universityId)
                || universityId == Guid.Empty
                || !bool.TryParse(principal.FindFirstValue(UniversityPrivileges.SuperAdminClaim), out var isSuperAdmin))
            {
                context.Fail("Sign in again to obtain a university-scoped token.");
                return;
            }
            // Re-check current membership and role, so changed accounts cannot reuse stale claims.
            var db = context.HttpContext.RequestServices.GetRequiredService<LearnAbleDbContext>();
            var user = await db.AppUsers.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(u => u.UserId == userId, context.HttpContext.RequestAborted);
            if (user is null || user.Status != LearnAble.BE.Repositories.Enums.UserStatus.Active
                || user.UniversityId != universityId || user.Role.ToString() != principal.FindFirstValue(ClaimTypes.Role)
                || user.IsSuperAdmin != isSuperAdmin
                || (user.IsSuperAdmin && user.Role != LearnAble.BE.Repositories.Enums.UserRole.Admin))
                context.Fail("The account or university membership has changed.");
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
    var universityPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireAssertion(context => Guid.TryParse(context.User.FindFirstValue("university_id"), out var id) && id != Guid.Empty)
        .Build();
    options.AddPolicy(UniversityPrivileges.SystemAdministrationPolicy,
        new AuthorizationPolicyBuilder().Combine(universityPolicy)
            .RequireRole("Admin").RequireClaim(UniversityPrivileges.SuperAdminClaim, "true").Build());
    options.DefaultPolicy = universityPolicy;
    options.FallbackPolicy = universityPolicy;
});
// FluentValidation
builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssemblyContaining<CreateUserRequestModelValidator>();

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("DevCors", policy =>
    {
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader().WithExposedHeaders("ETag", "Location");
    });
});

var app = builder.Build();

// ---------- Middleware pipeline ----------
app.Use(async (context, next) =>
{
    try { await next(context); }
    catch (ExamAuthoringException exception)
    {
        context.Response.StatusCode = exception.Error switch
        {
            ExamError.NotFound => StatusCodes.Status404NotFound,
            ExamError.Conflict => StatusCodes.Status409Conflict,
            ExamError.PreconditionRequired => StatusCodes.Status428PreconditionRequired,
            ExamError.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
            _ => StatusCodes.Status400BadRequest
        };
        await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
    }
    catch (Exception exception) when (exception.GetBaseException() is Npgsql.PostgresException { SqlState: "40001" or "40P01" })
    {
        context.Response.StatusCode = StatusCodes.Status412PreconditionFailed;
        await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail("Concurrent transaction changed the exam. Reload and retry."));
    }
    catch (DocumentParserUnavailableException exception)
    {
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
    }
    catch (AudioStorageException exception)
    {
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
    }
    catch (MaterialConflictException exception)
    {
        context.Response.StatusCode = StatusCodes.Status409Conflict;
        await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
    }
    catch (AudioConflictException exception)
    {
        context.Response.StatusCode = StatusCodes.Status409Conflict;
        await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
    }
    catch (Exception exception) when (exception is UniversityAccessException or EntityNotFoundException or InvalidRequestException)
    {
        context.Response.StatusCode = exception is EntityNotFoundException ? StatusCodes.Status404NotFound : StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception is EntityNotFoundException
            ? "Related resource not found in the university." : exception.Message));
    }
});

// Development enables Swagger automatically. Other environments (for example an
// EC2 test deployment) can opt in with Swagger__Enabled=true.
var swaggerEnabled = app.Environment.IsDevelopment()
    || app.Configuration.GetValue<bool>("Swagger:Enabled");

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

app.UseCors("DevCors");
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Health check endpoint CI/CD smoke test
app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTime.UtcNow })).AllowAnonymous();

app.Run();


public partial class Program { }
