using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProyectoMetarsis.Data;
using ProyectoMetarsis.Security;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace ProyectoMetarsis.Controllers
{
    // Controlador REST para consultar y tomar expedientes en espera de asignación
    [ApiController]
    [RequiereAdminApiKey]
    [Route("api/[controller]")]
    public class ExpedienteController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public ExpedienteController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Devuelve los expedientes pendientes ordenados por prioridad (ALTA -> MEDIA -> BAJA) y antigüedad
        [HttpGet("pendientes")]
        public async Task<IActionResult> ObtenerCasosPendientes()
        {
            var casosPendientes = await _context.Expedientes
                .Where(e => e.Estatus == "Esperando asignación")
                .Select(e => new
                {
                    e.Id,
                    e.FechaHoraRecepcion,
                    e.Estatus,
                    e.PasoTriage,
                    e.Categoria,
                    e.SentimientoActual,
                    e.EsUrgente,
                    e.Prioridad,
                    e.ProfesionalAsignadoId
                })
                .ToListAsync();

            var casosOrdenados = casosPendientes
                .OrderBy(e => e.Prioridad == "ALTA" ? 1 : (e.Prioridad == "MEDIA" ? 2 : 3))
                .ThenBy(e => e.FechaHoraRecepcion)
                .ToList();

            return Ok(casosOrdenados);
        }

        // Cambia un expediente pendiente a "En atención", asigna el profesional y registra la hora de inicio
        [HttpPut("tomar-caso/{id:int}")]
        public async Task<IActionResult> TomarCaso(int id, [FromQuery] int profesionalId)
        {
            if (profesionalId <= 0)
                return BadRequest(new { mensaje = "Debe indicar un profesionalId valido." });

            var profesional = await _context.Profesionales.FindAsync(profesionalId);
            if (profesional == null)
                return NotFound(new { mensaje = "El profesional no existe en la base de datos." });

            DateTime ahora = DateTime.UtcNow;
            int filasAfectadas = await _context.Expedientes
                .Where(e => e.Id == id && e.Estatus == "Esperando asignación")
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(e => e.Estatus, "En atención")
                    .SetProperty(e => e.ProfesionalAsignadoId, profesionalId)
                    .SetProperty(e => e.FechaInicioAtencion, ahora));

            if (filasAfectadas == 0)
            {
                var existe = await _context.Expedientes.AnyAsync(e => e.Id == id);
                if (!existe)
                    return NotFound(new { mensaje = "El caso no existe en la base de datos." });

                return Conflict(new { mensaje = "Este caso ya fue tomado por otro profesional o aun no termina su triage." });
            }

            profesional.CargaTrabajo += 1;
            await _context.SaveChangesAsync();

            var expediente = await _context.Expedientes.AsNoTracking().FirstAsync(e => e.Id == id);

            return Ok(new
            {
                mensaje = "Caso asignado exitosamente al profesional.",
                expediente = new
                {
                    expediente.Id,
                    expediente.Estatus,
                    expediente.Prioridad,
                    expediente.Categoria,
                    expediente.ProfesionalAsignadoId,
                    expediente.FechaInicioAtencion
                }
            });
        }
    }
}
