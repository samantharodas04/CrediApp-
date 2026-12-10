using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CreditosApi.Migrations
{
    /// <inheritdoc />
    public partial class AgregarRecuperacionPassword : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "FechaTokenRecuperacionExpiracion",
                table: "CodigosVerificacion",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tipo",
                table: "CodigosVerificacion",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Verificacion");

            migrationBuilder.AddColumn<string>(
                name: "TokenRecuperacionHash",
                table: "CodigosVerificacion",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CodigosVerificacion_ClienteId_Tipo_FechaCreacion",
                table: "CodigosVerificacion",
                columns: new[] { "ClienteId", "Tipo", "FechaCreacion" });

            migrationBuilder.CreateIndex(
                name: "IX_CodigosVerificacion_UsuarioId_Tipo_FechaCreacion",
                table: "CodigosVerificacion",
                columns: new[] { "UsuarioId", "Tipo", "FechaCreacion" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CodigosVerificacion_ClienteId_Tipo_FechaCreacion",
                table: "CodigosVerificacion");

            migrationBuilder.DropIndex(
                name: "IX_CodigosVerificacion_UsuarioId_Tipo_FechaCreacion",
                table: "CodigosVerificacion");

            migrationBuilder.DropColumn(
                name: "FechaTokenRecuperacionExpiracion",
                table: "CodigosVerificacion");

            migrationBuilder.DropColumn(
                name: "Tipo",
                table: "CodigosVerificacion");

            migrationBuilder.DropColumn(
                name: "TokenRecuperacionHash",
                table: "CodigosVerificacion");
        }
    }
}
