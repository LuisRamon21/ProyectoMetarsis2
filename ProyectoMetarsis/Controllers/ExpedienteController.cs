using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProyectoMetarsis.Data;
using ProyectoMetarsis.Models;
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
                .ToListAsync();

            var casosOrdenados = casosPendientes
                .OrderBy(e => e.Prioridad == "ALTA" ? 1 : (e.Prioridad == "MEDIA" ? 2 : 3))
                .ThenBy(e => e.FechaHoraRecepcion)
                .ToList();

            return Ok(casosOrdenados);
        }

        // Cambia un expediente pendiente a "En atención" y registra la hora de inicio de atención
        [HttpPut("tomar-caso/{id}")]
        public async Task<IActionResult> TomarCaso(int id)
        {
            var expediente = await _context.Expedientes.FindAsync(id);

            if (expediente == null)
            {
                return NotFound("El caso no existe en la base de datos");
            }

            // Evita tomar casos que ya fueron asignados o que aún no completan el triaje
            if (expediente.Estatus != "Esperando asignación")
            {
                return BadRequest("Este caso ya fue tomado por otro profesional o aún no termina su triage");
            }

            expediente.Estatus = "En atención";
            expediente.FechaInicioAtencion = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                Mensaje = "Caso asignado exitosamente al profesional",
                Expediente = expediente

            });
        }
    }
}
