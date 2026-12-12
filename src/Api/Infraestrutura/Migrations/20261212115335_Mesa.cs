using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssistenteMestre.Api.Infraestrutura.Migrations;

/// <inheritdoc />
public partial class _20261212115335_Mesa : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "detalhe_de",
            table: "mensagens",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "opcao_detalhada",
            table: "mensagens",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "opcoes",
            table: "mensagens",
            type: "jsonb",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "modo",
            table: "conversas",
            type: "character varying(20)",
            maxLength: 20,
            nullable: false,
            // As conversas que já existiam são todas de preparação.
            defaultValue: "Preparacao");

        migrationBuilder.AddColumn<Guid>(
            name: "sessao_id",
            table: "conversas",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_mensagens_detalhe_de",
            table: "mensagens",
            column: "detalhe_de");

        migrationBuilder.CreateIndex(
            name: "ix_conversas_sessao_id",
            table: "conversas",
            column: "sessao_id",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "fk_conversas_sessoes_sessao_id",
            table: "conversas",
            column: "sessao_id",
            principalTable: "sessoes",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "fk_mensagens_mensagens_detalhe_de",
            table: "mensagens",
            column: "detalhe_de",
            principalTable: "mensagens",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_conversas_sessoes_sessao_id",
            table: "conversas");

        migrationBuilder.DropForeignKey(
            name: "fk_mensagens_mensagens_detalhe_de",
            table: "mensagens");

        migrationBuilder.DropIndex(
            name: "ix_mensagens_detalhe_de",
            table: "mensagens");

        migrationBuilder.DropIndex(
            name: "ix_conversas_sessao_id",
            table: "conversas");

        migrationBuilder.DropColumn(
            name: "detalhe_de",
            table: "mensagens");

        migrationBuilder.DropColumn(
            name: "opcao_detalhada",
            table: "mensagens");

        migrationBuilder.DropColumn(
            name: "opcoes",
            table: "mensagens");

        migrationBuilder.DropColumn(
            name: "modo",
            table: "conversas");

        migrationBuilder.DropColumn(
            name: "sessao_id",
            table: "conversas");
    }
}
