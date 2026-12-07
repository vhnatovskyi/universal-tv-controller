import { ref, onScopeDispose } from "vue";

export function useTask() {
  const pending = ref(false);
  const error = ref("");
  let controller: AbortController | undefined;
  let disposed = false;
  onScopeDispose(() => {
    disposed = true;
    controller?.abort();
  });
  async function run<T>(action: (signal: AbortSignal) => Promise<T>) {
    if (pending.value) return;
    controller = new AbortController();
    pending.value = true;
    error.value = "";
    try {
      return await action(controller.signal);
    } catch (e) {
      if (!disposed)
        error.value =
          e instanceof Error ? e.message : "Не вдалося виконати дію.";
    } finally {
      if (!disposed) pending.value = false;
    }
  }
  return { pending, error, run };
}
