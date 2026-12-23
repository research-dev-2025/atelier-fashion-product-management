import { create } from 'zustand';
import { persist } from 'zustand/middleware';

export type UserRole = 'Admin' | 'Staff' | 'Viewer';

export interface AuthUser {
  id: string;
  email: string;
  fullName: string;
  role: UserRole;
}

interface AuthState {
  token: string | null;
  expiresAt: string | null;
  user: AuthUser | null;
  setSession: (token: string, expiresAt: string, user: AuthUser) => void;
  logout: () => void;
}

export const useAuthStore = create<AuthState>()(
  persist(
    (set) => ({
      token: null,
      expiresAt: null,
      user: null,
      setSession: (token, expiresAt, user) => set({ token, expiresAt, user }),
      logout: () => set({ token: null, expiresAt: null, user: null }),
    }),
    {
      name: 'atelier-auth-storage',
    }
  )
);

export function usePermissions() {
  const user = useAuthStore((s) => s.user);
  const role = user?.role ?? null;
  return {
    user,
    role,
    isAuthenticated: Boolean(user),
    canWrite: role === 'Admin' || role === 'Staff',
    canAdmin: role === 'Admin',
  };
}
