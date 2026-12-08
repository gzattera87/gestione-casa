using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Casa.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFornitori : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_MovimentoRicorrente_Coerenza",
                table: "MovimentoRicorrente");

            // Utenza.Fornitore (testo) si elimina in fondo, dopo averne ricavato i fornitori.
            migrationBuilder.AddColumn<int>(
                name: "FornitoreId",
                table: "Utenza",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PagamentoAutomatico",
                table: "Utenza",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "FornitoreId",
                table: "MovimentoRicorrente",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UtenzaId",
                table: "MovimentoRicorrente",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FornitoreId",
                table: "Movimento",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FornitoreId",
                table: "Categoria",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "DataOccorrenza",
                table: "Bolletta",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MovimentoRicorrenteId",
                table: "Bolletta",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Fornitore",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Attiva = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fornitore", x => x.Id);
                    table.UniqueConstraint("AK_Fornitore_AbitazioneId_Id", x => new { x.AbitazioneId, x.Id });
                    table.ForeignKey(
                        name: "FK_Fornitore_Abitazione_AbitazioneId",
                        column: x => x.AbitazioneId,
                        principalTable: "Abitazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Indice su espressione: EF Core non sa esprimerlo nel modello (vedi FornitoreConfigurazione).
            migrationBuilder.Sql(
                """CREATE UNIQUE INDEX "IX_Fornitore_AbitazioneId_lower_Nome" ON "Fornitore" ("AbitazioneId", lower("Nome"));""");

            migrationBuilder.CreateIndex(
                name: "IX_Utenza_AbitazioneId_FornitoreId",
                table: "Utenza",
                columns: new[] { "AbitazioneId", "FornitoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentoRicorrente_AbitazioneId_FornitoreId",
                table: "MovimentoRicorrente",
                columns: new[] { "AbitazioneId", "FornitoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentoRicorrente_AbitazioneId_UtenzaId",
                table: "MovimentoRicorrente",
                columns: new[] { "AbitazioneId", "UtenzaId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_MovimentoRicorrente_Coerenza",
                table: "MovimentoRicorrente",
                sql: "(\"Tipo\" IN (1, 2)\r\n    AND (\"CategoriaId\" IS NOT NULL OR (\"Tipo\" = 2 AND \"UtenzaId\" IS NOT NULL))\r\n    AND \"ModalitaDestinazioneId\" IS NULL)\r\nOR (\"Tipo\" = 3 AND \"CategoriaId\" IS NULL AND \"ModalitaDestinazioneId\" IS NOT NULL\r\n    AND \"ModalitaDestinazioneId\" <> \"ModalitaPagamentoId\")");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MovimentoRicorrente_Fornitore",
                table: "MovimentoRicorrente",
                sql: "\"Tipo\" <> 3 OR \"FornitoreId\" IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MovimentoRicorrente_Utenza",
                table: "MovimentoRicorrente",
                sql: "\"UtenzaId\" IS NULL OR (\"Tipo\" = 2 AND \"CategoriaId\" IS NULL AND \"FornitoreId\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_Movimento_AbitazioneId_FornitoreId_Data",
                table: "Movimento",
                columns: new[] { "AbitazioneId", "FornitoreId", "Data" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Movimento_Fornitore",
                table: "Movimento",
                sql: "\"Tipo\" <> 3 OR \"FornitoreId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Categoria_AbitazioneId_FornitoreId",
                table: "Categoria",
                columns: new[] { "AbitazioneId", "FornitoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_Bolletta_AbitazioneId_MovimentoRicorrenteId",
                table: "Bolletta",
                columns: new[] { "AbitazioneId", "MovimentoRicorrenteId" });

            migrationBuilder.CreateIndex(
                name: "IX_Bolletta_MovimentoRicorrenteId_DataOccorrenza",
                table: "Bolletta",
                columns: new[] { "MovimentoRicorrenteId", "DataOccorrenza" },
                unique: true,
                filter: "\"MovimentoRicorrenteId\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Bolletta_Ricorrenza",
                table: "Bolletta",
                sql: "(\"MovimentoRicorrenteId\" IS NULL) = (\"DataOccorrenza\" IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_Bolletta_MovimentoRicorrente_AbitazioneId_MovimentoRicorren~",
                table: "Bolletta",
                columns: new[] { "AbitazioneId", "MovimentoRicorrenteId" },
                principalTable: "MovimentoRicorrente",
                principalColumns: new[] { "AbitazioneId", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_Categoria_Fornitore_AbitazioneId_FornitoreId",
                table: "Categoria",
                columns: new[] { "AbitazioneId", "FornitoreId" },
                principalTable: "Fornitore",
                principalColumns: new[] { "AbitazioneId", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_Movimento_Fornitore_AbitazioneId_FornitoreId",
                table: "Movimento",
                columns: new[] { "AbitazioneId", "FornitoreId" },
                principalTable: "Fornitore",
                principalColumns: new[] { "AbitazioneId", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_MovimentoRicorrente_Fornitore_AbitazioneId_FornitoreId",
                table: "MovimentoRicorrente",
                columns: new[] { "AbitazioneId", "FornitoreId" },
                principalTable: "Fornitore",
                principalColumns: new[] { "AbitazioneId", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_MovimentoRicorrente_Utenza_AbitazioneId_UtenzaId",
                table: "MovimentoRicorrente",
                columns: new[] { "AbitazioneId", "UtenzaId" },
                principalTable: "Utenza",
                principalColumns: new[] { "AbitazioneId", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_Utenza_Fornitore_AbitazioneId_FornitoreId",
                table: "Utenza",
                columns: new[] { "AbitazioneId", "FornitoreId" },
                principalTable: "Fornitore",
                principalColumns: new[] { "AbitazioneId", "Id" });

            // Un fornitore per abitazione per ogni testo delle utenze, senza spazi ai lati e senza
            // distinzione di maiuscole: vale il testo della prima utenza (per Id).
            migrationBuilder.Sql(
                """
                INSERT INTO "Fornitore" ("AbitazioneId", "Nome", "Attiva", "CreatoIl", "ModificatoIl")
                SELECT DISTINCT ON ("AbitazioneId", lower(btrim("Fornitore")))
                       "AbitazioneId", btrim("Fornitore"), true, now(), now()
                FROM "Utenza"
                WHERE btrim(coalesce("Fornitore", '')) <> ''
                ORDER BY "AbitazioneId", lower(btrim("Fornitore")), "Id";
                """);
            migrationBuilder.Sql(
                """
                UPDATE "Utenza" AS u
                SET "FornitoreId" = f."Id"
                FROM "Fornitore" AS f
                WHERE f."AbitazioneId" = u."AbitazioneId"
                  AND lower(f."Nome") = lower(btrim(u."Fornitore"))
                  AND btrim(coalesce(u."Fornitore", '')) <> '';
                """);

            migrationBuilder.DropColumn(
                name: "Fornitore",
                table: "Utenza");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Il testo del fornitore torna sulle utenze prima di eliminare l'anagrafica: nessun dato perso.
            migrationBuilder.AddColumn<string>(
                name: "Fornitore",
                table: "Utenza",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "Utenza" AS u
                SET "Fornitore" = f."Nome"
                FROM "Fornitore" AS f
                WHERE f."Id" = u."FornitoreId";
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Bolletta_MovimentoRicorrente_AbitazioneId_MovimentoRicorren~",
                table: "Bolletta");

            migrationBuilder.DropForeignKey(
                name: "FK_Categoria_Fornitore_AbitazioneId_FornitoreId",
                table: "Categoria");

            migrationBuilder.DropForeignKey(
                name: "FK_Movimento_Fornitore_AbitazioneId_FornitoreId",
                table: "Movimento");

            migrationBuilder.DropForeignKey(
                name: "FK_MovimentoRicorrente_Fornitore_AbitazioneId_FornitoreId",
                table: "MovimentoRicorrente");

            migrationBuilder.DropForeignKey(
                name: "FK_MovimentoRicorrente_Utenza_AbitazioneId_UtenzaId",
                table: "MovimentoRicorrente");

            migrationBuilder.DropForeignKey(
                name: "FK_Utenza_Fornitore_AbitazioneId_FornitoreId",
                table: "Utenza");

            migrationBuilder.DropTable(
                name: "Fornitore");

            migrationBuilder.DropIndex(
                name: "IX_Utenza_AbitazioneId_FornitoreId",
                table: "Utenza");

            migrationBuilder.DropIndex(
                name: "IX_MovimentoRicorrente_AbitazioneId_FornitoreId",
                table: "MovimentoRicorrente");

            migrationBuilder.DropIndex(
                name: "IX_MovimentoRicorrente_AbitazioneId_UtenzaId",
                table: "MovimentoRicorrente");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MovimentoRicorrente_Coerenza",
                table: "MovimentoRicorrente");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MovimentoRicorrente_Fornitore",
                table: "MovimentoRicorrente");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MovimentoRicorrente_Utenza",
                table: "MovimentoRicorrente");

            // Senza collegamento all'utenza una ricorrenza di uscita richiede la categoria: si usa "Utenze".
            migrationBuilder.Sql(
                """
                UPDATE "MovimentoRicorrente" AS r
                SET "CategoriaId" = (
                    SELECT c."Id" FROM "Categoria" AS c
                    WHERE c."AbitazioneId" = r."AbitazioneId" AND c."DiSistema" AND c."Tipo" = 2
                    ORDER BY c."Id" LIMIT 1)
                WHERE r."UtenzaId" IS NOT NULL;
                """);

            migrationBuilder.DropIndex(
                name: "IX_Movimento_AbitazioneId_FornitoreId_Data",
                table: "Movimento");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Movimento_Fornitore",
                table: "Movimento");

            migrationBuilder.DropIndex(
                name: "IX_Categoria_AbitazioneId_FornitoreId",
                table: "Categoria");

            migrationBuilder.DropIndex(
                name: "IX_Bolletta_AbitazioneId_MovimentoRicorrenteId",
                table: "Bolletta");

            migrationBuilder.DropIndex(
                name: "IX_Bolletta_MovimentoRicorrenteId_DataOccorrenza",
                table: "Bolletta");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Bolletta_Ricorrenza",
                table: "Bolletta");

            migrationBuilder.DropColumn(
                name: "FornitoreId",
                table: "Utenza");

            migrationBuilder.DropColumn(
                name: "PagamentoAutomatico",
                table: "Utenza");

            migrationBuilder.DropColumn(
                name: "FornitoreId",
                table: "MovimentoRicorrente");

            migrationBuilder.DropColumn(
                name: "UtenzaId",
                table: "MovimentoRicorrente");

            migrationBuilder.DropColumn(
                name: "FornitoreId",
                table: "Movimento");

            migrationBuilder.DropColumn(
                name: "FornitoreId",
                table: "Categoria");

            migrationBuilder.DropColumn(
                name: "DataOccorrenza",
                table: "Bolletta");

            migrationBuilder.DropColumn(
                name: "MovimentoRicorrenteId",
                table: "Bolletta");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MovimentoRicorrente_Coerenza",
                table: "MovimentoRicorrente",
                sql: "(\"Tipo\" IN (1, 2) AND \"CategoriaId\" IS NOT NULL AND \"ModalitaDestinazioneId\" IS NULL)\r\nOR (\"Tipo\" = 3 AND \"CategoriaId\" IS NULL AND \"ModalitaDestinazioneId\" IS NOT NULL\r\n    AND \"ModalitaDestinazioneId\" <> \"ModalitaPagamentoId\")");
        }
    }
}
