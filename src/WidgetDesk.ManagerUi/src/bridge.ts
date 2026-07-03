declare global {
  interface Window {
    chrome?: {
      webview?: {
        postMessage: (message: unknown) => void;
        addEventListener: (type: "message", listener: (event: MessageEvent) => void) => void;
        removeEventListener: (type: "message", listener: (event: MessageEvent) => void) => void;
      };
    };
  }
}

type BridgeResponse<T> = {
  id: string;
  ok: boolean;
  result?: T;
  error?: { code: string; message: string };
};

let nextId = 1;
const pending = new Map<string, { resolve: (value: unknown) => void; reject: (reason: Error) => void }>();

window.chrome?.webview?.addEventListener("message", (event) => {
  const response = event.data as BridgeResponse<unknown>;
  const request = pending.get(response.id);
  if (!request) return;
  pending.delete(response.id);

  if (response.ok) {
    request.resolve(response.result);
    return;
  }

  request.reject(new Error(response.error?.message ?? "ManagerBridge request failed"));
});

export function invokeManager<T>(method: string, params: Record<string, unknown> = {}): Promise<T> {
  const webview = window.chrome?.webview;
  if (!webview) {
    return Promise.reject(new Error("ManagerBridge is only available inside WidgetDesk."));
  }

  const id = `manager-${nextId++}`;
  webview.postMessage({ id, method, params });
  return new Promise<T>((resolve, reject) => {
    pending.set(id, {
      resolve: (value) => resolve(value as T),
      reject
    });
  });
}
