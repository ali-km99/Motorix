import axios, { AxiosError, type AxiosInstance, type AxiosRequestConfig } from 'axios';
import { ApiRequestError, unwrap, type ApiResponse } from './envelope';

/** قاعدة الـ API: VITE_API_BASE_URL للإنتاج (Vercel)؛ فارغة في التطوير (Proxy من Vite). */
export const API_BASE_URL: string = (import.meta.env.VITE_API_BASE_URL as string | undefined) ?? '';

const ACCESS_KEY = 'motorix.accessToken';
const REFRESH_KEY = 'motorix.refreshToken';

export function getAccessToken(): string | null {
  return localStorage.getItem(ACCESS_KEY);
}

export function getRefreshToken(): string | null {
  return localStorage.getItem(REFRESH_KEY);
}

export function setTokens(access: string, refresh: string): void {
  localStorage.setItem(ACCESS_KEY, access);
  localStorage.setItem(REFRESH_KEY, refresh);
}

export function clearTokens(): void {
  localStorage.removeItem(ACCESS_KEY);
  localStorage.removeItem(REFRESH_KEY);
}

/** مفتاح Idempotency جديد لكل طلب مالي يولّد أثراً (إلزامي في العقد — docs/10 §1). */
export function newIdempotencyKey(): string {
  return crypto.randomUUID();
}

export const http: AxiosInstance = axios.create({
  baseURL: API_BASE_URL,
  timeout: 30000,
});

http.interceptors.request.use((config) => {
  const token = getAccessToken();
  if (token) {
    config.headers.Authorization = `Bearer ${token}`;
  }
  return config;
});

let refreshPromise: Promise<boolean> | null = null;

async function tryRefresh(): Promise<boolean> {
  const refreshToken = getRefreshToken();
  if (!refreshToken) {
    return false;
  }
  try {
    const response = await axios.post<ApiResponse<{ accessToken: string; refreshToken: string }>>(
      `${API_BASE_URL}/api/v1/auth/refresh`,
      { refreshToken },
    );
    const data = unwrap(response.data);
    setTokens(data.accessToken, data.refreshToken);
    return true;
  } catch {
    clearTokens();
    return false;
  }
}

http.interceptors.response.use(
  (response) => response,
  async (error: AxiosError<ApiResponse<unknown>>) => {
    const original = error.config as (AxiosRequestConfig & { _retried?: boolean }) | undefined;
    if (error.response?.status === 401 && original && !original._retried && getRefreshToken()) {
      original._retried = true;
      refreshPromise = refreshPromise ?? tryRefresh();
      const refreshed = await refreshPromise;
      refreshPromise = null;
      if (refreshed) {
        original.headers = { ...original.headers, Authorization: `Bearer ${getAccessToken()}` };
        return http.request(original);
      }
    }
    return Promise.reject(normalizeError(error));
  },
);

export function normalizeError(error: unknown): ApiRequestError {
  if (error instanceof ApiRequestError) {
    return error;
  }
  const axiosError = error as AxiosError<ApiResponse<unknown>>;
  const payload = axiosError.response?.data;
  if (payload?.error) {
    return new ApiRequestError(payload.error.message, payload.error.code, axiosError.response?.status ?? 0, payload.error.details);
  }
  if (axiosError.response) {
    return new ApiRequestError(`خطأ من الخادم (${axiosError.response.status})`, 'HTTP_ERROR', axiosError.response.status);
  }
  return new ApiRequestError('تعذر الاتصال بالخادم — تحقق من الشبكة', 'NETWORK');
}

/** طلب عام: يفك الغلاف ويطبّق الأخطاء الموحدة. */
export async function apiGet<T>(url: string, params?: Record<string, unknown>): Promise<T> {
  const response = await http.get<ApiResponse<T>>(url, { params });
  return unwrap(response.data);
}

export async function apiPost<T>(url: string, body?: unknown, idempotent = false): Promise<T> {
  const headers = idempotent ? { 'Idempotency-Key': newIdempotencyKey() } : undefined;
  const response = await http.post<ApiResponse<T>>(url, body, { headers });
  return unwrap(response.data);
}

export async function apiPut<T>(url: string, body?: unknown): Promise<T> {
  const response = await http.put<ApiResponse<T>>(url, body);
  return unwrap(response.data);
}

export async function apiPatch<T>(url: string, body?: unknown): Promise<T> {
  const response = await http.patch<ApiResponse<T>>(url, body);
  return unwrap(response.data);
}

export async function apiDelete<T>(url: string): Promise<T> {
  const response = await http.delete<ApiResponse<T>>(url);
  return unwrap(response.data);
}
