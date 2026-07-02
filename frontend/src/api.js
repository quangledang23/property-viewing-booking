// Thin wrapper around the backend API. The base URL can be overridden with a
// VITE_API_BASE env var; it defaults to the API's local dev port.
const API_BASE = import.meta.env.VITE_API_BASE ?? "http://localhost:5080";

async function request(path, { method = "GET", body, token } = {}) {
  const headers = {};
  if (body) headers["Content-Type"] = "application/json";
  if (token) headers["Authorization"] = `Bearer ${token}`;

  const response = await fetch(`${API_BASE}${path}`, {
    method,
    headers,
    body: body ? JSON.stringify(body) : undefined,
  });

  const text = await response.text();
  const data = text ? JSON.parse(text) : null;

  if (!response.ok) {
    // Surface the API's { error, code } so callers can branch on status/code.
    const message = data?.error ?? `Request failed (${response.status})`;
    throw Object.assign(new Error(message), { status: response.status, code: data?.code });
  }
  return data;
}

export const api = {
  login: (email, password) =>
    request("/api/auth/login", { method: "POST", body: { email, password } }),

  properties: () => request("/api/properties"),

  search: (propertyId, from, to) =>
    request(
      `/api/viewings/search?propertyId=${encodeURIComponent(propertyId)}&from=${from}&to=${to}`
    ),

  book: (propertyId, startTime, token) =>
    request("/api/viewings", {
      method: "POST",
      body: { propertyId, startTime },
      token,
    }),

  myBookings: (token) => request("/api/viewings/mine", { token }),

  cancel: (id, token) => request(`/api/viewings/${id}`, { method: "DELETE", token }),
};
