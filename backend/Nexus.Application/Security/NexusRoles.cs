namespace Nexus.Application.Security;

public static class NexusRoles
{
    public const string SuperAdministrator = "SUPER_ADMINISTRATOR";
    public const string NetworkAdministrator = "NETWORK_ADMINISTRATOR";
    public const string ItTechnician = "IT_TECHNICIAN";
    public const string SecurityAdministrator = "SECURITY_ADMINISTRATOR";
    public const string Auditor = "AUDITOR";

    public static readonly string[] All =
    [
        SuperAdministrator,
        NetworkAdministrator,
        ItTechnician,
        SecurityAdministrator,
        Auditor
    ];
}

public static class NexusPolicies
{
    public const string ManageUsers = "Policy.ManageUsers";
    public const string ManageOrganization = "Policy.ManageOrganization";
    public const string ManageAssets = "Policy.ManageAssets";
    public const string AcknowledgeAlerts = "Policy.AcknowledgeAlerts";
    public const string ReadOnlyAudit = "Policy.ReadOnlyAudit";
    public const string RemoteSupport = "Policy.RemoteSupport";
}
