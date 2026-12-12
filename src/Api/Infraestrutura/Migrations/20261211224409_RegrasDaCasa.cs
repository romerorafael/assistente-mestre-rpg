using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssistenteMestre.Api.Infraestrutura.Migrations;

/// <inheritdoc />
public partial class _20261211224409_RegrasDaCasa : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "regras_da_casa",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                mestre_id = table.Column<Guid>(type: "uuid", nullable: false),
                campanha_id = table.Column<Guid>(type: "uuid", nullable: true),
                texto = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_regras_da_casa", x => x.id);
                table.ForeignKey(
                    name: "fk_regras_da_casa_campanhas_campanha_id",
                    column: x => x.campanha_id,
                    principalTable: "campanhas",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_regras_da_casa_usuarios_mestre_id",
                    column: x => x.mestre_id,
                    principalTable: "usuarios",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_regras_da_casa_campanha_id",
            table: "regras_da_casa",
            column: "campanha_id");

        migrationBuilder.CreateIndex(
            name: "ix_regras_da_casa_mestre_id_campanha_id",
            table: "regras_da_casa",
            columns: new[] { "mestre_id", "campanha_id" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "regras_da_casa");
    }
}
