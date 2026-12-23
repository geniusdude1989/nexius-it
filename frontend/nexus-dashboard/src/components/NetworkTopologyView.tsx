import { useEffect, useState } from 'react';
import { api } from '../api/client';
import type { TopologyGraph, TopologyNode } from '../types/network';

const CATEGORY_TIER: Record<number, number> = {
  6: 0, // Firewall
  4: 0, // Router
  5: 1, // Switch
  7: 2, // AccessPoint
  3: 2, // Server
  10: 2, // NAS
  1: 3, // Desktop
  2: 3, // Laptop
  8: 3, // Printer
  9: 3, // Camera
  0: 3,
  99: 3,
};

export function NetworkTopologyView() {
  const [graph, setGraph] = useState<TopologyGraph | null>(null);
  const [selected, setSelected] = useState<TopologyNode | null>(null);

  useEffect(() => {
    api.getTopology().then(setGraph).catch(() => {});
  }, []);

  if (!graph) {
    return <div className="card">Loading network topology...</div>;
  }

  if (graph.nodes.length === 0) {
    return (
      <div className="card">
        <h3 style={{ margin: '0 0 8px', fontSize: 15 }}>Network Topology</h3>
        <p style={{ margin: 0, fontSize: 13, color: 'var(--text-muted)' }}>
          No discovered network nodes yet. Run a Network Discovery scan to populate nodes and LLDP/Switch MAC-table connections.
        </p>
      </div>
    );
  }

  const tiers: TopologyNode[][] = [[], [], [], []];
  graph.nodes.forEach((n) => {
    const tier = CATEGORY_TIER[n.category] ?? 3;
    tiers[tier].push(n);
  });

  const positions = new Map<string, { x: number; y: number }>();
  const width = 960;
  tiers.forEach((nodesInTier, tierIdx) => {
    const y = 70 + tierIdx * 120;
    const count = nodesInTier.length;
    nodesInTier.forEach((n, idx) => {
      const x = ((idx + 1) * width) / (count + 1);
      positions.set(n.id, { x, y });
    });
  });

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <div className="card">
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 10 }}>
          <h3 style={{ margin: 0, fontSize: 15 }}>Evidence-Based Network Topology</h3>
          <span style={{ fontSize: 12, color: 'var(--text-muted)' }}>
            {graph.nodes.length} nodes · {graph.edges.length} verified LLDP/MAC-table links
          </span>
        </div>

        <div style={{ overflowX: 'auto' }}>
          <svg viewBox="0 0 960 520" style={{ width: '100%', minWidth: 640, height: 460, background: 'var(--surface-2)', borderRadius: 8 }}>
            {graph.edges.map((e) => {
              const src = positions.get(e.sourceDeviceId);
              const dst = positions.get(e.targetDeviceId);
              if (!src || !dst) return null;
              return (
                <g key={e.id}>
                  <line x1={src.x} y1={src.y} x2={dst.x} y2={dst.y} stroke="var(--accent)" strokeWidth={1.8} strokeOpacity={0.7} />
                </g>
              );
            })}

            {graph.nodes.map((n) => {
              const pos = positions.get(n.id);
              if (!pos) return null;
              const color = n.status === 4 ? 'var(--offline)' : n.status === 2 ? 'var(--warn)' : 'var(--ok)';
              return (
                <g key={n.id} style={{ cursor: 'pointer' }} onClick={() => setSelected(n)}>
                  <circle cx={pos.x} cy={pos.y} r={18} fill="var(--surface)" stroke={color} strokeWidth={3} />
                  <text x={pos.x} y={pos.y + 32} textAnchor="middle" fill="var(--text)" fontSize={11} fontWeight={600}>
                    {n.label}
                  </text>
                  <text x={pos.x} y={pos.y + 45} textAnchor="middle" fill="var(--text-muted)" fontSize={10}>
                    {n.ipAddress}
                  </text>
                </g>
              );
            })}
          </svg>
        </div>
      </div>

      {selected && (
        <div className="card">
          <h4 style={{ margin: '0 0 8px' }}>{selected.label}</h4>
          <div style={{ fontSize: 13, display: 'grid', gap: 4 }}>
            <div><strong>IP:</strong> {selected.ipAddress}</div>
            <div><strong>MAC:</strong> {selected.macAddress ?? '—'}</div>
            <div><strong>Vendor:</strong> {selected.vendor ?? '—'}</div>
            <div><strong>SNMP:</strong> {selected.snmpAvailable ? 'Available' : 'Unavailable'}</div>
            <div><strong>Latency:</strong> {selected.responseTimeMs !== undefined ? `${selected.responseTimeMs} ms` : '—'}</div>
          </div>
        </div>
      )}
    </div>
  );
}
