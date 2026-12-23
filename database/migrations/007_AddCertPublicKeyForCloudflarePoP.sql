CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE audit_logs (
        "Id" uuid NOT NULL,
        "UserId" uuid,
        "Action" text NOT NULL,
        "EntityType" text NOT NULL,
        "EntityId" text,
        "IpAddress" text,
        "DetailsJson" text,
        "OccurredAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_audit_logs" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE device_heartbeats (
        "Id" uuid NOT NULL,
        "DeviceId" uuid NOT NULL,
        "IpAddress" text,
        "AgentVersion" text,
        "UptimeSeconds" bigint NOT NULL,
        "ReceivedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_device_heartbeats" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE device_metrics (
        "Id" uuid NOT NULL,
        "DeviceId" uuid NOT NULL,
        "BatchId" uuid,
        "CpuUsagePercent" double precision NOT NULL,
        "RamUsedBytes" bigint NOT NULL,
        "RamAvailableBytes" bigint NOT NULL,
        "RamUsagePercent" double precision NOT NULL,
        "DiskReadBytesPerSec" double precision NOT NULL,
        "DiskWriteBytesPerSec" double precision NOT NULL,
        "DiskQueueLength" double precision NOT NULL,
        "NetworkRxBytesPerSec" bigint NOT NULL,
        "NetworkTxBytesPerSec" bigint NOT NULL,
        "RecordedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_device_metrics" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE enrollment_tokens (
        "Id" uuid NOT NULL,
        "BranchId" uuid NOT NULL,
        "CreatedByUserId" uuid NOT NULL,
        "TokenHash" text NOT NULL,
        "Description" text,
        "MaxUses" integer NOT NULL,
        "UsesCount" integer NOT NULL,
        "ExpiresAt" timestamp with time zone NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_enrollment_tokens" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE organizations (
        "Id" uuid NOT NULL,
        "Name" character varying(200) NOT NULL,
        "Domain" character varying(200),
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_organizations" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE roles (
        "Id" uuid NOT NULL,
        "Name" character varying(100) NOT NULL,
        "Description" text NOT NULL,
        CONSTRAINT "PK_roles" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE system_events (
        "Id" uuid NOT NULL,
        "DeviceId" uuid NOT NULL,
        "Source" text NOT NULL,
        "EventId" integer,
        "Level" text NOT NULL,
        "Message" text NOT NULL,
        "OccurredAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_system_events" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE users (
        "Id" uuid NOT NULL,
        "Username" character varying(100) NOT NULL,
        "Email" character varying(255) NOT NULL,
        "FullName" character varying(200) NOT NULL,
        "PasswordHash" text NOT NULL,
        "MfaEnabled" boolean NOT NULL,
        "MfaSecretEncrypted" text,
        "IsActive" boolean NOT NULL,
        "FailedLoginAttempts" integer NOT NULL,
        "LockoutEndUtc" timestamp with time zone,
        "LastLoginAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_users" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE branches (
        "Id" uuid NOT NULL,
        "OrganizationId" uuid NOT NULL,
        "Name" character varying(200) NOT NULL,
        "Code" character varying(50) NOT NULL,
        "TimeZone" text,
        "Address" text,
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_branches" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_branches_organizations_OrganizationId" FOREIGN KEY ("OrganizationId") REFERENCES organizations ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE permissions (
        "Id" uuid NOT NULL,
        "RoleId" uuid NOT NULL,
        "Code" character varying(150) NOT NULL,
        CONSTRAINT "PK_permissions" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_permissions_roles_RoleId" FOREIGN KEY ("RoleId") REFERENCES roles ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE sessions (
        "Id" uuid NOT NULL,
        "UserId" uuid NOT NULL,
        "RefreshTokenHash" text NOT NULL,
        "IpAddress" text,
        "UserAgent" text,
        "ExpiresAt" timestamp with time zone NOT NULL,
        "RevokedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_sessions" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_sessions_users_UserId" FOREIGN KEY ("UserId") REFERENCES users ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE user_roles (
        "UserId" uuid NOT NULL,
        "RoleId" uuid NOT NULL,
        "BranchScopeId" uuid,
        CONSTRAINT "PK_user_roles" PRIMARY KEY ("UserId", "RoleId"),
        CONSTRAINT "FK_user_roles_roles_RoleId" FOREIGN KEY ("RoleId") REFERENCES roles ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_user_roles_users_UserId" FOREIGN KEY ("UserId") REFERENCES users ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE departments (
        "Id" uuid NOT NULL,
        "BranchId" uuid NOT NULL,
        "Name" character varying(150) NOT NULL,
        CONSTRAINT "PK_departments" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_departments_branches_BranchId" FOREIGN KEY ("BranchId") REFERENCES branches ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE locations (
        "Id" uuid NOT NULL,
        "BranchId" uuid NOT NULL,
        "Name" character varying(150) NOT NULL,
        "Floor" text,
        "Room" text,
        CONSTRAINT "PK_locations" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_locations_branches_BranchId" FOREIGN KEY ("BranchId") REFERENCES branches ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE devices (
        "Id" uuid NOT NULL,
        "BranchId" uuid NOT NULL,
        "DepartmentId" uuid,
        "LocationId" uuid,
        "HardwareFingerprintHash" character varying(128),
        "Hostname" character varying(255) NOT NULL,
        "DisplayName" text,
        "AssetTag" character varying(100),
        "Category" integer NOT NULL,
        "Status" integer NOT NULL,
        "PrimaryIpAddress" character varying(64),
        "PrimaryMacAddress" character varying(32),
        "AssignedOwner" text,
        "AgentVersion" text,
        "IsAgentManaged" boolean NOT NULL,
        "PurchaseDate" timestamp with time zone,
        "WarrantyExpiration" timestamp with time zone,
        "TechnicianNotes" text,
        "LastHeartbeatAt" timestamp with time zone,
        "LastInventoryAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_devices" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_devices_branches_BranchId" FOREIGN KEY ("BranchId") REFERENCES branches ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_devices_departments_DepartmentId" FOREIGN KEY ("DepartmentId") REFERENCES departments ("Id") ON DELETE SET NULL,
        CONSTRAINT "FK_devices_locations_LocationId" FOREIGN KEY ("LocationId") REFERENCES locations ("Id") ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE device_certificates (
        "Id" uuid NOT NULL,
        "DeviceId" uuid NOT NULL,
        "Thumbprint" character varying(128) NOT NULL,
        "SerialNumber" text NOT NULL,
        "IssuedAt" timestamp with time zone NOT NULL,
        "ExpiresAt" timestamp with time zone NOT NULL,
        "IsRevoked" boolean NOT NULL,
        "RevokedAt" timestamp with time zone,
        CONSTRAINT "PK_device_certificates" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_device_certificates_devices_DeviceId" FOREIGN KEY ("DeviceId") REFERENCES devices ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE device_disks (
        "Id" uuid NOT NULL,
        "DeviceId" uuid NOT NULL,
        "Model" text NOT NULL,
        "SerialNumber" text,
        "InterfaceType" text,
        "CapacityBytes" bigint NOT NULL,
        "SmartHealthStatus" text NOT NULL,
        "TemperatureCelsius" integer,
        "WearLevelPercent" integer,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_device_disks" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_device_disks_devices_DeviceId" FOREIGN KEY ("DeviceId") REFERENCES devices ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE device_hardware (
        "Id" uuid NOT NULL,
        "DeviceId" uuid NOT NULL,
        "Manufacturer" text,
        "Model" text,
        "SerialNumber" text,
        "SmbiosUuid" text,
        "CpuModel" text,
        "CpuCores" integer NOT NULL,
        "LogicalProcessors" integer NOT NULL,
        "TotalRamBytes" bigint NOT NULL,
        "Motherboard" text,
        "BiosVersion" text,
        "GpuModel" text,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_device_hardware" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_device_hardware_devices_DeviceId" FOREIGN KEY ("DeviceId") REFERENCES devices ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE device_history (
        "Id" uuid NOT NULL,
        "DeviceId" uuid NOT NULL,
        "EventType" text NOT NULL,
        "OldValue" text,
        "NewValue" text,
        "Description" text,
        "RecordedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_device_history" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_device_history_devices_DeviceId" FOREIGN KEY ("DeviceId") REFERENCES devices ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE device_network_interfaces (
        "Id" uuid NOT NULL,
        "DeviceId" uuid NOT NULL,
        "Name" text NOT NULL,
        "Description" text,
        "MacAddress" text,
        "IPv4Address" text,
        "IPv6Address" text,
        "Gateway" text,
        "DnsServers" text,
        "LinkSpeedBps" bigint NOT NULL,
        "OperationalStatus" text NOT NULL,
        "BytesReceived" bigint NOT NULL,
        "BytesSent" bigint NOT NULL,
        "InterfaceErrors" bigint NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_device_network_interfaces" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_device_network_interfaces_devices_DeviceId" FOREIGN KEY ("DeviceId") REFERENCES devices ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE device_operating_systems (
        "Id" uuid NOT NULL,
        "DeviceId" uuid NOT NULL,
        "Name" text NOT NULL,
        "Edition" text,
        "Version" text,
        "BuildNumber" text,
        "Architecture" text,
        "UptimeSeconds" bigint NOT NULL,
        "LastBootAt" timestamp with time zone,
        "AntivirusStatus" text,
        "WindowsUpdateStatus" text,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_device_operating_systems" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_device_operating_systems_devices_DeviceId" FOREIGN KEY ("DeviceId") REFERENCES devices ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE device_software (
        "Id" uuid NOT NULL,
        "DeviceId" uuid NOT NULL,
        "Name" text NOT NULL,
        "Version" text,
        "Publisher" text,
        "InstallDate" text,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_device_software" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_device_software_devices_DeviceId" FOREIGN KEY ("DeviceId") REFERENCES devices ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE device_volumes (
        "Id" uuid NOT NULL,
        "DeviceId" uuid NOT NULL,
        "DriveLetter" text NOT NULL,
        "Label" text,
        "FileSystem" text,
        "TotalBytes" bigint NOT NULL,
        "UsedBytes" bigint NOT NULL,
        "FreeBytes" bigint NOT NULL,
        "FreePercent" double precision NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_device_volumes" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_device_volumes_devices_DeviceId" FOREIGN KEY ("DeviceId") REFERENCES devices ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE TABLE monitoring_alerts (
        "Id" uuid NOT NULL,
        "DeviceId" uuid NOT NULL,
        "RuleCode" text NOT NULL,
        "Severity" integer NOT NULL,
        "Status" integer NOT NULL,
        "Title" text NOT NULL,
        "Message" text NOT NULL,
        "OccurrenceCount" integer NOT NULL,
        "FirstTriggeredAt" timestamp with time zone NOT NULL,
        "LastTriggeredAt" timestamp with time zone NOT NULL,
        "AcknowledgedByUserId" uuid,
        "AcknowledgedAt" timestamp with time zone,
        "ResolvedAt" timestamp with time zone,
        CONSTRAINT "PK_monitoring_alerts" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_monitoring_alerts_devices_DeviceId" FOREIGN KEY ("DeviceId") REFERENCES devices ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_audit_logs_OccurredAt" ON audit_logs ("OccurredAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_audit_logs_UserId_OccurredAt" ON audit_logs ("UserId", "OccurredAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_branches_OrganizationId_Code" ON branches ("OrganizationId", "Code");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_departments_BranchId" ON departments ("BranchId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_device_certificates_DeviceId" ON device_certificates ("DeviceId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_device_certificates_Thumbprint" ON device_certificates ("Thumbprint");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_device_disks_DeviceId" ON device_disks ("DeviceId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_device_hardware_DeviceId" ON device_hardware ("DeviceId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_device_heartbeats_DeviceId_ReceivedAt" ON device_heartbeats ("DeviceId", "ReceivedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_device_history_DeviceId_RecordedAt" ON device_history ("DeviceId", "RecordedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_device_metrics_DeviceId_BatchId" ON device_metrics ("DeviceId", "BatchId") WHERE "BatchId" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_device_metrics_DeviceId_RecordedAt" ON device_metrics ("DeviceId", "RecordedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_device_network_interfaces_DeviceId_MacAddress" ON device_network_interfaces ("DeviceId", "MacAddress");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_device_operating_systems_DeviceId" ON device_operating_systems ("DeviceId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_device_software_DeviceId_Name" ON device_software ("DeviceId", "Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_device_volumes_DeviceId_DriveLetter" ON device_volumes ("DeviceId", "DriveLetter");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_devices_AssetTag" ON devices ("AssetTag") WHERE "AssetTag" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_devices_BranchId_Status" ON devices ("BranchId", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_devices_DepartmentId" ON devices ("DepartmentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_devices_HardwareFingerprintHash" ON devices ("HardwareFingerprintHash") WHERE "HardwareFingerprintHash" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_devices_LastHeartbeatAt" ON devices ("LastHeartbeatAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_devices_LocationId" ON devices ("LocationId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_enrollment_tokens_TokenHash" ON enrollment_tokens ("TokenHash");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_locations_BranchId" ON locations ("BranchId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_monitoring_alerts_DeviceId_RuleCode_Status" ON monitoring_alerts ("DeviceId", "RuleCode", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_monitoring_alerts_Status_LastTriggeredAt" ON monitoring_alerts ("Status", "LastTriggeredAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_permissions_RoleId_Code" ON permissions ("RoleId", "Code");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_roles_Name" ON roles ("Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_sessions_RefreshTokenHash" ON sessions ("RefreshTokenHash");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_sessions_UserId_ExpiresAt" ON sessions ("UserId", "ExpiresAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_system_events_DeviceId_OccurredAt" ON system_events ("DeviceId", "OccurredAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE INDEX "IX_user_roles_RoleId" ON user_roles ("RoleId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_users_Email" ON users ("Email");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_users_Username" ON users ("Username");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223055601_InitialCreate') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261223055601_InitialCreate', '8.0.11');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    CREATE TABLE discovery_scans (
        "Id" uuid NOT NULL,
        "BranchId" uuid NOT NULL,
        "StartedByUserId" uuid,
        "TargetCidr" text NOT NULL,
        "Status" text NOT NULL,
        "DevicesFound" integer NOT NULL,
        "StartedAt" timestamp with time zone NOT NULL,
        "CompletedAt" timestamp with time zone,
        "ErrorMessage" text,
        CONSTRAINT "PK_discovery_scans" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    CREATE TABLE network_connections (
        "Id" uuid NOT NULL,
        "BranchId" uuid NOT NULL,
        "SourceDeviceId" uuid NOT NULL,
        "SourceInterfaceId" uuid,
        "TargetDeviceId" uuid NOT NULL,
        "TargetInterfaceId" uuid,
        "DiscoveryProtocol" text NOT NULL,
        "Details" text,
        "LastVerifiedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_network_connections" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    CREATE TABLE network_devices (
        "Id" uuid NOT NULL,
        "BranchId" uuid NOT NULL,
        "LinkedDeviceId" uuid,
        "IpAddress" character varying(64) NOT NULL,
        "MacAddress" character varying(32),
        "Hostname" text,
        "Vendor" text,
        "Category" integer NOT NULL,
        "Model" text,
        "SysDescr" text,
        "SysObjectId" text,
        "SnmpAvailable" boolean NOT NULL,
        "SnmpVersion" text,
        "Status" integer NOT NULL,
        "ResponseTimeMs" double precision,
        "PacketLossPercent" double precision NOT NULL,
        "LastSeenAt" timestamp with time zone NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_network_devices" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    CREATE TABLE network_metrics (
        "Id" uuid NOT NULL,
        "NetworkDeviceId" uuid NOT NULL,
        "LatencyMs" double precision NOT NULL,
        "PacketLossPercent" double precision NOT NULL,
        "IsReachable" boolean NOT NULL,
        "RecordedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_network_metrics" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    CREATE TABLE network_vlans (
        "Id" uuid NOT NULL,
        "BranchId" uuid NOT NULL,
        "VlanNumber" integer NOT NULL,
        "Name" text NOT NULL,
        "Description" text,
        CONSTRAINT "PK_network_vlans" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    CREATE TABLE networks (
        "Id" uuid NOT NULL,
        "BranchId" uuid NOT NULL,
        "Name" character varying(150) NOT NULL,
        "Cidr" character varying(64) NOT NULL,
        "GatewayIp" text,
        "DnsServer" text,
        "Description" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_networks" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_networks_branches_BranchId" FOREIGN KEY ("BranchId") REFERENCES branches ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    CREATE TABLE network_interfaces (
        "Id" uuid NOT NULL,
        "NetworkDeviceId" uuid NOT NULL,
        "IfIndex" integer NOT NULL,
        "Name" text NOT NULL,
        "MacAddress" text,
        "AdminStatus" text NOT NULL,
        "OperStatus" text NOT NULL,
        "SpeedBps" bigint NOT NULL,
        "VlanId" integer,
        "InOctets" bigint NOT NULL,
        "OutOctets" bigint NOT NULL,
        "InErrors" bigint NOT NULL,
        "OutErrors" bigint NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_network_interfaces" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_network_interfaces_network_devices_NetworkDeviceId" FOREIGN KEY ("NetworkDeviceId") REFERENCES network_devices ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    CREATE TABLE subnets (
        "Id" uuid NOT NULL,
        "NetworkId" uuid NOT NULL,
        "Cidr" character varying(64) NOT NULL,
        "VlanId" integer,
        "DhcpRangeStart" text,
        "DhcpRangeEnd" text,
        CONSTRAINT "PK_subnets" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_subnets_networks_NetworkId" FOREIGN KEY ("NetworkId") REFERENCES networks ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    CREATE INDEX "IX_discovery_scans_BranchId_StartedAt" ON discovery_scans ("BranchId", "StartedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    CREATE UNIQUE INDEX "IX_network_connections_BranchId_SourceDeviceId_TargetDeviceId_~" ON network_connections ("BranchId", "SourceDeviceId", "TargetDeviceId", "DiscoveryProtocol");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    CREATE UNIQUE INDEX "IX_network_devices_BranchId_IpAddress" ON network_devices ("BranchId", "IpAddress");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    CREATE INDEX "IX_network_devices_MacAddress" ON network_devices ("MacAddress");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    CREATE UNIQUE INDEX "IX_network_interfaces_NetworkDeviceId_IfIndex" ON network_interfaces ("NetworkDeviceId", "IfIndex");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    CREATE INDEX "IX_network_metrics_NetworkDeviceId_RecordedAt" ON network_metrics ("NetworkDeviceId", "RecordedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    CREATE UNIQUE INDEX "IX_network_vlans_BranchId_VlanNumber" ON network_vlans ("BranchId", "VlanNumber");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    CREATE INDEX "IX_networks_BranchId" ON networks ("BranchId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    CREATE INDEX "IX_subnets_NetworkId" ON subnets ("NetworkId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223065858_Phase2NetworkDiscovery') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261223065858_Phase2NetworkDiscovery', '8.0.11');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223070457_Phase3RemoteSupport') THEN
    CREATE TABLE remote_sessions (
        "Id" uuid NOT NULL,
        "DeviceId" uuid NOT NULL,
        "TechnicianUserId" uuid NOT NULL,
        "Status" text NOT NULL,
        "Reason" text,
        "StartedAt" timestamp with time zone NOT NULL,
        "EndedAt" timestamp with time zone,
        CONSTRAINT "PK_remote_sessions" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_remote_sessions_devices_DeviceId" FOREIGN KEY ("DeviceId") REFERENCES devices ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_remote_sessions_users_TechnicianUserId" FOREIGN KEY ("TechnicianUserId") REFERENCES users ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223070457_Phase3RemoteSupport') THEN
    CREATE TABLE remote_file_transfers (
        "Id" uuid NOT NULL,
        "RemoteSessionId" uuid NOT NULL,
        "Direction" text NOT NULL,
        "FileName" text NOT NULL,
        "FileSizeBytes" bigint NOT NULL,
        "Sha256Hash" text,
        "TransferredAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_remote_file_transfers" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_remote_file_transfers_remote_sessions_RemoteSessionId" FOREIGN KEY ("RemoteSessionId") REFERENCES remote_sessions ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223070457_Phase3RemoteSupport') THEN
    CREATE TABLE remote_session_events (
        "Id" uuid NOT NULL,
        "RemoteSessionId" uuid NOT NULL,
        "EventType" text NOT NULL,
        "CommandOrTarget" text,
        "OutputSummary" text,
        "ExitCode" integer,
        "OccurredAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_remote_session_events" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_remote_session_events_remote_sessions_RemoteSessionId" FOREIGN KEY ("RemoteSessionId") REFERENCES remote_sessions ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223070457_Phase3RemoteSupport') THEN
    CREATE INDEX "IX_remote_file_transfers_RemoteSessionId" ON remote_file_transfers ("RemoteSessionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223070457_Phase3RemoteSupport') THEN
    CREATE INDEX "IX_remote_session_events_RemoteSessionId_OccurredAt" ON remote_session_events ("RemoteSessionId", "OccurredAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223070457_Phase3RemoteSupport') THEN
    CREATE INDEX "IX_remote_sessions_DeviceId_StartedAt" ON remote_sessions ("DeviceId", "StartedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223070457_Phase3RemoteSupport') THEN
    CREATE INDEX "IX_remote_sessions_TechnicianUserId" ON remote_sessions ("TechnicianUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223070457_Phase3RemoteSupport') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261223070457_Phase3RemoteSupport', '8.0.11');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072233_Phase4BandwidthMonitoring') THEN
    CREATE TABLE device_quotas (
        "Id" uuid NOT NULL,
        "DeviceId" uuid NOT NULL,
        "DailyLimitBytes" bigint,
        "WeeklyLimitBytes" bigint,
        "MonthlyLimitBytes" bigint,
        "SpeedLimitKbps" bigint,
        "WarningThresholdPercent" integer NOT NULL,
        "CriticalThresholdPercent" integer NOT NULL,
        "ExceededAction" text NOT NULL,
        "IsExempt" boolean NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_device_quotas" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_device_quotas_devices_DeviceId" FOREIGN KEY ("DeviceId") REFERENCES devices ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072233_Phase4BandwidthMonitoring') THEN
    CREATE TABLE firewall_devices (
        "Id" uuid NOT NULL,
        "BranchId" uuid NOT NULL,
        "Name" text NOT NULL,
        "Platform" text NOT NULL,
        "ManagementUrl" text NOT NULL,
        "ApiKeyEncrypted" text NOT NULL,
        "ApiSecretEncrypted" text NOT NULL,
        "VerifyTlsCertificate" boolean NOT NULL,
        "IsActive" boolean NOT NULL,
        "LastSnapshotJson" text,
        "LastSyncAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_firewall_devices" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_firewall_devices_branches_BranchId" FOREIGN KEY ("BranchId") REFERENCES branches ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072233_Phase4BandwidthMonitoring') THEN
    CREATE TABLE traffic_usage (
        "Id" uuid NOT NULL,
        "BranchId" uuid NOT NULL,
        "DeviceId" uuid,
        "SourceIp" text NOT NULL,
        "TrafficCategory" text,
        "BytesDownloaded" bigint NOT NULL,
        "BytesUploaded" bigint NOT NULL,
        "UsageDate" date NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_traffic_usage" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072233_Phase4BandwidthMonitoring') THEN
    CREATE UNIQUE INDEX "IX_device_quotas_DeviceId" ON device_quotas ("DeviceId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072233_Phase4BandwidthMonitoring') THEN
    CREATE INDEX "IX_firewall_devices_BranchId" ON firewall_devices ("BranchId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072233_Phase4BandwidthMonitoring') THEN
    CREATE INDEX "IX_traffic_usage_BranchId_SourceIp_UsageDate" ON traffic_usage ("BranchId", "SourceIp", "UsageDate");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072233_Phase4BandwidthMonitoring') THEN
    CREATE INDEX "IX_traffic_usage_DeviceId_UsageDate" ON traffic_usage ("DeviceId", "UsageDate");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072233_Phase4BandwidthMonitoring') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261223072233_Phase4BandwidthMonitoring', '8.0.11');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072424_Phase5FirewallSecurity') THEN
    CREATE TABLE blocked_domains (
        "Id" uuid NOT NULL,
        "FirewallDeviceId" uuid NOT NULL,
        "DomainOrPattern" text NOT NULL,
        "Category" text NOT NULL,
        "IsWhitelist" boolean NOT NULL,
        "IsEnabled" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_blocked_domains" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_blocked_domains_firewall_devices_FirewallDeviceId" FOREIGN KEY ("FirewallDeviceId") REFERENCES firewall_devices ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072424_Phase5FirewallSecurity') THEN
    CREATE TABLE firewall_policies (
        "Id" uuid NOT NULL,
        "FirewallDeviceId" uuid NOT NULL,
        "Name" text NOT NULL,
        "Description" text,
        "Scope" text NOT NULL,
        "RuleType" text NOT NULL,
        "TargetJson" text NOT NULL,
        "Action" text NOT NULL,
        "Priority" integer NOT NULL,
        "ScheduleWindow" text,
        "ExpiresAt" timestamp with time zone,
        "IsEnabled" boolean NOT NULL,
        "IsAppliedToGateway" boolean NOT NULL,
        "LastAppliedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_firewall_policies" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_firewall_policies_firewall_devices_FirewallDeviceId" FOREIGN KEY ("FirewallDeviceId") REFERENCES firewall_devices ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072424_Phase5FirewallSecurity') THEN
    CREATE TABLE firewall_policy_history (
        "Id" uuid NOT NULL,
        "FirewallPolicyId" uuid NOT NULL,
        "Version" integer NOT NULL,
        "SnapshotJson" text NOT NULL,
        "ChangeAction" text NOT NULL,
        "ChangedByUserId" uuid,
        "ChangedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_firewall_policy_history" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_firewall_policy_history_firewall_policies_FirewallPolicyId" FOREIGN KEY ("FirewallPolicyId") REFERENCES firewall_policies ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072424_Phase5FirewallSecurity') THEN
    CREATE INDEX "IX_blocked_domains_FirewallDeviceId_DomainOrPattern" ON blocked_domains ("FirewallDeviceId", "DomainOrPattern");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072424_Phase5FirewallSecurity') THEN
    CREATE INDEX "IX_firewall_policies_FirewallDeviceId_Priority" ON firewall_policies ("FirewallDeviceId", "Priority");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072424_Phase5FirewallSecurity') THEN
    CREATE INDEX "IX_firewall_policy_history_FirewallPolicyId_Version" ON firewall_policy_history ("FirewallPolicyId", "Version");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072424_Phase5FirewallSecurity') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261223072424_Phase5FirewallSecurity', '8.0.11');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072630_Phase6EnterpriseManagement') THEN
    CREATE TABLE application_settings (
        "Id" uuid NOT NULL,
        "Key" text NOT NULL,
        "Value" text NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_application_settings" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072630_Phase6EnterpriseManagement') THEN
    CREATE TABLE backup_history (
        "Id" uuid NOT NULL,
        "FilePath" text NOT NULL,
        "FileSizeBytes" bigint NOT NULL,
        "Status" text NOT NULL,
        "ErrorMessage" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_backup_history" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072630_Phase6EnterpriseManagement') THEN
    CREATE TABLE device_maintenance (
        "Id" uuid NOT NULL,
        "DeviceId" uuid NOT NULL,
        "MaintenanceType" text NOT NULL,
        "Title" text NOT NULL,
        "Notes" text,
        "Status" text NOT NULL,
        "TechnicianUserId" uuid,
        "ScheduledFor" timestamp with time zone NOT NULL,
        "CompletedAt" timestamp with time zone,
        CONSTRAINT "PK_device_maintenance" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_device_maintenance_devices_DeviceId" FOREIGN KEY ("DeviceId") REFERENCES devices ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072630_Phase6EnterpriseManagement') THEN
    CREATE TABLE incidents (
        "Id" uuid NOT NULL,
        "DeviceId" uuid,
        "AlertId" uuid,
        "Title" text NOT NULL,
        "Description" text,
        "Severity" integer NOT NULL,
        "Status" text NOT NULL,
        "AssignedToUserId" uuid,
        "ResolutionNotes" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "ResolvedAt" timestamp with time zone,
        CONSTRAINT "PK_incidents" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_incidents_devices_DeviceId" FOREIGN KEY ("DeviceId") REFERENCES devices ("Id") ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072630_Phase6EnterpriseManagement') THEN
    CREATE TABLE incident_comments (
        "Id" uuid NOT NULL,
        "IncidentId" uuid NOT NULL,
        "AuthorUserId" uuid NOT NULL,
        "Body" text NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_incident_comments" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_incident_comments_incidents_IncidentId" FOREIGN KEY ("IncidentId") REFERENCES incidents ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072630_Phase6EnterpriseManagement') THEN
    CREATE UNIQUE INDEX "IX_application_settings_Key" ON application_settings ("Key");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072630_Phase6EnterpriseManagement') THEN
    CREATE INDEX "IX_backup_history_CreatedAt" ON backup_history ("CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072630_Phase6EnterpriseManagement') THEN
    CREATE INDEX "IX_device_maintenance_DeviceId_ScheduledFor" ON device_maintenance ("DeviceId", "ScheduledFor");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072630_Phase6EnterpriseManagement') THEN
    CREATE INDEX "IX_incident_comments_IncidentId" ON incident_comments ("IncidentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072630_Phase6EnterpriseManagement') THEN
    CREATE INDEX "IX_incidents_DeviceId" ON incidents ("DeviceId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072630_Phase6EnterpriseManagement') THEN
    CREATE INDEX "IX_incidents_Status_CreatedAt" ON incidents ("Status", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223072630_Phase6EnterpriseManagement') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261223072630_Phase6EnterpriseManagement', '8.0.11');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223120302_AddCertPublicKeyForCloudflarePoP') THEN
    ALTER TABLE device_certificates ADD "PublicKeyPem" text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261223120302_AddCertPublicKeyForCloudflarePoP') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261223120302_AddCertPublicKeyForCloudflarePoP', '8.0.11');
    END IF;
END $EF$;
COMMIT;

