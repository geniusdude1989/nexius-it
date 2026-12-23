import { useEffect, useState } from 'react';
import { Radar } from 'lucide-react';
import { api } from '../api/client';
import type { BranchItem } from '../types/nexus';
import type { DiscoveryScanItem, NetworkDeviceItem } from '../types/network';

export function NetworkDiscoveryView() {
  const [branches, setBranches] = useState<BranchItem[]>([]);
  const [cidr, setCidr] = useState('192.168.1.0/24');
  const [community, setCommunity] = useState('public');
  const [scanning, setScanning] = useState(false);
  const [scans, setScans] = useState<DiscoveryScanItem[]>([]);
  const [devices, setDevices] = useState<NetworkDeviceItem[]>([]);
  const [error, setError] = useState<string | null>(null);

  const load = async () => {
    const [s, d] = await Promise.all([api.listDiscoveryScans(), api.listNetworkDevices()]);
    setScans(s);
    setDevices(d);
  };

  useEffect(() => {
    api.listBranches().then(setBranches).catch(() => {});
    void load().catch(() => {});
  }, []);

  const handleScan = async (e: React.FormEvent) => {
    e.preventDefault();
    if (branches.length === 0) return;
    setError(null);
    setScanning(true);
    try {
      await api.startDiscoveryScan(branches[0].id, cidr, community);
      await load();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Scan failed');
    } finally {
      setScanning(false);
    }
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <form className="card" onSubmit={handleScan} style={{ display: 'flex', gap: 12, flexWrap: 'wrap', alignItems: 'end' }}>
        <div style={{ flex: '1 1 200px' }}>
          <label style={{ fontSize: 12, color: 'var(--text-muted)', display: 'block', marginBottom: 4 }}>Target CIDR (/20–/32)</label>
          <input className="input" value={cidr} onChange={(e) => setCidr(e.target.value)} required />
        </div>
        <div style={{ flex: '1 1 160px' }}>
          <label style={{ fontSize: 12, color: 'var(--text-muted)', display: 'block', marginBottom: 4 }}>SNMP v2c Community</label>
          <input className="input" value={community} onChange={(e) => setCommunity(e.target.value)} />
        </div>
        <button className="btn btn-primary" type="submit" disabled={scanning || branches.length === 0}>
          <Radar size={15} /> {scanning ? 'Scanning Subnet...' : 'Run Discovery Scan'}
        </button>
      </form>

      {error && <div className="card" style={{ color: 'var(--crit)' }}>{error}</div>}

      <div className="card">
        <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>Discovered Network Devices ({devices.length})</h3>
        {devices.length === 0 ? (
          <div style={{ fontSize: 13, color: 'var(--text-muted)' }}>No network devices discovered yet. Run an approved CIDR scan above.</div>
        ) : (
          <div className="table-wrap">
            <table className="nexus-table">
              <thead>
                <tr>
                  <th>IP Address</th>
                  <th>MAC Address</th>
                  <th>Hostname</th>
                  <th>Vendor</th>
                  <th>SNMP</th>
                  <th>Latency</th>
                  <th>Last Seen</th>
                </tr>
              </thead>
              <tbody>
                {devices.map((d) => (
                  <tr key={d.id}>
                    <td style={{ fontWeight: 600 }}>{d.ipAddress}</td>
                    <td>{d.macAddress ?? '—'}</td>
                    <td>{d.hostname ?? '—'}</td>
                    <td>{d.vendor ?? '—'}</td>
                    <td>{d.snmpAvailable ? d.snmpVersion : 'No'}</td>
                    <td>{d.responseTimeMs !== undefined ? `${d.responseTimeMs} ms` : '—'}</td>
                    <td style={{ color: 'var(--text-muted)' }}>{new Date(d.lastSeenAt).toLocaleString()}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      <div className="card">
        <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>Recent Scans</h3>
        <div className="table-wrap">
          <table className="nexus-table">
            <thead><tr><th>Target CIDR</th><th>Status</th><th>Devices Found</th><th>Started</th></tr></thead>
            <tbody>
              {scans.map((s) => (
                <tr key={s.id}>
                  <td>{s.targetCidr}</td><td>{s.status}</td><td>{s.devicesFound}</td>
                  <td>{new Date(s.startedAt).toLocaleString()}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
