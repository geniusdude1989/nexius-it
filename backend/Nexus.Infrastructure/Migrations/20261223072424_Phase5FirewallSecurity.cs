using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nexus.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase5FirewallSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "blocked_domains",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FirewallDeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                    DomainOrPattern = table.Column<string>(type: "text", nullable: false),
                    Category = table.Column<string>(type: "text", nullable: false),
                    IsWhitelist = table.Column<bool>(type: "boolean", nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_blocked_domains", x => x.Id);
                    table.ForeignKey(
                        name: "FK_blocked_domains_firewall_devices_FirewallDeviceId",
                        column: x => x.FirewallDeviceId,
                        principalTable: "firewall_devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "firewall_policies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FirewallDeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: true),
                    Scope = table.Column<string>(type: "text", nullable: false),
                    RuleType = table.Column<string>(type: "text", nullable: false),
                    TargetJson = table.Column<string>(type: "text", nullable: false),
                    Action = table.Column<string>(type: "text", nullable: false),
                    Priority = table.Column<int>(type: "integer", nullable: false),
                    ScheduleWindow = table.Column<string>(type: "text", nullable: true),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    IsAppliedToGateway = table.Column<bool>(type: "boolean", nullable: false),
                    LastAppliedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_firewall_policies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_firewall_policies_firewall_devices_FirewallDeviceId",
                        column: x => x.FirewallDeviceId,
                        principalTable: "firewall_devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "firewall_policy_history",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FirewallPolicyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    SnapshotJson = table.Column<string>(type: "text", nullable: false),
                    ChangeAction = table.Column<string>(type: "text", nullable: false),
                    ChangedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ChangedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_firewall_policy_history", x => x.Id);
                    table.ForeignKey(
                        name: "FK_firewall_policy_history_firewall_policies_FirewallPolicyId",
                        column: x => x.FirewallPolicyId,
                        principalTable: "firewall_policies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_blocked_domains_FirewallDeviceId_DomainOrPattern",
                table: "blocked_domains",
                columns: new[] { "FirewallDeviceId", "DomainOrPattern" });

            migrationBuilder.CreateIndex(
                name: "IX_firewall_policies_FirewallDeviceId_Priority",
                table: "firewall_policies",
                columns: new[] { "FirewallDeviceId", "Priority" });

            migrationBuilder.CreateIndex(
                name: "IX_firewall_policy_history_FirewallPolicyId_Version",
                table: "firewall_policy_history",
                columns: new[] { "FirewallPolicyId", "Version" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "blocked_domains");

            migrationBuilder.DropTable(
                name: "firewall_policy_history");

            migrationBuilder.DropTable(
                name: "firewall_policies");
        }
    }
}
