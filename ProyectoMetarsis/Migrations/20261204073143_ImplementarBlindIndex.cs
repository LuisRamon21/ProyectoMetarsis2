using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProyectoMetarsis.Migrations
{
    /// <inheritdoc />
    public partial class ImplementarBlindIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Expedientes_NumeroTelefono",
                table: "Expedientes");

            migrationBuilder.AddColumn<string>(
                name: "NumeroTelefonoHash",
                table: "Profesionales",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NumeroTelefono",
                table: "Expedientes",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NumeroTelefonoHash",
                table: "Expedientes",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Profesionales_NumeroTelefonoHash",
                table: "Profesionales",
                column: "NumeroTelefonoHash");

            migrationBuilder.CreateIndex(
                name: "IX_Expedientes_NumeroTelefonoHash",
                table: "Expedientes",
                column: "NumeroTelefonoHash");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Profesionales_NumeroTelefonoHash",
                table: "Profesionales");

            migrationBuilder.DropIndex(
                name: "IX_Expedientes_NumeroTelefonoHash",
                table: "Expedientes");

            migrationBuilder.DropColumn(
                name: "NumeroTelefonoHash",
                table: "Profesionales");

            migrationBuilder.DropColumn(
                name: "NumeroTelefonoHash",
                table: "Expedientes");

            migrationBuilder.AlterColumn<string>(
                name: "NumeroTelefono",
                table: "Expedientes",
                type: "nvarchar(450)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Expedientes_NumeroTelefono",
                table: "Expedientes",
                column: "NumeroTelefono");
        }
    }
}
