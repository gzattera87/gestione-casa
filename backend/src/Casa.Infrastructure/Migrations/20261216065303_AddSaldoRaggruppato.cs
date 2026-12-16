using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Casa.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSaldoRaggruppato : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_VoceDareAvere_AbitazioneId_MovimentoId",
                table: "VoceDareAvere");

            migrationBuilder.DropIndex(
                name: "IX_VoceDareAvere_MovimentoId",
                table: "VoceDareAvere");

            migrationBuilder.CreateIndex(
                name: "IX_VoceDareAvere_AbitazioneId_MovimentoId",
                table: "VoceDareAvere",
                columns: new[] { "AbitazioneId", "MovimentoId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_VoceDareAvere_AbitazioneId_MovimentoId",
                table: "VoceDareAvere");

            migrationBuilder.CreateIndex(
                name: "IX_VoceDareAvere_AbitazioneId_MovimentoId",
                table: "VoceDareAvere",
                columns: new[] { "AbitazioneId", "MovimentoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VoceDareAvere_MovimentoId",
                table: "VoceDareAvere",
                column: "MovimentoId",
                unique: true,
                filter: "\"MovimentoId\" IS NOT NULL");
        }
    }
}
