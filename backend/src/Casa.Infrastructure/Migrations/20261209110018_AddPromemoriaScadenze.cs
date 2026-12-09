using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Casa.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPromemoriaScadenze : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<short>(
                name: "GiorniPreavvisoBollette",
                table: "MembroAbitazione",
                type: "smallint",
                nullable: false,
                defaultValue: (short)3);

            migrationBuilder.AddColumn<bool>(
                name: "PromemoriaBollette",
                table: "MembroAbitazione",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Bolletta_AbitazioneId_Id",
                table: "Bolletta",
                columns: new[] { "AbitazioneId", "Id" });

            migrationBuilder.CreateTable(
                name: "DispositivoNotifiche",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UtenteId = table.Column<int>(type: "integer", nullable: false),
                    Token = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    Piattaforma = table.Column<short>(type: "smallint", nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    UltimoUsoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DispositivoNotifiche", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DispositivoNotifiche_Utente_UtenteId",
                        column: x => x.UtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PromemoriaInviato",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AbitazioneId = table.Column<int>(type: "integer", nullable: false),
                    BollettaId = table.Column<int>(type: "integer", nullable: false),
                    UtenteId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    InviatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PromemoriaInviato", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PromemoriaInviato_Abitazione_AbitazioneId",
                        column: x => x.AbitazioneId,
                        principalTable: "Abitazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PromemoriaInviato_Bolletta_AbitazioneId_BollettaId",
                        columns: x => new { x.AbitazioneId, x.BollettaId },
                        principalTable: "Bolletta",
                        principalColumns: new[] { "AbitazioneId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PromemoriaInviato_Utente_UtenteId",
                        column: x => x.UtenteId,
                        principalTable: "Utente",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_MembroAbitazione_GiorniPreavvisoBollette",
                table: "MembroAbitazione",
                sql: "\"GiorniPreavvisoBollette\" IN (1, 3, 7)");

            migrationBuilder.CreateIndex(
                name: "IX_DispositivoNotifiche_Token",
                table: "DispositivoNotifiche",
                column: "Token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DispositivoNotifiche_UtenteId",
                table: "DispositivoNotifiche",
                column: "UtenteId");

            migrationBuilder.CreateIndex(
                name: "IX_PromemoriaInviato_AbitazioneId_BollettaId",
                table: "PromemoriaInviato",
                columns: new[] { "AbitazioneId", "BollettaId" });

            migrationBuilder.CreateIndex(
                name: "IX_PromemoriaInviato_BollettaId_UtenteId_Tipo",
                table: "PromemoriaInviato",
                columns: new[] { "BollettaId", "UtenteId", "Tipo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PromemoriaInviato_UtenteId",
                table: "PromemoriaInviato",
                column: "UtenteId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DispositivoNotifiche");

            migrationBuilder.DropTable(
                name: "PromemoriaInviato");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MembroAbitazione_GiorniPreavvisoBollette",
                table: "MembroAbitazione");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Bolletta_AbitazioneId_Id",
                table: "Bolletta");

            migrationBuilder.DropColumn(
                name: "GiorniPreavvisoBollette",
                table: "MembroAbitazione");

            migrationBuilder.DropColumn(
                name: "PromemoriaBollette",
                table: "MembroAbitazione");
        }
    }
}
