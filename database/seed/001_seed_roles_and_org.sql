-- NEXUS IT INFRASTRUCTURE MANAGER
-- Initial Seed: Default Organization, HQ Branch, and 5 RBAC Roles

INSERT INTO organizations ("Id", "Name", "Domain", "CreatedAt")
SELECT '11111111-1111-1111-1111-111111111111', 'Default Organization', 'corp.local', NOW()
WHERE NOT EXISTS (SELECT 1 FROM organizations WHERE "Id" = '11111111-1111-1111-1111-111111111111');

INSERT INTO branches ("Id", "OrganizationId", "Name", "Code", "TimeZone", "IsActive", "CreatedAt")
SELECT '22222222-2222-2222-2222-222222222222', '11111111-1111-1111-1111-111111111111', 'Headquarters', 'HQ', 'UTC', TRUE, NOW()
WHERE NOT EXISTS (SELECT 1 FROM branches WHERE "Id" = '22222222-2222-2222-2222-222222222222');

INSERT INTO roles ("Id", "Name", "Description") VALUES
('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1', 'SUPER_ADMINISTRATOR', 'Full system access across all branches and settings'),
('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2', 'NETWORK_ADMINISTRATOR', 'Network discovery, topology, monitoring, and firewall management'),
('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa3', 'IT_TECHNICIAN', 'Endpoint monitoring, authorized remote support, and incident management'),
('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa4', 'SECURITY_ADMINISTRATOR', 'Security policies, audit logs, and access restrictions'),
('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa5', 'AUDITOR', 'Read-only access to reports, assets, and system history')
ON CONFLICT ("Name") DO NOTHING;
