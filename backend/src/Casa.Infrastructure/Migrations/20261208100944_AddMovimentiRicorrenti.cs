using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Casa.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMovimentiRicorrenti : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "DataOccorrenza",
                table: "Movimento",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MovimentoRicorrenteId",
                table: "Movimento",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MovimentoRicorrente",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    Importo = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    CategoriaId = table.Column<int>(type: "integer", nullable: true),
                    ModalitaPagamentoId = table.Column<int>(type: "integer", nullable: false),
                    ModalitaDestinazioneId = table.Column<int>(type: "integer", nullable: true),
                    Descrizione = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Frequenza = table.Column<short>(type: "smallint", nullable: false),
                    Intervallo = table.Column<short>(type: "smallint", nullable: false),
                    DataInizio = table.Column<DateOnly>(type: "date", nullable: false),
                    DataFine = table.Column<DateOnly>(type: "date", nullable: true),
                    NumeroOccorrenze = table.Column<short>(type: "smallint", nullable: true),
                    OccorrenzeGenerate = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    IndiceProssima = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    ProssimaData = table.Column<DateOnly>(type: "date", nullable: true),
                    Attiva = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatoDaUtenteId = table.Column<int>(type: "integer", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovimentoRicorrente", x => x.Id);
                    table.UniqueConstraint("AK_MovimentoRicorrente_AbitazioneId_Id", x => new { x.AbitazioneId, x.Id });
                    table.CheckConstraint("CK_MovimentoRicorrente_Coerenza", "(\"Tipo\" IN (1, 2) AND \"CategoriaId\" IS NOT NULL AND \"ModalitaDestinazioneId\" IS NULL)\nOR (\"Tipo\" = 3 AND \"CategoriaId\" IS NULL AND \"ModalitaDestinazioneId\" IS NOT NULL\n    AND \"ModalitaDestinazioneId\" <> \"ModalitaPagamentoId\")");
                    table.CheckConstraint("CK_MovimentoRicorrente_Fine", "(\"DataFine\" IS NULL OR \"NumeroOccorrenze\" IS NULL)\nAND (\"DataFine\" IS NULL OR \"DataFine\" >= \"DataInizio\")\nAND (\"NumeroOccorrenze\" IS NULL OR \"NumeroOccorrenze\" BETWEEN 1 AND 600)");
                    table.CheckConstraint("CK_MovimentoRicorrente_Frequenza", "\"Frequenza\" IN (1, 2, 3)");
                    table.CheckConstraint("CK_MovimentoRicorrente_Importo", "\"Importo\" > 0");
                    table.CheckConstraint("CK_MovimentoRicorrente_Intervallo", "\"Intervallo\" BETWEEN 1 AND 52");
                    table.CheckConstraint("CK_MovimentoRicorrente_Tipo", "\"Tipo\" IN (1, 2, 3)");
                    table.ForeignKey(
                        name: "FK_MovimentoRicorrente_Abitazione_AbitazioneId",
                        column: x => x.AbitazioneId,
                        principalTable: "Abitazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MovimentoRicorrente_Categoria_AbitazioneId_CategoriaId",
                        columns: x => new { x.AbitazioneId, x.CategoriaId },
                        principalTable: "Categoria",
                        principalColumns: new[] { "AbitazioneId", "Id" });
                    table.ForeignKey(
                        name: "FK_MovimentoRicorrente_ModalitaPagamento_AbitazioneId_Modalita~",
                        columns: x => new { x.AbitazioneId, x.ModalitaDestinazioneId },
                        principalTable: "ModalitaPagamento",
                        principalColumns: new[] { "AbitazioneId", "Id" });
                    table.ForeignKey(
                        name: "FK_MovimentoRicorrente_ModalitaPagamento_AbitazioneId_Modalit~1",
                        columns: x => new { x.AbitazioneId, x.ModalitaPagamentoId },
                        principalTable: "ModalitaPagamento",
                        principalColumns: new[] { "AbitazioneId", "Id" });
                    table.ForeignKey(
                        name: "FK_MovimentoRicorrente_Utente_CreatoDaUtenteId",
                        column: x => x.CreatoDaUtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Movimento_AbitazioneId_MovimentoRicorrenteId",
                table: "Movimento",
                columns: new[] { "AbitazioneId", "MovimentoRicorrenteId" });

            migrationBuilder.CreateIndex(
                name: "IX_Movimento_MovimentoRicorrenteId_DataOccorrenza",
                table: "Movimento",
                columns: new[] { "MovimentoRicorrenteId", "DataOccorrenza" },
                unique: true,
                filter: "\"MovimentoRicorrenteId\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Movimento_Ricorrenza",
                table: "Movimento",
                sql: "(\"MovimentoRicorrenteId\" IS NULL) = (\"DataOccorrenza\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_MovimentoRicorrente_AbitazioneId_Attiva_ProssimaData",
                table: "MovimentoRicorrente",
                columns: new[] { "AbitazioneId", "Attiva", "ProssimaData" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentoRicorrente_AbitazioneId_CategoriaId",
                table: "MovimentoRicorrente",
                columns: new[] { "AbitazioneId", "CategoriaId" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentoRicorrente_AbitazioneId_ModalitaDestinazioneId",
                table: "MovimentoRicorrente",
                columns: new[] { "AbitazioneId", "ModalitaDestinazioneId" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentoRicorrente_AbitazioneId_ModalitaPagamentoId",
                table: "MovimentoRicorrente",
                columns: new[] { "AbitazioneId", "ModalitaPagamentoId" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentoRicorrente_CreatoDaUtenteId",
                table: "MovimentoRicorrente",
                column: "CreatoDaUtenteId");

            migrationBuilder.AddForeignKey(
                name: "FK_Movimento_MovimentoRicorrente_AbitazioneId_MovimentoRicorre~",
                table: "Movimento",
                columns: new[] { "AbitazioneId", "MovimentoRicorrenteId" },
                principalTable: "MovimentoRicorrente",
                principalColumns: new[] { "AbitazioneId", "Id" });

            // Indice su espressione: EF Core non sa esprimerlo nel modello (vedi MovimentoRicorrenteConfigurazione).
            migrationBuilder.Sql(
                """CREATE UNIQUE INDEX "IX_MovimentoRicorrente_AbitazioneId_lower_Nome" ON "MovimentoRicorrente" ("AbitazioneId", lower("Nome"));""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Movimento_MovimentoRicorrente_AbitazioneId_MovimentoRicorre~",
                table: "Movimento");

            migrationBuilder.DropTable(
                name: "MovimentoRicorrente");

            migrationBuilder.DropIndex(
                name: "IX_Movimento_AbitazioneId_MovimentoRicorrenteId",
                table: "Movimento");

            migrationBuilder.DropIndex(
                name: "IX_Movimento_MovimentoRicorrenteId_DataOccorrenza",
                table: "Movimento");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Movimento_Ricorrenza",
                table: "Movimento");

            migrationBuilder.DropColumn(
                name: "DataOccorrenza",
                table: "Movimento");

            migrationBuilder.DropColumn(
                name: "MovimentoRicorrenteId",
                table: "Movimento");
        }
    }
}
