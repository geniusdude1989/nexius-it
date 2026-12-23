export type DeviceStatus = 0 | 1 | 2 | 3 | 4 | 5;
export type DeviceCategory = 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 99;
export type AlertSeverity = 0 | 1 | 2;
export type AlertStatus = 0 | 1 | 2 | 3;

export interface UserSummary {
  id: string;
  username: string;
  email: string;
  fullName: string;
  mfaEnabled: boolean;
  isActive: boolean;
  lastLoginAt?: string;
  roles: string[];
}

export interface LoginResponse {
  requiresMfa: boolean;
  mfaChallengeToken?: string;
  accessToken?: string;
  refreshToken?: string;
  expiresAt?: string;
  user?: UserSummary;
}

export interface AlertItem {
  id: string;
  deviceId: string;
  hostname: string;
  ruleCode: string;
  severity: AlertSeverity;
  status: AlertStatus;
  title: string;
  message: string;
  occurrenceCount: number;
  firstTriggeredAt: string;
  lastTriggeredAt: string;
  acknowledgedAt?: string;
  resolvedAt?: string;
}

export interface DashboardOverview {
  totalAssets: number;
  onlineDevices: number;
  offlineDevices: number;
  warningDevices: number;
  criticalDevices: number;
  activeAlerts: number;
  averageCpuPercent: number;
  averageRamPercent: number;
  recentAlerts: AlertItem[];
}

export interface DeviceListItem {
  id: string;
  branchId: string;
  hostname: string;
  displayName?: string;
  assetTag?: string;
  category: DeviceCategory;
  status: DeviceStatus;
  primaryIpAddress?: string;
  primaryMacAddress?: string;
  assignedOwner?: string;
  agentVersion?: string;
  isAgentManaged: boolean;
  lastHeartbeatAt?: string;
  lastInventoryAt?: string;
}

export interface DeviceDetail extends DeviceListItem {
  purchaseDate?: string;
  warrantyExpiration?: string;
  technicianNotes?: string;
  hardware?: {
    manufacturer?: string;
    model?: string;
    serialNumber?: string;
    smbiosUuid?: string;
    cpuModel?: string;
    cpuCores: number;
    logicalProcessors: number;
    totalRamBytes: number;
    motherboard?: string;
    biosVersion?: string;
    gpuModel?: string;
  };
  operatingSystem?: {
    name: string;
    edition?: string;
    version?: string;
    buildNumber?: string;
    architecture?: string;
    uptimeSeconds: number;
    lastBootAt?: string;
  };
  disks: Array<{
    id: string;
    model: string;
    serialNumber?: string;
    interfaceType?: string;
    capacityBytes: number;
    smartHealthStatus: string;
  }>;
  volumes: Array<{
    id: string;
    driveLetter: string;
    label?: string;
    fileSystem?: string;
    totalBytes: number;
    usedBytes: number;
    freeBytes: number;
    freePercent: number;
  }>;
  networkInterfaces: Array<{
    id: string;
    name: string;
    description?: string;
    macAddress?: string;
    iPv4Address?: string;
    iPv6Address?: string;
    gateway?: string;
    dnsServers?: string;
    linkSpeedBps: number;
    operationalStatus: string;
    bytesReceived: number;
    bytesSent: number;
    interfaceErrors: number;
  }>;
  software: Array<{
    id: string;
    name: string;
    version?: string;
    publisher?: string;
    installDate?: string;
  }>;
  history: Array<{
    id: string;
    eventType: string;
    oldValue?: string;
    newValue?: string;
    description?: string;
    recordedAt: string;
  }>;
}

export interface MetricPoint {
  recordedAt: string;
  cpuUsagePercent: number;
  ramUsagePercent: number;
  ramUsedBytes: number;
  diskReadBytesPerSec: number;
  diskWriteBytesPerSec: number;
  networkRxBytesPerSec: number;
  networkTxBytesPerSec: number;
}

export interface BranchItem {
  id: string;
  organizationId: string;
  name: string;
  code: string;
  timeZone?: string;
  address?: string;
  isActive: boolean;
}
