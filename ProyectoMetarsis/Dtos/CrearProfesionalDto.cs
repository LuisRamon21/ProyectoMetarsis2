using System.ComponentModel.DataAnnotations;

namespace ProyectoMetarsis.Dtos
{
    public class CrearProfesionalDto
    {
        [Required]
        [MaxLength(150)]
        public string Nombre { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string NumeroTelefono { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string Especialidad { get; set; } = string.Empty;

        [MaxLength(50)]
        public string Idioma { get; set; } = "Español";

        public bool EstaDisponible { get; set; } = true;
    }
}
