
using System.Text;
using System.Xml.Serialization;

using CreditosApi.Data;
using CreditosApi.Services;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

// ======================================================
// CONFIGURACIÓN INICIAL
// ======================================================

var builder = WebApplication.CreateBuilder(args);
// ======================================================
// RATE LIMITING - PROTECCIÓN DE INICIOS DE SESIÓN
// ======================================================


builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode =
        StatusCodes.Status429TooManyRequests;

    // Solicitudes OTP: máximo 10 cada 2 minutos.
    options.AddPolicy("SolicitarCodigoOTP", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey:
                httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(2),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    // Verificaciones OTP: máximo 10 cada 2 minutos.
    options.AddPolicy("VerificarCodigoOTP", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey:
                httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(2),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    // Login del propietario: máximo 5 cada minuto.
    options.AddPolicy("LoginPropietario", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey:
                httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    // Login del cliente: máximo 5 cada minuto.
    options.AddPolicy("LoginCliente", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey:
                httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

// ======================================================
// BASE DE DATOS - SQL SERVER
// ======================================================

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

// ======================================================
// CORS
// ======================================================

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod()
    );
});

// ======================================================
// AUTENTICACIÓN JWT
// ======================================================

// Obtener configuración JWT
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException(
        "No se ha configurado Jwt:Key."
    );

var jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException(
        "No se ha configurado Jwt:Issuer."
    );

var jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException(
        "No se ha configurado Jwt:Audience."
    );

// Validar que la clave tenga al menos 256 bits
if (Encoding.UTF8.GetByteCount(jwtKey) < 32)
{
    throw new InvalidOperationException(
        "La clave JWT debe tener al menos 32 bytes."
    );
}

// Configurar autenticación
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme =
            JwtBearerDefaults.AuthenticationScheme;

        options.DefaultChallengeScheme =
            JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                // Validar emisor
                ValidateIssuer = true,
                ValidIssuer = jwtIssuer,

                // Validar audiencia
                ValidateAudience = true,
                ValidAudience = jwtAudience,

                // Validar expiración
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromMinutes(1),

                // Validar firma del token
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(jwtKey)
                )
            };
    });

// Configurar autorización
builder.Services.AddAuthorization();

// ======================================================
// CONTROLADORES
// ======================================================

builder.Services.AddControllers();

// ======================================================
// SERVICIO AWS REKOGNITION
// ======================================================

builder.Services.AddScoped<AwsRekognitionService>();
// ======================================================
// SERVICIO DE CORREO - GMAIL
// ======================================================

builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<OtpService>();

// ======================================================
// SWAGGER
// ======================================================

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Description = "Introduce el token JWT. Ejemplo: Bearer {token}"
    });

    options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// ======================================================
// ONESIGNAL / NOTIFICACIONES
// ======================================================

builder.Services.AddHttpClient<NotificacionesService>();

builder.Services.AddScoped<NotificacionesService>();

// ======================================================
// SERVICIO EN SEGUNDO PLANO - RECORDATORIOS
// ======================================================

builder.Services.AddHostedService<RecordatorioBackgroundService>();

// ======================================================
// CONSTRUIR APLICACIÓN
// ======================================================

var app = builder.Build();

// ======================================================
// SWAGGER
// ======================================================

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// ======================================================
// MIDDLEWARE
// ======================================================

app.UseCors("AllowAll");

app.UseHttpsRedirection();
app.UseRateLimiter();
// IMPORTANTE:
// Primero autenticación y después autorización.
app.UseAuthentication();

app.UseAuthorization();

// ======================================================
// MAPEAR CONTROLADORES
// ======================================================

app.MapControllers();

// ======================================================
// EJECUTAR APLICACIÓN
// ======================================================

app.Run();
