using System;
using System.ComponentModel.DataAnnotations;

namespace ProyectoMetarsis.Models
{
    // Representa el caso/solicitud de atención de un paciente y concentra su ciclo de vida completo
    public class Expediente
    {
        public int Id { get; set; }

        // Teléfono del paciente (cifrado en BD) y su hash determinista para búsquedas sin exponer el dato
        public string? NumeroTelefono { get; set; }
        public string? NumeroTelefonoHash { get; set; }
        public DateTime FechaHoraRecepcion { get; set; } = DateTime.UtcNow;

        [MaxLength(450)]
        public string? Estatus { get; set; }

        // Número de la pregunta actual dentro del flujo de triage conversacional (1-5)
        public int PasoTriage { get; set; }

        // Respuestas del Triage (campos sensibles cifrados con AES-256 en DbContext)
        public string? SituacionActual { get; set; }
        public string? Categoria { get; set; }
        public string? SentimientoActual { get; set; }
        public bool EsUrgente { get; set; }
        public string? ContextoAdicional { get; set; }
        public string? Prioridad { get; set; }

        // Asignación y cierre
        public int? ProfesionalAsignadoId { get; set; }
        public string? ResultadoCaso { get; set; }

        // Módulo 7: Control de tiempos y duración real de la sesión
        public DateTime? FechaInicioAtencion { get; set; }
        public DateTime? FechaFinAtencion { get; set; }
        public int? DuracionMinutos { get; set; }
    }
}
