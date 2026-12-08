import { ref } from "vue";

function read(key: string) {
  try {
    return sessionStorage.getItem(key) || "";
  } catch {
    return "";
  }
}
export function remember(key: string, value: string) {
  try {
    value ? sessionStorage.setItem(key, value) : sessionStorage.removeItem(key);
  } catch {
    /* Private browser storage can be disabled. */
  }
}
export const token = ref(read("tvremote-token"));
export const browserSession = "browser-cookie-session";
export const selectedTv = ref(read("tvremote-selected"));
export function selectTv(id: string) {
  selectedTv.value = id;
  remember("tvremote-selected", id);
}
export function startSession(value: string) {
  token.value = value;
  remember("tvremote-token", value);
}
export function endSession() {
  token.value = "";
  remember("tvremote-token", "");
  selectTv("");
}
