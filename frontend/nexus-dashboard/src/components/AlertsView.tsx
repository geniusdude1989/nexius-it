import { useEffect, useState } from 'react';
import { api } from '../api/client';
import type { AlertItem } from '../types/nexus';

interface Props {
  onSelectDevice: (id: string) => void;
}

export function AlertsView({ onSelectDevice }: Props) {
  const [alerts, setAlerts] = useState<AlertItem[]>([]);
  const [filterStatus, setFilterStatus] = useState<number | undefined>(undefined);
  const [loading, setLoading] = useState(true);

  const load = async () => {
    setLoading(true);
    try {
      setAlerts(await api.listAlerts(filterStatus));
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void load();
  }, [filterStatus]);

  return (
    <div className="card">
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 14, flexWrap: 'wrap', gap: 10 }}>
        <h2 style={{ margin: 0, fontSize: 16 }}>Monitoring Alerts</h2>
        <div style={{ display: 'flex', gap: 8 }}>
          <button className={`btn ${filterStatus === undefined ? 'btn-primary' : ''}`} onClick={() => setFilterStatus(undefined)}>All</button>
          <button className={`btn ${filterStatus === 0 ? 'btn-primary' : ''}`} onClick={() => setFilterStatus(0)}>Active</button>
          <button className={`btn ${filterStatus === 1 ? 'btn-primary' : ''}`} onClick={() => setFilterStatus(1)}>Acknowledged</button>
          <button className={`btn ${filterStatus === 2 ? 'btn-primary' : ''}`} onClick={() => setFilterStatus(2)}>Resolved</button>
        </div>
      </div>

      {loading ? (
        <div style={{ fontSize: 13, color: 'var(--text-muted)' }}>Loading alerts...</div>
      ) : alerts.length === 0 ? (
        <div style={{ fontSize: 13, color: 'var(--text-muted)' }}>No alerts match the selected filter.</div>
      ) : (
        <div className="table-wrap">
          <table className="nexus-table">
            <thead>
              <tr>
                <th>Severity</th>
                <th>Status</th>
                <th>Device</th>
                <th>Title</th>
                <th>Message</th>
                <th>Occurrences</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {alerts.map((a) => (
                <tr key={a.id}>
                  <td>{a.severity === 2 ? 'Critical' : a.severity === 1 ? 'Warning' : 'Info'}</td>
                  <td>{a.status === 0 ? 'Active' : a.status === 1 ? 'Acknowledged' : 'Resolved'}</td>
                  <td style={{ fontWeight: 600, cursor: 'pointer', color: 'var(--accent)' }} onClick={() => onSelectDevice(a.deviceId)}>
                    {a.hostname}
                  </td>
                  <td>{a.title}</td>
                  <td style={{ color: 'var(--text-muted)' }}>{a.message}</td>
                  <td>{a.occurrenceCount}</td>
                  <td style={{ display: 'flex', gap: 6 }}>
                    {a.status === 0 && (
                      <button className="btn" onClick={async () => { await api.acknowledgeAlert(a.id); await load(); }}>
                        Acknowledge
                      </button>
                    )}
                    {a.status !== 2 && (
                      <button className="btn btn-primary" onClick={async () => { await api.resolveAlert(a.id); await load(); }}>
                        Resolve
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
