using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Casa.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMovimenti : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Movimento",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    Importo = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    CategoriaId = table.Column<int>(type: "integer", nullable: true),
                    ModalitaPagamentoId = table.Column<int>(type: "integer", nullable: false),
                    ModalitaDestinazioneId = table.Column<int>(type: "integer", nullable: true),
                    CreatoDaUtenteId = table.Column<int>(type: "integer", nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Movimento", x => x.Id);
                    table.CheckConstraint("CK_Movimento_Coerenza", "(\"Tipo\" IN (1, 2) AND \"CategoriaId\" IS NOT NULL AND \"ModalitaDestinazioneId\" IS NULL)\nOR (\"Tipo\" = 3 AND \"CategoriaId\" IS NULL AND \"ModalitaDestinazioneId\" IS NOT NULL\n    AND \"ModalitaDestinazioneId\" <> \"ModalitaPagamentoId\")");
                    table.CheckConstraint("CK_Movimento_Importo", "\"Importo\" > 0");
                    table.CheckConstraint("CK_Movimento_Tipo", "\"Tipo\" IN (1, 2, 3)");
                    table.ForeignKey(
                        name: "FK_Movimento_Abitazione_AbitazioneId",
                        column: x => x.AbitazioneId,
                        principalTable: "Abitazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Movimento_Categoria_AbitazioneId_CategoriaId",
                        columns: x => new { x.AbitazioneId, x.CategoriaId },
                        principalTable: "Categoria",
                        principalColumns: new[] { "AbitazioneId", "Id" });
                    table.ForeignKey(
                        name: "FK_Movimento_ModalitaPagamento_AbitazioneId_ModalitaDestinazio~",
                        columns: x => new { x.AbitazioneId, x.ModalitaDestinazioneId },
                        principalTable: "ModalitaPagamento",
                        principalColumns: new[] { "AbitazioneId", "Id" });
                    table.ForeignKey(
                        name: "FK_Movimento_ModalitaPagamento_AbitazioneId_ModalitaPagamentoId",
                        columns: x => new { x.AbitazioneId, x.ModalitaPagamentoId },
                        principalTable: "ModalitaPagamento",
                        principalColumns: new[] { "AbitazioneId", "Id" });
                    table.ForeignKey(
                        name: "FK_Movimento_Utente_CreatoDaUtenteId",
                        column: x => x.CreatoDaUtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Categoria_Tipo",
                table: "Categoria",
                sql: "\"Tipo\" IN (1, 2)");

            migrationBuilder.CreateIndex(
                name: "IX_Movimento_AbitazioneId_CategoriaId",
                table: "Movimento",
                columns: new[] { "AbitazioneId", "CategoriaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Movimento_AbitazioneId_Data",
                table: "Movimento",
                columns: new[] { "AbitazioneId", "Data" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Movimento_AbitazioneId_ModalitaDestinazioneId",
                table: "Movimento",
                columns: new[] { "AbitazioneId", "ModalitaDestinazioneId" });

            migrationBuilder.CreateIndex(
                name: "IX_Movimento_AbitazioneId_ModalitaPagamentoId",
                table: "Movimento",
                columns: new[] { "AbitazioneId", "ModalitaPagamentoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Movimento_CreatoDaUtenteId",
                table: "Movimento",
                column: "CreatoDaUtenteId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Movimento");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Categoria_Tipo",
                table: "Categoria");
        }
    }
}
