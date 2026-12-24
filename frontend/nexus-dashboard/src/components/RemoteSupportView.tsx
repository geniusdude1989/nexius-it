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
  const [screenFrame, setScreenFrame] = useState<{ image: string; width: number; height: number } | null>(null);
  const [streaming, setStreaming] = useState(false);
  const [keyText, setKeyText] = useState('');
  const [tab, setTab] = useState<'screen' | 'terminal' | 'processes' | 'services' | 'history'>('screen');
  const hubRef = useRef<HubConnection | null>(null);
  const streamingRef = useRef(false);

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
    conn.on('ScreenFrame', (frame: { image: string; width: number; height: number }) => {
      setScreenFrame(frame);
      if (streamingRef.current) {
        setTimeout(() => {
          if (streamingRef.current) {
            void conn.invoke('RequestScreenFrame', s.id, s.deviceId).catch(() => {});
          }
        }, 250);
      }
    });

    await conn.start();
    await conn.invoke('JoinSession', s.id);
    hubRef.current = conn;
    await loadData();
  };

  const handleEndSession = async () => {
    if (!activeSession) return;
    streamingRef.current = false;
    setStreaming(false);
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
        {(['screen', 'terminal', 'processes', 'services', 'history'] as const).map((t) => (
          <button key={t} className={`btn ${tab === t ? 'btn-primary' : ''}`} onClick={() => {
            setTab(t);
            if (activeSession && hubRef.current) {
              if (t === 'screen') void hubRef.current.invoke('RequestScreenFrame', activeSession.id, activeSession.deviceId);
              if (t === 'processes') void hubRef.current.invoke('RequestProcesses', activeSession.id, activeSession.deviceId);
              if (t === 'services') void hubRef.current.invoke('RequestServices', activeSession.id, activeSession.deviceId);
            }
          }}>
            {t === 'screen' ? 'Screen Control' : t.charAt(0).toUpperCase() + t.slice(1)}
          </button>
        ))}
      </div>

      {tab === 'screen' && (
        <div className="card" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
            <button
              className="btn btn-primary"
              disabled={!activeSession}
              onClick={() => {
                if (!activeSession || !hubRef.current) return;
                const next = !streaming;
                streamingRef.current = next;
                setStreaming(next);
                if (next) void hubRef.current.invoke('RequestScreenFrame', activeSession.id, activeSession.deviceId);
              }}
            >
              {streaming ? 'Stop Live Screen' : 'Start Live Screen'}
            </button>
            <button
              className="btn"
              disabled={!activeSession}
              onClick={() => activeSession && hubRef.current?.invoke('RequestScreenFrame', activeSession.id, activeSession.deviceId)}
            >
              Capture Single Frame
            </button>
            <form
              onSubmit={async (e) => {
                e.preventDefault();
                if (!activeSession || !hubRef.current || !keyText) return;
                await hubRef.current.invoke('SendKeyText', activeSession.id, activeSession.deviceId, keyText);
                setKeyText('');
              }}
              style={{ display: 'flex', gap: 6, flex: '1 1 240px' }}
            >
              <input className="input" placeholder="Send text / keys (e.g. hello{ENTER})..." value={keyText} onChange={(e) => setKeyText(e.target.value)} disabled={!activeSession} />
              <button className="btn" type="submit" disabled={!activeSession}>Send Keys</button>
            </form>
          </div>

          {screenFrame ? (
            <div style={{ overflow: 'auto', border: '1px solid var(--border)', borderRadius: 8, background: '#000' }}>
              <img
                src={`data:image/jpeg;base64,${screenFrame.image}`}
                alt="Remote Desktop"
                style={{ width: '100%', display: 'block', cursor: 'crosshair' }}
                onClick={(e) => {
                  if (!activeSession || !hubRef.current) return;
                  const rect = e.currentTarget.getBoundingClientRect();
                  const xNorm = (e.clientX - rect.left) / rect.width;
                  const yNorm = (e.clientY - rect.top) / rect.height;
                  void hubRef.current.invoke('SendMouseClick', activeSession.id, activeSession.deviceId, xNorm, yNorm, 'left');
                }}
                onContextMenu={(e) => {
                  e.preventDefault();
                  if (!activeSession || !hubRef.current) return;
                  const rect = e.currentTarget.getBoundingClientRect();
                  const xNorm = (e.clientX - rect.left) / rect.width;
                  const yNorm = (e.clientY - rect.top) / rect.height;
                  void hubRef.current.invoke('SendMouseClick', activeSession.id, activeSession.deviceId, xNorm, yNorm, 'right');
                }}
              />
            </div>
          ) : (
            <div style={{ padding: 32, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13, background: 'var(--surface-2)', borderRadius: 8 }}>
              Start an audited session and click <strong>Start Live Screen</strong> to view and control the remote desktop (left-click / right-click directly on screen).
            </div>
          )}
        </div>
      )}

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
