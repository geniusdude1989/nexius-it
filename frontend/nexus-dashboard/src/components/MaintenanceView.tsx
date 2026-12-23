import { useEffect, useState } from 'react';
import { api } from '../api/client';

export function MaintenanceView() {
  const [items, setItems] = useState<Array<{
    id: string;
    hostname: string;
    maintenanceType: string;
    title: string;
    status: string;
    scheduledFor: string;
    isOverdue: boolean;
  }>>([]);

  const load = async () => setItems(await api.listMaintenance());

  useEffect(() => {
    void load().catch(() => {});
  }, []);

  return (
    <div className="card table-wrap">
      <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>IT Maintenance Schedule ({items.length})</h3>
      {items.length === 0 ? (
        <div style={{ fontSize: 13, color: 'var(--text-muted)' }}>No maintenance tasks scheduled.</div>
      ) : (
        <table className="nexus-table">
          <thead><tr><th>Device</th><th>Type</th><th>Title</th><th>Scheduled</th><th>Status</th><th>Action</th></tr></thead>
          <tbody>
            {items.map((m) => (
              <tr key={m.id}>
                <td style={{ fontWeight: 600 }}>{m.hostname}</td>
                <td>{m.maintenanceType}</td>
                <td>{m.title}</td>
                <td style={{ color: m.isOverdue ? 'var(--crit)' : 'var(--text-muted)' }}>
                  {new Date(m.scheduledFor).toLocaleDateString()} {m.isOverdue ? '(Overdue)' : ''}
                </td>
                <td>{m.status}</td>
                <td>
                  {m.status !== 'Completed' && (
                    <button className="btn btn-primary" onClick={async () => { await api.completeMaintenance(m.id); await load(); }}>
                      Complete
                    </button>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  );
}
