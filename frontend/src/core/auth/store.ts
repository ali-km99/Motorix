import { defineStore } from 'pinia';
import { apiGet, apiPost, clearTokens, getRefreshToken, setTokens } from '../api/client';
import type { MeResponse, TokenResponse } from '../api/types';

interface AuthState {
  me: MeResponse | null;
  loading: boolean;
}

export const useAuthStore = defineStore('auth', {
  state: (): AuthState => ({ me: null, loading: false }),

  getters: {
    isAuthenticated: (state) => state.me !== null,
    permissions: (state) => state.me?.permissions ?? [],
    isOwner: (state) => state.me?.role === 'Owner',
    functionalCurrency: (state) => state.me?.functionalCurrencyCode ?? 'LYD',
    can: (state) => (code: string) => {
      const user = state.me;
      if (!user) {
        return false;
      }
      // المالك يتجاوز المصفوفة كلها (كما في الباك — HasPermission).
      return user.role === 'Owner' || (user.permissions ?? []).includes(code);
    },
  },

  actions: {
    async login(tenantSlug: string, username: string, password: string): Promise<void> {
      this.loading = true;
      try {
        const tokens = await apiPost<TokenResponse>('/api/v1/auth/login', { tenantSlug, username, password });
        setTokens(tokens.accessToken, tokens.refreshToken);
        this.me = await apiGet<MeResponse>('/api/v1/auth/me');
      } finally {
        this.loading = false;
      }
    },

    /** استعادة الجلسة عند إعادة التحميل إن وُجد refresh token. */
    async restore(): Promise<boolean> {
      if (!getRefreshToken()) {
        return false;
      }
      try {
        this.me = await apiGet<MeResponse>('/api/v1/auth/me');
        return true;
      } catch {
        clearTokens();
        this.me = null;
        return false;
      }
    },

    async logout(): Promise<void> {
      try {
        await apiPost('/api/v1/auth/logout');
      } catch {
        // حتى لو فشل الخادم نُنهي الجلسة محلياً.
      }
      clearTokens();
      this.me = null;
    },
  },
});
