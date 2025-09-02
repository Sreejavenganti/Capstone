


using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using TaskProjectManagement.Api.Data;
using TaskProjectManagement.Api.Hubs;
using TaskProjectManagement.Api.Models;
using TaskProjectManagement.Api.Services;
using TaskProjectManagement.Api.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

// ---- Configuration
var cfg = builder.Configuration;

// ---- MVC + JSON (allow enum names like "Admin", "InProgress")
builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.PropertyNamingPolicy = null;
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

// ---- SignalR
builder.Services.AddSignalR();

// ---- Swagger (Bearer on every op)
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "TPM API", Version = "v1" });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "Enter: Bearer {your token}",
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

// ---- CORS (adjust AllowedOrigin as needed)
builder.Services.AddCors(opt =>
{
    opt.AddPolicy("Default", policy => policy
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials()
        .WithOrigins(cfg.GetValue<string>("Cors:AllowedOrigin") ?? "http://localhost:3000"));
});

// ---- EF Core
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseSqlServer(cfg.GetConnectionString("DefaultConnection")));

// ---- DI Services
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IProjectService, ProjectService>();
builder.Services.AddScoped<ITaskService, TaskService>();
builder.Services.AddScoped<ICommentService, CommentService>();
builder.Services.AddScoped<INotificationService, NotificationService>();

// Optional integrations (stubs)
builder.Services.Configure<SlackOptions>(cfg.GetSection("Slack"));
builder.Services.Configure<GoogleCalendarOptions>(cfg.GetSection("GoogleCalendar"));
builder.Services.Configure<JiraOptions>(cfg.GetSection("Jira"));
builder.Services.AddScoped<ISlackService, SlackService>();
builder.Services.AddScoped<IGoogleCalendarService, GoogleCalendarService>();
builder.Services.AddScoped<IJiraService, JiraService>();

// ---- Auth / JWT
var key = cfg["Jwt:Key"] ?? "CHANGE_THIS_IN_PROD_32+CHARS";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = cfg["Jwt:Issuer"] ?? "tpm.local",
            ValidAudience = cfg["Jwt:Audience"] ?? "tpm.local",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key))
        };

        // Helpful console messages when debugging 401s locally
        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = ctx =>
            {
                Console.WriteLine($"[JWT] Auth failed: {ctx.Exception.Message}");
                return Task.CompletedTask;
            },
            OnChallenge = ctx =>
            {
                Console.WriteLine($"[JWT] Challenge: {ctx.Error} - {ctx.ErrorDescription}");
                return Task.CompletedTask;
            },
            OnMessageReceived = context =>
            {
                // Allow SignalR access token from query string
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/notifications"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });

// ---- Authorization policies
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("ViewerOrHigher", p => p.RequireRole("Viewer", "TeamMember", "ProjectManager", "Admin"));
    options.AddPolicy("TeamMemberOrHigher", p => p.RequireRole("TeamMember", "ProjectManager", "Admin"));
    options.AddPolicy("ProjectManagerOrHigher", p => p.RequireRole("ProjectManager", "Admin"));
    options.AddPolicy("AdminOnly", p => p.RequireRole("Admin"));
});

var app = builder.Build();

// ---- Pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("Default");
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notifications");

app.Run();
