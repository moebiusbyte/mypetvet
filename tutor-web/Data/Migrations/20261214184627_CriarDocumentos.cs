using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TutorWeb.Data.Migrations
{
    /// <inheritdoc />
    public partial class CriarDocumentos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "documentos",
                schema: "tutor",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pet_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tutor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    descricao = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    nome_arquivo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    content_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    tamanho = table.Column<int>(type: "integer", nullable: false),
                    compartilhado = table.Column<bool>(type: "boolean", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    removido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_documentos", x => x.id);
                    table.CheckConstraint("ck_documentos_content_type", "content_type IN ('application/pdf', 'image/jpeg', 'image/png')");
                    table.CheckConstraint("ck_documentos_tipo", "tipo IN ('exame', 'laudo', 'atestado', 'outro')");
                });

            migrationBuilder.CreateTable(
                name: "documentos_arquivos",
                schema: "tutor",
                columns: table => new
                {
                    documento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    conteudo = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_documentos_arquivos", x => x.documento_id);
                    table.ForeignKey(
                        name: "FK_documentos_arquivos_documentos_documento_id",
                        column: x => x.documento_id,
                        principalSchema: "tutor",
                        principalTable: "documentos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_documentos_pet_id",
                schema: "tutor",
                table: "documentos",
                column: "pet_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "documentos_arquivos",
                schema: "tutor");

            migrationBuilder.DropTable(
                name: "documentos",
                schema: "tutor");
        }
    }
}
