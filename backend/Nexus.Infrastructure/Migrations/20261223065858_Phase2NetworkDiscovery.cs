using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nexus.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase2NetworkDiscovery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "discovery_scans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    TargetCidr = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    DevicesFound = table.Column<int>(type: "integer", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ErrorMessage = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_discovery_scans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "network_connections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceDeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceInterfaceId = table.Column<Guid>(type: "uuid", nullable: true),
                    TargetDeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetInterfaceId = table.Column<Guid>(type: "uuid", nullable: true),
                    DiscoveryProtocol = table.Column<string>(type: "text", nullable: false),
                    Details = table.Column<string>(type: "text", nullable: true),
                    LastVerifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_network_connections", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "network_devices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                    LinkedDeviceId = table.Column<Guid>(type: "uuid", nullable: true),
                    IpAddress = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    MacAddress = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Hostname = table.Column<string>(type: "text", nullable: true),
                    Vendor = table.Column<string>(type: "text", nullable: true),
                    Category = table.Column<int>(type: "integer", nullable: false),
                    Model = table.Column<string>(type: "text", nullable: true),
                    SysDescr = table.Column<string>(type: "text", nullable: true),
                    SysObjectId = table.Column<string>(type: "text", nullable: true),
                    SnmpAvailable = table.Column<bool>(type: "boolean", nullable: false),
                    SnmpVersion = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    ResponseTimeMs = table.Column<double>(type: "double precision", nullable: true),
                    PacketLossPercent = table.Column<double>(type: "double precision", nullable: false),
                    LastSeenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_network_devices", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "network_metrics",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    NetworkDeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                    LatencyMs = table.Column<double>(type: "double precision", nullable: false),
                    PacketLossPercent = table.Column<double>(type: "double precision", nullable: false),
                    IsReachable = table.Column<bool>(type: "boolean", nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_network_metrics", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "network_vlans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                    VlanNumber = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_network_vlans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "networks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Cidr = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    GatewayIp = table.Column<string>(type: "text", nullable: true),
                    DnsServer = table.Column<string>(type: "text", nullable: true),
                    Description = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_networks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_networks_branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "network_interfaces",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    NetworkDeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                    IfIndex = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    MacAddress = table.Column<string>(type: "text", nullable: true),
                    AdminStatus = table.Column<string>(type: "text", nullable: false),
                    OperStatus = table.Column<string>(type: "text", nullable: false),
                    SpeedBps = table.Column<long>(type: "bigint", nullable: false),
                    VlanId = table.Column<int>(type: "integer", nullable: true),
                    InOctets = table.Column<long>(type: "bigint", nullable: false),
                    OutOctets = table.Column<long>(type: "bigint", nullable: false),
                    InErrors = table.Column<long>(type: "bigint", nullable: false),
                    OutErrors = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_network_interfaces", x => x.Id);
                    table.ForeignKey(
                        name: "FK_network_interfaces_network_devices_NetworkDeviceId",
                        column: x => x.NetworkDeviceId,
                        principalTable: "network_devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "subnets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    NetworkId = table.Column<Guid>(type: "uuid", nullable: false),
                    Cidr = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    VlanId = table.Column<int>(type: "integer", nullable: true),
                    DhcpRangeStart = table.Column<string>(type: "text", nullable: true),
                    DhcpRangeEnd = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_subnets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_subnets_networks_NetworkId",
                        column: x => x.NetworkId,
                        principalTable: "networks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_discovery_scans_BranchId_StartedAt",
                table: "discovery_scans",
                columns: new[] { "BranchId", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_network_connections_BranchId_SourceDeviceId_TargetDeviceId_~",
                table: "network_connections",
                columns: new[] { "BranchId", "SourceDeviceId", "TargetDeviceId", "DiscoveryProtocol" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_network_devices_BranchId_IpAddress",
                table: "network_devices",
                columns: new[] { "BranchId", "IpAddress" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_network_devices_MacAddress",
                table: "network_devices",
                column: "MacAddress");

            migrationBuilder.CreateIndex(
                name: "IX_network_interfaces_NetworkDeviceId_IfIndex",
                table: "network_interfaces",
                columns: new[] { "NetworkDeviceId", "IfIndex" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_network_metrics_NetworkDeviceId_RecordedAt",
                table: "network_metrics",
                columns: new[] { "NetworkDeviceId", "RecordedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_network_vlans_BranchId_VlanNumber",
                table: "network_vlans",
                columns: new[] { "BranchId", "VlanNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_networks_BranchId",
                table: "networks",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_subnets_NetworkId",
                table: "subnets",
                column: "NetworkId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "discovery_scans");

            migrationBuilder.DropTable(
                name: "network_connections");

            migrationBuilder.DropTable(
                name: "network_interfaces");

            migrationBuilder.DropTable(
                name: "network_metrics");

            migrationBuilder.DropTable(
                name: "network_vlans");

            migrationBuilder.DropTable(
                name: "subnets");

            migrationBuilder.DropTable(
                name: "network_devices");

            migrationBuilder.DropTable(
                name: "networks");
        }
    }
}
