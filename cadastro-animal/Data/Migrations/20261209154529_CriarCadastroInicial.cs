using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadastroAnimal.Data.Migrations
{
    /// <inheritdoc />
    public partial class CriarCadastroInicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "cadastro_animal");

            migrationBuilder.CreateTable(
                name: "pets",
                schema: "cadastro_animal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    especie = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    raca = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    data_nascimento = table.Column<DateOnly>(type: "date", nullable: true),
                    microchip = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    origem_tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    origem_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pets", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "autorizacoes_acesso",
                schema: "cadastro_animal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pet_id = table.Column<Guid>(type: "uuid", nullable: false),
                    clinica_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    concedida_por = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    concedida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revogada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_autorizacoes_acesso", x => x.id);
                    table.ForeignKey(
                        name: "FK_autorizacoes_acesso_pets_pet_id",
                        column: x => x.pet_id,
                        principalSchema: "cadastro_animal",
                        principalTable: "pets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "vinculos_tutela",
                schema: "cadastro_animal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pet_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tutor_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    inicio = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fim = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vinculos_tutela", x => x.id);
                    table.ForeignKey(
                        name: "FK_vinculos_tutela_pets_pet_id",
                        column: x => x.pet_id,
                        principalSchema: "cadastro_animal",
                        principalTable: "pets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_autorizacoes_acesso_pet_id_clinica_id",
                schema: "cadastro_animal",
                table: "autorizacoes_acesso",
                columns: new[] { "pet_id", "clinica_id" },
                unique: true,
                filter: "revogada_em IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_pets_microchip",
                schema: "cadastro_animal",
                table: "pets",
                column: "microchip",
                unique: true,
                filter: "microchip IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_vinculos_tutela_pet_id",
                schema: "cadastro_animal",
                table: "vinculos_tutela",
                column: "pet_id",
                unique: true,
                filter: "fim IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "autorizacoes_acesso",
                schema: "cadastro_animal");

            migrationBuilder.DropTable(
                name: "vinculos_tutela",
                schema: "cadastro_animal");

            migrationBuilder.DropTable(
                name: "pets",
                schema: "cadastro_animal");
        }
    }
}
