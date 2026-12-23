import { useEffect, useState } from 'react';
import { RotateCcw, Shield, UploadCloud } from 'lucide-react';
import { api } from '../api/client';

export function FirewallView() {
  const [gateways, setGateways] = useState<Array<{ id: string; name: string; platform: string; managementUrl: string; isActive: boolean }>>([]);
  const [policies, setPolicies] = useState<Array<{
    id: string;
    name: string;
    scope: string;
    ruleType: string;
    action: string;
    priority: number;
    isAppliedToGateway: boolean;
  }>>([]);
  const [domains, setDomains] = useState<Array<{ id: string; domainOrPattern: string; category: string; isWhitelist: boolean }>>([]);
  const [msg, setMsg] = useState<string | null>(null);

  const load = async () => {
    const [g, p, d] = await Promise.all([
      api.listFirewallGateways(),
      api.listFirewallPolicies(),
      api.listBlockedDomains(),
    ]);
    setGateways(g);
    setPolicies(p);
    setDomains(d);
  };

  useEffect(() => {
    void load().catch(() => {});
  }, []);

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <div className="card" style={{ borderColor: 'var(--warn)' }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 8, fontWeight: 600, fontSize: 13, marginBottom: 4 }}>
          <Shield size={15} color="var(--warn)" /> OPNsense Dedicated Gateway & TLS Inspection Boundary
        </div>
        <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>
          All traffic rules, DNS category filtering, streaming/download limits, and bandwidth shaping are enforced by the dedicated OPNsense gateway.
          Without a managed TLS-inspection proxy/root CA, HTTPS URL paths, DoH/DoT, and encrypted VPN payloads are governed at the DNS/IP/SNI layer.
        </div>
      </div>

      {msg && <div className="card" style={{ borderColor: 'var(--accent)', fontSize: 13 }}>{msg}</div>}

      <div className="card">
        <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>Registered Security Gateways ({gateways.length})</h3>
        {gateways.length === 0 ? (
          <div style={{ fontSize: 13, color: 'var(--text-muted)' }}>No OPNsense gateway registered yet.</div>
        ) : (
          <div className="table-wrap">
            <table className="nexus-table">
              <thead><tr><th>Name</th><th>Platform</th><th>Management URL</th><th>Status</th></tr></thead>
              <tbody>
                {gateways.map((g) => (
                  <tr key={g.id}><td style={{ fontWeight: 600 }}>{g.name}</td><td>{g.platform}</td><td>{g.managementUrl}</td><td>{g.isActive ? 'Active' : 'Inactive'}</td></tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      <div className="card table-wrap">
        <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>Firewall & Internet Policies ({policies.length})</h3>
        <table className="nexus-table">
          <thead><tr><th>Priority</th><th>Name</th><th>Type</th><th>Scope</th><th>Action</th><th>Gateway State</th><th>Controls</th></tr></thead>
          <tbody>
            {policies.map((p) => (
              <tr key={p.id}>
                <td>{p.priority}</td>
                <td style={{ fontWeight: 600 }}>{p.name}</td>
                <td>{p.ruleType}</td>
                <td>{p.scope}</td>
                <td>{p.action}</td>
                <td>{p.isAppliedToGateway ? 'Applied' : 'Pending / Rolled Back'}</td>
                <td style={{ display: 'flex', gap: 6 }}>
                  <button className="btn btn-primary" onClick={async () => {
                    try {
                      const r = await api.applyFirewallPolicy(p.id);
                      setMsg(r.message);
                      await load();
                    } catch (e) {
                      setMsg(e instanceof Error ? e.message : 'Apply failed (auto-rolled back)');
                    }
                  }}>
                    <UploadCloud size={14} /> Apply
                  </button>
                  <button className="btn" onClick={async () => {
                    const r = await api.rollbackFirewallPolicy(p.id);
                    setMsg(`Rolled back to snapshot v${r.restoredVersion}`);
                    await load();
                  }}>
                    <RotateCcw size={14} /> Rollback
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <div className="card table-wrap">
        <h3 style={{ margin: '0 0 12px', fontSize: 15 }}>DNS / Website Category Filtering & Whitelist ({domains.length})</h3>
        <table className="nexus-table">
          <thead><tr><th>Domain / Pattern</th><th>Category</th><th>Mode</th></tr></thead>
          <tbody>
            {domains.map((d) => (
              <tr key={d.id}>
                <td style={{ fontWeight: 600 }}>{d.domainOrPattern}</td>
                <td>{d.category}</td>
                <td>{d.isWhitelist ? 'Whitelist' : 'Blocked'}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
