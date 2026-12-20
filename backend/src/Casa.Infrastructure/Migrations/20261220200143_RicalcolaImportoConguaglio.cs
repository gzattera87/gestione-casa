using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Casa.Infrastructure.Migrations
{
    /// <summary>
    /// Solo dati. Il movimento di pagamento di una bolletta positiva con quota di conguaglio positiva e
    /// minore dell'importo vale importo meno quota (vedi <c>Bolletta.ImportoMovimento</c>): ricalcola i
    /// movimenti già registrati e riscala le loro quote di ripartizione in proporzione a quelle salvate.
    /// </summary>
    public partial class RicalcolaImportoConguaglio : Migration
    {
        /// <summary>Bollette pagate a cui si applica la regola.</summary>
        private const string Condizione =
            """b."MovimentoId" IS NOT NULL AND b."Importo" > 0 AND b."QuotaConguaglio" > 0 AND b."QuotaConguaglio" < b."Importo" """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Riallinea(migrationBuilder, """b."Importo" - b."QuotaConguaglio" """);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Riallinea(migrationBuilder, """b."Importo" """);

        /// <summary>
        /// Porta il movimento delle bollette interessate al nuovo importo e riscala le quote in centesimi
        /// interi (vecchia × nuovo / vecchio totale): i centesimi residui vanno ai resti maggiori e, a parità,
        /// all'UtenteId minore, come in <c>CalcoloQuote</c>. Le quote si riscalano prima, sul loro totale attuale.
        /// </summary>
        private static void Riallinea(MigrationBuilder migrationBuilder, string nuovoImporto)
        {
            migrationBuilder.Sql(
                $"""
                WITH bersaglio AS (
                    SELECT b."MovimentoId" AS mid, ROUND(({nuovoImporto}) * 100)::bigint AS nuovo
                    FROM "Bolletta" b
                    WHERE {Condizione}
                ),
                totali AS (
                    SELECT q."MovimentoId" AS mid, SUM(ROUND(q."Importo" * 100)::bigint) AS vecchio
                    FROM "QuotaMovimento" q
                    JOIN bersaglio t ON t.mid = q."MovimentoId"
                    GROUP BY q."MovimentoId"
                ),
                parti AS (
                    SELECT q."Id" AS qid, q."MovimentoId" AS mid, q."UtenteId" AS uid, t.nuovo,
                        (ROUND(q."Importo" * 100)::bigint * t.nuovo) / v.vecchio AS base,
                        (ROUND(q."Importo" * 100)::bigint * t.nuovo) % v.vecchio AS resto
                    FROM "QuotaMovimento" q
                    JOIN bersaglio t ON t.mid = q."MovimentoId"
                    JOIN totali v ON v.mid = q."MovimentoId"
                    WHERE v.vecchio > 0
                ),
                ordinate AS (
                    SELECT qid, base,
                        nuovo - SUM(base) OVER (PARTITION BY mid) AS residuo,
                        ROW_NUMBER() OVER (PARTITION BY mid ORDER BY resto DESC, uid) AS pos
                    FROM parti
                )
                UPDATE "QuotaMovimento" q
                SET "Importo" = (o.base + CASE WHEN o.pos <= o.residuo THEN 1 ELSE 0 END) / 100.0,
                    "ModificatoIl" = now()
                FROM ordinate o
                WHERE q."Id" = o.qid;
                """);

            migrationBuilder.Sql(
                $"""
                UPDATE "Movimento" m
                SET "Importo" = {nuovoImporto}, "ModificatoIl" = now()
                FROM "Bolletta" b
                WHERE b."MovimentoId" = m."Id" AND {Condizione};
                """);
        }
    }
}
