import { useEffect, useState } from 'react';
import { api } from '../api/client';

export function IncidentsView() {
  const [incidents, setIncidents] = useState<Array<{
    id: string;
    hostname?: string;
    title: string;
    severity: number;
    status: string;
    createdAt: string;
  }>>([]);
  const [title, setTitle] = useState('');

  const load = async () => setIncidents(await api.listIncidents());

  useEffect(() => {
    void load().catch(() => {});
  }, []);

  const create = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!title.trim()) return;
    await api.createIncident(title, 1);
    setTitle('');
    await load();
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <form className="card" onSubmit={create} style={{ display: 'flex', gap: 10 }}>
        <input className="input" placeholder="New incident title..." value={title} onChange={(e) => setTitle(e.target.value)} required />
        <button className="btn btn-primary" type="submit">Create Incident</button>
      </form>

      <div className="card table-wrap">
        <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>IT Incidents ({incidents.length})</h3>
        <table className="nexus-table">
          <thead><tr><th>Title</th><th>Device</th><th>Status</th><th>Created</th><th>Action</th></tr></thead>
          <tbody>
            {incidents.map((i) => (
              <tr key={i.id}>
                <td style={{ fontWeight: 600 }}>{i.title}</td>
                <td>{i.hostname ?? 'General'}</td>
                <td>{i.status}</td>
                <td>{new Date(i.createdAt).toLocaleString()}</td>
                <td>
                  {i.status !== 'Resolved' && (
                    <button className="btn btn-primary" onClick={async () => { await api.resolveIncident(i.id, 'Resolved by IT'); await load(); }}>
                      Resolve
                    </button>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
