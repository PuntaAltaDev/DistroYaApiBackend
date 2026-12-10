using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Azure.NotificationHubs;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Identity.Web;
using System.IdentityModel.Tokens.Jwt;
using System.Text.Json;


// Evita que .NET renombre los claims del JWT (vital para que lea "roles" y "name" tal como vienen)
JwtSecurityTokenHandler.DefaultInboundClaimTypeMap.Clear();

var builder = WebApplication.CreateBuilder(args);

// 1. Autenticación con Microsoft Entra External ID (CIAM)
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"));
// 2. Políticas de Autorización basadas en Roles y Claims de Aplicación ('azp')
builder.Services.AddAuthorization(options =>
{
    // Política para la app móvil/web de Clientes
     options.AddPolicy("RequireClient", policy =>
        policy.RequireAssertion(context =>
        {
            var clientAppId = builder.Configuration["AzureAd:ClientAppClientId"];
            
            // Buscamos el claim "azp" (o "appid" por si acaso)
            var azpClaim = context.User.FindFirst("azp")?.Value 
                        ?? context.User.FindFirst("appid")?.Value;

            // Imprime en la consola de depuración de Visual Studio / Terminal
            System.Diagnostics.Debug.WriteLine($"[Auth Debug] Token azp: '{azpClaim}' | Configured ClientAppId: '{clientAppId}'");

            return !string.IsNullOrEmpty(azpClaim) && azpClaim.Equals(clientAppId, StringComparison.OrdinalIgnoreCase);
        }
        ));

    

    // Política para la app móvil/web de Proveedores
    options.AddPolicy("RequireProvider", policy =>
       policy.RequireAssertion(context =>
        {
            var providerAppId = builder.Configuration["AzureAd:ProviderAppClientId"];
            
            // Buscamos el claim "azp" (o "appid" por si acaso)
            var azpClaim = context.User.FindFirst("azp")?.Value 
                        ?? context.User.FindFirst("appid")?.Value;
            return !string.IsNullOrEmpty(azpClaim) && azpClaim.Equals(providerAppId, StringComparison.OrdinalIgnoreCase);
        }
        ));

    // Política para Administradores (vía roles configurados en Entra ID)
    options.AddPolicy("RequireAdmin", policy =>
        policy.RequireRole("admin"));
});

// 3. Health Checks para validar credenciales y conectividad con Azure SQL
builder.Services.AddHealthChecks()
    // 1. Azure SQL Database
    .AddSqlServer(
        connectionString: builder.Configuration.GetConnectionString("DefaultConnection")!,
        name: "Azure SQL Database",
        tags: ["db", "sql", "ready"]
    )
    
    // 2. Azure Blob Storage (Health Check personalizado)
    .AddCheck("Azure Blob Storage", () =>
    {
        try
        {
            var connString = builder.Configuration["AzureStorage:ConnectionString"];
            if (string.IsNullOrEmpty(connString))
            {
                return HealthCheckResult.Unhealthy("Azure Blob Storage connection string is missing.");
            }

            var blobServiceClient = new BlobServiceClient(connString);
            var accountInfo = blobServiceClient.GetAccountInfo();

            return accountInfo != null 
                ? HealthCheckResult.Healthy("Blob Storage is accessible.") 
                : HealthCheckResult.Unhealthy("Failed to retrieve Blob Storage account info.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Blob Storage check failed", ex);
        }
    }, tags: ["storage", "ready"])

    // 3. Azure Notification Hubs (Health Check personalizado)
    .AddCheck("Azure Notification Hub", () =>
    {
        try
        {
            var connString = builder.Configuration["NotificationHub:ConnectionString"];
            var hubName = builder.Configuration["NotificationHub:HubName"];
            
            if (string.IsNullOrEmpty(connString) || string.IsNullOrEmpty(hubName))
            {
                return HealthCheckResult.Unhealthy("Notification Hub configuration is missing.");
            }

            var client = NotificationHubClient.CreateClientFromConnectionString(connString, hubName);
            return client != null 
                ? HealthCheckResult.Healthy("Notification Hub client initialized successfully.") 
                : HealthCheckResult.Unhealthy("Failed to initialize Notification Hub client.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Notification Hub check failed", ex);
        }
    }, tags: ["notifications", "ready"]);

// 4. Configuración de CORS para el Frontend (Azure Static Web Apps)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowSWA", policy =>
    {
        policy.WithOrigins("https://wonderful-tree-068f6d40f.6.azurestaticapps.net")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddControllers();

// 5. OpenAPI nativo de .NET 10
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi(); 

var app = builder.Build();

// Pipeline HTTP
if (app.Environment.IsDevelopment())
{
    // Habilita el punto de finalización de OpenAPI / Swagger nativo en .NET 10
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseCors("AllowSWA");

app.UseAuthentication();
app.UseAuthorization();

// 6. Endpoint de Health Check detallado
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        var response = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                exception = e.Value.Exception?.Message,
                duration = e.Value.Duration.ToString()
            }),
            totalDuration = report.TotalDuration.ToString()
        };
        await context.Response.WriteAsync(JsonSerializer.Serialize(response));
    }
});

app.MapControllers();

app.Run();