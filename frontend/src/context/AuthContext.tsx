import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from 'react'
import { apiRequest, readStoredAuth, writeStoredAuth } from '../lib/api'
import { UserRole, type AuthResponse, type AuthUser, type UserRoleValue } from '../types/api'

interface AuthContextValue {
  auth: AuthResponse | null
  user: AuthUser | null
  isAuthenticated: boolean
  isManager: boolean
  isStaff: boolean
  isAccountant: boolean
  login: (usernameOrEmail: string, password: string) => Promise<AuthUser>
  register: (input: {
    username: string
    email: string
    fullName: string
    password: string
  }) => Promise<AuthUser>
  logout: () => Promise<void>
  hasRole: (...roles: UserRoleValue[]) => boolean
}

const AuthContext = createContext<AuthContextValue | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const [auth, setAuth] = useState<AuthResponse | null>(() => readStoredAuth())

  useEffect(() => {
    const onUnauthorized = () => {
      writeStoredAuth(null)
      setAuth(null)
    }
    window.addEventListener('stockhub:unauthorized', onUnauthorized)
    return () => window.removeEventListener('stockhub:unauthorized', onUnauthorized)
  }, [])

  const login = useCallback(async (usernameOrEmail: string, password: string) => {
    const result = await apiRequest<AuthResponse>('/api/auth/login', {
      method: 'POST',
      body: { usernameOrEmail, password },
      skipAuth: true,
    })
    writeStoredAuth(result)
    setAuth(result)
    return result.user
  }, [])

  const register = useCallback(
    async (input: { username: string; email: string; fullName: string; password: string }) => {
      const result = await apiRequest<AuthResponse>('/api/auth/register', {
        method: 'POST',
        body: input,
        skipAuth: true,
      })
      writeStoredAuth(result)
      setAuth(result)
      return result.user
    },
    [],
  )

  const logout = useCallback(async () => {
    const current = readStoredAuth()
    try {
      if (current?.refreshToken) {
        await apiRequest<void>('/api/auth/logout', {
          method: 'POST',
          body: { refreshToken: current.refreshToken },
        })
      }
    } catch {
      // Ignore logout error and clear local session regardless.
    } finally {
      writeStoredAuth(null)
      setAuth(null)
    }
  }, [])

  const value = useMemo<AuthContextValue>(() => {
    const user = auth?.user ?? null
    const role = user?.role
    return {
      auth,
      user,
      isAuthenticated: Boolean(auth?.accessToken && user),
      isManager: role === UserRole.Manager,
      isStaff: role === UserRole.Staff,
      isAccountant: role === UserRole.Accountant,
      login,
      register,
      logout,
      hasRole: (...roles) => Boolean(role && roles.includes(role)),
    }
  }, [auth, login, register, logout])

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext)
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider.')
  return ctx
}
