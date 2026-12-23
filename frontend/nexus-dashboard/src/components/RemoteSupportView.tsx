import { useEffect, useRef, useState } from 'react';
import { HubConnection, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { Play, Power, Square, Terminal } from 'lucide-react';
import { api, getApiBase, getStoredAccessToken } from '../api/client';
import type { DeviceListItem } from '../types/nexus';

interface SessionSummary {
  id: string;
  deviceId: string;
  hostname: string;
  technicianUsername: string;
  status: string;
  reason?: string;
  startedAt: string;
  endedAt?: string;
}

export function RemoteSupportView() {
  const [devices, setDevices] = useState<DeviceListItem[]>([]);
  const [selectedDeviceId, setSelectedDeviceId] = useState('');
  const [reason, setReason] = useState('Remote troubleshooting');
  const [activeSession, setActiveSession] = useState<{ id: string; deviceId: string; hostname: string } | null>(null);
  const [sessions, setSessions] = useState<SessionSummary[]>([]);
  const [command, setCommand] = useState('Get-ComputerInfo | Select-Object CsName, OsName, OsVersion');
  const [terminalLog, setTerminalLog] = useState<string[]>([]);
  const [processes, setProcesses] = useState<Array<{ pid: number; name: string; workingSetBytes: number }>>([]);
  const [services, setServices] = useState<Array<{ serviceName: string; displayName: string; status: string }>>([]);
  const [tab, setTab] = useState<'terminal' | 'processes' | 'services' | 'history'>('terminal');
  const hubRef = useRef<HubConnection | null>(null);

  const loadData = async () => {
    const [devs, sess] = await Promise.all([api.listDevices(), api.listRemoteSessions()]);
    const managed = devs.filter((d) => d.isAgentManaged);
    setDevices(managed);
    if (!selectedDeviceId && managed.length > 0) setSelectedDeviceId(managed[0].id);
    setSessions(sess);
  };

  useEffect(() => {
    void loadData().catch(() => {});
    return () => {
      void hubRef.current?.stop();
    };
  }, []);

  const handleStartSession = async () => {
    if (!selectedDeviceId) return;
    const s = await api.startRemoteSession(selectedDeviceId, reason);
    setActiveSession({ id: s.id, deviceId: s.deviceId, hostname: s.hostname });
    setTerminalLog([`[Session ${s.id}] Connected to ${s.hostname}`]);

    const conn = new HubConnectionBuilder()
      .withUrl(`${getApiBase()}/hubs/remote`, { accessTokenFactory: () => getStoredAccessToken() ?? '' })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    conn.on('CommandResult', (res: { stdout: string; stderr: string; exitCode: number }) => {
      setTerminalLog((prev) => [
        ...prev,
        res.stdout || '',
        res.stderr ? `[STDERR] ${res.stderr}` : '',
        `[ExitCode: ${res.exitCode}]`,
      ].filter(Boolean));
    });

    conn.on('ProcessList', setProcesses);
    conn.on('ServiceList', setServices);

    await conn.start();
    await conn.invoke('JoinSession', s.id);
    hubRef.current = conn;
    await loadData();
  };

  const handleEndSession = async () => {
    if (!activeSession) return;
    await api.endRemoteSession(activeSession.id);
    await hubRef.current?.stop();
    hubRef.current = null;
    setActiveSession(null);
    await loadData();
  };

  const runPowerShell = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!activeSession || !hubRef.current) return;
    setTerminalLog((prev) => [...prev, `PS> ${command}`]);
    await hubRef.current.invoke('SendCommand', activeSession.id, activeSession.deviceId, command);
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <div className="card" style={{ display: 'flex', gap: 12, flexWrap: 'wrap', alignItems: 'end' }}>
        <div style={{ flex: '1 1 220px' }}>
          <label style={{ fontSize: 12, color: 'var(--text-muted)', display: 'block', marginBottom: 4 }}>Managed Endpoint</label>
          <select className="input" value={selectedDeviceId} onChange={(e) => setSelectedDeviceId(e.target.value)} disabled={!!activeSession}>
            {devices.map((d) => (
              <option key={d.id} value={d.id}>{d.hostname} ({d.primaryIpAddress ?? 'No IP'})</option>
            ))}
          </select>
        </div>
        <div style={{ flex: '1 1 220px' }}>
          <label style={{ fontSize: 12, color: 'var(--text-muted)', display: 'block', marginBottom: 4 }}>Audit Reason</label>
          <input className="input" value={reason} onChange={(e) => setReason(e.target.value)} disabled={!!activeSession} />
        </div>
        {!activeSession ? (
          <button className="btn btn-primary" onClick={handleStartSession} disabled={!selectedDeviceId}>
            <Play size={15} /> Start Audited Session
          </button>
        ) : (
          <div style={{ display: 'flex', gap: 8 }}>
            <button className="btn" onClick={() => hubRef.current?.invoke('SendPowerAction', activeSession.id, activeSession.deviceId, 'restart')}>
              <Power size={15} /> Restart PC
            </button>
            <button className="btn" style={{ color: 'var(--crit)' }} onClick={handleEndSession}>
              <Square size={15} /> End Session
            </button>
          </div>
        )}
      </div>

      <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
        {(['terminal', 'processes', 'services', 'history'] as const).map((t) => (
          <button key={t} className={`btn ${tab === t ? 'btn-primary' : ''}`} onClick={() => {
            setTab(t);
            if (activeSession && hubRef.current) {
              if (t === 'processes') void hubRef.current.invoke('RequestProcesses', activeSession.id, activeSession.deviceId);
              if (t === 'services') void hubRef.current.invoke('RequestServices', activeSession.id, activeSession.deviceId);
            }
          }}>
            {t.charAt(0).toUpperCase() + t.slice(1)}
          </button>
        ))}
      </div>

      {tab === 'terminal' && (
        <div className="card">
          <form onSubmit={runPowerShell} style={{ display: 'flex', gap: 8, marginBottom: 12 }}>
            <input className="input" value={command} onChange={(e) => setCommand(e.target.value)} disabled={!activeSession} />
            <button className="btn btn-primary" type="submit" disabled={!activeSession}><Terminal size={15} /> Run</button>
          </form>
          <pre style={{ background: '#020617', color: '#e2e8f0', padding: 14, borderRadius: 8, minHeight: 220, maxHeight: 380, overflow: 'auto', fontSize: 12, margin: 0 }}>
            {terminalLog.length > 0 ? terminalLog.join('\n') : 'Start an audited session to run remote PowerShell commands.'}
          </pre>
        </div>
      )}

      {tab === 'processes' && (
        <div className="card table-wrap">
          <table className="nexus-table">
            <thead><tr><th>PID</th><th>Process</th><th>Memory (MB)</th><th>Action</th></tr></thead>
            <tbody>
              {processes.map((p) => (
                <tr key={p.pid}>
                  <td>{p.pid}</td><td>{p.name}</td><td>{(p.workingSetBytes / 1048576).toFixed(1)} MB</td>
                  <td>
                    <button className="btn" onClick={() => activeSession && hubRef.current?.invoke('StopProcess', activeSession.id, activeSession.deviceId, p.pid, p.name)}>
                      Stop
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {tab === 'services' && (
        <div className="card table-wrap">
          <table className="nexus-table">
            <thead><tr><th>Service</th><th>Display Name</th><th>Status</th><th>Actions</th></tr></thead>
            <tbody>
              {services.map((s) => (
                <tr key={s.serviceName}>
                  <td>{s.serviceName}</td><td>{s.displayName}</td><td>{s.status}</td>
                  <td style={{ display: 'flex', gap: 6 }}>
                    <button className="btn" onClick={() => activeSession && hubRef.current?.invoke('ControlService', activeSession.id, activeSession.deviceId, s.serviceName, 'start')}>Start</button>
                    <button className="btn" onClick={() => activeSession && hubRef.current?.invoke('ControlService', activeSession.id, activeSession.deviceId, s.serviceName, 'restart')}>Restart</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {tab === 'history' && (
        <div className="card table-wrap">
          <table className="nexus-table">
            <thead><tr><th>Device</th><th>Technician</th><th>Status</th><th>Reason</th><th>Started</th></tr></thead>
            <tbody>
              {sessions.map((s) => (
                <tr key={s.id}>
                  <td style={{ fontWeight: 600 }}>{s.hostname}</td><td>{s.technicianUsername}</td>
                  <td>{s.status}</td><td>{s.reason ?? '—'}</td><td>{new Date(s.startedAt).toLocaleString()}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
