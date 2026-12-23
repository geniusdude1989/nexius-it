import {
  Activity, AlertTriangle, Bell, Database, FileBarChart, HardDrive, Laptop,
  LayoutDashboard, Monitor, Network, Radar, Server, Settings,
  Shield, Terminal, Users, Wrench, Moon, Sun, LogOut,
} from 'lucide-react';

export type NavSection =
  | 'overview' | 'assets' | 'computers' | 'servers'
  | 'discovery' | 'topology' | 'netmon' | 'remote'
  | 'firewall' | 'bandwidth' | 'alerts' | 'incidents'
  | 'maintenance' | 'reports' | 'dbadmin' | 'users' | 'settings';

interface NavEntry {
  id: NavSection;
  label: string;
  icon: React.ReactNode;
  phase?: number;
}

const NAV_ITEMS: NavEntry[] = [
  { id: 'overview', label: 'Overview', icon: <LayoutDashboard size={16} /> },
  { id: 'assets', label: 'Assets', icon: <HardDrive size={16} /> },
  { id: 'computers', label: 'Computers', icon: <Laptop size={16} /> },
  { id: 'servers', label: 'Servers', icon: <Server size={16} /> },
  { id: 'discovery', label: 'Network Discovery', icon: <Radar size={16} />, phase: 2 },
  { id: 'topology', label: 'Network Topology', icon: <Network size={16} />, phase: 2 },
  { id: 'netmon', label: 'Network Monitoring', icon: <Activity size={16} />, phase: 2 },
  { id: 'remote', label: 'Remote Support', icon: <Terminal size={16} />, phase: 3 },
  { id: 'firewall', label: 'Firewall', icon: <Shield size={16} />, phase: 5 },
  { id: 'bandwidth', label: 'Bandwidth Management', icon: <Monitor size={16} />, phase: 4 },
  { id: 'alerts', label: 'Alerts', icon: <Bell size={16} /> },
  { id: 'incidents', label: 'Incidents', icon: <AlertTriangle size={16} />, phase: 6 },
  { id: 'maintenance', label: 'Maintenance', icon: <Wrench size={16} />, phase: 6 },
  { id: 'reports', label: 'Reports', icon: <FileBarChart size={16} />, phase: 6 },
  { id: 'dbadmin', label: 'Database Admin & Phenix', icon: <Database size={16} /> },
  { id: 'users', label: 'Users & Permissions', icon: <Users size={16} />, phase: 1 },
  { id: 'settings', label: 'System Settings', icon: <Settings size={16} />, phase: 1 },
];

interface Props {
  active: NavSection;
  onSelect: (section: NavSection) => void;
  theme: 'dark' | 'light';
  onToggleTheme: () => void;
  onLogout: () => void;
  mobileOpen: boolean;
  onCloseMobile: () => void;
}

export function Sidebar({ active, onSelect, theme, onToggleTheme, onLogout, mobileOpen, onCloseMobile }: Props) {
  return (
    <aside className={`nexus-sidebar ${mobileOpen ? 'open' : ''}`}>
      <div style={{ display: 'flex', alignItems: 'center', gap: 10, padding: '6px 8px 16px', borderBottom: '1px solid var(--border)', marginBottom: 10 }}>
        <Shield size={22} color="var(--accent)" />
        <div>
          <div style={{ fontWeight: 700, fontSize: 15, letterSpacing: '0.02em' }}>NEXUS</div>
          <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>IT Infrastructure</div>
        </div>
      </div>

      <nav style={{ flex: 1, overflowY: 'auto', display: 'flex', flexDirection: 'column', gap: 2 }}>
        {NAV_ITEMS.map((item) => (
          <button
            key={item.id}
            className={`nav-item ${active === item.id ? 'active' : ''}`}
            onClick={() => {
              onSelect(item.id);
              onCloseMobile();
            }}
          >
            <span style={{ display: 'flex', alignItems: 'center', gap: 9 }}>
              {item.icon}
              {item.label}
            </span>
            {item.phase && item.phase > 1 && (
              <span style={{ fontSize: 10, opacity: 0.65 }}>P{item.phase}</span>
            )}
          </button>
        ))}
      </nav>

      <div style={{ borderTop: '1px solid var(--border)', paddingTop: 10, display: 'flex', gap: 8 }}>
        <button className="btn" style={{ flex: 1, justifyContent: 'center' }} onClick={onToggleTheme}>
          {theme === 'dark' ? <Sun size={15} /> : <Moon size={15} />}
          {theme === 'dark' ? 'Light' : 'Dark'}
        </button>
        <button className="btn" onClick={onLogout} title="Sign Out">
          <LogOut size={15} />
        </button>
      </div>
    </aside>
  );
}
