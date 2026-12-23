namespace Nexus.Domain.Enums;

public enum DeviceCategory
{
    Unknown = 0,
    Desktop = 1,
    Laptop = 2,
    Server = 3,
    Router = 4,
    Switch = 5,
    Firewall = 6,
    AccessPoint = 7,
    Printer = 8,
    Camera = 9,
    Nas = 10,
    Other = 99
}

public enum DeviceStatus
{
    Pending = 0,
    Online = 1,
    Warning = 2,
    Critical = 3,
    Offline = 4,
    Retired = 5
}

public enum AlertSeverity
{
    Informational = 0,
    Warning = 1,
    Critical = 2
}

public enum AlertStatus
{
    Active = 0,
    Acknowledged = 1,
    Resolved = 2,
    Suppressed = 3
}

public enum SystemRoleName
{
    SuperAdministrator = 1,
    NetworkAdministrator = 2,
    ItTechnician = 3,
    SecurityAdministrator = 4,
    Auditor = 5
}
