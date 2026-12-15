using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProyectoMetarsis.Migrations
{
    /// <inheritdoc />
    public partial class AjustesIntegridadYBlindIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Profesionales_NumeroTelefonoHash",
                table: "Profesionales");

            migrationBuilder.CreateIndex(
                name: "IX_Profesionales_NumeroTelefonoHash",
                table: "Profesionales",
                column: "NumeroTelefonoHash",
                unique: true,
                filter: "[NumeroTelefonoHash] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MensajesChat_ExpedienteId",
                table: "MensajesChat",
                column: "ExpedienteId");

            migrationBuilder.CreateIndex(
                name: "IX_Expedientes_ProfesionalAsignadoId",
                table: "Expedientes",
                column: "ProfesionalAsignadoId");

            migrationBuilder.AddForeignKey(
                name: "FK_Expedientes_Profesionales_ProfesionalAsignadoId",
                table: "Expedientes",
                column: "ProfesionalAsignadoId",
                principalTable: "Profesionales",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_MensajesChat_Expedientes_ExpedienteId",
                table: "MensajesChat",
                column: "ExpedienteId",
                principalTable: "Expedientes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Expedientes_Profesionales_ProfesionalAsignadoId",
                table: "Expedientes");

            migrationBuilder.DropForeignKey(
                name: "FK_MensajesChat_Expedientes_ExpedienteId",
                table: "MensajesChat");

            migrationBuilder.DropIndex(
                name: "IX_Profesionales_NumeroTelefonoHash",
                table: "Profesionales");

            migrationBuilder.DropIndex(
                name: "IX_MensajesChat_ExpedienteId",
                table: "MensajesChat");

            migrationBuilder.DropIndex(
                name: "IX_Expedientes_ProfesionalAsignadoId",
                table: "Expedientes");

            migrationBuilder.CreateIndex(
                name: "IX_Profesionales_NumeroTelefonoHash",
                table: "Profesionales",
                column: "NumeroTelefonoHash");
        }
    }
}
