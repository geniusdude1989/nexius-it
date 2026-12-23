import { FileDown } from 'lucide-react';
import { getApiBase, getStoredAccessToken } from '../api/client';

async function downloadReport(path: string, filename: string) {
  const token = getStoredAccessToken();
  const res = await fetch(`${getApiBase()}${path}`, {
    headers: token ? { Authorization: `Bearer ${token}` } : {},
  });
  if (!res.ok) return;
  const blob = await res.blob();
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = filename;
  a.click();
  URL.revokeObjectURL(url);
}

const REPORT_GROUPS = [
  {
    title: 'IT Asset & Storage Reports',
    items: [
      { label: 'Full Asset Inventory (Excel .xlsx)', path: '/api/v1/reports/assets/excel', file: 'nexus-assets.xlsx' },
      { label: 'Full Asset Inventory (PDF)', path: '/api/v1/reports/assets/pdf', file: 'nexus-assets.pdf' },
      { label: 'Disk Utilization & Storage Warnings (Excel .xlsx)', path: '/api/v1/reports/storage/excel', file: 'nexus-storage.xlsx' },
    ],
  },
  {
    title: 'Database, Backup & Security Reports',
    items: [
      { label: 'Database Backups & Integrity (PDF)', path: '/api/v1/reports/db-backups/pdf', file: 'nexus-db-backups.pdf' },
      { label: 'Firewall & Security Policies (PDF)', path: '/api/v1/reports/firewall/pdf', file: 'nexus-firewall.pdf' },
      { label: 'Bandwidth Consumption (Excel .xlsx)', path: '/api/v1/reports/bandwidth/excel', file: 'nexus-bandwidth.xlsx' },
    ],
  },
  {
    title: 'Operations & Audit Reports',
    items: [
      { label: 'Incident History (PDF)', path: '/api/v1/reports/incidents/pdf', file: 'nexus-incidents.pdf' },
      { label: 'Remote Support Sessions Audit (Excel .xlsx)', path: '/api/v1/reports/remote-sessions/excel', file: 'nexus-remote-sessions.xlsx' },
    ],
  },
];

export function ReportsView() {
  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      {REPORT_GROUPS.map((group) => (
        <div className="card" key={group.title}>
          <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>{group.title}</h3>
          <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
            {group.items.map((r) => (
              <button key={r.path} className="btn btn-primary" onClick={() => downloadReport(r.path, r.file)}>
                <FileDown size={15} /> {r.label}
              </button>
            ))}
          </div>
        </div>
      ))}
    </div>
  );
}
