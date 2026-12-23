using Microsoft.EntityFrameworkCore;
using Nexus.Domain.Entities;

namespace Nexus.Infrastructure.Persistence;

public class NexusDbContext : DbContext
{
    public NexusDbContext(DbContextOptions<NexusDbContext> options) : base(options)
    {
    }

    // Organization
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Location> Locations => Set<Location>();

    // Authentication & Security
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<DeviceCertificate> DeviceCertificates => Set<DeviceCertificate>();
    public DbSet<EnrollmentToken> EnrollmentTokens => Set<EnrollmentToken>();

    // Asset Management
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<DeviceHardware> DeviceHardware => Set<DeviceHardware>();
    public DbSet<DeviceOperatingSystem> DeviceOperatingSystems => Set<DeviceOperatingSystem>();
    public DbSet<DeviceNetworkInterface> DeviceNetworkInterfaces => Set<DeviceNetworkInterface>();
    public DbSet<DeviceDisk> DeviceDisks => Set<DeviceDisk>();
    public DbSet<DeviceVolume> DeviceVolumes => Set<DeviceVolume>();
    public DbSet<DeviceSoftware> DeviceSoftware => Set<DeviceSoftware>();
    public DbSet<DeviceHistory> DeviceHistory => Set<DeviceHistory>();

    // Monitoring & Audit
    public DbSet<DeviceMetric> DeviceMetrics => Set<DeviceMetric>();
    public DbSet<DeviceHeartbeat> DeviceHeartbeats => Set<DeviceHeartbeat>();
    public DbSet<SystemEvent> SystemEvents => Set<SystemEvent>();
    public DbSet<MonitoringAlert> MonitoringAlerts => Set<MonitoringAlert>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // Network Discovery & Topology (Phase 2)
    public DbSet<Nexus.Domain.Entities.Network> Networks => Set<Nexus.Domain.Entities.Network>();
    public DbSet<Subnet> Subnets => Set<Subnet>();
    public DbSet<NetworkVlan> NetworkVlans => Set<NetworkVlan>();
    public DbSet<NetworkDevice> NetworkDevices => Set<NetworkDevice>();
    public DbSet<NetworkInterface> NetworkInterfaces => Set<NetworkInterface>();
    public DbSet<NetworkConnection> NetworkConnections => Set<NetworkConnection>();
    public DbSet<DiscoveryScan> DiscoveryScans => Set<DiscoveryScan>();
    public DbSet<NetworkMetric> NetworkMetrics => Set<NetworkMetric>();

    // Remote Support (Phase 3)
    public DbSet<RemoteSession> RemoteSessions => Set<RemoteSession>();
    public DbSet<RemoteSessionEvent> RemoteSessionEvents => Set<RemoteSessionEvent>();
    public DbSet<RemoteFileTransfer> RemoteFileTransfers => Set<RemoteFileTransfer>();

    // Bandwidth & Firewall (Phase 4 & 5)
    public DbSet<FirewallDevice> FirewallDevices => Set<FirewallDevice>();
    public DbSet<DeviceQuota> DeviceQuotas => Set<DeviceQuota>();
    public DbSet<TrafficUsage> TrafficUsages => Set<TrafficUsage>();
    public DbSet<FirewallPolicy> FirewallPolicies => Set<FirewallPolicy>();
    public DbSet<FirewallPolicyHistory> FirewallPolicyHistory => Set<FirewallPolicyHistory>();
    public DbSet<BlockedDomain> BlockedDomains => Set<BlockedDomain>();

    // Enterprise Management (Phase 6)
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<IncidentComment> IncidentComments => Set<IncidentComment>();
    public DbSet<DeviceMaintenance> DeviceMaintenances => Set<DeviceMaintenance>();
    public DbSet<ApplicationSetting> ApplicationSettings => Set<ApplicationSetting>();
    public DbSet<BackupHistory> BackupHistories => Set<BackupHistory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Organization
        modelBuilder.Entity<Organization>(e =>
        {
            e.ToTable("organizations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Domain).HasMaxLength(200);
        });

        modelBuilder.Entity<Branch>(e =>
        {
            e.ToTable("branches");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Code).HasMaxLength(50).IsRequired();
            e.HasIndex(x => new { x.OrganizationId, x.Code }).IsUnique();
            e.HasOne(x => x.Organization).WithMany(o => o.Branches).HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Department>(e =>
        {
            e.ToTable("departments");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.HasOne(x => x.Branch).WithMany(b => b.Departments).HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Location>(e =>
        {
            e.ToTable("locations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.HasOne(x => x.Branch).WithMany(b => b.Locations).HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Cascade);
        });

        // Authentication & Security
        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.Property(x => x.Username).HasMaxLength(100).IsRequired();
            e.Property(x => x.Email).HasMaxLength(255).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            e.Property(x => x.PasswordHash).IsRequired();
            e.HasIndex(x => x.Username).IsUnique();
            e.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<Role>(e =>
        {
            e.ToTable("roles");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<Permission>(e =>
        {
            e.ToTable("permissions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(150).IsRequired();
            e.HasIndex(x => new { x.RoleId, x.Code }).IsUnique();
            e.HasOne(x => x.Role).WithMany(r => r.Permissions).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserRole>(e =>
        {
            e.ToTable("user_roles");
            e.HasKey(x => new { x.UserId, x.RoleId });
            e.HasOne(x => x.User).WithMany(u => u.UserRoles).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Role).WithMany(r => r.UserRoles).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Session>(e =>
        {
            e.ToTable("sessions");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.RefreshTokenHash).IsUnique();
            e.HasIndex(x => new { x.UserId, x.ExpiresAt });
            e.HasOne(x => x.User).WithMany(u => u.Sessions).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DeviceCertificate>(e =>
        {
            e.ToTable("device_certificates");
            e.HasKey(x => x.Id);
            e.Property(x => x.Thumbprint).HasMaxLength(128).IsRequired();
            e.HasIndex(x => x.Thumbprint).IsUnique();
            e.HasOne(x => x.Device).WithMany(d => d.Certificates).HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EnrollmentToken>(e =>
        {
            e.ToTable("enrollment_tokens");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.TokenHash).IsUnique();
        });

        // Asset Management
        modelBuilder.Entity<Device>(e =>
        {
            e.ToTable("devices");
            e.HasKey(x => x.Id);
            e.Property(x => x.Hostname).HasMaxLength(255).IsRequired();
            e.Property(x => x.HardwareFingerprintHash).HasMaxLength(128);
            e.Property(x => x.AssetTag).HasMaxLength(100);
            e.Property(x => x.PrimaryIpAddress).HasMaxLength(64);
            e.Property(x => x.PrimaryMacAddress).HasMaxLength(32);

            e.HasIndex(x => x.HardwareFingerprintHash).IsUnique().HasFilter("\"HardwareFingerprintHash\" IS NOT NULL");
            e.HasIndex(x => x.AssetTag).IsUnique().HasFilter("\"AssetTag\" IS NOT NULL");
            e.HasIndex(x => new { x.BranchId, x.Status });
            e.HasIndex(x => x.LastHeartbeatAt);

            e.HasOne(x => x.Branch).WithMany(b => b.Devices).HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Location).WithMany().HasForeignKey(x => x.LocationId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<DeviceHardware>(e =>
        {
            e.ToTable("device_hardware");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.DeviceId).IsUnique();
            e.HasOne(x => x.Device).WithOne(d => d.Hardware).HasForeignKey<DeviceHardware>(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DeviceOperatingSystem>(e =>
        {
            e.ToTable("device_operating_systems");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.DeviceId).IsUnique();
            e.HasOne(x => x.Device).WithOne(d => d.OperatingSystem).HasForeignKey<DeviceOperatingSystem>(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DeviceNetworkInterface>(e =>
        {
            e.ToTable("device_network_interfaces");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.DeviceId, x.MacAddress });
            e.HasOne(x => x.Device).WithMany(d => d.NetworkInterfaces).HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DeviceDisk>(e =>
        {
            e.ToTable("device_disks");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.DeviceId);
            e.HasOne(x => x.Device).WithMany(d => d.Disks).HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DeviceVolume>(e =>
        {
            e.ToTable("device_volumes");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.DeviceId, x.DriveLetter });
            e.HasOne(x => x.Device).WithMany(d => d.Volumes).HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DeviceSoftware>(e =>
        {
            e.ToTable("device_software");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.DeviceId, x.Name });
            e.HasOne(x => x.Device).WithMany(d => d.Software).HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DeviceHistory>(e =>
        {
            e.ToTable("device_history");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.DeviceId, x.RecordedAt });
            e.HasOne(x => x.Device).WithMany(d => d.History).HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
        });

        // Monitoring & Audit
        modelBuilder.Entity<DeviceMetric>(e =>
        {
            e.ToTable("device_metrics");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.DeviceId, x.RecordedAt });
            e.HasIndex(x => new { x.DeviceId, x.BatchId }).IsUnique().HasFilter("\"BatchId\" IS NOT NULL");
        });

        modelBuilder.Entity<DeviceHeartbeat>(e =>
        {
            e.ToTable("device_heartbeats");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.DeviceId, x.ReceivedAt });
        });

        modelBuilder.Entity<SystemEvent>(e =>
        {
            e.ToTable("system_events");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.DeviceId, x.OccurredAt });
        });

        modelBuilder.Entity<MonitoringAlert>(e =>
        {
            e.ToTable("monitoring_alerts");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.DeviceId, x.RuleCode, x.Status });
            e.HasIndex(x => new { x.Status, x.LastTriggeredAt });
            e.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_logs");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.OccurredAt);
            e.HasIndex(x => new { x.UserId, x.OccurredAt });
        });

        // Network Discovery & Topology
        modelBuilder.Entity<Nexus.Domain.Entities.Network>(e =>
        {
            e.ToTable("networks");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.Property(x => x.Cidr).HasMaxLength(64).IsRequired();
            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Subnet>(e =>
        {
            e.ToTable("subnets");
            e.HasKey(x => x.Id);
            e.Property(x => x.Cidr).HasMaxLength(64).IsRequired();
            e.HasOne(x => x.Network).WithMany(n => n.Subnets).HasForeignKey(x => x.NetworkId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<NetworkVlan>(e =>
        {
            e.ToTable("network_vlans");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.BranchId, x.VlanNumber }).IsUnique();
        });

        modelBuilder.Entity<NetworkDevice>(e =>
        {
            e.ToTable("network_devices");
            e.HasKey(x => x.Id);
            e.Property(x => x.IpAddress).HasMaxLength(64).IsRequired();
            e.Property(x => x.MacAddress).HasMaxLength(32);
            e.HasIndex(x => new { x.BranchId, x.IpAddress }).IsUnique();
            e.HasIndex(x => x.MacAddress);
        });

        modelBuilder.Entity<NetworkInterface>(e =>
        {
            e.ToTable("network_interfaces");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.NetworkDeviceId, x.IfIndex }).IsUnique();
            e.HasOne(x => x.NetworkDevice).WithMany(d => d.Interfaces).HasForeignKey(x => x.NetworkDeviceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<NetworkConnection>(e =>
        {
            e.ToTable("network_connections");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.BranchId, x.SourceDeviceId, x.TargetDeviceId, x.DiscoveryProtocol }).IsUnique();
        });

        modelBuilder.Entity<DiscoveryScan>(e =>
        {
            e.ToTable("discovery_scans");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.BranchId, x.StartedAt });
        });

        modelBuilder.Entity<NetworkMetric>(e =>
        {
            e.ToTable("network_metrics");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.NetworkDeviceId, x.RecordedAt });
        });

        // Remote Support
        modelBuilder.Entity<RemoteSession>(e =>
        {
            e.ToTable("remote_sessions");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.DeviceId, x.StartedAt });
            e.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.TechnicianUser).WithMany().HasForeignKey(x => x.TechnicianUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RemoteSessionEvent>(e =>
        {
            e.ToTable("remote_session_events");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.RemoteSessionId, x.OccurredAt });
            e.HasOne(x => x.RemoteSession).WithMany(s => s.Events).HasForeignKey(x => x.RemoteSessionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RemoteFileTransfer>(e =>
        {
            e.ToTable("remote_file_transfers");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.RemoteSessionId);
            e.HasOne(x => x.RemoteSession).WithMany(s => s.FileTransfers).HasForeignKey(x => x.RemoteSessionId).OnDelete(DeleteBehavior.Cascade);
        });

        // Bandwidth & Quotas
        modelBuilder.Entity<FirewallDevice>(e =>
        {
            e.ToTable("firewall_devices");
            e.HasKey(x => x.Id);
            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DeviceQuota>(e =>
        {
            e.ToTable("device_quotas");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.DeviceId).IsUnique();
            e.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TrafficUsage>(e =>
        {
            e.ToTable("traffic_usage");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.BranchId, x.SourceIp, x.UsageDate });
            e.HasIndex(x => new { x.DeviceId, x.UsageDate });
        });

        // Firewall Policies
        modelBuilder.Entity<FirewallPolicy>(e =>
        {
            e.ToTable("firewall_policies");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.FirewallDeviceId, x.Priority });
            e.HasOne(x => x.FirewallDevice).WithMany().HasForeignKey(x => x.FirewallDeviceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FirewallPolicyHistory>(e =>
        {
            e.ToTable("firewall_policy_history");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.FirewallPolicyId, x.Version });
            e.HasOne(x => x.FirewallPolicy).WithMany(p => p.History).HasForeignKey(x => x.FirewallPolicyId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<BlockedDomain>(e =>
        {
            e.ToTable("blocked_domains");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.FirewallDeviceId, x.DomainOrPattern });
            e.HasOne(x => x.FirewallDevice).WithMany().HasForeignKey(x => x.FirewallDeviceId).OnDelete(DeleteBehavior.Cascade);
        });

        // Enterprise Management
        modelBuilder.Entity<Incident>(e =>
        {
            e.ToTable("incidents");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.Status, x.CreatedAt });
            e.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<IncidentComment>(e =>
        {
            e.ToTable("incident_comments");
            e.HasKey(x => x.Id);
            e.HasOne(x => x.Incident).WithMany(i => i.Comments).HasForeignKey(x => x.IncidentId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DeviceMaintenance>(e =>
        {
            e.ToTable("device_maintenance");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.DeviceId, x.ScheduledFor });
            e.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ApplicationSetting>(e =>
        {
            e.ToTable("application_settings");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Key).IsUnique();
        });

        modelBuilder.Entity<BackupHistory>(e =>
        {
            e.ToTable("backup_history");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.CreatedAt);
        });
    }
}
