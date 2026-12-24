import { useEffect, useState } from 'react';
import { ArrowLeft, DownloadCloud } from 'lucide-react';
import { api } from '../api/client';
import type { DeviceDetail, MetricPoint } from '../types/nexus';

interface Props {
  deviceId: string;
  onBack: () => void;
}

function formatBytes(bytes: number): string {
  if (!bytes) return '0 B';
  const units = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.min(units.length - 1, Math.floor(Math.log(bytes) / Math.log(1024)));
  return `${(bytes / Math.pow(1024, i)).toFixed(1)} ${units[i]}`;
}

export function DeviceDetailView({ deviceId, onBack }: Props) {
  const [device, setDevice] = useState<DeviceDetail | null>(null);
  const [metrics, setMetrics] = useState<MetricPoint[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [updateMsg, setUpdateMsg] = useState<string | null>(null);
  const [tab, setTab] = useState<'overview' | 'disks' | 'network' | 'software' | 'history'>('overview');

  useEffect(() => {
    setError(null);
    api.getDevice(deviceId).then(setDevice).catch((e) => setError(e instanceof Error ? e.message : 'Failed to load device'));
    api.getDeviceMetrics(deviceId, 24).then(setMetrics).catch(() => {});
  }, [deviceId]);

  if (error) {
    return (
      <div className="card" style={{ borderColor: 'var(--crit)' }}>
        <button className="btn" onClick={onBack} style={{ marginBottom: 12 }}><ArrowLeft size={15} /> Back</button>
        <div style={{ color: 'var(--crit)', fontSize: 13 }}>{error}</div>
      </div>
    );
  }

  if (!device) {
    return <div className="card">Loading device details...</div>;
  }

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 12 }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
          <button className="btn" onClick={onBack}><ArrowLeft size={15} /> Back</button>
          <div>
            <h2 style={{ margin: 0, fontSize: 18 }}>{device.hostname}</h2>
            <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>
              UUID: {device.id} · IP: {device.primaryIpAddress ?? '—'}
            </div>
          </div>
        </div>
        {device.isAgentManaged && (
          <button className="btn btn-primary" onClick={async () => {
            try {
              const r = await api.triggerRemoteUpdate(device.id);
              setUpdateMsg(`Remote update to v${r.version} dispatched to ${r.hostname}.`);
            } catch (e) {
              setUpdateMsg(e instanceof Error ? e.message : 'Update failed');
            }
          }}>
            <DownloadCloud size={15} /> Remote Update Agent
          </button>
        )}
      </div>
      {updateMsg && <div className="card" style={{ borderColor: 'var(--accent)', fontSize: 13 }}>{updateMsg}</div>}

      <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
        {(['overview', 'disks', 'network', 'software', 'history'] as const).map((t) => (
          <button key={t} className={`btn ${tab === t ? 'btn-primary' : ''}`} onClick={() => setTab(t)}>
            {t.charAt(0).toUpperCase() + t.slice(1)}
          </button>
        ))}
      </div>

      {tab === 'overview' && (
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(300px, 1fr))', gap: 16 }}>
          <div className="card">
            <h3 style={{ margin: '0 0 10px', fontSize: 15 }}>Hardware</h3>
            <div style={{ fontSize: 13, display: 'grid', gap: 6 }}>
              <div><strong>Manufacturer:</strong> {device.hardware?.manufacturer ?? '—'}</div>
              <div><strong>Model:</strong> {device.hardware?.model ?? '—'}</div>
              <div><strong>Serial:</strong> {device.hardware?.serialNumber ?? '—'}</div>
              <div><strong>CPU:</strong> {device.hardware?.cpuModel ?? '—'} ({device.hardware?.cpuCores ?? 0}C / {device.hardware?.logicalProcessors ?? 0}T)</div>
              <div><strong>RAM:</strong> {device.hardware ? formatBytes(device.hardware.totalRamBytes) : '—'}</div>
              <div><strong>Motherboard:</strong> {device.hardware?.motherboard ?? '—'}</div>
              <div><strong>BIOS:</strong> {device.hardware?.biosVersion ?? '—'}</div>
              <div><strong>GPU:</strong> {device.hardware?.gpuModel ?? '—'}</div>
            </div>
          </div>

          <div className="card">
            <h3 style={{ margin: '0 0 10px', fontSize: 15 }}>Operating System & Telemetry</h3>
            <div style={{ fontSize: 13, display: 'grid', gap: 6 }}>
              <div><strong>OS:</strong> {device.operatingSystem?.name ?? '—'}</div>
              <div><strong>Version / Build:</strong> {device.operatingSystem?.version ?? '—'} ({device.operatingSystem?.buildNumber ?? '—'})</div>
              <div><strong>Architecture:</strong> {device.operatingSystem?.architecture ?? '—'}</div>
              <div><strong>Uptime:</strong> {device.operatingSystem ? `${Math.floor(device.operatingSystem.uptimeSeconds / 3600)}h` : '—'}</div>
              <div><strong>Last Metrics Samples (24h):</strong> {metrics.length}</div>
              {metrics.length > 0 && (
                <>
                  <div><strong>Latest CPU:</strong> {metrics[metrics.length - 1].cpuUsagePercent.toFixed(1)}%</div>
                  <div><strong>Latest RAM:</strong> {metrics[metrics.length - 1].ramUsagePercent.toFixed(1)}%</div>
                </>
              )}
            </div>
          </div>
        </div>
      )}

      {tab === 'disks' && (
        <div className="card">
          <h3 style={{ margin: '0 0 10px', fontSize: 15 }}>Physical Disks & Logical Volumes</h3>
          <div className="table-wrap" style={{ marginBottom: 16 }}>
            <table className="nexus-table">
              <thead><tr><th>Model</th><th>Serial</th><th>Interface</th><th>Capacity</th><th>SMART</th></tr></thead>
              <tbody>
                {device.disks.map((d) => (
                  <tr key={d.id}>
                    <td>{d.model}</td><td>{d.serialNumber ?? '—'}</td><td>{d.interfaceType ?? '—'}</td>
                    <td>{formatBytes(d.capacityBytes)}</td><td>{d.smartHealthStatus}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <div className="table-wrap">
            <table className="nexus-table">
              <thead><tr><th>Drive</th><th>Label</th><th>FS</th><th>Total</th><th>Free</th><th>Free %</th></tr></thead>
              <tbody>
                {device.volumes.map((v) => (
                  <tr key={v.id}>
                    <td style={{ fontWeight: 600 }}>{v.driveLetter}</td><td>{v.label ?? '—'}</td><td>{v.fileSystem ?? '—'}</td>
                    <td>{formatBytes(v.totalBytes)}</td><td>{formatBytes(v.freeBytes)}</td><td>{v.freePercent.toFixed(1)}%</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'network' && (
        <div className="card table-wrap">
          <table className="nexus-table">
            <thead><tr><th>Name</th><th>Status</th><th>MAC</th><th>IPv4</th><th>Gateway</th><th>DNS</th></tr></thead>
            <tbody>
              {device.networkInterfaces.map((n) => (
                <tr key={n.id}>
                  <td>{n.name}</td><td>{n.operationalStatus}</td><td>{n.macAddress ?? '—'}</td>
                  <td>{n.iPv4Address ?? '—'}</td><td>{n.gateway ?? '—'}</td><td>{n.dnsServers ?? '—'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {tab === 'software' && (
        <div className="card table-wrap">
          <table className="nexus-table">
            <thead><tr><th>Application</th><th>Version</th><th>Publisher</th></tr></thead>
            <tbody>
              {device.software.map((s) => (
                <tr key={s.id}><td>{s.name}</td><td>{s.version ?? '—'}</td><td>{s.publisher ?? '—'}</td></tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {tab === 'history' && (
        <div className="card table-wrap">
          <table className="nexus-table">
            <thead><tr><th>Time</th><th>Event</th><th>Old</th><th>New</th></tr></thead>
            <tbody>
              {device.history.map((h) => (
                <tr key={h.id}>
                  <td>{new Date(h.recordedAt).toLocaleString()}</td><td>{h.eventType}</td>
                  <td>{h.oldValue ?? '—'}</td><td>{h.newValue ?? '—'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
