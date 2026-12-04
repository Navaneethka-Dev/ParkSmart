using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ParkSmart.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddM1ToM4Features : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AreaKeywords",
                table: "ParkingLocations",
                type: "TEXT",
                maxLength: 300,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "ParkingLocations",
                type: "REAL",
                nullable: false,
                defaultValue: 11.0168);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "ParkingLocations",
                type: "REAL",
                nullable: false,
                defaultValue: 76.9558);

            migrationBuilder.AddColumn<string>(
                name: "OperatorUserId",
                table: "ParkingLocations",
                type: "TEXT",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LevelId",
                table: "ParkingSlots",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsMonthlyPass",
                table: "Bookings",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "Levels",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ParkingLocationId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    ZoneCode = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    DisplayOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Levels", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Levels_ParkingLocations_ParkingLocationId",
                        column: x => x.ParkingLocationId,
                        principalTable: "ParkingLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EntryExitLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    BookingId = table.Column<int>(type: "INTEGER", nullable: false),
                    ParkingSlotId = table.Column<int>(type: "INTEGER", nullable: false),
                    VehicleId = table.Column<int>(type: "INTEGER", nullable: false),
                    OperatorUserId = table.Column<string>(type: "TEXT", maxLength: 450, nullable: true),
                    EntryTimeUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ExitTimeUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    GateCode = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    Remarks = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntryExitLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EntryExitLogs_AspNetUsers_OperatorUserId",
                        column: x => x.OperatorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_EntryExitLogs_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EntryExitLogs_ParkingSlots_ParkingSlotId",
                        column: x => x.ParkingSlotId,
                        principalTable: "ParkingSlots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EntryExitLogs_Vehicles_VehicleId",
                        column: x => x.VehicleId,
                        principalTable: "Vehicles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Payments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    InvoiceNumber = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    BookingId = table.Column<int>(type: "INTEGER", nullable: false),
                    UserId = table.Column<string>(type: "TEXT", nullable: false),
                    DurationHours = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    HourlyRate = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    IsMonthlyPassApplied = table.Column<bool>(type: "INTEGER", nullable: false),
                    PaymentMethod = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    CalculationSource = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    GeneratedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    PaidAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Payments_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payments_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ParkingLocations_OperatorUserId",
                table: "ParkingLocations",
                column: "OperatorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ParkingSlots_LevelId",
                table: "ParkingSlots",
                column: "LevelId");

            migrationBuilder.CreateIndex(
                name: "IX_EntryExitLogs_BookingId",
                table: "EntryExitLogs",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EntryExitLogs_OperatorUserId",
                table: "EntryExitLogs",
                column: "OperatorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EntryExitLogs_ParkingSlotId",
                table: "EntryExitLogs",
                column: "ParkingSlotId");

            migrationBuilder.CreateIndex(
                name: "IX_EntryExitLogs_VehicleId",
                table: "EntryExitLogs",
                column: "VehicleId");

            migrationBuilder.CreateIndex(
                name: "IX_Levels_ParkingLocationId_Name",
                table: "Levels",
                columns: new[] { "ParkingLocationId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_BookingId",
                table: "Payments",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_InvoiceNumber",
                table: "Payments",
                column: "InvoiceNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_UserId",
                table: "Payments",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_ParkingLocations_AspNetUsers_OperatorUserId",
                table: "ParkingLocations",
                column: "OperatorUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_ParkingSlots_Levels_LevelId",
                table: "ParkingSlots",
                column: "LevelId",
                principalTable: "Levels",
                principalColumn: "Id");

            if (ActiveProvider == "Microsoft.EntityFrameworkCore.SqlServer")
            {
                migrationBuilder.Sql(@"
CREATE OR ALTER PROCEDURE dbo.sp_CalculateAndCreateBill
    @BookingId INT,
    @EntryTimeUtc DATETIME2,
    @ExitTimeUtc DATETIME2,
    @ApplyMonthlyPass BIT
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM dbo.Payments WHERE BookingId = @BookingId)
        RETURN;

    DECLARE @UserId NVARCHAR(450), @HourlyRate DECIMAL(10,2);
    SELECT @UserId = b.UserId,
           @HourlyRate = CASE WHEN b.HourlyRate > 0 THEN b.HourlyRate ELSE COALESCE(s.PricePerHourOverride, l.PricePerHour) END
    FROM dbo.Bookings b
    INNER JOIN dbo.ParkingSlots s ON b.ParkingSlotId = s.Id
    INNER JOIN dbo.ParkingLocations l ON s.ParkingLocationId = l.Id
    WHERE b.Id = @BookingId;

    IF @UserId IS NULL RETURN;

    DECLARE @Minutes FLOAT = DATEDIFF(MINUTE, @EntryTimeUtc, CASE WHEN @ExitTimeUtc > @EntryTimeUtc THEN @ExitTimeUtc ELSE DATEADD(MINUTE, 30, @EntryTimeUtc) END);
    DECLARE @HalfHours DECIMAL(8,2) = CEILING(@Minutes / 30.0);
    DECLARE @DurationHours DECIMAL(8,2) = CASE WHEN @HalfHours * 0.5 < 1.0 THEN 1.0 ELSE @HalfHours * 0.5 END;
    DECLARE @Amount DECIMAL(10,2) = CASE WHEN @ApplyMonthlyPass = 1 THEN 0.00 ELSE ROUND(@DurationHours * @HourlyRate, 2) END;
    DECLARE @Invoice NVARCHAR(36) = CONCAT('INV-', FORMAT(SYSUTCDATETIME(), 'yyyyMMdd'), '-', LEFT(REPLACE(CONVERT(NVARCHAR(36), NEWID()), '-', ''), 6));

    INSERT INTO dbo.Payments (InvoiceNumber, BookingId, UserId, DurationHours, HourlyRate, Amount, IsMonthlyPassApplied, PaymentMethod, Status, CalculationSource, GeneratedAtUtc, PaidAtUtc)
    VALUES (
        @Invoice,
        @BookingId,
        @UserId,
        @DurationHours,
        @HourlyRate,
        @Amount,
        @ApplyMonthlyPass,
        CASE WHEN @ApplyMonthlyPass = 1 THEN 3 ELSE 0 END,
        CASE WHEN @ApplyMonthlyPass = 1 THEN 2 ELSE 0 END,
        'StoredProcedure',
        SYSUTCDATETIME(),
        CASE WHEN @ApplyMonthlyPass = 1 THEN SYSUTCDATETIME() ELSE NULL END
    );
END;");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider == "Microsoft.EntityFrameworkCore.SqlServer")
            {
                migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.sp_CalculateAndCreateBill;");
            }

            migrationBuilder.DropForeignKey(
                name: "FK_ParkingLocations_AspNetUsers_OperatorUserId",
                table: "ParkingLocations");

            migrationBuilder.DropForeignKey(
                name: "FK_ParkingSlots_Levels_LevelId",
                table: "ParkingSlots");

            migrationBuilder.DropTable(
                name: "EntryExitLogs");

            migrationBuilder.DropTable(
                name: "Levels");

            migrationBuilder.DropTable(
                name: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_ParkingLocations_OperatorUserId",
                table: "ParkingLocations");

            migrationBuilder.DropIndex(
                name: "IX_ParkingSlots_LevelId",
                table: "ParkingSlots");

            migrationBuilder.DropColumn(
                name: "AreaKeywords",
                table: "ParkingLocations");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "ParkingLocations");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "ParkingLocations");

            migrationBuilder.DropColumn(
                name: "OperatorUserId",
                table: "ParkingLocations");

            migrationBuilder.DropColumn(
                name: "LevelId",
                table: "ParkingSlots");

            migrationBuilder.DropColumn(
                name: "IsMonthlyPass",
                table: "Bookings");
        }
    }
}
