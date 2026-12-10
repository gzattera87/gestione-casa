using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Casa.Infrastructure.Migrations
{
    /// <summary>
    /// Anagrafica dei conti: ogni modalità di tipo Conto diventa un conto con stesso nome, saldo iniziale,
    /// data e titolare come intestatario; la modalità e le carte addebitate su di essa vi vengono collegate.
    /// Saldo iniziale, data e conto di addebito escono dalla modalità. Nessun movimento cambia.
    /// </summary>
    public partial class AddConti : Migration
    {
        /// <summary>Valori di <c>TipoModalita</c> usati nello SQL di conversione.</summary>
        private const int TipoConto = 1;
        private const int TipoCarta = 2;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Nuove tabelle, indice univoco sul nome e colonna ContoId sulla modalità.
            migrationBuilder.CreateTable(
                name: "Conto",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Istituto = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    SaldoIniziale = table.Column<decimal>(type: "numeric(12,2)", nullable: false, defaultValue: 0m),
                    DataSaldoIniziale = table.Column<DateOnly>(type: "date", nullable: true),
                    Icona = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Ordine = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Conto", x => x.Id);
                    table.UniqueConstraint("AK_Conto_AbitazioneId_Id", x => new { x.AbitazioneId, x.Id });
                    table.ForeignKey(
                        name: "FK_Conto_Abitazione_AbitazioneId",
                        column: x => x.AbitazioneId,
                        principalTable: "Abitazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "IntestatarioConto",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    ContoId = table.Column<int>(type: "integer", nullable: false),
                    UtenteId = table.Column<int>(type: "integer", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IntestatarioConto", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IntestatarioConto_Conto_AbitazioneId_ContoId",
                        columns: x => new { x.AbitazioneId, x.ContoId },
                        principalTable: "Conto",
                        principalColumns: new[] { "AbitazioneId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_IntestatarioConto_Utente_UtenteId",
                        column: x => x.UtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IntestatarioConto_AbitazioneId_ContoId",
                table: "IntestatarioConto",
                columns: new[] { "AbitazioneId", "ContoId" });

            migrationBuilder.CreateIndex(
                name: "IX_IntestatarioConto_ContoId_UtenteId",
                table: "IntestatarioConto",
                columns: new[] { "ContoId", "UtenteId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IntestatarioConto_UtenteId",
                table: "IntestatarioConto",
                column: "UtenteId");

            migrationBuilder.Sql(
                """CREATE UNIQUE INDEX "IX_Conto_AbitazioneId_lower_Nome" ON "Conto" ("AbitazioneId", lower("Nome"));""");

            migrationBuilder.AddColumn<int>(
                name: "ContoId",
                table: "ModalitaPagamento",
                type: "integer",
                nullable: true);

            // 2. Un conto per ogni modalità di tipo Conto, con stessi nome, saldo iniziale, data, icona, ordine e stato.
            migrationBuilder.Sql($"""
                INSERT INTO "Conto" ("AbitazioneId", "Nome", "SaldoIniziale", "DataSaldoIniziale", "Icona", "Ordine",
                                     "Attivo", "CreatoIl", "ModificatoIl")
                SELECT "AbitazioneId", "Nome", "SaldoIniziale", "DataSaldoIniziale", "Icona", "Ordine",
                       "Attiva", now(), now()
                FROM "ModalitaPagamento"
                WHERE "Tipo" = {TipoConto};
                """);

            // 3. La modalità di tipo Conto si collega al conto generato: il nome è univoco per abitazione in entrambe.
            migrationBuilder.Sql($"""
                UPDATE "ModalitaPagamento" m
                SET "ContoId" = c."Id"
                FROM "Conto" c
                WHERE m."Tipo" = {TipoConto}
                  AND c."AbitazioneId" = m."AbitazioneId"
                  AND c."Nome" = m."Nome";
                """);

            // 4. Le carte prendono il conto della modalità su cui erano addebitate.
            migrationBuilder.Sql("""
                UPDATE "ModalitaPagamento" carta
                SET "ContoId" = addebito."ContoId"
                FROM "ModalitaPagamento" addebito
                WHERE carta."ContoAddebitoId" = addebito."Id";
                """);

            // 5. Il titolare della modalità di tipo Conto diventa l'unico intestatario del conto.
            migrationBuilder.Sql($"""
                INSERT INTO "IntestatarioConto" ("AbitazioneId", "ContoId", "UtenteId", "CreatoIl", "ModificatoIl")
                SELECT "AbitazioneId", "ContoId", "TitolareUtenteId", now(), now()
                FROM "ModalitaPagamento"
                WHERE "Tipo" = {TipoConto} AND "TitolareUtenteId" IS NOT NULL AND "ContoId" IS NOT NULL;
                """);

            // 6. Via conto di addebito e saldo iniziale dalla modalità; FK composita e indice su ContoId.
            migrationBuilder.DropForeignKey(
                name: "FK_ModalitaPagamento_ModalitaPagamento_ContoAddebitoId",
                table: "ModalitaPagamento");

            migrationBuilder.DropIndex(
                name: "IX_ModalitaPagamento_ContoAddebitoId",
                table: "ModalitaPagamento");

            migrationBuilder.DropColumn(
                name: "ContoAddebitoId",
                table: "ModalitaPagamento");

            migrationBuilder.DropColumn(
                name: "DataSaldoIniziale",
                table: "ModalitaPagamento");

            migrationBuilder.DropColumn(
                name: "SaldoIniziale",
                table: "ModalitaPagamento");

            migrationBuilder.CreateIndex(
                name: "IX_ModalitaPagamento_AbitazioneId_ContoId",
                table: "ModalitaPagamento",
                columns: new[] { "AbitazioneId", "ContoId" });

            migrationBuilder.AddForeignKey(
                name: "FK_ModalitaPagamento_Conto_AbitazioneId_ContoId",
                table: "ModalitaPagamento",
                columns: new[] { "AbitazioneId", "ContoId" },
                principalTable: "Conto",
                principalColumns: new[] { "AbitazioneId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <summary>
        /// Ripristino best effort: le modalità di tipo Conto riprendono saldo iniziale e data dal loro conto,
        /// le carte il conto di addebito (la prima modalità di tipo Conto dello stesso conto). Conti e
        /// intestatari vanno persi.
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ModalitaPagamento_Conto_AbitazioneId_ContoId",
                table: "ModalitaPagamento");

            migrationBuilder.DropIndex(
                name: "IX_ModalitaPagamento_AbitazioneId_ContoId",
                table: "ModalitaPagamento");

            migrationBuilder.AddColumn<int>(
                name: "ContoAddebitoId",
                table: "ModalitaPagamento",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "DataSaldoIniziale",
                table: "ModalitaPagamento",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SaldoIniziale",
                table: "ModalitaPagamento",
                type: "numeric(12,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.Sql($"""
                UPDATE "ModalitaPagamento" m
                SET "SaldoIniziale" = c."SaldoIniziale", "DataSaldoIniziale" = c."DataSaldoIniziale"
                FROM "Conto" c
                WHERE m."Tipo" = {TipoConto} AND m."ContoId" = c."Id";
                """);

            migrationBuilder.Sql($"""
                UPDATE "ModalitaPagamento" carta
                SET "ContoAddebitoId" = (
                    SELECT min(conto."Id") FROM "ModalitaPagamento" conto
                    WHERE conto."Tipo" = {TipoConto} AND conto."ContoId" = carta."ContoId")
                WHERE carta."Tipo" = {TipoCarta} AND carta."ContoId" IS NOT NULL;
                """);

            migrationBuilder.DropColumn(
                name: "ContoId",
                table: "ModalitaPagamento");

            migrationBuilder.DropTable(
                name: "IntestatarioConto");

            migrationBuilder.DropTable(
                name: "Conto");

            migrationBuilder.CreateIndex(
                name: "IX_ModalitaPagamento_ContoAddebitoId",
                table: "ModalitaPagamento",
                column: "ContoAddebitoId");

            migrationBuilder.AddForeignKey(
                name: "FK_ModalitaPagamento_ModalitaPagamento_ContoAddebitoId",
                table: "ModalitaPagamento",
                column: "ContoAddebitoId",
                principalTable: "ModalitaPagamento",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
