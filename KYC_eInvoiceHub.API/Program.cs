using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using FluentValidation;
using KYC_eInvoiceHub.API.Authorization;
using KYC_eInvoiceHub.API.Middleware;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.Business.Services;
using KYC_eInvoiceHub.Business.Services.Export;
using KYC_eInvoiceHub.Business.Validators;
using KYC_eInvoiceHub.DataAccess.Context;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// ─── Kestrel Security Limits (remove Server header, cap request body at 10 MB) ─
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 10 * 1024 * 1024;
});

// ─── Database ─────────────────────────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ─── JWT Bearer Authentication & Authorization ────────────────────────────────
var jwtSection = builder.Configuration.GetSection("Jwt");
var jwtKey = jwtSection["Key"] ?? throw new InvalidOperationException("Jwt:Key is not configured.");
if (Encoding.UTF8.GetByteCount(jwtKey) < 32)
{
    throw new InvalidOperationException("Jwt:Key must be at least 32 bytes (256 bits).");
}
var jwtIssuer = jwtSection["Issuer"] ?? "KYC_eInvoiceHub.API";
var jwtAudience = jwtSection["Audience"] ?? "KYC_eInvoiceHub.Frontend";

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.Zero
        };

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var role = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
                if (string.Equals(role, Policies.RoleAdmin, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(role, Policies.RoleUser, StringComparison.OrdinalIgnoreCase))
                {
                    var idVal = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                    if (!int.TryParse(idVal, out var adminId))
                    {
                        context.Fail("Invalid admin token claims.");
                        return;
                    }

                    // Single lightweight AsNoTracking PK seek (IsActive + Role only) so demotion or deactivation takes effect immediately
                    var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                    var current = await db.AdminUsers
                        .AsNoTracking()
                        .Where(a => a.AdminUserId == adminId)
                        .Select(a => new { a.IsActive, a.Role })
                        .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

                    if (current != null &&
                        (!current.IsActive || !string.Equals(current.Role.ToString(), role, StringComparison.OrdinalIgnoreCase)))
                    {
                        context.HttpContext.Items["AuthFailureCode"] = "SESSION_OUTDATED";
                        context.Fail("SESSION_OUTDATED");
                    }
                }
            },
            OnChallenge = async context =>
            {
                if (context.HttpContext.Items.TryGetValue("AuthFailureCode", out var codeObj) &&
                    codeObj is string failureCode &&
                    failureCode == "SESSION_OUTDATED")
                {
                    context.HandleResponse();
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.ContentType = "application/json";
                    var payload = JsonSerializer.Serialize(new
                    {
                        code = "SESSION_OUTDATED",
                        message = "Your access changed. Please sign in again."
                    });
                    await context.Response.WriteAsync(payload);
                }
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();

    options.AddPolicy(Policies.AdminPortalAccess, policy =>
        policy.RequireRole(Policies.RoleAdmin, Policies.RoleUser));

    options.AddPolicy(Policies.AdminOnly, policy =>
        policy.RequireRole(Policies.RoleAdmin));

    options.AddPolicy(Policies.RequirePasswordChanged, policy =>
        policy.Requirements.Add(new PasswordChangedRequirement()));
});
builder.Services.AddSingleton<IAuthorizationHandler, PasswordChangedHandler>();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, RbacAuthorizationMiddlewareResultHandler>();

// ─── Built-in Rate Limiting ───────────────────────────────────────────────────
var authPermitLimit = int.TryParse(builder.Configuration["RateLimiting:AuthPermitLimit"], out var apl) ? apl : 20;
var uploadPermitLimit = int.TryParse(builder.Configuration["RateLimiting:UploadPermitLimit"], out var upl) ? upl : 30;
var exportPermitLimit = int.TryParse(builder.Configuration["RateLimiting:ExportPermitLimit"], out var epl) ? epl : ExcelExportDefaults.DefaultExportRateLimitPerMinute;

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddFixedWindowLimiter("auth-strict", limiter =>
    {
        limiter.PermitLimit = authPermitLimit;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });

    options.AddFixedWindowLimiter("upload-limit", limiter =>
    {
        limiter.PermitLimit = uploadPermitLimit;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });

    options.AddPolicy("export", httpContext =>
    {
        var userKey = httpContext.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
            ?? httpContext.Connection.RemoteIpAddress?.ToString()
            ?? "anonymous";
        var roleKey = httpContext.User?.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "anon";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"export:{roleKey}:{userKey}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = exportPermitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
});

// ─── Application Services ─────────────────────────────────────────────────────
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ISupplierAccountService, SupplierAccountService>();
builder.Services.AddScoped<IFormProgressService, FormProgressService>();
builder.Services.AddScoped<IExcelExportService, ExcelExportService>();
builder.Services.AddScoped<ISectionService<KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections.HeaderSectionDto>, KYC_eInvoiceHub.Business.Services.Sections.HeaderSectionService>();
builder.Services.AddScoped<ISectionService<KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections.SectionA1Dto>, KYC_eInvoiceHub.Business.Services.Sections.SectionA1Service>();
builder.Services.AddScoped<ISectionService<KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections.SectionA2Dto>, KYC_eInvoiceHub.Business.Services.Sections.SectionA2Service>();
builder.Services.AddScoped<ISectionService<KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections.SectionA3Dto>, KYC_eInvoiceHub.Business.Services.Sections.SectionA3Service>();
builder.Services.AddScoped<ISectionService<KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections.SectionBDto>, KYC_eInvoiceHub.Business.Services.Sections.SectionBService>();
builder.Services.AddScoped<ISectionService<KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections.SectionCDto>, KYC_eInvoiceHub.Business.Services.Sections.SectionCService>();
builder.Services.AddScoped<ISectionService<KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections.SectionDDto>, KYC_eInvoiceHub.Business.Services.Sections.SectionDService>();
builder.Services.AddScoped<ISectionService<KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections.SectionEDto>, KYC_eInvoiceHub.Business.Services.Sections.SectionEService>();
builder.Services.AddScoped<ISectionService<KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections.SectionFDto>, KYC_eInvoiceHub.Business.Services.Sections.SectionFService>();
builder.Services.AddScoped<ISectionService<KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections.SectionHDto>, KYC_eInvoiceHub.Business.Services.Sections.SectionHService>();
builder.Services.AddScoped<IFileStorageService, LocalFileStorageService>();
builder.Services.AddScoped<IVirusScanner, NoOpVirusScanner>();
builder.Services.AddScoped<IDocumentRequirementService, DocumentRequirementService>();
builder.Services.AddScoped<IDocumentService, DocumentService>();
builder.Services.AddScoped<ISubmissionSnapshotStore, EfSubmissionSnapshotStore>();
builder.Services.AddScoped<ISubmissionService, SubmissionService>();
builder.Services.AddScoped<IAdminVerificationService, KYC_eInvoiceHub.Business.Services.Admin.AdminVerificationService>();
builder.Services.AddScoped<IAdminUserService, KYC_eInvoiceHub.Business.Services.Admin.AdminUserService>();
builder.Services.AddValidatorsFromAssemblyContaining<CreateSupplierValidator>();
builder.Services.AddValidatorsFromAssemblyContaining<KYC_eInvoiceHub.Business.Validators.Sections.HeaderSectionValidator>();

// ─── Controllers ─────────────────────────────────────────────────────────────
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.WriteIndented = true;
    });

// ─── Swagger / OpenAPI (Development only) ────────────────────────────────────
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Supplier KYC & UAE e-Invoicing API",
        Version = "v1",
        Description = "ASP.NET Core Web API for Safari Hypermarket LLC Supplier KYC & UAE e-Invoicing Data Collection System"
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT token. Example: eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9..."
    });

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

// ─── CORS (explicit origins, methods, headers; no wildcard) ──────────────────
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? new[] { "http://localhost:5173" };

builder.Services.AddCors(options =>
{
    options.AddPolicy("ReactFrontend", policy =>
        policy.WithOrigins(allowedOrigins)
              .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
              .WithHeaders("Authorization", "Content-Type", "Accept"));
});

var app = builder.Build();

// ─── Security Headers & Global Exception Handling ────────────────────────────
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<GlobalExceptionMiddleware>();

// ─── Middleware Pipeline ──────────────────────────────────────────────────────
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Supplier KYC & UAE e-Invoicing API v1");
        c.RoutePrefix = "swagger";
    });
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseCors("ReactFrontend");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();

app.Run();

// Exposes the entry point to WebApplicationFactory<Program> in integration tests.
public partial class Program { }
