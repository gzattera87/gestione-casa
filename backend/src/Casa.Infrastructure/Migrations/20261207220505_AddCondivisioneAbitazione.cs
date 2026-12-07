using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Casa.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCondivisioneAbitazione : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InvitoAbitazione",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    Codice = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Ruolo = table.Column<short>(type: "smallint", nullable: false),
                    CreatoDaUtenteId = table.Column<int>(type: "integer", nullable: false),
                    ScadeIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    UsatoDaUtenteId = table.Column<int>(type: "integer", nullable: true),
                    UsatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    RevocatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvitoAbitazione", x => x.Id);
                    table.CheckConstraint("CK_InvitoAbitazione_Ruolo", "\"Ruolo\" IN (1, 2)");
                    table.CheckConstraint("CK_InvitoAbitazione_Uso", "(\"UsatoIl\" IS NULL) = (\"UsatoDaUtenteId\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_InvitoAbitazione_Abitazione_AbitazioneId",
                        column: x => x.AbitazioneId,
                        principalTable: "Abitazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InvitoAbitazione_Utente_CreatoDaUtenteId",
                        column: x => x.CreatoDaUtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_InvitoAbitazione_Utente_UsatoDaUtenteId",
                        column: x => x.UsatoDaUtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_InvitoAbitazione_AbitazioneId",
                table: "InvitoAbitazione",
                column: "AbitazioneId");

            migrationBuilder.CreateIndex(
                name: "IX_InvitoAbitazione_Codice",
                table: "InvitoAbitazione",
                column: "Codice",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvitoAbitazione_CreatoDaUtenteId",
                table: "InvitoAbitazione",
                column: "CreatoDaUtenteId");

            migrationBuilder.CreateIndex(
                name: "IX_InvitoAbitazione_UsatoDaUtenteId",
                table: "InvitoAbitazione",
                column: "UsatoDaUtenteId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InvitoAbitazione");
        }
    }
}
