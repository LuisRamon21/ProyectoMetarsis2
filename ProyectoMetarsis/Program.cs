using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using ProyectoMetarsis.Data;
using Twilio.AspNet.Core;

var builder = WebApplication.CreateBuilder(args);

// Registro del contexto de EF Core con SQL Server (cadena de conexión desde configuración)
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Infraestructura base de la API y documentación OpenAPI
builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Validación de firma de Twilio para asegurar que los webhooks provienen realmente de Twilio
builder.Services.AddTwilioRequestValidation(options =>
{
    options.AuthToken = builder.Configuration["Twilio:AuthToken"]
        ?? throw new InvalidOperationException("No se encontró 'Twilio:AuthToken' en la configuración.");
    options.AllowLocal = false;
});

// Configuración de encabezados reenviados para operar correctamente detrás de un proxy/reverse proxy
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                             | ForwardedHeaders.XForwardedProto
                             | ForwardedHeaders.XForwardedHost;
    // Necesario cuando se despliega detrás de un proxy/plataforma (Azure, Railway, Nginx, etc.).
    // Asegúrate de exponer la app solo detrás de un proxy de confianza.
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

// Expone la especificación OpenAPI únicamente en entorno de desarrollo
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Pipeline HTTP: encabezados reenviados, HTTPS, autorización y enrutamiento de controladores
app.UseForwardedHeaders();
app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();
