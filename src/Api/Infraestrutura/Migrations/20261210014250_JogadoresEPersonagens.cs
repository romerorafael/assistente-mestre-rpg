using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssistenteMestre.Api.Infraestrutura.Migrations;

/// <inheritdoc />
public partial class _20261210014250_JogadoresEPersonagens : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "jogadores",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                campanha_id = table.Column<Guid>(type: "uuid", nullable: false),
                nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_jogadores", x => x.id);
                table.ForeignKey(
                    name: "fk_jogadores_campanhas_campanha_id",
                    column: x => x.campanha_id,
                    principalTable: "campanhas",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "personagens",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                campanha_id = table.Column<Guid>(type: "uuid", nullable: false),
                jogador_id = table.Column<Guid>(type: "uuid", nullable: false),
                nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ficha = table.Column<string>(type: "character varying(50000)", maxLength: 50000, nullable: true),
                historia = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: true),
                criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_personagens", x => x.id);
                table.ForeignKey(
                    name: "fk_personagens_campanhas_campanha_id",
                    column: x => x.campanha_id,
                    principalTable: "campanhas",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_personagens_jogadores_jogador_id",
                    column: x => x.jogador_id,
                    principalTable: "jogadores",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_jogadores_campanha_id_criado_em",
            table: "jogadores",
            columns: new[] { "campanha_id", "criado_em" });

        migrationBuilder.CreateIndex(
            name: "ix_personagens_campanha_id_criado_em",
            table: "personagens",
            columns: new[] { "campanha_id", "criado_em" });

        migrationBuilder.CreateIndex(
            name: "ix_personagens_jogador_id",
            table: "personagens",
            column: "jogador_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "personagens");

        migrationBuilder.DropTable(
            name: "jogadores");
    }
}
