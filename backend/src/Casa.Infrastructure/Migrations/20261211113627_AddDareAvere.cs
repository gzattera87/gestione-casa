using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Casa.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDareAvere : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CategoriaCreditiId",
                table: "Abitazione",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CategoriaDebitiId",
                table: "Abitazione",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "VoceDareAvere",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    Controparte = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Importo = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    MovimentoId = table.Column<int>(type: "integer", nullable: true),
                    CreatoDaUtenteId = table.Column<int>(type: "integer", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VoceDareAvere", x => x.Id);
                    table.CheckConstraint("CK_VoceDareAvere_Controparte", "length(btrim(\"Controparte\")) > 0");
                    table.CheckConstraint("CK_VoceDareAvere_Importo", "\"Importo\" > 0");
                    table.CheckConstraint("CK_VoceDareAvere_Tipo", "\"Tipo\" IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_VoceDareAvere_Abitazione_AbitazioneId",
                        column: x => x.AbitazioneId,
                        principalTable: "Abitazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_VoceDareAvere_Movimento_AbitazioneId_MovimentoId",
                        columns: x => new { x.AbitazioneId, x.MovimentoId },
                        principalTable: "Movimento",
                        principalColumns: new[] { "AbitazioneId", "Id" });
                    table.ForeignKey(
                        name: "FK_VoceDareAvere_Utente_CreatoDaUtenteId",
                        column: x => x.CreatoDaUtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Abitazione_Id_CategoriaCreditiId",
                table: "Abitazione",
                columns: new[] { "Id", "CategoriaCreditiId" });

            migrationBuilder.CreateIndex(
                name: "IX_Abitazione_Id_CategoriaDebitiId",
                table: "Abitazione",
                columns: new[] { "Id", "CategoriaDebitiId" });

            migrationBuilder.CreateIndex(
                name: "IX_VoceDareAvere_AbitazioneId_CreatoDaUtenteId_Data",
                table: "VoceDareAvere",
                columns: new[] { "AbitazioneId", "CreatoDaUtenteId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_VoceDareAvere_AbitazioneId_MovimentoId",
                table: "VoceDareAvere",
                columns: new[] { "AbitazioneId", "MovimentoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VoceDareAvere_CreatoDaUtenteId",
                table: "VoceDareAvere",
                column: "CreatoDaUtenteId");

            migrationBuilder.CreateIndex(
                name: "IX_VoceDareAvere_MovimentoId",
                table: "VoceDareAvere",
                column: "MovimentoId",
                unique: true,
                filter: "\"MovimentoId\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Abitazione_Categoria_Id_CategoriaCreditiId",
                table: "Abitazione",
                columns: new[] { "Id", "CategoriaCreditiId" },
                principalTable: "Categoria",
                principalColumns: new[] { "AbitazioneId", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_Abitazione_Categoria_Id_CategoriaDebitiId",
                table: "Abitazione",
                columns: new[] { "Id", "CategoriaDebitiId" },
                principalTable: "Categoria",
                principalColumns: new[] { "AbitazioneId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Abitazione_Categoria_Id_CategoriaCreditiId",
                table: "Abitazione");

            migrationBuilder.DropForeignKey(
                name: "FK_Abitazione_Categoria_Id_CategoriaDebitiId",
                table: "Abitazione");

            migrationBuilder.DropTable(
                name: "VoceDareAvere");

            migrationBuilder.DropIndex(
                name: "IX_Abitazione_Id_CategoriaCreditiId",
                table: "Abitazione");

            migrationBuilder.DropIndex(
                name: "IX_Abitazione_Id_CategoriaDebitiId",
                table: "Abitazione");

            migrationBuilder.DropColumn(
                name: "CategoriaCreditiId",
                table: "Abitazione");

            migrationBuilder.DropColumn(
                name: "CategoriaDebitiId",
                table: "Abitazione");
        }
    }
}
