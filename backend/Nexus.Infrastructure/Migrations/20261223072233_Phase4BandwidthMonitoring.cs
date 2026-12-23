using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nexus.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase4BandwidthMonitoring : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "device_quotas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                    DailyLimitBytes = table.Column<long>(type: "bigint", nullable: true),
                    WeeklyLimitBytes = table.Column<long>(type: "bigint", nullable: true),
                    MonthlyLimitBytes = table.Column<long>(type: "bigint", nullable: true),
                    SpeedLimitKbps = table.Column<long>(type: "bigint", nullable: true),
                    WarningThresholdPercent = table.Column<int>(type: "integer", nullable: false),
                    CriticalThresholdPercent = table.Column<int>(type: "integer", nullable: false),
                    ExceededAction = table.Column<string>(type: "text", nullable: false),
                    IsExempt = table.Column<bool>(type: "boolean", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_device_quotas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_device_quotas_devices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "firewall_devices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Platform = table.Column<string>(type: "text", nullable: false),
                    ManagementUrl = table.Column<string>(type: "text", nullable: false),
                    ApiKeyEncrypted = table.Column<string>(type: "text", nullable: false),
                    ApiSecretEncrypted = table.Column<string>(type: "text", nullable: false),
                    VerifyTlsCertificate = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    LastSnapshotJson = table.Column<string>(type: "text", nullable: true),
                    LastSyncAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_firewall_devices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_firewall_devices_branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "traffic_usage",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                    DeviceId = table.Column<Guid>(type: "uuid", nullable: true),
                    SourceIp = table.Column<string>(type: "text", nullable: false),
                    TrafficCategory = table.Column<string>(type: "text", nullable: true),
                    BytesDownloaded = table.Column<long>(type: "bigint", nullable: false),
                    BytesUploaded = table.Column<long>(type: "bigint", nullable: false),
                    UsageDate = table.Column<DateOnly>(type: "date", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_traffic_usage", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_device_quotas_DeviceId",
                table: "device_quotas",
                column: "DeviceId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_firewall_devices_BranchId",
                table: "firewall_devices",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_traffic_usage_BranchId_SourceIp_UsageDate",
                table: "traffic_usage",
                columns: new[] { "BranchId", "SourceIp", "UsageDate" });

            migrationBuilder.CreateIndex(
                name: "IX_traffic_usage_DeviceId_UsageDate",
                table: "traffic_usage",
                columns: new[] { "DeviceId", "UsageDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "device_quotas");

            migrationBuilder.DropTable(
                name: "firewall_devices");

            migrationBuilder.DropTable(
                name: "traffic_usage");
        }
    }
}
