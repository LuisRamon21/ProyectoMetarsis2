using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ProyectoMetarsis.Data;
using ProyectoMetarsis.Dtos;
using ProyectoMetarsis.Models;
using ProyectoMetarsis.Security;
using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace ProyectoMetarsis.Controllers
{
    // Endpoints administrativos protegidos para gestionar psicólogos y su disponibilidad
    [ApiController]
    [Route("api/[controller]")]
    public class ProfesionalesController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<ProfesionalesController> _logger;
        private readonly string _llaveBlindIndex;
        private readonly string _adminApiKey;

        public ProfesionalesController(
            ApplicationDbContext context,
            IConfiguration config,
            ILogger<ProfesionalesController> logger)
        {
            _context = context;
            _logger = logger;
            // Llave HMAC para calcular el Blind Index de búsqueda sin exponer números en texto plano
            _llaveBlindIndex = config["Seguridad:LlaveBlindIndex"]
                ?? throw new InvalidOperationException("No se encontró 'Seguridad:LlaveBlindIndex' en la configuración.");
            // Clave administrativa requerida en el encabezado X-Admin-Api-Key
            _adminApiKey = config["Seguridad:AdminApiKey"]
                ?? throw new InvalidOperationException("No se encontró 'Seguridad:AdminApiKey' en la configuración.");
        }

        // Actualiza el estado de disponibilidad de un profesional existente
        [HttpPatch("{id:int}/disponibilidad")]
        public async Task<IActionResult> ActualizarDisponibilidad(
            int id,
            [FromBody] ActualizarDisponibilidadDto dto)
        {
            // Verifica autorización administrativa antes de modificar datos
            if (!Request.Headers.TryGetValue("X-Admin-Api-Key", out var apiKeyRecibida) ||
                !ClaveCoincide(apiKeyRecibida.ToString(), _adminApiKey))
            {
                return Unauthorized(new { mensaje = "API Key administrativa inválida o ausente." });
            }

            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var profesional = await _context.Profesionales.FindAsync(id);
            if (profesional == null)
                return NotFound(new { mensaje = $"No se encontró un profesional con Id {id}." });

            profesional.EstaDisponible = dto.EstaDisponible;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Error al actualizar disponibilidad del ProfesionalId: {Id}", id);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { mensaje = "No se pudo actualizar la disponibilidad del profesional." });
            }

            return Ok(new
            {
                profesional.Id,
                profesional.Nombre,
                profesional.EstaDisponible,
                profesional.CargaTrabajo
            });
        }

        // Registra un nuevo profesional validando duplicados mediante Blind Index
        [HttpPost]
        public async Task<IActionResult> CrearProfesional([FromBody] CrearProfesionalDto dto)
        {
            // Verifica autorización administrativa antes de crear registros
            if (!Request.Headers.TryGetValue("X-Admin-Api-Key", out var apiKeyRecibida) ||
                !ClaveCoincide(apiKeyRecibida.ToString(), _adminApiKey))
            {
                return Unauthorized(new { mensaje = "API Key administrativa inválida o ausente." });
            }

            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            string telefonoNormalizado = dto.NumeroTelefono.Trim();
            string? hash = CriptografiaHelper.GenerarBlindIndex(telefonoNormalizado, _llaveBlindIndex);

            if (string.IsNullOrEmpty(hash))
                return BadRequest(new { mensaje = "El número de teléfono no es válido." });

            // Busca duplicados consultando el hash determinista (Blind Index)
            bool yaExiste = await _context.Profesionales
                .AnyAsync(p => p.NumeroTelefonoHash == hash);

            if (yaExiste)
                return Conflict(new { mensaje = "Ya existe un profesional registrado con ese número de teléfono." });

            var profesional = new Profesional
            {
                Nombre = dto.Nombre.Trim(),
                NumeroTelefono = telefonoNormalizado, // Se cifra con AES-256 al guardar
                NumeroTelefonoHash = hash,            // HMAC-SHA256 para búsquedas
                Especialidad = dto.Especialidad.Trim(),
                Idioma = string.IsNullOrWhiteSpace(dto.Idioma) ? "Español" : dto.Idioma.Trim(),
                EstaDisponible = dto.EstaDisponible,
                CargaTrabajo = 0
            };

            try
            {
                _context.Profesionales.Add(profesional);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Error al guardar el nuevo profesional en la base de datos.");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { mensaje = "No se pudo guardar el profesional." });
            }

            return CreatedAtAction(nameof(CrearProfesional), new { id = profesional.Id }, new
            {
                profesional.Id,
                profesional.Nombre,
                profesional.Especialidad,
                profesional.Idioma,
                profesional.EstaDisponible,
                profesional.CargaTrabajo
            });
        }

        // Compara claves en tiempo constante para mitigar ataques de temporización (timing attacks)
        private static bool ClaveCoincide(string recibida, string esperada)
        {
            byte[] a = Encoding.UTF8.GetBytes(recibida);
            byte[] b = Encoding.UTF8.GetBytes(esperada);
            return CryptographicOperations.FixedTimeEquals(a, b);
        }
    }
}
