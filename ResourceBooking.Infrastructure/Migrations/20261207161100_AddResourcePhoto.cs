using Microsoft.EntityFrameworkCore.Migrations;

namespace ResourceBooking.Infrastructure.Migrations;

public partial class AddResourcePhoto : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "PhotoFileName", table: "Resources",
            type: "varchar(255)", maxLength: 255, nullable: true)
            .Annotation("MySql:CharSet", "utf8mb4");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "PhotoFileName", table: "Resources");
    }
}
