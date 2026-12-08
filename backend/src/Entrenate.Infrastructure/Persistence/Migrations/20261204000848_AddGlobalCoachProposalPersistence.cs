using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entrenate.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGlobalCoachProposalPersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PropuestasConversacionCoach",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ConversacionId = table.Column<Guid>(type: "uuid", nullable: false),
                    TurnoOrigenId = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    Tipo = table.Column<int>(type: "integer", nullable: false),
                    ExternalProposalId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ProposalHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    SchemaVersion = table.Column<int>(type: "integer", nullable: false),
                    RequestSnapshotJson = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    ResumenEstructuradoJson = table.Column<string>(type: "character varying(64000)", maxLength: 64000, nullable: false),
                    EsFactible = table.Column<bool>(type: "boolean", nullable: false),
                    Estado = table.Column<int>(type: "integer", nullable: false),
                    CreadoEnUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiraEnUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ActualizadoEnUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ConfirmacionAttemptId = table.Column<Guid>(type: "uuid", nullable: true),
                    ConfirmandoExpiraUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RecursoCreadoId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResultadoEjecucionJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    UltimoCodigoError = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UltimoMensajeErrorSeguro = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropuestasConversacionCoach", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PropuestasConversacionCoach_ConversacionesCoach_Conversacio~",
                        column: x => x.ConversacionId,
                        principalTable: "ConversacionesCoach",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PropuestasConversacionCoach_TurnosConversacionalesCoach_Tur~",
                        column: x => x.TurnoOrigenId,
                        principalTable: "TurnosConversacionalesCoach",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PropuestasConversacionCoach_Conversacion_Estado",
                table: "PropuestasConversacionCoach",
                columns: new[] { "ConversacionId", "Estado" });

            migrationBuilder.CreateIndex(
                name: "IX_PropuestasConversacionCoach_TurnoOrigenId",
                table: "PropuestasConversacionCoach",
                column: "TurnoOrigenId");

            migrationBuilder.CreateIndex(
                name: "IX_PropuestasConversacionCoach_Usuario_Conversacion_Creado",
                table: "PropuestasConversacionCoach",
                columns: new[] { "UsuarioId", "ConversacionId", "CreadoEnUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_PropuestasConversacionCoach_Conversacion_Confirmando",
                table: "PropuestasConversacionCoach",
                column: "ConversacionId",
                unique: true,
                filter: "\"Estado\" = 2");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PropuestasConversacionCoach");
        }
    }
}
