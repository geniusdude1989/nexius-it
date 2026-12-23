import { useEffect, useState } from 'react';
import { api } from '../api/client';
import type { UserSummary } from '../types/nexus';

export function UsersAndSettingsView({ mode }: { mode: 'users' | 'settings' }) {
  const [users, setUsers] = useState<UserSummary[]>([]);
  const [auditLogs, setAuditLogs] = useState<Array<{ id: string; action: string; entityType: string; ipAddress?: string; occurredAt: string }>>([]);

  useEffect(() => {
    if (mode === 'users') {
      api.listUsers().then(setUsers).catch(() => {});
    } else {
      api.listAuditLogs().then(setAuditLogs).catch(() => {});
    }
  }, [mode]);

  if (mode === 'users') {
    return (
      <div className="card table-wrap">
        <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>Users & RBAC Permissions ({users.length})</h3>
        <table className="nexus-table">
          <thead><tr><th>Username</th><th>Full Name</th><th>Email</th><th>MFA</th><th>Roles</th></tr></thead>
          <tbody>
            {users.map((u) => (
              <tr key={u.id}>
                <td style={{ fontWeight: 600 }}>{u.username}</td>
                <td>{u.fullName}</td>
                <td>{u.email}</td>
                <td>{u.mfaEnabled ? 'Enabled' : 'Disabled'}</td>
                <td>{u.roles.join(', ')}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    );
  }

  return (
    <div className="card table-wrap">
      <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>System Audit Logs (Recent {auditLogs.length})</h3>
      <table className="nexus-table">
        <thead><tr><th>Time</th><th>Action</th><th>Entity</th><th>IP</th></tr></thead>
        <tbody>
          {auditLogs.map((l) => (
            <tr key={l.id}>
              <td>{new Date(l.occurredAt).toLocaleString()}</td>
              <td style={{ fontWeight: 600 }}>{l.action}</td>
              <td>{l.entityType}</td>
              <td>{l.ipAddress ?? '—'}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
