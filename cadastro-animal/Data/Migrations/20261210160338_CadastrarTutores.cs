using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadastroAnimal.Data.Migrations
{
    /// <inheritdoc />
    public partial class CadastrarTutores : Migration
    {
        // Tutor fictício criado por esta migração (substitui o antigo "tutor-demo").
        public const string TutorDemoId = "01a26000-0000-7000-8000-000000000001";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tutores",
                schema: "cadastro_animal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    cpf = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    telefone = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: true),
                    email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    origem_tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    origem_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tutores", x => x.id);
                    table.CheckConstraint("ck_tutores_contato", "telefone IS NOT NULL OR email IS NOT NULL");
                });

            // Ajuste manual: até aqui os vínculos guardavam o texto "tutor-demo".
            // Esse tutor fictício vira um registro de verdade (CPF de teste) e os
            // vínculos antigos passam a apontar para ele antes da conversão para uuid.
            migrationBuilder.Sql($$"""
                INSERT INTO cadastro_animal.tutores (id, nome, cpf, telefone, email, criado_em, origem_tipo, origem_id)
                VALUES ('{{TutorDemoId}}', 'Tutor Demo', '52998224725', NULL, 'tutor.demo@mypetvet.local', now(), 'sistema', 'migracao')
                ON CONFLICT (id) DO NOTHING;

                UPDATE cadastro_animal.vinculos_tutela
                SET tutor_id = '{{TutorDemoId}}'
                WHERE tutor_id !~ '^[0-9a-fA-F-]{36}$';

                ALTER TABLE cadastro_animal.vinculos_tutela
                ALTER COLUMN tutor_id TYPE uuid USING tutor_id::uuid;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_vinculos_tutela_tutor_id",
                schema: "cadastro_animal",
                table: "vinculos_tutela",
                column: "tutor_id");

            migrationBuilder.CreateIndex(
                name: "IX_tutores_cpf",
                schema: "cadastro_animal",
                table: "tutores",
                column: "cpf",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_vinculos_tutela_tutores_tutor_id",
                schema: "cadastro_animal",
                table: "vinculos_tutela",
                column: "tutor_id",
                principalSchema: "cadastro_animal",
                principalTable: "tutores",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_vinculos_tutela_tutores_tutor_id",
                schema: "cadastro_animal",
                table: "vinculos_tutela");

            migrationBuilder.DropTable(
                name: "tutores",
                schema: "cadastro_animal");

            migrationBuilder.DropIndex(
                name: "IX_vinculos_tutela_tutor_id",
                schema: "cadastro_animal",
                table: "vinculos_tutela");

            migrationBuilder.AlterColumn<string>(
                name: "tutor_id",
                schema: "cadastro_animal",
                table: "vinculos_tutela",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid");
        }
    }
}
