using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.Extensions.Configuration;
using ProyectoMetarsis.Models;
using ProyectoMetarsis.Security;
using System;

namespace ProyectoMetarsis.Data
{
    // Contexto principal de EF Core: define tablas, relaciones y reglas de persistencia del sistema
    public class ApplicationDbContext : DbContext
    {
        // Llave AES usada por los convertidores para cifrar/descifrar datos sensibles al guardar y leer
        private readonly string _llaveAes;

        // Carga la llave de cifrado desde la configuración (User Secrets / variables de entorno)
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, IConfiguration config)
            : base(options)
        {
            _llaveAes = config["Seguridad:LlaveAES"]
                ?? throw new InvalidOperationException("No se encontró 'Seguridad:LlaveAES' en User Secrets o variables de entorno.");
        }

        // Tablas del dominio: expedientes clínicos, profesionales y historial de chat
        public DbSet<Expediente> Expedientes { get; set; }
        public DbSet<Profesional> Profesionales { get; set; }
        public DbSet<MensajeChat> MensajesChat { get; set; }

        // Configura el modelo: cifrado de campos sensibles, índices y relaciones entre entidades
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            var conversorEncriptacion = new ValueConverter<string?, string?>(
                textoPlano => CriptografiaHelper.Encriptar(textoPlano, _llaveAes),
                textoCifrado => CriptografiaHelper.Desencriptar(textoCifrado, _llaveAes)
            );

            // MensajesChat cifrado con AES-256
            modelBuilder.Entity<MensajeChat>()
                .Property(m => m.Contenido)
                .HasConversion(conversorEncriptacion)
                .HasColumnType("nvarchar(max)");

            modelBuilder.Entity<MensajeChat>()
                .HasIndex(m => m.ExpedienteId);

            modelBuilder.Entity<MensajeChat>()
                .HasOne<Expediente>()
                .WithMany()
                .HasForeignKey(m => m.ExpedienteId)
                .OnDelete(DeleteBehavior.Cascade);

            // Expediente: campos clínicos y teléfono cifrados con AES-256
            modelBuilder.Entity<Expediente>()
                .Property(e => e.SituacionActual)
                .HasConversion(conversorEncriptacion)
                .HasColumnType("nvarchar(max)");

            modelBuilder.Entity<Expediente>()
                .Property(e => e.ContextoAdicional)
                .HasConversion(conversorEncriptacion)
                .HasColumnType("nvarchar(max)");

            modelBuilder.Entity<Expediente>()
                .Property(e => e.NumeroTelefono)
                .HasConversion(conversorEncriptacion)
                .HasColumnType("nvarchar(max)");

            // Profesional: teléfono cifrado con AES-256
            modelBuilder.Entity<Profesional>()
                .Property(p => p.NumeroTelefono)
                .HasConversion(conversorEncriptacion)
                .HasColumnType("nvarchar(max)");

            // Blind Index para búsquedas rápidas sin exponer el teléfono
            modelBuilder.Entity<Expediente>()
                .Property(e => e.NumeroTelefonoHash)
                .HasMaxLength(64);

            modelBuilder.Entity<Expediente>()
                .HasIndex(e => e.NumeroTelefonoHash);

            modelBuilder.Entity<Expediente>()
                .Property(e => e.Estatus)
                .HasMaxLength(450);

            modelBuilder.Entity<Expediente>()
                .HasIndex(e => e.Estatus);

            modelBuilder.Entity<Expediente>()
                .HasOne<Profesional>()
                .WithMany()
                .HasForeignKey(e => e.ProfesionalAsignadoId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Profesional>()
                .Property(p => p.NumeroTelefonoHash)
                .HasMaxLength(64);

            modelBuilder.Entity<Profesional>()
                .HasIndex(p => p.NumeroTelefonoHash)
                .IsUnique()
                .HasFilter("[NumeroTelefonoHash] IS NOT NULL");
        }
    }
}
