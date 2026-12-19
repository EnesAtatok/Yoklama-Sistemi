using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yoklama.Api.Veri.Migrations
{
    /// <inheritdoc />
    public partial class MudurRolu : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Rol",
                table: "Ogretmen",
                type: "TEXT",
                maxLength: 10,
                nullable: false,
                defaultValue: "ogretmen");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Rol",
                table: "Ogretmen");
        }
    }
}
