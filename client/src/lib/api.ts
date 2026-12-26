const TOKEN_KEY = "insuresure.token";

export const tokenStore = {
  get(): string | null {
    try { return sessionStorage.getItem(TOKEN_KEY); } catch { return null; }
  },
  set(token: string | null) {
    try {
      if (token) sessionStorage.setItem(TOKEN_KEY, token);
      else sessionStorage.removeItem(TOKEN_KEY);
    } catch { /* storage blocked */ }
  },
};

/** Error carrying the API's RFC 7807 problem details: `title` plus an optional list of `errors`. */
export class ApiError extends Error {
  status: number;
  errors: string[];
  constructor(status: number, message: string, errors: string[] = []) {
    super(message);
    this.status = status;
    this.errors = errors;
  }
}

let onUnauthorized: () => void = () => {};
export const setUnauthorizedHandler = (fn: () => void) => { onUnauthorized = fn; };

async function request(path: string, init: RequestInit = {}): Promise<Response> {
  const headers = new Headers(init.headers);
  const token = tokenStore.get();
  if (token) headers.set("Authorization", `Bearer ${token}`);
  if (init.body && !(init.body instanceof FormData)) headers.set("Content-Type", "application/json");
  const res = await fetch(`/api${path}`, { ...init, headers });
  if (!res.ok) {
    const body = await res.json().catch(() => null);
    if (res.status === 401 && token) onUnauthorized();
    // ASP.NET model validation returns { errors: { Field: [msg] } }; our handler returns { title, errors: [msg] }.
    let errors: string[] = [];
    if (Array.isArray(body?.errors)) errors = body.errors;
    else if (body?.errors && typeof body.errors === "object") errors = Object.values(body.errors as Record<string, string[]>).flat();
    const message = (Array.isArray(body?.errors) ? body?.title : errors[0]) ?? body?.title ?? defaultMessage(res.status);
    throw new ApiError(res.status, message, errors);
  }
  return res;
}

function defaultMessage(status: number) {
  if (status === 403) return "You don't have access to this.";
  if (status === 404) return "We couldn't find that.";
  if (status >= 500) return "Something went wrong on our side. Please try again.";
  return "Something went wrong. Please try again.";
}

export const api = {
  async get<T>(path: string): Promise<T> {
    return (await request(path)).json();
  },
  async send<T>(method: "POST" | "PUT" | "DELETE", path: string, body?: unknown): Promise<T> {
    const res = await request(path, { method, body: body instanceof FormData ? body : body === undefined ? undefined : JSON.stringify(body) });
    return res.status === 204 ? (undefined as T) : res.json();
  },
  /** Fetches a protected file with the token and opens or downloads it. */
  async openFile(path: string, download?: string) {
    const blob = await (await request(path)).blob();
    const url = URL.createObjectURL(blob);
    if (download) {
      const a = document.createElement("a");
      a.href = url;
      a.download = download;
      a.click();
    } else {
      window.open(url, "_blank", "noopener");
    }
    setTimeout(() => URL.revokeObjectURL(url), 60_000);
  },
};
