using Microsoft.EntityFrameworkCore.Migrations;

namespace ResourceBooking.Infrastructure.Migrations;

public partial class AddBookingSearchIndex : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_Bookings_ResourceId_Status_StartTime_Id",
            table: "Bookings",
            columns: new[] { "ResourceId", "Status", "StartTime", "Id" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_Bookings_ResourceId_Status_StartTime_Id", table: "Bookings");
    }
}
