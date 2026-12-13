using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Casa.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddListaSpesa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ListaSpesa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    CreatoDaUtenteId = table.Column<int>(type: "integer", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ListaSpesa", x => x.Id);
                    table.UniqueConstraint("AK_ListaSpesa_AbitazioneId_Id", x => new { x.AbitazioneId, x.Id });
                    table.CheckConstraint("CK_ListaSpesa_Nome", "length(btrim(\"Nome\")) > 0");
                    table.ForeignKey(
                        name: "FK_ListaSpesa_Abitazione_AbitazioneId",
                        column: x => x.AbitazioneId,
                        principalTable: "Abitazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ListaSpesa_Utente_CreatoDaUtenteId",
                        column: x => x.CreatoDaUtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ArticoloSpesa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    ListaSpesaId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Quantita = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    Nota = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    AcquistatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    AcquistatoDaUtenteId = table.Column<int>(type: "integer", nullable: true),
                    CreatoDaUtenteId = table.Column<int>(type: "integer", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArticoloSpesa", x => x.Id);
                    table.CheckConstraint("CK_ArticoloSpesa_Acquisto", "(\"AcquistatoIl\" IS NULL) = (\"AcquistatoDaUtenteId\" IS NULL)");
                    table.CheckConstraint("CK_ArticoloSpesa_Nome", "length(btrim(\"Nome\")) > 0");
                    table.ForeignKey(
                        name: "FK_ArticoloSpesa_Abitazione_AbitazioneId",
                        column: x => x.AbitazioneId,
                        principalTable: "Abitazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ArticoloSpesa_ListaSpesa_AbitazioneId_ListaSpesaId",
                        columns: x => new { x.AbitazioneId, x.ListaSpesaId },
                        principalTable: "ListaSpesa",
                        principalColumns: new[] { "AbitazioneId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ArticoloSpesa_Utente_AcquistatoDaUtenteId",
                        column: x => x.AcquistatoDaUtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ArticoloSpesa_Utente_CreatoDaUtenteId",
                        column: x => x.CreatoDaUtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ArticoloSpesa_AbitazioneId_ListaSpesaId",
                table: "ArticoloSpesa",
                columns: new[] { "AbitazioneId", "ListaSpesaId" });

            migrationBuilder.CreateIndex(
                name: "IX_ArticoloSpesa_AcquistatoDaUtenteId",
                table: "ArticoloSpesa",
                column: "AcquistatoDaUtenteId");

            migrationBuilder.CreateIndex(
                name: "IX_ArticoloSpesa_CreatoDaUtenteId",
                table: "ArticoloSpesa",
                column: "CreatoDaUtenteId");

            migrationBuilder.CreateIndex(
                name: "IX_ArticoloSpesa_ListaSpesaId",
                table: "ArticoloSpesa",
                column: "ListaSpesaId");

            migrationBuilder.CreateIndex(
                name: "IX_ListaSpesa_CreatoDaUtenteId",
                table: "ListaSpesa",
                column: "CreatoDaUtenteId");

            // Indici su espressione: EF Core non sa esprimerli nel modello (vedi le configurazioni).
            migrationBuilder.Sql(
                """CREATE UNIQUE INDEX "IX_ListaSpesa_AbitazioneId_lower_Nome" ON "ListaSpesa" ("AbitazioneId", lower("Nome"));""");
            // Parziale: un nome si ripete solo tra articoli già acquistati.
            migrationBuilder.Sql(
                """CREATE UNIQUE INDEX "IX_ArticoloSpesa_ListaSpesaId_lower_Nome_DaAcquistare" ON "ArticoloSpesa" ("ListaSpesaId", lower("Nome")) WHERE "AcquistatoIl" IS NULL;""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP INDEX "IX_ArticoloSpesa_ListaSpesaId_lower_Nome_DaAcquistare";""");
            migrationBuilder.Sql("""DROP INDEX "IX_ListaSpesa_AbitazioneId_lower_Nome";""");

            migrationBuilder.DropTable(
                name: "ArticoloSpesa");

            migrationBuilder.DropTable(
                name: "ListaSpesa");
        }
    }
}
