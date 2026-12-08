using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Casa.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSoglieModalitaCategoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Movimento_AbitazioneId_CategoriaId",
                table: "Movimento");

            migrationBuilder.AddColumn<int>(
                name: "ModalitaPagamentoId",
                table: "Categoria",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SogliaSpesa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    CategoriaId = table.Column<int>(type: "integer", nullable: false),
                    Periodo = table.Column<short>(type: "smallint", nullable: false),
                    Importo = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    PercentualeAvviso = table.Column<short>(type: "smallint", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SogliaSpesa", x => x.Id);
                    table.CheckConstraint("CK_SogliaSpesa_Importo", "\"Importo\" > 0");
                    table.CheckConstraint("CK_SogliaSpesa_PercentualeAvviso", "\"PercentualeAvviso\" BETWEEN 1 AND 100");
                    table.CheckConstraint("CK_SogliaSpesa_Periodo", "\"Periodo\" IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_SogliaSpesa_Abitazione_AbitazioneId",
                        column: x => x.AbitazioneId,
                        principalTable: "Abitazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SogliaSpesa_Categoria_AbitazioneId_CategoriaId",
                        columns: x => new { x.AbitazioneId, x.CategoriaId },
                        principalTable: "Categoria",
                        principalColumns: new[] { "AbitazioneId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Movimento_AbitazioneId_CategoriaId_Data",
                table: "Movimento",
                columns: new[] { "AbitazioneId", "CategoriaId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_Categoria_AbitazioneId_ModalitaPagamentoId",
                table: "Categoria",
                columns: new[] { "AbitazioneId", "ModalitaPagamentoId" });

            migrationBuilder.CreateIndex(
                name: "IX_SogliaSpesa_AbitazioneId_CategoriaId",
                table: "SogliaSpesa",
                columns: new[] { "AbitazioneId", "CategoriaId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Categoria_ModalitaPagamento_AbitazioneId_ModalitaPagamentoId",
                table: "Categoria",
                columns: new[] { "AbitazioneId", "ModalitaPagamentoId" },
                principalTable: "ModalitaPagamento",
                principalColumns: new[] { "AbitazioneId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Categoria_ModalitaPagamento_AbitazioneId_ModalitaPagamentoId",
                table: "Categoria");

            migrationBuilder.DropTable(
                name: "SogliaSpesa");

            migrationBuilder.DropIndex(
                name: "IX_Movimento_AbitazioneId_CategoriaId_Data",
                table: "Movimento");

            migrationBuilder.DropIndex(
                name: "IX_Categoria_AbitazioneId_ModalitaPagamentoId",
                table: "Categoria");

            migrationBuilder.DropColumn(
                name: "ModalitaPagamentoId",
                table: "Categoria");

            migrationBuilder.CreateIndex(
                name: "IX_Movimento_AbitazioneId_CategoriaId",
                table: "Movimento",
                columns: new[] { "AbitazioneId", "CategoriaId" });
        }
    }
}
