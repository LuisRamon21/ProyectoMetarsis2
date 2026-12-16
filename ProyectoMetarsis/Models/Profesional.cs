using System;

namespace ProyectoMetarsis.Models
{
    // Representa a un psicólogo/profesional que puede recibir y atender casos por WhatsApp
    public class Profesional
    {
        public int Id { get; set; }
        public string? Nombre { get; set; }

        // Teléfono (cifrado en BD) y su Blind Index para localizar al profesional sin descifrar
        public string? NumeroTelefono { get; set; }
        public string? NumeroTelefonoHash { get; set; }

        // Disponibilidad operativa y cantidad de casos activos asignados actualmente
        public bool EstaDisponible { get; set; }
        public int CargaTrabajo { get; set; }

        // Módulo 4: Criterios de asignación inteligente
        public string? Especialidad { get; set; } // Ej. "Ansiedad", "Duelo", "General"
        public string? Idioma { get; set; } = "Español";
    }
}
