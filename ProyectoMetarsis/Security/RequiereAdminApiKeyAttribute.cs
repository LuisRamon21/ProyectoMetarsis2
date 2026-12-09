using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ProyectoMetarsis.Security
{
    // Exige el encabezado X-Admin-Api-Key antes de ejecutar el endpoint
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class RequiereAdminApiKeyAttribute : Attribute, IAuthorizationFilter
    {
        public void OnAuthorization(AuthorizationFilterContext context)
        {
            var config = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
            string? esperada = config["Seguridad:AdminApiKey"];
            string recibida = context.HttpContext.Request.Headers["X-Admin-Api-Key"].ToString();

            // Si no hay clave configurada, se rechaza todo
            if (string.IsNullOrWhiteSpace(esperada) ||
                !CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(recibida), Encoding.UTF8.GetBytes(esperada)))
            {
                context.Result = new UnauthorizedObjectResult(
                    new { mensaje = "API Key administrativa inválida o ausente." });
            }
        }
    }
}
