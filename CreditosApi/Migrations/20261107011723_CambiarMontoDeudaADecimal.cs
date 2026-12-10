
using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CreditosApi.Migrations
{
    public partial class CambiarMontoDeudaADecimal : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Eliminar tabla histórica de blockchain
            migrationBuilder.DropTable(
                name: "BlockchainLogs");

            // Eliminar columnas antiguas de blockchain
            migrationBuilder.DropColumn(
                name: "OnChain",
                table: "Deudas");

            migrationBuilder.DropColumn(
                name: "TxHash",
                table: "Deudas");

            // Eliminar temporalmente la restricción
            // que depende de Monto
            migrationBuilder.DropCheckConstraint(
                name: "CK_Deudas_Monto_NoNegativo",
                table: "Deudas");

            // Cambiar FLOAT a DECIMAL(10,2)
            migrationBuilder.AlterColumn<decimal>(
                name: "Monto",
                table: "Deudas",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                oldClrType: typeof(double),
                oldType: "float");

            // Restaurar la restricción de integridad
            migrationBuilder.AddCheckConstraint(
                name: "CK_Deudas_Monto_NoNegativo",
                table: "Deudas",
                sql: "[Monto] >= (0)");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Retirar la restricción antes de revertir el tipo
            migrationBuilder.DropCheckConstraint(
                name: "CK_Deudas_Monto_NoNegativo",
                table: "Deudas");

            // Volver a FLOAT
            migrationBuilder.AlterColumn<double>(
                name: "Monto",
                table: "Deudas",
                type: "float",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(10,2)",
                oldPrecision: 10,
                oldScale: 2);

            // Restaurar OnChain
            migrationBuilder.AddColumn<bool>(
                name: "OnChain",
                table: "Deudas",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Restaurar TxHash
            migrationBuilder.AddColumn<string>(
                name: "TxHash",
                table: "Deudas",
                type: "nvarchar(max)",
                nullable: true);

            // Restaurar la estructura de BlockchainLogs
            migrationBuilder.CreateTable(
                name: "BlockchainLogs",
                columns: table => new
                {
                    Id = table.Column<int>(
                        type: "int",
                        nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),

                    DeudaId = table.Column<int>(
                        type: "int",
                        nullable: true),

                    Error = table.Column<string>(
                        type: "nvarchar(max)",
                        nullable: true),

                    Exitoso = table.Column<bool>(
                        type: "bit",
                        nullable: false),

                    Fecha = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: false),

                    PagoId = table.Column<int>(
                        type: "int",
                        nullable: true),

                    Tipo = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false),

                    TxHash = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_BlockchainLogs",
                        x => x.Id);
                });

            // Restaurar la restricción de monto no negativo
            migrationBuilder.AddCheckConstraint(
                name: "CK_Deudas_Monto_NoNegativo",
                table: "Deudas",
                sql: "[Monto] >= (0)");
        }
    }
}
