import { ref, watch } from "vue";
import { api } from "../api";
import type { Tv, DiscoveredTv, Pairing } from "../types";
import { remember, token } from "./session";

export const televisions = ref<Tv[]>([]);
export const profilesLoaded = ref(false);
export const currentVolume = ref<Record<string, number | null>>({});
export const volumeRevision = ref<Record<string, number>>({});
export const deviceFeedback = ref<
  Record<string, { text: string; pending: boolean; failed: boolean }>
>({});
export async function loadTelevisions(signal?: AbortSignal) {
  televisions.value = await api<Tv[]>("/tvs", { signal });
  profilesLoaded.value = true;
  return televisions.value;
}
export function clearTelevisions() {
  televisions.value = [];
  profilesLoaded.value = false;
  currentVolume.value = {};
  volumeRevision.value = {};
  deviceFeedback.value = {};
}
function restorePairing(): {
  device: DiscoveredTv | null;
  session: Pairing | null;
} {
  try {
    const value = JSON.parse(
      sessionStorage.getItem("tvremote-pairing") || "null",
    );
    if (
      typeof value?.device?.name !== "string" ||
      typeof value?.device?.address !== "string"
    )
      return { device: null, session: null };
    const session =
      typeof value.session?.id === "string" &&
      Date.parse(value.session.expires) > Date.now()
        ? value.session
        : null;
    return { device: value.device, session };
  } catch {
    return { device: null, session: null };
  }
}
const restored = restorePairing();
export const pairingDevice = ref<DiscoveredTv | null>(restored.device);
export const pairingSession = ref<Pairing | null>(restored.session);
// Resume an unexpired pairing after a reload; never store the TV code or certificate.
watch(
  [pairingDevice, pairingSession],
  () => {
    remember(
      "tvremote-pairing",
      pairingDevice.value
        ? JSON.stringify({
            device: pairingDevice.value,
            session: pairingSession.value,
          })
        : "",
    );
  },
  { flush: "sync", deep: true },
);
export function clearPairing() {
  pairingSession.value = null;
  pairingDevice.value = null;
}
export async function cancelPendingPairing() {
  const id = pairingSession.value?.id;
  pairingSession.value = null;
  if (id && token.value)
    await api<void>(`/pairings/${id}`, {
      method: "DELETE",
      timeoutMs: 5000,
    }).catch(() => {});
}
export async function choosePairingDevice(device: DiscoveredTv) {
  await cancelPendingPairing();
  pairingDevice.value = device;
}
