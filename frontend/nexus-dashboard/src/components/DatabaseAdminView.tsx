import { useEffect, useState } from 'react';
import { Database, HardDriveDownload, ShieldCheck, Stethoscope, Wrench } from 'lucide-react';
import { api } from '../api/client';
import type { DeviceListItem } from '../types/nexus';

export function DatabaseAdminView() {
  const [status, setStatus] = useState<{
    databaseName: string;
    postgresVersion: string;
    sizeBytes: number;
    activeConnections: number;
    blockedLocks: number;
    lastBackupAt?: string;
    lastBackupStatus?: string;
  } | null>(null);
  const [backups, setBackups] = useState<Array<{ id: string; filePath: string; fileSizeBytes: number; status: string; createdAt: string; errorMessage?: string }>>([]);
  const [devices, setDevices] = useState<DeviceListItem[]>([]);
  const [phenixHost, setPhenixHost] = useState('127.0.0.1');
  const [phenixPort, setPhenixPort] = useState(1433);
  const [phenixEngine, setPhenixEngine] = useState('SQL Server');
  const [selectedDeviceId, setSelectedDeviceId] = useState('');
  const [diag, setDiag] = useState<{ tcpPortOpen: boolean; dnsResolved: boolean; pingReachable: boolean; findings: string[]; recommendedAction: string } | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const load = async () => {
    const [st, bk, devs] = await Promise.all([
      api.getDbAdminStatus(),
      api.listDbBackups(),
      api.listDevices(),
    ]);
    setStatus(st);
    setBackups(bk);
    const managed = devs.filter((d) => d.isAgentManaged);
    setDevices(managed);
    if (!selectedDeviceId && managed.length > 0) setSelectedDeviceId(managed[0].id);
  };

  useEffect(() => {
    void load().catch(() => {});
  }, []);

  const handleBackup = async () => {
    setBusy(true);
    setMessage(null);
    try {
      const b = await api.runDbSafeBackup();
      setMessage(`Backup ${b.status}: ${b.filePath} (${(b.fileSizeBytes / 1024).toFixed(1)} KB)`);
      await load();
    } catch (e) {
      setMessage(e instanceof Error ? e.message : 'Backup failed');
    } finally {
      setBusy(false);
    }
  };

  const handleSafeRepair = async () => {
    setBusy(true);
    setMessage(null);
    try {
      const r = await api.runDbSafeRepair();
      setMessage(r.summary);
      await load();
    } catch (e) {
      setMessage(e instanceof Error ? e.message : 'Safe repair failed');
    } finally {
      setBusy(false);
    }
  };

  const handlePhenixDiagnose = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    try {
      setDiag(await api.diagnosePhenixDb(phenixHost, phenixPort, phenixEngine));
    } finally {
      setBusy(false);
    }
  };

  const handlePhenixRepairClient = async () => {
    if (!selectedDeviceId) return;
    setBusy(true);
    try {
      const r = await api.repairPhenixClient(selectedDeviceId, phenixHost, phenixPort, phenixEngine);
      setMessage(`Dispatched safe Phenix DB connectivity repair to ${r.targetDevice} (Session ${r.sessionId}).`);
    } finally {
      setBusy(false);
    }
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      {message && (
        <div className="card" style={{ borderColor: 'var(--accent)', fontSize: 13 }}>{message}</div>
      )}

      {status && (
        <div className="kpi-grid">
          <div className="card">
            <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Database</div>
            <div style={{ fontSize: 20, fontWeight: 700, color: 'var(--accent)' }}>{status.databaseName}</div>
            <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>{status.postgresVersion}</div>
          </div>
          <div className="card">
            <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Database Size</div>
            <div style={{ fontSize: 22, fontWeight: 700 }}>{(status.sizeBytes / 1048576).toFixed(2)} MB</div>
          </div>
          <div className="card">
            <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Active Connections</div>
            <div style={{ fontSize: 22, fontWeight: 700, color: 'var(--ok)' }}>{status.activeConnections}</div>
          </div>
          <div className="card">
            <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Blocked Locks</div>
            <div style={{ fontSize: 22, fontWeight: 700, color: status.blockedLocks > 0 ? 'var(--crit)' : 'var(--ok)' }}>
              {status.blockedLocks}
            </div>
          </div>
        </div>
      )}

      <div className="card" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
        <div>
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, fontWeight: 600, fontSize: 15 }}>
            <Database size={16} color="var(--accent)" /> Safe Non-Blocking Auto-Backup & Database Repair
          </div>
          <div style={{ fontSize: 12, color: 'var(--text-muted)', marginTop: 4 }}>
            Backups use MVCC snapshots (pg_dump -Fc + pg_restore --list verification). Safe repair takes a verified backup first, then runs non-blocking VACUUM (ANALYZE) with zero table locks.
          </div>
        </div>
        <div style={{ display: 'flex', gap: 8 }}>
          <button className="btn btn-primary" onClick={handleBackup} disabled={busy}>
            <HardDriveDownload size={15} /> Run Safe Backup Now
          </button>
          <button className="btn" onClick={handleSafeRepair} disabled={busy}>
            <ShieldCheck size={15} /> Safe Non-Blocking Repair
          </button>
        </div>
      </div>

      <div className="card">
        <h3 style={{ margin: '0 0 10px', fontSize: 15 }}>Phenix ERP — Client-to-Database Connectivity Diagnostics & Safe Repair</h3>
        <form onSubmit={handlePhenixDiagnose} style={{ display: 'flex', gap: 10, flexWrap: 'wrap', alignItems: 'end', marginBottom: 12 }}>
          <div style={{ flex: '1 1 180px' }}>
            <label style={{ fontSize: 12, color: 'var(--text-muted)', display: 'block', marginBottom: 4 }}>Phenix DB Server IP / Host</label>
            <input className="input" value={phenixHost} onChange={(e) => setPhenixHost(e.target.value)} required />
          </div>
          <div style={{ flex: '0 1 150px' }}>
            <label style={{ fontSize: 12, color: 'var(--text-muted)', display: 'block', marginBottom: 4 }}>DB Engine</label>
            <select className="input" value={phenixEngine} onChange={(e) => {
              const eng = e.target.value;
              setPhenixEngine(eng);
              if (eng === 'SQL Server') setPhenixPort(1433);
              else if (eng === 'PostgreSQL') setPhenixPort(5432);
              else if (eng === 'Firebird') setPhenixPort(3050);
            }}>
              <option value="SQL Server">SQL Server (1433)</option>
              <option value="PostgreSQL">PostgreSQL (5432)</option>
              <option value="Firebird">Firebird (3050)</option>
            </select>
          </div>
          <div style={{ flex: '0 1 100px' }}>
            <label style={{ fontSize: 12, color: 'var(--text-muted)', display: 'block', marginBottom: 4 }}>TCP Port</label>
            <input className="input" type="number" value={phenixPort} onChange={(e) => setPhenixPort(Number(e.target.value))} required />
          </div>
          <button className="btn btn-primary" type="submit" disabled={busy}>
            <Stethoscope size={15} /> Diagnose Connectivity
          </button>
        </form>

        <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap', alignItems: 'center' }}>
          <select className="input" style={{ maxWidth: 280 }} value={selectedDeviceId} onChange={(e) => setSelectedDeviceId(e.target.value)}>
            {devices.length === 0 ? <option value="">No enrolled client PCs</option> : devices.map((d) => (
              <option key={d.id} value={d.id}>{d.hostname} ({d.primaryIpAddress ?? 'No IP'})</option>
            ))}
          </select>
          <button className="btn" onClick={handlePhenixRepairClient} disabled={busy || !selectedDeviceId}>
            <Wrench size={15} /> Safe Repair Client PC Connectivity
          </button>
        </div>

        {diag && (
          <div style={{ marginTop: 14, padding: 12, borderRadius: 8, background: 'var(--surface-2)', fontSize: 13 }}>
            <div style={{ fontWeight: 600, color: diag.tcpPortOpen ? 'var(--ok)' : 'var(--crit)', marginBottom: 6 }}>
              {diag.tcpPortOpen ? `TCP :${phenixPort} OPEN` : `TCP :${phenixPort} UNREACHABLE`}
            </div>
            <ul style={{ margin: '0 0 8px', paddingLeft: 18 }}>
              {diag.findings.map((f, idx) => <li key={idx}>{f}</li>)}
            </ul>
            <div style={{ color: 'var(--text-muted)' }}><strong>Recommendation:</strong> {diag.recommendedAction}</div>
          </div>
        )}
      </div>

      <div className="card table-wrap">
        <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>Verified Backup History ({backups.length})</h3>
        <table className="nexus-table">
          <thead><tr><th>Timestamp</th><th>File Path</th><th>Size</th><th>Status</th></tr></thead>
          <tbody>
            {backups.map((b) => (
              <tr key={b.id}>
                <td>{new Date(b.createdAt).toLocaleString()}</td>
                <td style={{ fontSize: 12 }}>{b.filePath}</td>
                <td>{(b.fileSizeBytes / 1024).toFixed(1)} KB</td>
                <td style={{ color: b.status === 'Verified' ? 'var(--ok)' : 'var(--crit)', fontWeight: 600 }}>{b.status}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
