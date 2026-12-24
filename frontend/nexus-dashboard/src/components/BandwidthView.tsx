import { useEffect, useState } from 'react';
import { api } from '../api/client';
import type { DeviceListItem } from '../types/nexus';

function formatGb(bytes: number): string {
  return `${(bytes / (1024 * 1024 * 1024)).toFixed(2)} GB`;
}

export function BandwidthView() {
  const [devices, setDevices] = useState<DeviceListItem[]>([]);
  const [selectedDeviceId, setSelectedDeviceId] = useState('');
  const [monthlyGb, setMonthlyGb] = useState('100');
  const [dailyGb, setDailyGb] = useState('10');
  const [action, setAction] = useState('Warn');
  const [msg, setMsg] = useState<string | null>(null);
  const [summary, setSummary] = useState<{
    totalDownloadedToday: number;
    totalUploadedToday: number;
    totalDownloadedMonth: number;
    totalUploadedMonth: number;
    topConsumers: Array<{
      deviceId?: string;
      hostname: string;
      sourceIp: string;
      bytesDownloaded: number;
      bytesUploaded: number;
      totalBytes: number;
      monthlyLimitBytes?: number;
      quotaUsedPercent?: number;
      isExempt: boolean;
    }>;
  } | null>(null);

  const load = async () => {
    const [sum, devs] = await Promise.all([api.getBandwidthSummary(), api.listDevices()]);
    setSummary(sum);
    setDevices(devs);
    if (!selectedDeviceId && devs.length > 0) setSelectedDeviceId(devs[0].id);
  };

  useEffect(() => {
    void load().catch(() => {});
  }, []);

  const handleSaveQuota = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedDeviceId) return;
    await api.upsertBandwidthQuota({
      deviceId: selectedDeviceId,
      dailyLimitBytes: Number(dailyGb) > 0 ? Number(dailyGb) * 1024 * 1024 * 1024 : undefined,
      monthlyLimitBytes: Number(monthlyGb) > 0 ? Number(monthlyGb) * 1024 * 1024 * 1024 : undefined,
      exceededAction: action,
      isExempt: false,
    });
    setMsg('Device bandwidth quota saved.');
    await load();
  };

  if (!summary) return <div className="card">Loading bandwidth & NetFlow telemetry...</div>;

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      {msg && <div className="card" style={{ borderColor: 'var(--accent)', fontSize: 13 }}>{msg}</div>}

      <div className="kpi-grid">
        <div className="card"><div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Downloaded Today</div><div style={{ fontSize: 22, fontWeight: 700, color: 'var(--accent)' }}>{formatGb(summary.totalDownloadedToday)}</div></div>
        <div className="card"><div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Uploaded Today</div><div style={{ fontSize: 22, fontWeight: 700, color: 'var(--accent)' }}>{formatGb(summary.totalUploadedToday)}</div></div>
        <div className="card"><div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Monthly Download</div><div style={{ fontSize: 22, fontWeight: 700, color: 'var(--ok)' }}>{formatGb(summary.totalDownloadedMonth)}</div></div>
        <div className="card"><div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Monthly Upload</div><div style={{ fontSize: 22, fontWeight: 700, color: 'var(--warn)' }}>{formatGb(summary.totalUploadedMonth)}</div></div>
      </div>

      <form className="card" onSubmit={handleSaveQuota} style={{ display: 'flex', gap: 10, flexWrap: 'wrap', alignItems: 'end' }}>
        <div style={{ flex: '1 1 200px' }}>
          <label style={{ fontSize: 12, color: 'var(--text-muted)', display: 'block', marginBottom: 4 }}>Device</label>
          <select className="input" value={selectedDeviceId} onChange={(e) => setSelectedDeviceId(e.target.value)}>
            {devices.map((d) => <option key={d.id} value={d.id}>{d.hostname} ({d.primaryIpAddress ?? 'No IP'})</option>)}
          </select>
        </div>
        <div style={{ flex: '0 1 120px' }}>
          <label style={{ fontSize: 12, color: 'var(--text-muted)', display: 'block', marginBottom: 4 }}>Daily (GB)</label>
          <input className="input" type="number" value={dailyGb} onChange={(e) => setDailyGb(e.target.value)} />
        </div>
        <div style={{ flex: '0 1 120px' }}>
          <label style={{ fontSize: 12, color: 'var(--text-muted)', display: 'block', marginBottom: 4 }}>Monthly (GB)</label>
          <input className="input" type="number" value={monthlyGb} onChange={(e) => setMonthlyGb(e.target.value)} />
        </div>
        <div style={{ flex: '0 1 130px' }}>
          <label style={{ fontSize: 12, color: 'var(--text-muted)', display: 'block', marginBottom: 4 }}>Exceeded Policy</label>
          <select className="input" value={action} onChange={(e) => setAction(e.target.value)}>
            <option value="Warn">Warn</option>
            <option value="Throttle">Throttle</option>
            <option value="Block">Block</option>
          </select>
        </div>
        <button className="btn btn-primary" type="submit" disabled={!selectedDeviceId}>Save Quota</button>
      </form>

      <div className="card table-wrap">
        <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>Top Bandwidth Consumers (Current Month)</h3>
        {summary.topConsumers.length === 0 ? (
          <div style={{ fontSize: 13, color: 'var(--text-muted)' }}>
            No NetFlow v5 traffic accounting datagrams received yet on UDP :2055. Configure OPNsense Reporting -&gt; NetFlow to export to this server on port 2055.
          </div>
        ) : (
          <table className="nexus-table">
            <thead><tr><th>Device / IP</th><th>Download</th><th>Upload</th><th>Total</th><th>Monthly Quota</th></tr></thead>
            <tbody>
              {summary.topConsumers.map((c) => (
                <tr key={`${c.sourceIp}-${c.hostname}`}>
                  <td style={{ fontWeight: 600 }}>{c.hostname} ({c.sourceIp})</td>
                  <td>{formatGb(c.bytesDownloaded)}</td>
                  <td>{formatGb(c.bytesUploaded)}</td>
                  <td>{formatGb(c.totalBytes)}</td>
                  <td>{c.isExempt ? 'Exempt' : c.quotaUsedPercent !== undefined ? `${c.quotaUsedPercent}%` : 'No limit'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>
    </div>
  );
}
