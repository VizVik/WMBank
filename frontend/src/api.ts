export type Session = {
  email: string
  role: 'Customer' | 'BankingOfficer' | 'SupportAgent'
}

export class ApiError extends Error {
  constructor(publicStatus: number, message: string) {
    super(message)
    this.status = publicStatus
  }
  readonly status: number
}

export function api<T>(path: string): Promise<T>
export function api(path: '/applications', method: 'POST', data: { productId: number }): Promise<{ id: string }>
export function api(path: string, method: 'POST' | 'PUT', data?: unknown): Promise<void>
export async function api(path: string, method = 'GET', data?: unknown): Promise<unknown> {
  const headers = new Headers()
  if (method !== 'GET') {
    // Request a token bound to the current cookie, even after a login or logout.
    const { token } = await api<{ token: string }>('/auth/csrf')
    headers.set('X-CSRF-TOKEN', token)
    if (!(data instanceof FormData)) headers.set('Content-Type', 'application/json')
  }
  const response = await fetch('/api' + path, {
    method, headers, credentials: 'same-origin', cache: 'no-store',
    body: data instanceof FormData ? data : JSON.stringify(data),
  })
  if (!response.ok) {
    const problem = await response.json().catch(() => null)
    const messages = Object.values(problem?.errors ?? {}).flat()
    let message = messages.join(' ') || problem?.title || 'Service unavailable. Please try again.'
    if (response.status === 429) message = 'Too many attempts. Wait a minute and try again.'
    if (response.status === 401 && path !== '/auth/login' && path !== '/auth/me') {
      window.location.replace('/login')
    }
    throw new ApiError(response.status, message)
  }
  if (method === 'GET' || (response.status === 201 && response.headers.get('content-type')?.includes('json'))) return response.json()
}

export function explain(error: unknown) {
  return error instanceof ApiError ? error.message : 'Unable to reach WMBank. Please try again.'
}
