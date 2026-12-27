import type { AuthResponse, ProblemDetails } from '../types/api'

const STORAGE_KEY = 'stockhub_auth'
const API_BASE = (import.meta.env.VITE_API_BASE_URL as string | undefined)?.replace(/\/$/, '') ?? ''

export class ApiError extends Error {
  status: number
  title: string
  detail: string
  traceId?: string
  errors?: Record<string, string[]>

  constructor(status: number, problem?: ProblemDetails, fallbackMessage?: string) {
    const firstValidationError = problem?.errors
      ? Object.values(problem.errors).flat()[0]
      : undefined
    const detail =
      firstValidationError ||
      problem?.detail ||
      fallbackMessage ||
      'Không thể thực hiện yêu cầu. Vui lòng thử lại.'

    super(detail)
    this.name = 'ApiError'
    this.status = status
    this.title = 'Thông báo'
    this.detail = detail
    this.traceId = problem?.traceId
    this.errors = problem?.errors
  }
}

export function readStoredAuth(): AuthResponse | null {
  try {
    const raw = localStorage.getItem(STORAGE_KEY)
    if (!raw) return null
    return JSON.parse(raw) as AuthResponse
  } catch {
    return null
  }
}

export function writeStoredAuth(auth: AuthResponse | null): void {
  if (!auth) {
    localStorage.removeItem(STORAGE_KEY)
  } else {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(auth))
  }
}

let refreshPromise: Promise<AuthResponse | null> | null = null

async function tryRefreshToken(): Promise<AuthResponse | null> {
  const current = readStoredAuth()
  if (!current?.refreshToken) return null

  if (!refreshPromise) {
    refreshPromise = (async () => {
      try {
        const res = await fetch(`${API_BASE}/api/auth/refresh`, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ refreshToken: current.refreshToken }),
        })
        if (!res.ok) {
          writeStoredAuth(null)
          return null
        }
        const next = (await res.json()) as AuthResponse
        writeStoredAuth(next)
        return next
      } catch {
        return null
      } finally {
        refreshPromise = null
      }
    })()
  }

  return refreshPromise
}

export function buildQueryString(params: Record<string, unknown>): string {
  const sp = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value === undefined || value === null || value === '') continue
    sp.set(key, String(value))
  }
  const qs = sp.toString()
  return qs ? `?${qs}` : ''
}

interface RequestOptions extends Omit<RequestInit, 'body'> {
  body?: unknown
  skipAuth?: boolean
  _retried?: boolean
}

export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const { body, skipAuth, _retried, headers, ...rest } = options
  const auth = skipAuth ? null : readStoredAuth()

  const finalHeaders = new Headers(headers)
  if (body !== undefined && !finalHeaders.has('Content-Type')) {
    finalHeaders.set('Content-Type', 'application/json')
  }
  if (auth?.accessToken) {
    finalHeaders.set('Authorization', `Bearer ${auth.accessToken}`)
  }

  const res = await fetch(`${API_BASE}${path}`, {
    ...rest,
    headers: finalHeaders,
    body: body !== undefined ? JSON.stringify(body) : undefined,
  })

  if (res.status === 401 && !skipAuth && !_retried && auth?.refreshToken) {
    const refreshed = await tryRefreshToken()
    if (refreshed?.accessToken) {
      return apiRequest<T>(path, { ...options, _retried: true })
    }
    window.dispatchEvent(new Event('stockhub:unauthorized'))
  }

  if (res.status === 204) {
    return undefined as T
  }

  if (!res.ok) {
    let problem: ProblemDetails | undefined
    try {
      problem = (await res.json()) as ProblemDetails
    } catch {
      problem = undefined
    }
    throw new ApiError(res.status, problem, res.statusText)
  }

  const text = await res.text()
  if (!text) return undefined as T
  return JSON.parse(text) as T
}
