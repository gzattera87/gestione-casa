using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Casa.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAnagrafiche : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Categoria",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    Icona = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Colore = table.Column<string>(type: "char(7)", nullable: true),
                    Ordine = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    DiSistema = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    Attiva = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categoria", x => x.Id);
                    table.UniqueConstraint("AK_Categoria_AbitazioneId_Id", x => new { x.AbitazioneId, x.Id });
                    table.ForeignKey(
                        name: "FK_Categoria_Abitazione_AbitazioneId",
                        column: x => x.AbitazioneId,
                        principalTable: "Abitazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ModalitaPagamento",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    TitolareUtenteId = table.Column<int>(type: "integer", nullable: true),
                    ContoAddebitoId = table.Column<int>(type: "integer", nullable: true),
                    SaldoIniziale = table.Column<decimal>(type: "numeric(12,2)", nullable: false, defaultValue: 0m),
                    DataSaldoIniziale = table.Column<DateOnly>(type: "date", nullable: true),
                    Icona = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Ordine = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    Predefinita = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    Attiva = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModalitaPagamento", x => x.Id);
                    table.UniqueConstraint("AK_ModalitaPagamento_AbitazioneId_Id", x => new { x.AbitazioneId, x.Id });
                    table.ForeignKey(
                        name: "FK_ModalitaPagamento_Abitazione_AbitazioneId",
                        column: x => x.AbitazioneId,
                        principalTable: "Abitazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ModalitaPagamento_ModalitaPagamento_ContoAddebitoId",
                        column: x => x.ContoAddebitoId,
                        principalTable: "ModalitaPagamento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ModalitaPagamento_Utente_TitolareUtenteId",
                        column: x => x.TitolareUtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ModalitaPagamento_AbitazioneId_Predefinita",
                table: "ModalitaPagamento",
                column: "AbitazioneId",
                unique: true,
                filter: "\"Predefinita\" = true");

            migrationBuilder.CreateIndex(
                name: "IX_ModalitaPagamento_ContoAddebitoId",
                table: "ModalitaPagamento",
                column: "ContoAddebitoId");

            migrationBuilder.CreateIndex(
                name: "IX_ModalitaPagamento_TitolareUtenteId",
                table: "ModalitaPagamento",
                column: "TitolareUtenteId");

            // Indici di unicità del nome senza distinzione maiuscole/minuscole: indici su
            // espressione, non rappresentabili nel modello EF (vedi le configurazioni).
            migrationBuilder.Sql(
                """CREATE UNIQUE INDEX "IX_Categoria_AbitazioneId_Tipo_lower_Nome" ON "Categoria" ("AbitazioneId", "Tipo", lower("Nome"));""");
            migrationBuilder.Sql(
                """CREATE UNIQUE INDEX "IX_ModalitaPagamento_AbitazioneId_lower_Nome" ON "ModalitaPagamento" ("AbitazioneId", lower("Nome"));""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Categoria");

            migrationBuilder.DropTable(
                name: "ModalitaPagamento");
        }
    }
}
