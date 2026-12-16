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

            if (!ApiKeyValida(recibida, esperada))
            {
                context.Result = new UnauthorizedObjectResult(
                    new { mensaje = "API Key administrativa invalida o ausente." });
            }
        }

        // Compara hashes SHA-256 en tiempo constante para evitar filtrado por timing attacks
        internal static bool ApiKeyValida(string? recibida, string? esperada)
        {
            if (string.IsNullOrWhiteSpace(esperada))
                return false;

            byte[] hashRecibida = SHA256.HashData(Encoding.UTF8.GetBytes(recibida ?? string.Empty));
            byte[] hashEsperada = SHA256.HashData(Encoding.UTF8.GetBytes(esperada));
            return CryptographicOperations.FixedTimeEquals(hashRecibida, hashEsperada);
        }
    }
}
