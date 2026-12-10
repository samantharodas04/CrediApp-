using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CreditosApi.Migrations
{
    /// <inheritdoc />
    public partial class AgregarVerificacionTenderos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "EmailVerificado",
                table: "Usuarios",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AlterColumn<int>(
                name: "ClienteId",
                table: "CodigosVerificacion",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "UsuarioId",
                table: "CodigosVerificacion",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CodigosVerificacion_UsuarioId",
                table: "CodigosVerificacion",
                column: "UsuarioId");

            migrationBuilder.AddForeignKey(
                name: "FK_CodigosVerificacion_Usuarios_UsuarioId",
                table: "CodigosVerificacion",
                column: "UsuarioId",
                principalTable: "Usuarios",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CodigosVerificacion_Usuarios_UsuarioId",
                table: "CodigosVerificacion");

            migrationBuilder.DropIndex(
                name: "IX_CodigosVerificacion_UsuarioId",
                table: "CodigosVerificacion");

            migrationBuilder.DropColumn(
                name: "EmailVerificado",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "UsuarioId",
                table: "CodigosVerificacion");

            migrationBuilder.AlterColumn<int>(
                name: "ClienteId",
                table: "CodigosVerificacion",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
