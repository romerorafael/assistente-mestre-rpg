using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssistenteMestre.Api.Infraestrutura.Migrations;

/// <inheritdoc />
public partial class _20261210012504_Campanhas : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "campanhas",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                mestre_id = table.Column<Guid>(type: "uuid", nullable: false),
                nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                sistema = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                edicao = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                ambientacao = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: true),
                historia_troncal = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: true),
                anotacoes = table.Column<string>(type: "character varying(50000)", maxLength: 50000, nullable: true),
                criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                atualizada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_campanhas", x => x.id);
                table.ForeignKey(
                    name: "fk_campanhas_usuarios_mestre_id",
                    column: x => x.mestre_id,
                    principalTable: "usuarios",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "livros_das_campanhas",
            columns: table => new
            {
                campanha_id = table.Column<Guid>(type: "uuid", nullable: false),
                livro_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_livros_das_campanhas", x => new { x.campanha_id, x.livro_id });
                table.ForeignKey(
                    name: "fk_livros_das_campanhas_campanhas_campanha_id",
                    column: x => x.campanha_id,
                    principalTable: "campanhas",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_livros_das_campanhas_livros_livro_id",
                    column: x => x.livro_id,
                    principalTable: "livros",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_campanhas_mestre_id_atualizada_em",
            table: "campanhas",
            columns: new[] { "mestre_id", "atualizada_em" });

        migrationBuilder.CreateIndex(
            name: "ix_livros_das_campanhas_livro_id",
            table: "livros_das_campanhas",
            column: "livro_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "livros_das_campanhas");

        migrationBuilder.DropTable(
            name: "campanhas");
    }
}
