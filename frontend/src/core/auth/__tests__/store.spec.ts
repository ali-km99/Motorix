import { beforeEach, describe, expect, it, vi } from 'vitest';
import { createPinia, setActivePinia } from 'pinia';
import type { MeResponse, TokenResponse } from '../../api/types';

vi.mock('../../api/client', () => ({
  apiPost: vi.fn(),
  apiGet: vi.fn(),
  setTokens: vi.fn(),
  clearTokens: vi.fn(),
  getRefreshToken: vi.fn(),
}));

import { apiGet, apiPost, clearTokens, getRefreshToken, setTokens } from '../../api/client';
import { useAuthStore } from '../store';

const me: MeResponse = {
  userId: 1,
  username: 'owner1',
  email: 'o@x.ly',
  role: 'Owner',
  tenantId: 5,
  tenantName: 'معرض الفارس',
  functionalCurrencyCode: 'LYD',
  permissions: ['CarsView'],
};

describe('auth store — الجلسة والصلاحيات', () => {
  beforeEach(() => {
    setActivePinia(createPinia());
    vi.clearAllMocks();
    vi.mocked(getRefreshToken).mockReturnValue('refresh-token');
  });

  it('login يخزّن التوكنات ويحمّل /me', async () => {
    const tokens: TokenResponse = { accessToken: 'a', refreshToken: 'r', refreshTokenExpiry: '2027-01-01' };
    vi.mocked(apiPost).mockResolvedValue(tokens);
    vi.mocked(apiGet).mockResolvedValue(me);

    const auth = useAuthStore();
    await auth.login('shop-a', 'owner1', 'secret');

    expect(setTokens).toHaveBeenCalledWith('a', 'r');
    expect(auth.isAuthenticated).toBe(true);
    expect(auth.me?.tenantName).toBe('معرض الفارس');
    expect(auth.can('AnythingElse')).toBe(true); // المالك يتجاوز المصفوفة كلها
  });

  it('can() تتحقق من صلاحيات Staff فقط', async () => {
    vi.mocked(apiGet).mockResolvedValue({ ...me, role: 'Staff', permissions: ['CarsView'] });
    const auth = useAuthStore();
    await auth.restore();

    expect(auth.can('CarsView')).toBe(true);
    expect(auth.can('TreasuryManage')).toBe(false);
  });

  it('logout يمسح الجلسة حتى لو فشل الخادم', async () => {
    vi.mocked(apiPost).mockRejectedValue(new Error('network'));
    const auth = useAuthStore();
    await auth.logout();

    expect(clearTokens).toHaveBeenCalled();
    expect(auth.isAuthenticated).toBe(false);
    expect(auth.can('CarsView')).toBe(false);
  });
});
