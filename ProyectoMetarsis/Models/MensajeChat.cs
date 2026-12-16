using System;

namespace ProyectoMetarsis.Models
{
    // Mensaje individual del chat anónimo paciente-profesional, persistido para historial del expediente
    public class MensajeChat
    {
        public int Id { get; set; }
        public int ExpedienteId { get; set; } // Llave foránea hacia Expediente
        public string? Remitente { get; set; } // "Paciente" o "Psicólogo"
        public string? Contenido { get; set; } // Cifrado con AES-256 en DbContext
        public DateTime FechaHora { get; set; } = DateTime.UtcNow;
    }
}
