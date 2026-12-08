using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Casa.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddChiaveClientMovimento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ChiaveClient",
                table: "Movimento",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Movimento_AbitazioneId_ChiaveClient",
                table: "Movimento",
                columns: new[] { "AbitazioneId", "ChiaveClient" },
                unique: true,
                filter: "\"ChiaveClient\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Movimento_AbitazioneId_ChiaveClient",
                table: "Movimento");

            migrationBuilder.DropColumn(
                name: "ChiaveClient",
                table: "Movimento");
        }
    }
}
