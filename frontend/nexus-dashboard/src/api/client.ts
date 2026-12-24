import type {
  AlertItem,
  BranchItem,
  DashboardOverview,
  DeviceDetail,
  DeviceListItem,
  LoginResponse,
  MetricPoint,
  UserSummary,
} from '../types/nexus';
import type {
  DiscoveryScanItem,
  NetworkDeviceItem,
  NetworkDiagnostics,
  TopologyGraph,
} from '../types/network';

const API_BASE = (import.meta.env.VITE_API_URL as string | undefined) ?? 'https://localhost:5001';

const ACCESS_KEY = 'nexus.accessToken';
const REFRESH_KEY = 'nexus.refreshToken';

export function getStoredAccessToken(): string | null {
  return localStorage.getItem(ACCESS_KEY);
}

export function storeTokens(accessToken: string, refreshToken: string): void {
  localStorage.setItem(ACCESS_KEY, accessToken);
  localStorage.setItem(REFRESH_KEY, refreshToken);
}

export function clearTokens(): void {
  localStorage.removeItem(ACCESS_KEY);
  localStorage.removeItem(REFRESH_KEY);
  window.dispatchEvent(new Event('nexus:unauthorized'));
}

export function getApiBase(): string {
  return API_BASE;
}

async function request<T>(path: string, init: RequestInit = {}, retryOn401 = true): Promise<T> {
  const token = getStoredAccessToken();
  const headers = new Headers(init.headers);
  if (!headers.has('Content-Type') && init.body) {
    headers.set('Content-Type', 'application/json');
  }
  if (token) {
    headers.set('Authorization', `Bearer ${token}`);
  }

  const res = await fetch(`${API_BASE}${path}`, { ...init, headers });

  if (res.status === 401 && retryOn401) {
    const refresh = localStorage.getItem(REFRESH_KEY);
    if (refresh) {
      const refreshRes = await fetch(`${API_BASE}/api/v1/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken: refresh }),
      });
      if (refreshRes.ok) {
        const data = (await refreshRes.json()) as LoginResponse;
        if (data.accessToken && data.refreshToken) {
          storeTokens(data.accessToken, data.refreshToken);
          return request<T>(path, init, false);
        }
      }
      clearTokens();
    }
  }

  if (!res.ok) {
    const text = await res.text();
    throw new Error(text || `HTTP ${res.status}`);
  }

  if (res.status === 204) {
    return undefined as T;
  }

  return (await res.json()) as T;
}

export const api = {
  login: (username: string, password: string) =>
    request<LoginResponse>('/api/v1/auth/login', {
      method: 'POST',
      body: JSON.stringify({ username, password }),
    }, false),

  verifyMfa: (mfaChallengeToken: string, code: string) =>
    request<LoginResponse>('/api/v1/auth/mfa/verify', {
      method: 'POST',
      body: JSON.stringify({ mfaChallengeToken, code }),
    }, false),

  me: () => request<UserSummary>('/api/v1/auth/me'),

  logout: async () => {
    const refreshToken = localStorage.getItem(REFRESH_KEY);
    if (refreshToken) {
      await request<void>('/api/v1/auth/logout', {
        method: 'POST',
        body: JSON.stringify({ refreshToken }),
      }).catch(() => {});
    }
    clearTokens();
  },

  getOverview: () => request<DashboardOverview>('/api/v1/dashboard/overview'),

  listDevices: (params?: { search?: string; category?: number; status?: number }) => {
    const qs = new URLSearchParams();
    if (params?.search) qs.set('search', params.search);
    if (params?.category !== undefined) qs.set('category', String(params.category));
    if (params?.status !== undefined) qs.set('status', String(params.status));
    const q = qs.toString();
    return request<DeviceListItem[]>(`/api/v1/devices${q ? `?${q}` : ''}`);
  },

  getDevice: (id: string) => request<DeviceDetail>(`/api/v1/devices/${id}`),

  getDeviceMetrics: (id: string, hours = 24) =>
    request<MetricPoint[]>(`/api/v1/devices/${id}/metrics?hours=${hours}`),

  listAlerts: (status?: number) =>
    request<AlertItem[]>(`/api/v1/alerts${status !== undefined ? `?status=${status}` : ''}`),

  acknowledgeAlert: (id: string) =>
    request<void>(`/api/v1/alerts/${id}/acknowledge`, { method: 'POST' }),

  resolveAlert: (id: string) =>
    request<void>(`/api/v1/alerts/${id}/resolve`, { method: 'POST' }),

  listBranches: () => request<BranchItem[]>('/api/v1/branches'),

  createEnrollmentToken: (branchId: string, description: string, maxUses = 5) =>
    request<{ id: string; rawToken: string; expiresAt: string }>('/api/v1/agent/enroll-tokens', {
      method: 'POST',
      body: JSON.stringify({ branchId, description, maxUses, expiresInHours: 24 }),
    }),

  listDiscoveryScans: () => request<DiscoveryScanItem[]>('/api/v1/discovery/scans'),

  startDiscoveryScan: (branchId: string, targetCidr: string, snmpCommunity?: string) =>
    request<DiscoveryScanItem>('/api/v1/discovery/scans', {
      method: 'POST',
      body: JSON.stringify({ branchId, targetCidr, snmpCommunity: snmpCommunity || 'public' }),
    }),

  listNetworkDevices: () => request<NetworkDeviceItem[]>('/api/v1/network-devices'),

  getTopology: () => request<TopologyGraph>('/api/v1/topology'),

  getNetworkDiagnostics: () => request<NetworkDiagnostics>('/api/v1/network-monitoring/diagnostics'),

  listRemoteSessions: () =>
    request<Array<{
      id: string;
      deviceId: string;
      hostname: string;
      technicianUsername: string;
      status: string;
      reason?: string;
      startedAt: string;
      endedAt?: string;
    }>>('/api/v1/remote-sessions'),

  startRemoteSession: (deviceId: string, reason: string) =>
    request<{ id: string; deviceId: string; hostname: string; status: string; startedAt: string }>('/api/v1/remote-sessions', {
      method: 'POST',
      body: JSON.stringify({ deviceId, reason }),
    }),

  endRemoteSession: (sessionId: string) =>
    request<void>(`/api/v1/remote-sessions/${sessionId}/end`, { method: 'POST' }),

  listRemoteSessionEvents: (sessionId: string) =>
    request<Array<{
      id: string;
      eventType: string;
      commandOrTarget?: string;
      outputSummary?: string;
      exitCode?: number;
      occurredAt: string;
    }>>(`/api/v1/remote-sessions/${sessionId}/events`),

  getBandwidthSummary: () => request<{
    totalDownloadedToday: number;
    totalUploadedToday: number;
    totalDownloadedMonth: number;
    totalUploadedMonth: number;
    topConsumers: Array<{
      deviceId?: string;
      hostname: string;
      sourceIp: string;
      bytesDownloaded: number;
      bytesUploaded: number;
      totalBytes: number;
      monthlyLimitBytes?: number;
      quotaUsedPercent?: number;
      isExempt: boolean;
    }>;
  }>('/api/v1/bandwidth/summary'),

  listFirewallGateways: () =>
    request<Array<{ id: string; branchId: string; name: string; platform: string; managementUrl: string; isActive: boolean }>>('/api/v1/firewall/gateways'),

  registerFirewallGateway: (payload: {
    branchId: string;
    name: string;
    platform: string;
    managementUrl: string;
    apiKey: string;
    apiSecret: string;
    verifyTlsCertificate: boolean;
  }) =>
    request<{ id: string; name: string }>('/api/v1/firewall/gateways', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),

  listFirewallPolicies: () =>
    request<Array<{
      id: string;
      name: string;
      scope: string;
      ruleType: string;
      action: string;
      priority: number;
      isAppliedToGateway: boolean;
    }>>('/api/v1/firewall/policies'),

  createFirewallPolicy: (payload: {
    firewallDeviceId: string;
    name: string;
    description: string;
    scope: string;
    ruleType: string;
    targetJson: string;
    action: string;
    priority: number;
  }) =>
    request<{ id: string }>('/api/v1/firewall/policies', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),

  applyFirewallPolicy: (id: string) =>
    request<{ message: string }>(`/api/v1/firewall/policies/${id}/apply`, { method: 'POST' }),

  rollbackFirewallPolicy: (id: string) =>
    request<{ restoredVersion: number }>(`/api/v1/firewall/policies/${id}/rollback`, { method: 'POST' }),

  listBlockedDomains: () =>
    request<Array<{ id: string; domainOrPattern: string; category: string; isWhitelist: boolean }>>('/api/v1/firewall/blocked-domains'),

  addBlockedDomain: (payload: {
    firewallDeviceId: string;
    domainOrPattern: string;
    category: string;
    isWhitelist: boolean;
  }) =>
    request<{ id: string }>('/api/v1/firewall/blocked-domains', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),

  upsertBandwidthQuota: (payload: {
    deviceId: string;
    dailyLimitBytes?: number;
    monthlyLimitBytes?: number;
    speedLimitKbps?: number;
    exceededAction: string;
    isExempt: boolean;
  }) =>
    request<void>('/api/v1/bandwidth/quotas', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),

  listIncidents: () =>
    request<Array<{ id: string; hostname?: string; title: string; severity: number; status: string; createdAt: string }>>('/api/v1/incidents'),

  createIncident: (title: string, severity: number) =>
    request<{ id: string }>('/api/v1/incidents', { method: 'POST', body: JSON.stringify({ title, severity }) }),

  resolveIncident: (id: string, resolutionNotes: string) =>
    request<void>(`/api/v1/incidents/${id}/resolve`, { method: 'POST', body: JSON.stringify({ resolutionNotes }) }),

  listMaintenance: () =>
    request<Array<{ id: string; hostname: string; maintenanceType: string; title: string; status: string; scheduledFor: string; isOverdue: boolean }>>('/api/v1/maintenance'),

  completeMaintenance: (id: string) =>
    request<void>(`/api/v1/maintenance/${id}/complete`, { method: 'POST' }),

  listUsers: () => request<UserSummary[]>('/api/v1/users'),

  listAuditLogs: () =>
    request<Array<{ id: string; action: string; entityType: string; ipAddress?: string; occurredAt: string }>>('/api/v1/system/audit-logs'),

  getDbAdminStatus: () =>
    request<{
      databaseName: string;
      postgresVersion: string;
      sizeBytes: number;
      activeConnections: number;
      blockedLocks: number;
      lastBackupAt?: string;
      lastBackupStatus?: string;
    }>('/api/v1/db-admin/status'),

  listDbBackups: () =>
    request<Array<{ id: string; filePath: string; fileSizeBytes: number; status: string; createdAt: string; errorMessage?: string }>>('/api/v1/system/backups'),

  runDbSafeBackup: () =>
    request<{ id: string; filePath: string; fileSizeBytes: number; status: string }>('/api/v1/db-admin/backup', { method: 'POST' }),

  runDbSafeRepair: () =>
    request<{ summary: string }>('/api/v1/db-admin/safe-repair', { method: 'POST' }),

  diagnosePhenixDb: (targetHost: string, port: number, engine: string) =>
    request<{ tcpPortOpen: boolean; dnsResolved: boolean; pingReachable: boolean; findings: string[]; recommendedAction: string }>(
      '/api/v1/db-admin/phenix-diagnose',
      { method: 'POST', body: JSON.stringify({ targetHost, port, engine }) }
    ),

  repairPhenixClient: (deviceId: string, dbServerHost: string, port: number, engine: string) =>
    request<{ sessionId: string; dispatched: boolean; targetDevice: string }>(
      '/api/v1/db-admin/phenix-repair-client',
      { method: 'POST', body: JSON.stringify({ deviceId, dbServerHost, port, engine }) }
    ),

  getLatestAgentVersion: () =>
    request<{ version: string; downloadUrl: string; sha256: string }>('/api/v1/agent/latest-version'),

  configureAgentUpdate: (version: string, downloadUrl: string, sha256: string) =>
    request<void>('/api/v1/agent/configure-update', {
      method: 'POST',
      body: JSON.stringify({ version, downloadUrl, sha256 }),
    }),

  triggerRemoteUpdate: (deviceId: string) =>
    request<{ triggered: boolean; hostname: string; version: string }>(`/api/v1/devices/${deviceId}/remote-update`, {
      method: 'POST',
    }),
};
