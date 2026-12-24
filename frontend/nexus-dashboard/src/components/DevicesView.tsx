import { useEffect, useState } from 'react';
import { KeyRound, Search } from 'lucide-react';
import { api } from '../api/client';
import type { BranchItem, DeviceListItem } from '../types/nexus';

interface Props {
  title: string;
  categoryFilter?: number[];
  onSelectDevice: (id: string) => void;
}

const STATUS_LABELS: Record<number, { label: string; color: string }> = {
  0: { label: 'Pending', color: 'var(--text-muted)' },
  1: { label: 'Online', color: 'var(--ok)' },
  2: { label: 'Warning', color: 'var(--warn)' },
  3: { label: 'Critical', color: 'var(--crit)' },
  4: { label: 'Offline', color: 'var(--offline)' },
  5: { label: 'Retired', color: 'var(--text-muted)' },
};

export function DevicesView({ title, categoryFilter, onSelectDevice }: Props) {
  const [devices, setDevices] = useState<DeviceListItem[]>([]);
  const [search, setSearch] = useState('');
  const [loading, setLoading] = useState(true);
  const [branches, setBranches] = useState<BranchItem[]>([]);
  const [enrollToken, setEnrollToken] = useState<string | null>(null);
  const [tokenError, setTokenError] = useState<string | null>(null);

  const load = async () => {
    setLoading(true);
    try {
      const items = await api.listDevices({ search: search || undefined });
      setDevices(categoryFilter ? items.filter((d) => categoryFilter.includes(d.category)) : items);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void load();
  }, [search, title]);

  useEffect(() => {
    api.listBranches().then(setBranches).catch(() => {});
  }, []);

  const handleGenerateToken = async () => {
    if (branches.length === 0) return;
    setTokenError(null);
    try {
      const res = await api.createEnrollmentToken(branches[0].id, 'Dashboard generated token', 10);
      setEnrollToken(res.rawToken);
    } catch (err) {
      setTokenError(err instanceof Error ? err.message : 'Failed to generate token. Please sign in again.');
    }
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
      <div className="card" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 12, flexWrap: 'wrap' }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 10, flex: '1 1 260px' }}>
          <Search size={16} color="var(--text-muted)" />
          <input
            className="input"
            placeholder="Search hostname, IP, asset tag..."
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            style={{ maxWidth: 360 }}
          />
        </div>
        <button className="btn btn-primary" onClick={handleGenerateToken} disabled={branches.length === 0}>
          <KeyRound size={15} /> Generate Agent Enrollment Token
        </button>
      </div>

      {tokenError && (
        <div className="card" style={{ borderColor: 'var(--crit)', color: 'var(--crit)', fontSize: 13 }}>
          {tokenError}
        </div>
      )}

      {enrollToken && (
        <div className="card" style={{ borderColor: 'var(--accent)' }}>
          <div style={{ fontSize: 12, color: 'var(--text-muted)', marginBottom: 4 }}>
            One-time / multi-use agent enrollment token (valid 24h):
          </div>
          <code style={{ fontSize: 13, wordBreak: 'break-all' }}>{enrollToken}</code>
        </div>
      )}

      <div className="card">
        <h2 style={{ margin: '0 0 12px', fontSize: 16 }}>{title} ({devices.length})</h2>
        {loading ? (
          <div style={{ fontSize: 13, color: 'var(--text-muted)' }}>Loading devices...</div>
        ) : devices.length === 0 ? (
          <div style={{ fontSize: 13, color: 'var(--text-muted)' }}>No devices registered yet. Enroll a Windows agent or register an asset manually.</div>
        ) : (
          <div className="table-wrap">
            <table className="nexus-table">
              <thead>
                <tr>
                  <th>Status</th>
                  <th>Hostname</th>
                  <th>IP Address</th>
                  <th>MAC</th>
                  <th>Asset Tag</th>
                  <th>Agent</th>
                  <th>Last Heartbeat</th>
                </tr>
              </thead>
              <tbody>
                {devices.map((d) => {
                  const st = STATUS_LABELS[d.status] ?? STATUS_LABELS[0];
                  return (
                    <tr key={d.id} style={{ cursor: 'pointer' }} onClick={() => onSelectDevice(d.id)}>
                      <td>
                        <span className="badge" style={{ color: st.color, border: `1px solid ${st.color}` }}>
                          {st.label}
                        </span>
                      </td>
                      <td style={{ fontWeight: 600 }}>{d.hostname}</td>
                      <td>{d.primaryIpAddress ?? '—'}</td>
                      <td>{d.primaryMacAddress ?? '—'}</td>
                      <td>{d.assetTag ?? '—'}</td>
                      <td>{d.isAgentManaged ? `v${d.agentVersion ?? '?'}` : 'Manual'}</td>
                      <td style={{ color: 'var(--text-muted)' }}>
                        {d.lastHeartbeatAt ? new Date(d.lastHeartbeatAt).toLocaleString() : 'Never'}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}
