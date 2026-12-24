import { useEffect, useState } from 'react';
import { api } from '../api/client';
import type { UserSummary } from '../types/nexus';

export function UsersAndSettingsView({ mode }: { mode: 'users' | 'settings' }) {
  const [users, setUsers] = useState<UserSummary[]>([]);
  const [auditLogs, setAuditLogs] = useState<Array<{ id: string; action: string; entityType: string; ipAddress?: string; occurredAt: string }>>([]);
  const [updVersion, setUpdVersion] = useState('1.0.1');
  const [updUrl, setUpdUrl] = useState('');
  const [updSha, setUpdSha] = useState('');
  const [updMsg, setUpdMsg] = useState<string | null>(null);

  useEffect(() => {
    if (mode === 'users') {
      api.listUsers().then(setUsers).catch(() => {});
    } else {
      api.listAuditLogs().then(setAuditLogs).catch(() => {});
      api.getLatestAgentVersion().then((v) => {
        setUpdVersion(v.version);
        setUpdUrl(v.downloadUrl);
        setUpdSha(v.sha256);
      }).catch(() => {});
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
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <form
        className="card"
        onSubmit={async (e) => {
          e.preventDefault();
          await api.configureAgentUpdate(updVersion, updUrl, updSha);
          setUpdMsg('Agent auto-update source saved (SHA-256 verified).');
        }}
        style={{ display: 'flex', flexDirection: 'column', gap: 10 }}
      >
        <h3 style={{ margin: 0, fontSize: 15 }}>Agent Smart Auto-Update (GitHub Releases / Self-Hosted)</h3>
        <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>
          Leave URL pointing to this server or set a GitHub Releases asset URL (e.g. https://github.com/org/repo/releases/latest/download/agent-payload.zip).
        </div>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))', gap: 10 }}>
          <input className="input" placeholder="Version (e.g. 1.0.2)" value={updVersion} onChange={(e) => setUpdVersion(e.target.value)} required />
          <input className="input" placeholder="Download URL (.zip)" value={updUrl} onChange={(e) => setUpdUrl(e.target.value)} required />
          <input className="input" placeholder="Expected SHA-256" value={updSha} onChange={(e) => setUpdSha(e.target.value)} required />
        </div>
        <div style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
          <button className="btn btn-primary" type="submit">Save Update Source</button>
          {updMsg && <span style={{ fontSize: 12, color: 'var(--ok)' }}>{updMsg}</span>}
        </div>
      </form>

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
    </div>
  );
}
