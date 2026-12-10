using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;
using Pgvector;

#nullable disable

namespace AssistenteMestre.Api.Infraestrutura.Migrations;

/// <inheritdoc />
public partial class _20261205160249_Trechos : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:PostgresExtension:vector", ",,");

        migrationBuilder.AddColumn<string>(
            name: "erro_da_indexacao",
            table: "livros",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "indexado_em",
            table: "livros",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "modelo_dos_vetores",
            table: "livros",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "trechos",
            columns: table => new
            {
                livro_id = table.Column<Guid>(type: "uuid", nullable: false),
                pagina = table.Column<int>(type: "integer", nullable: false),
                ordem = table.Column<int>(type: "integer", nullable: false),
                texto = table.Column<string>(type: "text", nullable: false),
                dicionario = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                palavras = table.Column<NpgsqlTsVector>(type: "tsvector", nullable: true),
                vetor = table.Column<Vector>(type: "vector", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_trechos", x => new { x.livro_id, x.pagina, x.ordem });
                table.ForeignKey(
                    name: "fk_trechos_livros_livro_id",
                    column: x => x.livro_id,
                    principalTable: "livros",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "trechos");

        migrationBuilder.DropColumn(
            name: "erro_da_indexacao",
            table: "livros");

        migrationBuilder.DropColumn(
            name: "indexado_em",
            table: "livros");

        migrationBuilder.DropColumn(
            name: "modelo_dos_vetores",
            table: "livros");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:PostgresExtension:vector", ",,");
    }
}
