using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgendaFlow.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class CodigoDoCliente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "CodigoClienteHash",
                table: "Agendamentos",
                type: "varbinary(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Agendamentos_EmpresaId_CodigoClienteHash",
                table: "Agendamentos",
                columns: new[] { "EmpresaId", "CodigoClienteHash" },
                unique: true,
                filter: "[CodigoClienteHash] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Agendamentos_EmpresaId_CodigoClienteHash",
                table: "Agendamentos");

            migrationBuilder.DropColumn(
                name: "CodigoClienteHash",
                table: "Agendamentos");
        }
    }
}
