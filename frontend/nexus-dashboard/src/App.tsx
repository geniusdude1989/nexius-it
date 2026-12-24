import { useEffect, useState } from 'react';
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { Menu } from 'lucide-react';
import { api, getApiBase, getStoredAccessToken } from './api/client';
import { AlertsView } from './components/AlertsView';
import { BandwidthView } from './components/BandwidthView';
import { DatabaseAdminView } from './components/DatabaseAdminView';
import { DeviceDetailView } from './components/DeviceDetailView';
import { DevicesView } from './components/DevicesView';
import { FirewallView } from './components/FirewallView';
import { IncidentsView } from './components/IncidentsView';
import { LoginView } from './components/LoginView';
import { MaintenanceView } from './components/MaintenanceView';
import { NetworkDiscoveryView } from './components/NetworkDiscoveryView';
import { NetworkMonitoringView } from './components/NetworkMonitoringView';
import { NetworkTopologyView } from './components/NetworkTopologyView';
import { OverviewView } from './components/OverviewView';
import { RemoteSupportView } from './components/RemoteSupportView';
import { ReportsView } from './components/ReportsView';
import { Sidebar, type NavSection } from './components/Sidebar';
import { UsersAndSettingsView } from './components/UsersAndSettingsView';
import type { DashboardOverview, UserSummary } from './types/nexus';

export function App() {
  const [user, setUser] = useState<UserSummary | null>(null);
  const [authChecked, setAuthChecked] = useState(false);
  const [section, setSection] = useState<NavSection>('overview');
  const [selectedDeviceId, setSelectedDeviceId] = useState<string | null>(null);
  const [overview, setOverview] = useState<DashboardOverview | null>(null);
  const [theme, setTheme] = useState<'dark' | 'light'>('dark');
  const [mobileOpen, setMobileOpen] = useState(false);
  const [liveConnected, setLiveConnected] = useState(false);

  useEffect(() => {
    document.documentElement.setAttribute('data-theme', theme);
  }, [theme]);

  useEffect(() => {
    const onUnauth = () => setUser(null);
    window.addEventListener('nexus:unauthorized', onUnauth);
    return () => window.removeEventListener('nexus:unauthorized', onUnauth);
  }, []);

  useEffect(() => {
    const token = getStoredAccessToken();
    if (!token) {
      setAuthChecked(true);
      return;
    }
    api.me()
      .then(setUser)
      .catch(() => setUser(null))
      .finally(() => setAuthChecked(true));
  }, []);

  useEffect(() => {
    if (!user) return;
    const loadOverview = () => {
      api.getOverview().then(setOverview).catch(() => {});
    };
    loadOverview();

    const connection = new HubConnectionBuilder()
      .withUrl(`${getApiBase()}/hubs/telemetry`, {
        accessTokenFactory: () => getStoredAccessToken() ?? '',
      })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    connection.on('DeviceHeartbeat', loadOverview);
    connection.on('MetricReceived', loadOverview);
    connection.on('AlertTriggered', loadOverview);

    connection.start()
      .then(() => setLiveConnected(true))
      .catch(() => setLiveConnected(false));

    return () => {
      void connection.stop();
    };
  }, [user]);

  if (!authChecked) {
    return <div style={{ padding: 24 }}>Initializing NEXUS...</div>;
  }

  if (!user) {
    return <LoginView onAuthenticated={setUser} />;
  }

  const openDevice = (id: string) => {
    setSelectedDeviceId(id);
  };

  const renderContent = () => {
    if (selectedDeviceId) {
      return <DeviceDetailView deviceId={selectedDeviceId} onBack={() => setSelectedDeviceId(null)} />;
    }

    switch (section) {
      case 'overview':
        return <OverviewView overview={overview} onSelectDevice={openDevice} />;
      case 'assets':
        return <DevicesView title="All IT Assets" onSelectDevice={openDevice} />;
      case 'computers':
        return <DevicesView title="Desktops & Laptops" categoryFilter={[1, 2]} onSelectDevice={openDevice} />;
      case 'servers':
        return <DevicesView title="Servers" categoryFilter={[3]} onSelectDevice={openDevice} />;
      case 'discovery':
        return <NetworkDiscoveryView />;
      case 'topology':
        return <NetworkTopologyView />;
      case 'netmon':
        return <NetworkMonitoringView />;
      case 'remote':
        return <RemoteSupportView />;
      case 'firewall':
        return <FirewallView />;
      case 'bandwidth':
        return <BandwidthView />;
      case 'alerts':
        return <AlertsView onSelectDevice={openDevice} />;
      case 'incidents':
        return <IncidentsView />;
      case 'maintenance':
        return <MaintenanceView />;
      case 'reports':
        return <ReportsView />;
      case 'dbadmin':
        return <DatabaseAdminView />;
      case 'users':
        return <UsersAndSettingsView mode="users" />;
      case 'settings':
        return <UsersAndSettingsView mode="settings" />;
      default:
        return <OverviewView overview={overview} onSelectDevice={openDevice} />;
    }
  };

  return (
    <div className="nexus-shell">
      <Sidebar
        active={section}
        onSelect={(s) => {
          setSelectedDeviceId(null);
          setSection(s);
        }}
        theme={theme}
        onToggleTheme={() => setTheme((t) => (t === 'dark' ? 'light' : 'dark'))}
        onLogout={async () => {
          await api.logout();
          setUser(null);
        }}
        mobileOpen={mobileOpen}
        onCloseMobile={() => setMobileOpen(false)}
      />

      <div className="nexus-main">
        <header className="nexus-topbar">
          <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
            <button className="btn" onClick={() => setMobileOpen((o) => !o)} aria-label="Toggle menu">
              <Menu size={16} />
            </button>
            <span style={{ fontWeight: 600, fontSize: 14, textTransform: 'capitalize' }}>
              {selectedDeviceId ? 'Device Inspector' : section}
            </span>
          </div>

          <div style={{ display: 'flex', alignItems: 'center', gap: 12, fontSize: 12 }}>
            <span style={{ color: liveConnected ? 'var(--ok)' : 'var(--text-muted)' }}>
              ● {liveConnected ? 'Live SignalR' : 'Polling/Standby'}
            </span>
            <span style={{ color: 'var(--text-muted)' }}>{user.fullName} ({user.roles[0] ?? 'User'})</span>
          </div>
        </header>

        <main className="nexus-content">{renderContent()}</main>
      </div>
    </div>
  );
}

export default App;
