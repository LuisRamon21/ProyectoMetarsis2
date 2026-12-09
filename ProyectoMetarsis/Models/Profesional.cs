using System;


namespace ProyectoMetarsis.Models
{
    public class Profesional
    {
        public int Id { get; set; }
        public string? Nombre { get; set; }
        public string? NumeroTelefono { get; set; }
        public string? NumeroTelefonoHash { get; set; }
        public bool EstaDisponible { get; set; }
        public int CargaTrabajo { get; set; }

        // Módulo 4: Criterios de asignación inteligente
        public string? Especialidad { get; set; } // Ej. "Ansiedad", "Duelo", "General"
        public string? Idioma { get; set; } = "Español";
    }
}
