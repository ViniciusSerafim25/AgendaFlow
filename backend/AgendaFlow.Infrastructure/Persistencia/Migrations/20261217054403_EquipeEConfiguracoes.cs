using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgendaFlow.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class EquipeEConfiguracoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DesativadoEm",
                table: "Usuarios",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "Versao",
                table: "Empresas",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DesativadoEm",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "Versao",
                table: "Empresas");
        }
    }
}
