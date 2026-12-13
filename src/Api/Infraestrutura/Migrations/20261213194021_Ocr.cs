using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssistenteMestre.Api.Infraestrutura.Migrations;

/// <inheritdoc />
public partial class _20261213194021_Ocr : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "lida_por_ocr",
            table: "paginas",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "aviso_do_ocr",
            table: "livros",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "paginas_lidas_por_ocr",
            table: "livros",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "paginas_para_ocr",
            table: "livros",
            type: "integer",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "lida_por_ocr",
            table: "paginas");

        migrationBuilder.DropColumn(
            name: "aviso_do_ocr",
            table: "livros");

        migrationBuilder.DropColumn(
            name: "paginas_lidas_por_ocr",
            table: "livros");

        migrationBuilder.DropColumn(
            name: "paginas_para_ocr",
            table: "livros");
    }
}
