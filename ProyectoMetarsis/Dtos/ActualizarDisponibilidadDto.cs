using System.ComponentModel.DataAnnotations;

namespace ProyectoMetarsis.Dtos
{
    // Payload para cambiar el estado de disponibilidad (activo/inactivo) de un profesional
    public class ActualizarDisponibilidadDto
    {
        [Required]
        public bool EstaDisponible { get; set; }
    }
}
