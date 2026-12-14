using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TutorWeb.Data.Migrations
{
    /// <inheritdoc />
    public partial class CriarRegistrosSaude : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "tutor");

            migrationBuilder.CreateTable(
                name: "registros_saude",
                schema: "tutor",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pet_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tutor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    catalogo_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    dose = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    frequencia = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    data_fim = table.Column<DateOnly>(type: "date", nullable: true),
                    local = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    lote = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    proxima_dose = table.Column<DateOnly>(type: "date", nullable: true),
                    observacoes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    origem_atendimento_id = table.Column<Guid>(type: "uuid", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    removido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_registros_saude", x => x.id);
                    table.CheckConstraint("ck_registros_saude_fim", "data_fim IS NULL OR data_fim >= data");
                    table.CheckConstraint("ck_registros_saude_tipo", "tipo IN ('vacina', 'vermifugo', 'medicamento')");
                });

            migrationBuilder.CreateIndex(
                name: "IX_registros_saude_pet_id",
                schema: "tutor",
                table: "registros_saude",
                column: "pet_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "registros_saude",
                schema: "tutor");
        }
    }
}
