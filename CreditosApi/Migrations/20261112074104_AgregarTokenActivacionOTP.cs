using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CreditosApi.Migrations
{
    /// <inheritdoc />
    public partial class AgregarTokenActivacionOTP : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "FechaTokenExpiracion",
                table: "CodigosVerificacion",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TokenActivacionHash",
                table: "CodigosVerificacion",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FechaTokenExpiracion",
                table: "CodigosVerificacion");

            migrationBuilder.DropColumn(
                name: "TokenActivacionHash",
                table: "CodigosVerificacion");
        }
    }
}
