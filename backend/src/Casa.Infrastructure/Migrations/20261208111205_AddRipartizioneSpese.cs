using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Casa.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddRipartizioneSpese : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<short>(
                name: "Divisione",
                table: "Movimento",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PagatoDaUtenteId",
                table: "Movimento",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RipartizioneAttiva",
                table: "Abitazione",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "RipartizioneDal",
                table: "Abitazione",
                type: "date",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Movimento_AbitazioneId_Id",
                table: "Movimento",
                columns: new[] { "AbitazioneId", "Id" });

            migrationBuilder.CreateTable(
                name: "QuotaMembro",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    UtenteId = table.Column<int>(type: "integer", nullable: false),
                    Peso = table.Column<short>(type: "smallint", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuotaMembro", x => x.Id);
                    table.CheckConstraint("CK_QuotaMembro_Peso", "\"Peso\" BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_QuotaMembro_Abitazione_AbitazioneId",
                        column: x => x.AbitazioneId,
                        principalTable: "Abitazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_QuotaMembro_Utente_UtenteId",
                        column: x => x.UtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "QuotaMovimento",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    MovimentoId = table.Column<int>(type: "integer", nullable: false),
                    UtenteId = table.Column<int>(type: "integer", nullable: false),
                    Importo = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuotaMovimento", x => x.Id);
                    table.CheckConstraint("CK_QuotaMovimento_Importo", "\"Importo\" >= 0");
                    table.ForeignKey(
                        name: "FK_QuotaMovimento_Movimento_AbitazioneId_MovimentoId",
                        columns: x => new { x.AbitazioneId, x.MovimentoId },
                        principalTable: "Movimento",
                        principalColumns: new[] { "AbitazioneId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_QuotaMovimento_Utente_UtenteId",
                        column: x => x.UtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Regolamento",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    DaUtenteId = table.Column<int>(type: "integer", nullable: false),
                    AUtenteId = table.Column<int>(type: "integer", nullable: false),
                    Importo = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    Nota = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CreatoDaUtenteId = table.Column<int>(type: "integer", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Regolamento", x => x.Id);
                    table.CheckConstraint("CK_Regolamento_Importo", "\"Importo\" > 0");
                    table.CheckConstraint("CK_Regolamento_Persone", "\"DaUtenteId\" <> \"AUtenteId\"");
                    table.ForeignKey(
                        name: "FK_Regolamento_Abitazione_AbitazioneId",
                        column: x => x.AbitazioneId,
                        principalTable: "Abitazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Regolamento_Utente_AUtenteId",
                        column: x => x.AUtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Regolamento_Utente_CreatoDaUtenteId",
                        column: x => x.CreatoDaUtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Regolamento_Utente_DaUtenteId",
                        column: x => x.DaUtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Movimento_PagatoDaUtenteId",
                table: "Movimento",
                column: "PagatoDaUtenteId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Movimento_Ripartizione",
                table: "Movimento",
                sql: "(\"Tipo\" = 2 OR (\"PagatoDaUtenteId\" IS NULL AND \"Divisione\" IS NULL))\r\nAND (\"Divisione\" IS NULL OR (\"PagatoDaUtenteId\" IS NOT NULL AND \"Divisione\" IN (1, 2, 3)))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Abitazione_Ripartizione",
                table: "Abitazione",
                sql: "NOT \"RipartizioneAttiva\" OR \"RipartizioneDal\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_QuotaMembro_AbitazioneId_UtenteId",
                table: "QuotaMembro",
                columns: new[] { "AbitazioneId", "UtenteId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuotaMembro_UtenteId",
                table: "QuotaMembro",
                column: "UtenteId");

            migrationBuilder.CreateIndex(
                name: "IX_QuotaMovimento_AbitazioneId_MovimentoId",
                table: "QuotaMovimento",
                columns: new[] { "AbitazioneId", "MovimentoId" });

            migrationBuilder.CreateIndex(
                name: "IX_QuotaMovimento_MovimentoId_UtenteId",
                table: "QuotaMovimento",
                columns: new[] { "MovimentoId", "UtenteId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuotaMovimento_UtenteId",
                table: "QuotaMovimento",
                column: "UtenteId");

            migrationBuilder.CreateIndex(
                name: "IX_Regolamento_AUtenteId",
                table: "Regolamento",
                column: "AUtenteId");

            migrationBuilder.CreateIndex(
                name: "IX_Regolamento_AbitazioneId_Data",
                table: "Regolamento",
                columns: new[] { "AbitazioneId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_Regolamento_CreatoDaUtenteId",
                table: "Regolamento",
                column: "CreatoDaUtenteId");

            migrationBuilder.CreateIndex(
                name: "IX_Regolamento_DaUtenteId",
                table: "Regolamento",
                column: "DaUtenteId");

            migrationBuilder.AddForeignKey(
                name: "FK_Movimento_Utente_PagatoDaUtenteId",
                table: "Movimento",
                column: "PagatoDaUtenteId",
                principalTable: "Utente",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Movimento_Utente_PagatoDaUtenteId",
                table: "Movimento");

            migrationBuilder.DropTable(
                name: "QuotaMembro");

            migrationBuilder.DropTable(
                name: "QuotaMovimento");

            migrationBuilder.DropTable(
                name: "Regolamento");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Movimento_AbitazioneId_Id",
                table: "Movimento");

            migrationBuilder.DropIndex(
                name: "IX_Movimento_PagatoDaUtenteId",
                table: "Movimento");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Movimento_Ripartizione",
                table: "Movimento");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Abitazione_Ripartizione",
                table: "Abitazione");

            migrationBuilder.DropColumn(
                name: "Divisione",
                table: "Movimento");

            migrationBuilder.DropColumn(
                name: "PagatoDaUtenteId",
                table: "Movimento");

            migrationBuilder.DropColumn(
                name: "RipartizioneAttiva",
                table: "Abitazione");

            migrationBuilder.DropColumn(
                name: "RipartizioneDal",
                table: "Abitazione");
        }
    }
}
