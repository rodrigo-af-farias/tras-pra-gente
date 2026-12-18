using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrazPraGente.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class RenameCodigoAmigoParaCodigoContato : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "CodigoAmigo",
                table: "Usuarios",
                newName: "CodigoContato");

            migrationBuilder.RenameIndex(
                name: "IX_Usuarios_CodigoAmigo",
                table: "Usuarios",
                newName: "IX_Usuarios_CodigoContato");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "CodigoContato",
                table: "Usuarios",
                newName: "CodigoAmigo");

            migrationBuilder.RenameIndex(
                name: "IX_Usuarios_CodigoContato",
                table: "Usuarios",
                newName: "IX_Usuarios_CodigoAmigo");
        }
    }
}
