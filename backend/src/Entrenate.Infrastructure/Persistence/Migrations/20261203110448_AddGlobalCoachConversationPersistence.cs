using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entrenate.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGlobalCoachConversationPersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ConversacionesCoach",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    CreadaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UltimaActividadUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UltimaSecuencia = table.Column<int>(type: "integer", nullable: false),
                    EstadoEstructuradoJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    VersionEstadoEstructurado = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConversacionesCoach", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TurnosConversacionalesCoach",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ConversacionId = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    ClientTurnId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Secuencia = table.Column<int>(type: "integer", nullable: false),
                    MensajeUsuario = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    RespuestaCoach = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    Estado = table.Column<int>(type: "integer", nullable: false),
                    AttemptId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProcesandoExpiraUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CodigoError = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    MensajeErrorSeguro = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ActualizadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TurnosConversacionalesCoach", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TurnosConversacionalesCoach_ConversacionesCoach_Conversacio~",
                        column: x => x.ConversacionId,
                        principalTable: "ConversacionesCoach",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ConversacionesCoach_UltimaActividadUtc",
                table: "ConversacionesCoach",
                column: "UltimaActividadUtc");

            migrationBuilder.CreateIndex(
                name: "IX_ConversacionesCoach_UsuarioId_UltimaActividadUtc",
                table: "ConversacionesCoach",
                columns: new[] { "UsuarioId", "UltimaActividadUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TurnosConversacionalesCoach_ConversacionId_Estado_Secuencia",
                table: "TurnosConversacionalesCoach",
                columns: new[] { "ConversacionId", "Estado", "Secuencia" });

            migrationBuilder.CreateIndex(
                name: "UX_TurnosConversacionalesCoach_ConversacionId_ClientTurnId",
                table: "TurnosConversacionalesCoach",
                columns: new[] { "ConversacionId", "ClientTurnId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_TurnosConversacionalesCoach_ConversacionId_Procesando",
                table: "TurnosConversacionalesCoach",
                column: "ConversacionId",
                unique: true,
                filter: "\"Estado\" = 1");

            migrationBuilder.CreateIndex(
                name: "UX_TurnosConversacionalesCoach_ConversacionId_Secuencia",
                table: "TurnosConversacionalesCoach",
                columns: new[] { "ConversacionId", "Secuencia" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TurnosConversacionalesCoach");

            migrationBuilder.DropTable(
                name: "ConversacionesCoach");
        }
    }
}
