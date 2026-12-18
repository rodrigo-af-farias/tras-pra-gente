using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrazPraGente.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMotivoRecusaPedido : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MotivoRecusa",
                table: "Pedidos",
                type: "nvarchar(240)",
                maxLength: 240,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MotivoRecusa",
                table: "Pedidos");
        }
    }
}
