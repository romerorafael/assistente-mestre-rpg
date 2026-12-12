using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssistenteMestre.Api.Infraestrutura.Migrations;

/// <inheritdoc />
public partial class _20261212112120_Sessoes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "sessoes",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                campanha_id = table.Column<Guid>(type: "uuid", nullable: false),
                data = table.Column<DateOnly>(type: "date", nullable: false),
                plano = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: true),
                criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                atualizada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sessoes", x => x.id);
                table.ForeignKey(
                    name: "fk_sessoes_campanhas_campanha_id",
                    column: x => x.campanha_id,
                    principalTable: "campanhas",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "presencas_nas_sessoes",
            columns: table => new
            {
                sessao_id = table.Column<Guid>(type: "uuid", nullable: false),
                personagem_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_presencas_nas_sessoes", x => new { x.sessao_id, x.personagem_id });
                table.ForeignKey(
                    name: "fk_presencas_nas_sessoes_personagens_personagem_id",
                    column: x => x.personagem_id,
                    principalTable: "personagens",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_presencas_nas_sessoes_sessoes_sessao_id",
                    column: x => x.sessao_id,
                    principalTable: "sessoes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_presencas_nas_sessoes_personagem_id",
            table: "presencas_nas_sessoes",
            column: "personagem_id");

        migrationBuilder.CreateIndex(
            name: "ix_sessoes_campanha_id_data",
            table: "sessoes",
            columns: new[] { "campanha_id", "data" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "presencas_nas_sessoes");

        migrationBuilder.DropTable(
            name: "sessoes");
    }
}
