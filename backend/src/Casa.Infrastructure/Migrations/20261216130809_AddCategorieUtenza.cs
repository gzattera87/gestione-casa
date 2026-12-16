using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Casa.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCategorieUtenza : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CategoriaUtenzaId",
                table: "Utenza",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Conguaglio",
                table: "Bolletta",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "QuotaConguaglio",
                table: "Bolletta",
                type: "numeric(12,2)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CategoriaUtenza",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Attiva = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategoriaUtenza", x => x.Id);
                    table.UniqueConstraint("AK_CategoriaUtenza_AbitazioneId_Id", x => new { x.AbitazioneId, x.Id });
                    table.ForeignKey(
                        name: "FK_CategoriaUtenza_Abitazione_AbitazioneId",
                        column: x => x.AbitazioneId,
                        principalTable: "Abitazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Utenza_AbitazioneId_CategoriaUtenzaId",
                table: "Utenza",
                columns: new[] { "AbitazioneId", "CategoriaUtenzaId" });

            // Indice su espressione: EF Core non sa esprimerlo nel modello (vedi CategoriaUtenzaConfigurazione).
            migrationBuilder.Sql(
                """CREATE UNIQUE INDEX "IX_CategoriaUtenza_AbitazioneId_lower_Nome" ON "CategoriaUtenza" ("AbitazioneId", lower("Nome"));""");

            // "Spesa energetica" nelle abitazioni esistenti, assegnata alle utenze Luce (1) e Gas (2).
            migrationBuilder.Sql(
                """
                INSERT INTO "CategoriaUtenza" ("AbitazioneId", "Nome", "Attiva", "CreatoIl", "ModificatoIl")
                SELECT "Id", 'Spesa energetica', true, now(), now() FROM "Abitazione";
                """);
            migrationBuilder.Sql(
                """
                UPDATE "Utenza" AS u
                SET "CategoriaUtenzaId" = c."Id"
                FROM "CategoriaUtenza" AS c
                WHERE c."AbitazioneId" = u."AbitazioneId" AND u."Tipo" IN (1, 2);
                """);

            // Le bollette con importo negativo sono conguagli: prima del check che lo impone.
            migrationBuilder.Sql("""UPDATE "Bolletta" SET "Conguaglio" = true WHERE "Importo" < 0;""");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Bolletta_Conguaglio",
                table: "Bolletta",
                sql: "\"Importo\" > 0 OR \"Conguaglio\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Bolletta_QuotaConguaglio",
                table: "Bolletta",
                sql: "\"QuotaConguaglio\" IS NULL OR (\"Conguaglio\" AND \"QuotaConguaglio\" <> 0)");

            migrationBuilder.AddForeignKey(
                name: "FK_Utenza_CategoriaUtenza_AbitazioneId_CategoriaUtenzaId",
                table: "Utenza",
                columns: new[] { "AbitazioneId", "CategoriaUtenzaId" },
                principalTable: "CategoriaUtenza",
                principalColumns: new[] { "AbitazioneId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Utenza_CategoriaUtenza_AbitazioneId_CategoriaUtenzaId",
                table: "Utenza");

            migrationBuilder.DropTable(
                name: "CategoriaUtenza");

            migrationBuilder.DropIndex(
                name: "IX_Utenza_AbitazioneId_CategoriaUtenzaId",
                table: "Utenza");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Bolletta_Conguaglio",
                table: "Bolletta");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Bolletta_QuotaConguaglio",
                table: "Bolletta");

            migrationBuilder.DropColumn(
                name: "CategoriaUtenzaId",
                table: "Utenza");

            migrationBuilder.DropColumn(
                name: "Conguaglio",
                table: "Bolletta");

            migrationBuilder.DropColumn(
                name: "QuotaConguaglio",
                table: "Bolletta");
        }
    }
}
