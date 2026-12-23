import type { DeviceCategory, DeviceStatus } from './nexus';

export interface DiscoveryScanItem {
  id: string;
  branchId: string;
  targetCidr: string;
  status: string;
  devicesFound: number;
  startedAt: string;
  completedAt?: string;
  errorMessage?: string;
}

export interface NetworkDeviceItem {
  id: string;
  branchId: string;
  ipAddress: string;
  macAddress?: string;
  hostname?: string;
  vendor?: string;
  category: DeviceCategory;
  model?: string;
  snmpAvailable: boolean;
  snmpVersion?: string;
  status: DeviceStatus;
  responseTimeMs?: number;
  packetLossPercent: number;
  lastSeenAt: string;
}

export interface TopologyNode {
  id: string;
  label: string;
  ipAddress: string;
  macAddress?: string;
  category: DeviceCategory;
  status: DeviceStatus;
  vendor?: string;
  responseTimeMs?: number;
  snmpAvailable: boolean;
}

export interface TopologyEdge {
  id: string;
  sourceDeviceId: string;
  targetDeviceId: string;
  discoveryProtocol: string;
  details?: string;
  lastVerifiedAt: string;
}

export interface TopologyGraph {
  nodes: TopologyNode[];
  edges: TopologyEdge[];
}

export interface NetworkDiagnostics {
  totalNetworkDevices: number;
  reachableDevices: number;
  unreachableDevices: number;
  averageLatencyMs: number;
  averagePacketLossPercent: number;
  gatewayReachable: boolean;
  gatewayIp?: string;
  dnsResolutionHealthy: boolean;
  duplicateIpCount: number;
}
