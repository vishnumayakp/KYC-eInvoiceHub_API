using System.Text;
using System.Text.Json;
using FluentValidation;
using KYC_eInvoiceHub.API.Authorization;
using KYC_eInvoiceHub.API.Data;
using KYC_eInvoiceHub.API.Middleware;
using KYC_eInvoiceHub.Business.DTOs.Admin;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.Business.Services;
using KYC_eInvoiceHub.Business.Validators;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Interfaces;
using KYC_eInvoiceHub.DataAccess.Repositories;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// ─── Database ─────────────────────────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ─── JWT Bearer Authentication & Authorization ────────────────────────────────
var jwtSection = builder.Configuration.GetSection("Jwt");
var jwtKey = jwtSection["Key"] ?? throw new InvalidOperationException("Jwt:Key is not configured.");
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
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.Zero
        };

        options.Events = new JwtBearerEvents
        {
            OnForbidden = async context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json";
                var payload = JsonSerializer.Serialize(new
                {
                    code = "PASSWORD_CHANGE_REQUIRED",
                    message = "You must change your default password before accessing this resource."
                });
                await context.Response.WriteAsync(payload);
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("RequirePasswordChanged", policy =>
        policy.Requirements.Add(new PasswordChangedRequirement()));
});
builder.Services.AddSingleton<IAuthorizationHandler, PasswordChangedHandler>();

// ─── Application Services ─────────────────────────────────────────────────────
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<ISupplierAccountService, SupplierAccountService>();
builder.Services.AddScoped<IFormProgressService, FormProgressService>();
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
builder.Services.AddScoped<IDocumentRequirementService, DocumentRequirementService>();
builder.Services.AddScoped<IDocumentService, DocumentService>();
builder.Services.AddSingleton<ISubmissionSnapshotStore>(InMemorySubmissionSnapshotStore.Default);
builder.Services.AddScoped<ISubmissionService, SubmissionService>();
builder.Services.AddScoped<IAdminVerificationService, KYC_eInvoiceHub.Business.Services.Admin.AdminVerificationService>();
builder.Services.AddValidatorsFromAssemblyContaining<CreateSupplierValidator>();
builder.Services.AddValidatorsFromAssemblyContaining<KYC_eInvoiceHub.Business.Validators.Sections.HeaderSectionValidator>();

// Existing sample registrations:
builder.Services.AddScoped<IEmployeeRepository, EmployeeRepository>();
builder.Services.AddScoped<IEmployeeService, EmployeeService>();

// Phase 4+: SupplierManagementService, ExcelImportService
// Phase 7+: SupplierFormService, SectionValidationService
// Phase 8+: DocumentStorageService
// Phase 11+: AdminVerificationService

// ─── Controllers ─────────────────────────────────────────────────────────────
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.WriteIndented = true;
    });

// ─── Swagger / OpenAPI with JWT Bearer Security Definition ───────────────────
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

// ─── CORS ─────────────────────────────────────────────────────────────────────
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? new[] { "http://localhost:5173", "http://localhost:3000" };

builder.Services.AddCors(options =>
{
    options.AddPolicy("ReactFrontend", policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

// ─── Seed Initial Admin User ──────────────────────────────────────────────────
await AdminSeeder.SeedAsync(app.Services);

// ─── Global Exception Handling Middleware ─────────────────────────────────────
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

app.UseHttpsRedirection();
app.UseCors("ReactFrontend");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

// Exposes the entry point to WebApplicationFactory<Program> in integration tests.
public partial class Program { }
