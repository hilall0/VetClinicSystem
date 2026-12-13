using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetClinicSystem.Migrations
{
    /// <inheritdoc />
    public partial class UpdateModelsForRequirements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PhotoUrl",
                table: "Pets",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Weight",
                table: "Pets",
                type: "double precision",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ServiceVeterinarian",
                columns: table => new
                {
                    ServicesId = table.Column<int>(type: "integer", nullable: false),
                    VeterinariansId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceVeterinarian", x => new { x.ServicesId, x.VeterinariansId });
                    table.ForeignKey(
                        name: "FK_ServiceVeterinarian_Services_ServicesId",
                        column: x => x.ServicesId,
                        principalTable: "Services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ServiceVeterinarian_Veterinarians_VeterinariansId",
                        column: x => x.VeterinariansId,
                        principalTable: "Veterinarians",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceVeterinarian_VeterinariansId",
                table: "ServiceVeterinarian",
                column: "VeterinariansId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ServiceVeterinarian");

            migrationBuilder.DropColumn(
                name: "PhotoUrl",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "Weight",
                table: "Pets");
        }
    }
}
