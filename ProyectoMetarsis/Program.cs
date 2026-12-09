using Microsoft.AspNetCore.HttpOverrides;
using Twilio.AspNet.Core;
using Microsoft.EntityFrameworkCore;
using ProyectoMetarsis.Data;



var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddControllers();


builder.Services.AddOpenApi();


builder.Services.AddTwilioRequestValidation(options =>
{
    options.AuthToken = builder.Configuration["Twilio:AuthToken"]
        ?? throw new InvalidOperationException("No se encontró 'Twilio:AuthToken' en la configuración.");
    options.AllowLocal = false;
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                             | ForwardedHeaders.XForwardedProto
                             | ForwardedHeaders.XForwardedHost;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});



var app = builder.Build();

if (app.Environment.IsDevelopment())
{

    app.MapOpenApi();
}

app.UseForwardedHeaders();
app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();
