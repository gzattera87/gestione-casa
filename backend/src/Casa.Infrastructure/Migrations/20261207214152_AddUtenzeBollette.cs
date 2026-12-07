using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Casa.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUtenzeBollette : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Utenza",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    Fornitore = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    CodiceFornitura = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    UnitaMisura = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    ModalitaPagamentoId = table.Column<int>(type: "integer", nullable: true),
                    Attiva = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Utenza", x => x.Id);
                    table.UniqueConstraint("AK_Utenza_AbitazioneId_Id", x => new { x.AbitazioneId, x.Id });
                    table.CheckConstraint("CK_Utenza_Tipo", "\"Tipo\" IN (1, 2, 3, 4, 5, 6, 7, 99)");
                    table.CheckConstraint("CK_Utenza_UnitaMisura", "\"UnitaMisura\" IN (0, 1, 2, 3, 4)");
                    table.ForeignKey(
                        name: "FK_Utenza_Abitazione_AbitazioneId",
                        column: x => x.AbitazioneId,
                        principalTable: "Abitazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Utenza_ModalitaPagamento_AbitazioneId_ModalitaPagamentoId",
                        columns: x => new { x.AbitazioneId, x.ModalitaPagamentoId },
                        principalTable: "ModalitaPagamento",
                        principalColumns: new[] { "AbitazioneId", "Id" });
                });

            migrationBuilder.CreateTable(
                name: "Bolletta",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    UtenzaId = table.Column<int>(type: "integer", nullable: false),
                    NumeroDocumento = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    DataEmissione = table.Column<DateOnly>(type: "date", nullable: true),
                    PeriodoDal = table.Column<DateOnly>(type: "date", nullable: false),
                    PeriodoAl = table.Column<DateOnly>(type: "date", nullable: false),
                    Consumo = table.Column<decimal>(type: "numeric(12,3)", nullable: true),
                    Importo = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    DataScadenza = table.Column<DateOnly>(type: "date", nullable: false),
                    DataPagamento = table.Column<DateOnly>(type: "date", nullable: true),
                    MovimentoId = table.Column<int>(type: "integer", nullable: true),
                    CreatoDaUtenteId = table.Column<int>(type: "integer", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bolletta", x => x.Id);
                    table.CheckConstraint("CK_Bolletta_Consumo", "\"Consumo\" >= 0");
                    table.CheckConstraint("CK_Bolletta_Importo", "\"Importo\" <> 0");
                    table.CheckConstraint("CK_Bolletta_Pagamento", "(\"DataPagamento\" IS NULL) = (\"MovimentoId\" IS NULL)");
                    table.CheckConstraint("CK_Bolletta_Periodo", "\"PeriodoAl\" >= \"PeriodoDal\"");
                    table.ForeignKey(
                        name: "FK_Bolletta_Abitazione_AbitazioneId",
                        column: x => x.AbitazioneId,
                        principalTable: "Abitazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Bolletta_Movimento_MovimentoId",
                        column: x => x.MovimentoId,
                        principalTable: "Movimento",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Bolletta_Utente_CreatoDaUtenteId",
                        column: x => x.CreatoDaUtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Bolletta_Utenza_AbitazioneId_UtenzaId",
                        columns: x => new { x.AbitazioneId, x.UtenzaId },
                        principalTable: "Utenza",
                        principalColumns: new[] { "AbitazioneId", "Id" });
                });

            migrationBuilder.CreateIndex(
                name: "IX_Bolletta_AbitazioneId_DataScadenza",
                table: "Bolletta",
                columns: new[] { "AbitazioneId", "DataScadenza" });

            migrationBuilder.CreateIndex(
                name: "IX_Bolletta_AbitazioneId_UtenzaId",
                table: "Bolletta",
                columns: new[] { "AbitazioneId", "UtenzaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Bolletta_CreatoDaUtenteId",
                table: "Bolletta",
                column: "CreatoDaUtenteId");

            migrationBuilder.CreateIndex(
                name: "IX_Bolletta_MovimentoId",
                table: "Bolletta",
                column: "MovimentoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bolletta_UtenzaId_PeriodoDal",
                table: "Bolletta",
                columns: new[] { "UtenzaId", "PeriodoDal" });

            migrationBuilder.CreateIndex(
                name: "IX_Utenza_AbitazioneId_ModalitaPagamentoId",
                table: "Utenza",
                columns: new[] { "AbitazioneId", "ModalitaPagamentoId" });

            // Indice su espressione: EF Core non sa esprimerlo nel modello (vedi UtenzaConfigurazione).
            migrationBuilder.Sql(
                """CREATE UNIQUE INDEX "IX_Utenza_AbitazioneId_lower_Nome" ON "Utenza" ("AbitazioneId", lower("Nome"));""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Bolletta");

            migrationBuilder.DropTable(
                name: "Utenza");
        }
    }
}
