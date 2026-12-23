import { useEffect, useState } from 'react';
import { api } from '../api/client';
import type { NetworkDeviceItem, NetworkDiagnostics } from '../types/network';

export function NetworkMonitoringView() {
  const [diag, setDiag] = useState<NetworkDiagnostics | null>(null);
  const [devices, setDevices] = useState<NetworkDeviceItem[]>([]);

  useEffect(() => {
    api.getNetworkDiagnostics().then(setDiag).catch(() => {});
    api.listNetworkDevices().then(setDevices).catch(() => {});
  }, []);

  if (!diag) {
    return <div className="card">Loading network diagnostics...</div>;
  }

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <div className="kpi-grid">
        <div className="card">
          <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Reachable Devices</div>
          <div style={{ fontSize: 24, fontWeight: 700, color: 'var(--ok)' }}>{diag.reachableDevices} / {diag.totalNetworkDevices}</div>
        </div>
        <div className="card">
          <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Avg Latency</div>
          <div style={{ fontSize: 24, fontWeight: 700, color: 'var(--accent)' }}>{diag.averageLatencyMs} ms</div>
        </div>
        <div className="card">
          <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Avg Packet Loss</div>
          <div style={{ fontSize: 24, fontWeight: 700, color: diag.averagePacketLossPercent > 5 ? 'var(--warn)' : 'var(--ok)' }}>
            {diag.averagePacketLossPercent}%
          </div>
        </div>
        <div className="card">
          <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>DNS Resolution</div>
          <div style={{ fontSize: 24, fontWeight: 700, color: diag.dnsResolutionHealthy ? 'var(--ok)' : 'var(--crit)' }}>
            {diag.dnsResolutionHealthy ? 'Healthy' : 'Failed'}
          </div>
        </div>
      </div>

      <div className="card table-wrap">
        <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>Endpoint & Infrastructure Latency</h3>
        <table className="nexus-table">
          <thead><tr><th>IP</th><th>Hostname</th><th>Latency</th><th>Packet Loss</th><th>Last Seen</th></tr></thead>
          <tbody>
            {devices.map((d) => (
              <tr key={d.id}>
                <td style={{ fontWeight: 600 }}>{d.ipAddress}</td>
                <td>{d.hostname ?? '—'}</td>
                <td>{d.responseTimeMs !== undefined ? `${d.responseTimeMs} ms` : '—'}</td>
                <td>{d.packetLossPercent}%</td>
                <td style={{ color: 'var(--text-muted)' }}>{new Date(d.lastSeenAt).toLocaleString()}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
