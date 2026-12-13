using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssistenteMestre.Api.Infraestrutura.Migrations;

/// <inheritdoc />
public partial class _20261212171055_PropostasDoEncerramento : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "sessao_id",
            table: "propostas",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_propostas_sessao_id",
            table: "propostas",
            column: "sessao_id");

        migrationBuilder.AddForeignKey(
            name: "fk_propostas_sessoes_sessao_id",
            table: "propostas",
            column: "sessao_id",
            principalTable: "sessoes",
            principalColumn: "id",
            onDelete: ReferentialAction.SetNull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_propostas_sessoes_sessao_id",
            table: "propostas");

        migrationBuilder.DropIndex(
            name: "ix_propostas_sessao_id",
            table: "propostas");

        migrationBuilder.DropColumn(
            name: "sessao_id",
            table: "propostas");
    }
}
