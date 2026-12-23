import { useEffect, useState } from 'react';
import { api } from '../api/client';

function formatGb(bytes: number): string {
  return `${(bytes / (1024 * 1024 * 1024)).toFixed(2)} GB`;
}

export function BandwidthView() {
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

  useEffect(() => {
    api.getBandwidthSummary().then(setSummary).catch(() => {});
  }, []);

  if (!summary) return <div className="card">Loading bandwidth & NetFlow telemetry...</div>;

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <div className="kpi-grid">
        <div className="card"><div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Downloaded Today</div><div style={{ fontSize: 22, fontWeight: 700, color: 'var(--accent)' }}>{formatGb(summary.totalDownloadedToday)}</div></div>
        <div className="card"><div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Uploaded Today</div><div style={{ fontSize: 22, fontWeight: 700, color: 'var(--accent)' }}>{formatGb(summary.totalUploadedToday)}</div></div>
        <div className="card"><div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Monthly Download</div><div style={{ fontSize: 22, fontWeight: 700, color: 'var(--ok)' }}>{formatGb(summary.totalDownloadedMonth)}</div></div>
        <div className="card"><div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Monthly Upload</div><div style={{ fontSize: 22, fontWeight: 700, color: 'var(--warn)' }}>{formatGb(summary.totalUploadedMonth)}</div></div>
      </div>

      <div className="card table-wrap">
        <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>Top Bandwidth Consumers (Current Month)</h3>
        {summary.topConsumers.length === 0 ? (
          <div style={{ fontSize: 13, color: 'var(--text-muted)' }}>No NetFlow/IPFIX traffic accounting records received yet on UDP :2055.</div>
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
