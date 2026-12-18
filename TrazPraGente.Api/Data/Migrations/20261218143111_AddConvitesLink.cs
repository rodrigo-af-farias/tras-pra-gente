using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrazPraGente.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddConvitesLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ConvitesLink",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Token = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CriadoPorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpiraEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    MaxUsos = table.Column<int>(type: "int", nullable: false),
                    UsosAtuais = table.Column<int>(type: "int", nullable: false),
                    Revogado = table.Column<bool>(type: "bit", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConvitesLink", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConvitesLink_Usuarios_CriadoPorId",
                        column: x => x.CriadoPorId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ConvitesLink_CriadoPorId",
                table: "ConvitesLink",
                column: "CriadoPorId");

            migrationBuilder.CreateIndex(
                name: "IX_ConvitesLink_Token",
                table: "ConvitesLink",
                column: "Token",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConvitesLink");
        }
    }
}
