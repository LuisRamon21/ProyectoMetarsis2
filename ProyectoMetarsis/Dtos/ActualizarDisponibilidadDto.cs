using System.ComponentModel.DataAnnotations;

namespace ProyectoMetarsis.Dtos
{
    public class ActualizarDisponibilidadDto
    {
        [Required]
        public bool EstaDisponible { get; set; }
    }
}
