using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssistenteMestre.Api.Infraestrutura.Migrations;

/// <inheritdoc />
public partial class _20261205151925_Biblioteca : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "livros",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                mestre_id = table.Column<Guid>(type: "uuid", nullable: false),
                titulo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                sistema = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                edicao = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                idioma = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                nome_arquivo = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                tamanho_bytes = table.Column<long>(type: "bigint", nullable: false),
                situacao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                erro = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                tentativas = table.Column<int>(type: "integer", nullable: false),
                total_paginas = table.Column<int>(type: "integer", nullable: true),
                paginas_sem_texto = table.Column<int>(type: "integer", nullable: true),
                enviado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                processado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_livros", x => x.id);
                table.ForeignKey(
                    name: "fk_livros_usuarios_mestre_id",
                    column: x => x.mestre_id,
                    principalTable: "usuarios",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "paginas",
            columns: table => new
            {
                livro_id = table.Column<Guid>(type: "uuid", nullable: false),
                numero = table.Column<int>(type: "integer", nullable: false),
                numero_impresso = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                texto = table.Column<string>(type: "text", nullable: false),
                tem_texto = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_paginas", x => new { x.livro_id, x.numero });
                table.ForeignKey(
                    name: "fk_paginas_livros_livro_id",
                    column: x => x.livro_id,
                    principalTable: "livros",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_livros_mestre_id_enviado_em",
            table: "livros",
            columns: new[] { "mestre_id", "enviado_em" });

        migrationBuilder.CreateIndex(
            name: "ix_livros_situacao_enviado_em",
            table: "livros",
            columns: new[] { "situacao", "enviado_em" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "paginas");

        migrationBuilder.DropTable(
            name: "livros");
    }
}
