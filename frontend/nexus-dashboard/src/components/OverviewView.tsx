import { useEffect, useState } from 'react';
import { api } from '../api/client';
import type { DashboardOverview } from '../types/nexus';

interface Props {
  overview: DashboardOverview | null;
  onSelectDevice: (deviceId: string) => void;
}

export function OverviewView({ overview, onSelectDevice }: Props) {
  const [agentVersion, setAgentVersion] = useState<{ version: string; downloadUrl: string; sha256: string } | null>(null);

  useEffect(() => {
    api.getLatestAgentVersion().then(setAgentVersion).catch(() => {});
  }, []);

  if (!overview) {
    return <div className="card">Loading real-time infrastructure telemetry...</div>;
  }

  const kpis = [
    { label: 'Total Assets', value: overview.totalAssets, color: 'var(--accent)' },
    { label: 'Online', value: overview.onlineDevices, color: 'var(--ok)' },
    { label: 'Offline', value: overview.offlineDevices, color: 'var(--offline)' },
    { label: 'Warning', value: overview.warningDevices, color: 'var(--warn)' },
    { label: 'Critical', value: overview.criticalDevices, color: 'var(--crit)' },
    { label: 'Active Alerts', value: overview.activeAlerts, color: 'var(--crit)' },
    { label: 'Avg CPU (5m)', value: `${overview.averageCpuPercent}%`, color: 'var(--accent)' },
    { label: 'Avg RAM (5m)', value: `${overview.averageRamPercent}%`, color: 'var(--accent)' },
  ];

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
      <div className="kpi-grid">
        {kpis.map((k) => (
          <div className="card" key={k.label}>
            <div style={{ fontSize: 12, color: 'var(--text-muted)', marginBottom: 6 }}>{k.label}</div>
            <div style={{ fontSize: 26, fontWeight: 700, color: k.color }}>{k.value}</div>
          </div>
        ))}
      </div>

      <div className="card" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
        <div>
          <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Platform &amp; Agent Release</div>
          <div style={{ fontSize: 15, fontWeight: 700, marginTop: 2 }}>
            NEXUS Server v1.0.0 · Latest Agent v{agentVersion?.version ?? '1.0.1'}
          </div>
        </div>
        {agentVersion?.sha256 && (
          <div style={{ fontSize: 11, color: 'var(--text-muted)', fontFamily: 'monospace' }}>
            SHA-256: {agentVersion.sha256.slice(0, 16)}...
          </div>
        )}
      </div>

      <div className="card">
        <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>Recent Alerts</h3>
        {overview.recentAlerts.length === 0 ? (
          <div style={{ color: 'var(--text-muted)', fontSize: 13 }}>No alerts recorded. All monitored endpoints are healthy.</div>
        ) : (
          <div className="table-wrap">
            <table className="nexus-table">
              <thead>
                <tr>
                  <th>Severity</th>
                  <th>Device</th>
                  <th>Title</th>
                  <th>Message</th>
                  <th>Count</th>
                  <th>Last Triggered</th>
                </tr>
              </thead>
              <tbody>
                {overview.recentAlerts.map((a) => (
                  <tr key={a.id} style={{ cursor: 'pointer' }} onClick={() => onSelectDevice(a.deviceId)}>
                    <td>
                      <span
                        className="badge"
                        style={{
                          background: a.severity === 2 ? 'rgba(220,38,38,0.15)' : a.severity === 1 ? 'rgba(217,119,6,0.15)' : 'rgba(37,99,235,0.15)',
                          color: a.severity === 2 ? 'var(--crit)' : a.severity === 1 ? 'var(--warn)' : 'var(--accent)',
                        }}
                      >
                        {a.severity === 2 ? 'Critical' : a.severity === 1 ? 'Warning' : 'Info'}
                      </span>
                    </td>
                    <td style={{ fontWeight: 600 }}>{a.hostname}</td>
                    <td>{a.title}</td>
                    <td style={{ color: 'var(--text-muted)' }}>{a.message}</td>
                    <td>{a.occurrenceCount}</td>
                    <td style={{ color: 'var(--text-muted)' }}>{new Date(a.lastTriggeredAt).toLocaleString()}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}
