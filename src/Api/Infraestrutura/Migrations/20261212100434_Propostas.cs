using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssistenteMestre.Api.Infraestrutura.Migrations;

/// <inheritdoc />
public partial class _20261212100434_Propostas : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "propostas",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                campanha_id = table.Column<Guid>(type: "uuid", nullable: false),
                conversa_id = table.Column<Guid>(type: "uuid", nullable: true),
                tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                tipo_do_elemento = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                texto = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                situacao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                decidida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                elemento_id = table.Column<Guid>(type: "uuid", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_propostas", x => x.id);
                table.ForeignKey(
                    name: "fk_propostas_campanhas_campanha_id",
                    column: x => x.campanha_id,
                    principalTable: "campanhas",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_propostas_conversas_conversa_id",
                    column: x => x.conversa_id,
                    principalTable: "conversas",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "fk_propostas_elementos_da_historia_elemento_id",
                    column: x => x.elemento_id,
                    principalTable: "elementos_da_historia",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateIndex(
            name: "ix_propostas_campanha_id_situacao",
            table: "propostas",
            columns: new[] { "campanha_id", "situacao" });

        migrationBuilder.CreateIndex(
            name: "ix_propostas_conversa_id",
            table: "propostas",
            column: "conversa_id");

        migrationBuilder.CreateIndex(
            name: "ix_propostas_elemento_id",
            table: "propostas",
            column: "elemento_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "propostas");
    }
}
