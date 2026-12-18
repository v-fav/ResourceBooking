using Microsoft.EntityFrameworkCore.Migrations;

namespace ResourceBooking.Infrastructure.Migrations;

public partial class AddGoogleLogin : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "GoogleId", table: "Users", type: "varchar(255)",
            maxLength: 255, nullable: true, collation: "utf8mb4_bin");
        migrationBuilder.CreateIndex(
            name: "IX_Users_GoogleId", table: "Users", column: "GoogleId", unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_Users_GoogleId", table: "Users");
        migrationBuilder.DropColumn(name: "GoogleId", table: "Users");
    }
}
