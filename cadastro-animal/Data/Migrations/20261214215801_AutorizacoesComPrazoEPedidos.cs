using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadastroAnimal.Data.Migrations
{
    /// <inheritdoc />
    public partial class AutorizacoesComPrazoEPedidos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "expira_em",
                schema: "cadastro_animal",
                table: "autorizacoes_acesso",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "revogada_por",
                schema: "cadastro_animal",
                table: "autorizacoes_acesso",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "pedidos_acesso",
                schema: "cadastro_animal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pet_id = table.Column<Guid>(type: "uuid", nullable: false),
                    clinica_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    pedido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    situacao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    respondido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    respondido_por = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pedidos_acesso", x => x.id);
                    table.CheckConstraint("ck_pedidos_acesso_resposta", "(situacao = 'pendente') = (respondido_em IS NULL)");
                    table.CheckConstraint("ck_pedidos_acesso_situacao", "situacao IN ('pendente', 'aprovado', 'recusado', 'cancelado')");
                    table.ForeignKey(
                        name: "FK_pedidos_acesso_pets_pet_id",
                        column: x => x.pet_id,
                        principalSchema: "cadastro_animal",
                        principalTable: "pets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_autorizacoes_revogacao",
                schema: "cadastro_animal",
                table: "autorizacoes_acesso",
                sql: "(revogada_em IS NULL) = (revogada_por IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_pedidos_acesso_clinica_id",
                schema: "cadastro_animal",
                table: "pedidos_acesso",
                column: "clinica_id");

            migrationBuilder.CreateIndex(
                name: "IX_pedidos_acesso_pet_id_clinica_id",
                schema: "cadastro_animal",
                table: "pedidos_acesso",
                columns: new[] { "pet_id", "clinica_id" },
                unique: true,
                filter: "situacao = 'pendente'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pedidos_acesso",
                schema: "cadastro_animal");

            migrationBuilder.DropCheckConstraint(
                name: "ck_autorizacoes_revogacao",
                schema: "cadastro_animal",
                table: "autorizacoes_acesso");

            migrationBuilder.DropColumn(
                name: "expira_em",
                schema: "cadastro_animal",
                table: "autorizacoes_acesso");

            migrationBuilder.DropColumn(
                name: "revogada_por",
                schema: "cadastro_animal",
                table: "autorizacoes_acesso");
        }
    }
}
