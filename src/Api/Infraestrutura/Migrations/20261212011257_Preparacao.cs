using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssistenteMestre.Api.Infraestrutura.Migrations;

/// <inheritdoc />
public partial class _20261212011257_Preparacao : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "conversas",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                campanha_id = table.Column<Guid>(type: "uuid", nullable: false),
                titulo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                atualizada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_conversas", x => x.id);
                table.ForeignKey(
                    name: "fk_conversas_campanhas_campanha_id",
                    column: x => x.campanha_id,
                    principalTable: "campanhas",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "mensagens",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                conversa_id = table.Column<Guid>(type: "uuid", nullable: false),
                papel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                texto = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: false),
                situacao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_mensagens", x => x.id);
                table.ForeignKey(
                    name: "fk_mensagens_conversas_conversa_id",
                    column: x => x.conversa_id,
                    principalTable: "conversas",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "fontes_das_mensagens",
            columns: table => new
            {
                mensagem_id = table.Column<Guid>(type: "uuid", nullable: false),
                numero = table.Column<int>(type: "integer", nullable: false),
                livro_id = table.Column<Guid>(type: "uuid", nullable: true),
                livro = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                pagina = table.Column<int>(type: "integer", nullable: false),
                pagina_impressa = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                ordem = table.Column<int>(type: "integer", nullable: false),
                citada = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_fontes_das_mensagens", x => new { x.mensagem_id, x.numero });
                table.ForeignKey(
                    name: "fk_fontes_das_mensagens_livros_livro_id",
                    column: x => x.livro_id,
                    principalTable: "livros",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "fk_fontes_das_mensagens_mensagens_mensagem_id",
                    column: x => x.mensagem_id,
                    principalTable: "mensagens",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_conversas_campanha_id_atualizada_em",
            table: "conversas",
            columns: new[] { "campanha_id", "atualizada_em" });

        migrationBuilder.CreateIndex(
            name: "ix_fontes_das_mensagens_livro_id",
            table: "fontes_das_mensagens",
            column: "livro_id");

        migrationBuilder.CreateIndex(
            name: "ix_mensagens_conversa_id_id",
            table: "mensagens",
            columns: new[] { "conversa_id", "id" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "fontes_das_mensagens");

        migrationBuilder.DropTable(
            name: "mensagens");

        migrationBuilder.DropTable(
            name: "conversas");
    }
}
