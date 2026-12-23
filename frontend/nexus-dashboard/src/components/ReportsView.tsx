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

export function ReportsView() {
  return (
    <div className="card">
      <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>Enterprise Reports (PDF & Excel)</h3>
      <div style={{ display: 'flex', gap: 12, flexWrap: 'wrap' }}>
        <button className="btn btn-primary" onClick={() => downloadReport('/api/v1/reports/assets/excel', 'nexus-assets.xlsx')}>
          <FileDown size={15} /> Asset Inventory (Excel .xlsx)
        </button>
        <button className="btn btn-primary" onClick={() => downloadReport('/api/v1/reports/assets/pdf', 'nexus-assets.pdf')}>
          <FileDown size={15} /> Asset Inventory (PDF)
        </button>
        <button className="btn btn-primary" onClick={() => downloadReport('/api/v1/reports/bandwidth/excel', 'nexus-bandwidth.xlsx')}>
          <FileDown size={15} /> Bandwidth Consumption (Excel .xlsx)
        </button>
      </div>
    </div>
  );
}
