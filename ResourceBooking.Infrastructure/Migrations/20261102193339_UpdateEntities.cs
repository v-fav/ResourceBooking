using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceBooking.Infrastructure.Migrations;

/// <inheritdoc />
public partial class UpdateEntities : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Bookings_Resources_ResourceId",
            table: "Bookings");

        migrationBuilder.DropForeignKey(
            name: "FK_Bookings_Users_UserId",
            table: "Bookings");

        migrationBuilder.AlterColumn<string>(
            name: "Username",
            table: "Users",
            type: "varchar(100)",
            maxLength: 100,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "longtext")
            .Annotation("MySql:CharSet", "utf8mb4")
            .OldAnnotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.AlterColumn<string>(
            name: "Role",
            table: "Users",
            type: "varchar(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "client",
            oldClrType: typeof(string),
            oldType: "longtext")
            .Annotation("MySql:CharSet", "utf8mb4")
            .OldAnnotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.AlterColumn<string>(
            name: "Email",
            table: "Users",
            type: "varchar(255)",
            maxLength: 255,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "longtext")
            .Annotation("MySql:CharSet", "utf8mb4")
            .OldAnnotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.AlterColumn<string>(
            name: "Name",
            table: "Resources",
            type: "varchar(150)",
            maxLength: 150,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "longtext")
            .Annotation("MySql:CharSet", "utf8mb4")
            .OldAnnotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.AlterColumn<decimal>(
            name: "HourlyRate",
            table: "Resources",
            type: "decimal(10,2)",
            precision: 10,
            scale: 2,
            nullable: false,
            oldClrType: typeof(decimal),
            oldType: "decimal(65,30)");

        migrationBuilder.AlterColumn<string>(
            name: "Description",
            table: "Resources",
            type: "varchar(1000)",
            maxLength: 1000,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "longtext",
            oldNullable: true)
            .Annotation("MySql:CharSet", "utf8mb4")
            .OldAnnotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.AddColumn<int>(
            name: "OwnerId",
            table: "Resources",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "PhotoUrl",
            table: "Resources",
            type: "varchar(2048)",
            maxLength: 2048,
            nullable: true)
            .Annotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.AddColumn<string>(
            name: "Type",
            table: "Resources",
            type: "varchar(80)",
            maxLength: 80,
            nullable: false,
            defaultValue: "")
            .Annotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.AlterColumn<string>(
            name: "Status",
            table: "Bookings",
            type: "varchar(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "Pending",
            oldClrType: typeof(string),
            oldType: "longtext")
            .Annotation("MySql:CharSet", "utf8mb4")
            .OldAnnotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.CreateIndex(
            name: "IX_Users_Email",
            table: "Users",
            column: "Email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Resources_OwnerId",
            table: "Resources",
            column: "OwnerId");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Resources_HourlyRate",
            table: "Resources",
            sql: "`HourlyRate` >= 0");

        migrationBuilder.CreateIndex(
            name: "IX_Bookings_ResourceId_StartTime_EndTime",
            table: "Bookings",
            columns: new[] { "ResourceId", "StartTime", "EndTime" });

        migrationBuilder.AddCheckConstraint(
            name: "CK_Bookings_TimeRange",
            table: "Bookings",
            sql: "`EndTime` > `StartTime`");

        migrationBuilder.AddForeignKey(
            name: "FK_Bookings_Resources_ResourceId",
            table: "Bookings",
            column: "ResourceId",
            principalTable: "Resources",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Bookings_Users_UserId",
            table: "Bookings",
            column: "UserId",
            principalTable: "Users",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Resources_Users_OwnerId",
            table: "Resources",
            column: "OwnerId",
            principalTable: "Users",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Bookings_Resources_ResourceId",
            table: "Bookings");

        migrationBuilder.DropForeignKey(
            name: "FK_Bookings_Users_UserId",
            table: "Bookings");

        migrationBuilder.DropForeignKey(
            name: "FK_Resources_Users_OwnerId",
            table: "Resources");

        migrationBuilder.DropIndex(
            name: "IX_Users_Email",
            table: "Users");

        migrationBuilder.DropIndex(
            name: "IX_Resources_OwnerId",
            table: "Resources");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Resources_HourlyRate",
            table: "Resources");

        migrationBuilder.DropIndex(
            name: "IX_Bookings_ResourceId_StartTime_EndTime",
            table: "Bookings");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Bookings_TimeRange",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "OwnerId",
            table: "Resources");

        migrationBuilder.DropColumn(
            name: "PhotoUrl",
            table: "Resources");

        migrationBuilder.DropColumn(
            name: "Type",
            table: "Resources");

        migrationBuilder.AlterColumn<string>(
            name: "Username",
            table: "Users",
            type: "longtext",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "varchar(100)",
            oldMaxLength: 100)
            .Annotation("MySql:CharSet", "utf8mb4")
            .OldAnnotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.AlterColumn<string>(
            name: "Role",
            table: "Users",
            type: "longtext",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "varchar(20)",
            oldMaxLength: 20,
            oldDefaultValue: "client")
            .Annotation("MySql:CharSet", "utf8mb4")
            .OldAnnotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.AlterColumn<string>(
            name: "Email",
            table: "Users",
            type: "longtext",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "varchar(255)",
            oldMaxLength: 255)
            .Annotation("MySql:CharSet", "utf8mb4")
            .OldAnnotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.AlterColumn<string>(
            name: "Name",
            table: "Resources",
            type: "longtext",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "varchar(150)",
            oldMaxLength: 150)
            .Annotation("MySql:CharSet", "utf8mb4")
            .OldAnnotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.AlterColumn<decimal>(
            name: "HourlyRate",
            table: "Resources",
            type: "decimal(65,30)",
            nullable: false,
            oldClrType: typeof(decimal),
            oldType: "decimal(10,2)",
            oldPrecision: 10,
            oldScale: 2);

        migrationBuilder.AlterColumn<string>(
            name: "Description",
            table: "Resources",
            type: "longtext",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "varchar(1000)",
            oldMaxLength: 1000,
            oldNullable: true)
            .Annotation("MySql:CharSet", "utf8mb4")
            .OldAnnotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.AlterColumn<string>(
            name: "Status",
            table: "Bookings",
            type: "longtext",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "varchar(20)",
            oldMaxLength: 20,
            oldDefaultValue: "Pending")
            .Annotation("MySql:CharSet", "utf8mb4")
            .OldAnnotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.AddForeignKey(
            name: "FK_Bookings_Resources_ResourceId",
            table: "Bookings",
            column: "ResourceId",
            principalTable: "Resources",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Bookings_Users_UserId",
            table: "Bookings",
            column: "UserId",
            principalTable: "Users",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }
}
