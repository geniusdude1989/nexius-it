import { useEffect, useState } from 'react';
import { Plus, RotateCcw, Shield, UploadCloud } from 'lucide-react';
import { api } from '../api/client';
import type { BranchItem } from '../types/nexus';

export function FirewallView() {
  const [branches, setBranches] = useState<BranchItem[]>([]);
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

  // Gateway form
  const [gwName, setGwName] = useState('OPNsense-HQ-Gateway');
  const [gwUrl, setGwUrl] = useState('https://192.168.1.1');
  const [gwKey, setGwKey] = useState('');
  const [gwSecret, setGwSecret] = useState('');
  const [gwVerifyTls, setGwVerifyTls] = useState(false);

  // Policy form
  const [polName, setPolName] = useState('');
  const [polType, setPolType] = useState('STREAMING_LIMIT');
  const [polAction, setPolAction] = useState('Block');

  // Domain form
  const [domPattern, setDomPattern] = useState('');
  const [domCategory, setDomCategory] = useState('VideoStreaming');
  const [domWhitelist, setDomWhitelist] = useState(false);

  const load = async () => {
    const [b, g, p, d] = await Promise.all([
      api.listBranches(),
      api.listFirewallGateways(),
      api.listFirewallPolicies(),
      api.listBlockedDomains(),
    ]);
    setBranches(b);
    setGateways(g);
    setPolicies(p);
    setDomains(d);
  };

  useEffect(() => {
    void load().catch(() => {});
  }, []);

  const handleRegisterGateway = async (e: React.FormEvent) => {
    e.preventDefault();
    if (branches.length === 0) return;
    setMsg(null);
    try {
      await api.registerFirewallGateway({
        branchId: branches[0].id,
        name: gwName,
        platform: 'OPNsense',
        managementUrl: gwUrl,
        apiKey: gwKey,
        apiSecret: gwSecret,
        verifyTlsCertificate: gwVerifyTls,
      });
      setGwKey('');
      setGwSecret('');
      setMsg('OPNsense gateway registered (API credentials encrypted with DataProtection).');
      await load();
    } catch (err) {
      setMsg(err instanceof Error ? err.message : 'Failed to register gateway');
    }
  };

  const handleCreatePolicy = async (e: React.FormEvent) => {
    e.preventDefault();
    if (gateways.length === 0 || !polName.trim()) return;
    await api.createFirewallPolicy({
      firewallDeviceId: gateways[0].id,
      name: polName,
      description: `${polType} policy`,
      scope: 'Branch',
      ruleType: polType,
      targetJson: JSON.stringify({ category: polType }),
      action: polAction,
      priority: 100,
    });
    setPolName('');
    setMsg('Policy created (click Apply to push to OPNsense with savepoint & auto-rollback).');
    await load();
  };

  const handleAddDomain = async (e: React.FormEvent) => {
    e.preventDefault();
    if (gateways.length === 0 || !domPattern.trim()) return;
    await api.addBlockedDomain({
      firewallDeviceId: gateways[0].id,
      domainOrPattern: domPattern,
      category: domCategory,
      isWhitelist: domWhitelist,
    });
    setDomPattern('');
    await load();
  };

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

      <form className="card" onSubmit={handleRegisterGateway} style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
        <h3 style={{ margin: 0, fontSize: 15 }}>Register OPNsense Gateway</h3>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(180px, 1fr))', gap: 10 }}>
          <input className="input" placeholder="Gateway Name" value={gwName} onChange={(e) => setGwName(e.target.value)} required />
          <input className="input" placeholder="https://192.168.1.1" value={gwUrl} onChange={(e) => setGwUrl(e.target.value)} required />
          <input className="input" placeholder="OPNsense API Key" value={gwKey} onChange={(e) => setGwKey(e.target.value)} required />
          <input className="input" type="password" placeholder="OPNsense API Secret" value={gwSecret} onChange={(e) => setGwSecret(e.target.value)} required />
        </div>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10 }}>
          <label style={{ fontSize: 12, display: 'flex', alignItems: 'center', gap: 6 }}>
            <input type="checkbox" checked={gwVerifyTls} onChange={(e) => setGwVerifyTls(e.target.checked)} />
            Verify Gateway TLS Certificate (uncheck for self-signed OPNsense WebGUI cert)
          </label>
          <button className="btn btn-primary" type="submit" disabled={branches.length === 0}>
            <Plus size={15} /> Register Gateway
          </button>
        </div>
      </form>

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
        <form onSubmit={handleCreatePolicy} style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginBottom: 12 }}>
          <input className="input" style={{ flex: '1 1 200px' }} placeholder="Policy Name (e.g. Block-YouTube-WorkHours)" value={polName} onChange={(e) => setPolName(e.target.value)} required />
          <select className="input" style={{ flex: '0 1 180px' }} value={polType} onChange={(e) => setPolType(e.target.value)}>
            <option value="FIREWALL_RULE">Firewall Rule</option>
            <option value="DNS_CATEGORY">DNS Category Filter</option>
            <option value="STREAMING_LIMIT">Video Streaming Limit</option>
            <option value="DOWNLOAD_LIMIT">Download Restriction</option>
            <option value="THROTTLE">Bandwidth Throttle</option>
          </select>
          <select className="input" style={{ flex: '0 1 120px' }} value={polAction} onChange={(e) => setPolAction(e.target.value)}>
            <option value="Block">Block</option>
            <option value="Throttle">Throttle</option>
            <option value="Allow">Allow</option>
          </select>
          <button className="btn btn-primary" type="submit" disabled={gateways.length === 0}>Add Policy</button>
        </form>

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
        <form onSubmit={handleAddDomain} style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginBottom: 12 }}>
          <input className="input" style={{ flex: '1 1 200px' }} placeholder="Domain (e.g. youtube.com)" value={domPattern} onChange={(e) => setDomPattern(e.target.value)} required />
          <select className="input" style={{ flex: '0 1 180px' }} value={domCategory} onChange={(e) => setDomCategory(e.target.value)}>
            <option value="VideoStreaming">Video Streaming</option>
            <option value="SocialMedia">Social Media</option>
            <option value="Entertainment">Entertainment</option>
            <option value="Gaming">Gaming</option>
            <option value="FileSharing">File Sharing</option>
            <option value="CloudStorage">Cloud Storage</option>
            <option value="SoftwareDownloads">Software Downloads</option>
            <option value="Adult">Adult Content</option>
            <option value="Malicious">Malicious</option>
          </select>
          <label style={{ fontSize: 12, display: 'flex', alignItems: 'center', gap: 4 }}>
            <input type="checkbox" checked={domWhitelist} onChange={(e) => setDomWhitelist(e.target.checked)} /> Whitelist
          </label>
          <button className="btn btn-primary" type="submit" disabled={gateways.length === 0}>Add Domain</button>
        </form>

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
