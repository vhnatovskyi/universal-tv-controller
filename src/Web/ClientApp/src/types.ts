export interface Tv {
  id: string;
  name: string;
  address: string;
  macAddress: string | null;
}
export interface DiscoveredTv {
  name: string;
  address: string;
}
export interface Pairing {
  id: string;
  expires: string;
}
export interface Command {
  action: string;
  text?: string;
  package?: string;
  volume?: number;
}
export interface CommandResult {
  status?: string;
  volume?: number;
}
