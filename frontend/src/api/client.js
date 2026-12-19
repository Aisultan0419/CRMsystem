// Production defaults to same-origin /api/*; development keeps the Vite proxy.
const configuredUrl = import.meta.env.VITE_API_URL?.trim() || ''
export const apiBaseUrl = import.meta.env.DEV ? '/__crm_api' : configuredUrl.replace(/\/+$/, '')

export const apiConfigurationError = import.meta.env.DEV && !configuredUrl
  ? 'Для локальной разработки задайте VITE_API_URL — полный URL backend для Vite proxy.'
  : configuredUrl && (!/^https?:\/\//i.test(configuredUrl) || !isValidUrl(configuredUrl))
    ? 'Некорректная VITE_API_URL. Укажите полный HTTP(S) URL сервера API без query-параметров и фрагмента; для same-origin production оставьте значение пустым.'
    : null

function isValidUrl(value) {
  try {
    const url = new URL(value)
    return !url.search && !url.hash && !url.username && !url.password
  } catch {
    return false
  }
}

export class ApiError extends Error {
  constructor(status, detail) {
    super(`API request failed: ${status}`)
    this.status = status
    this.detail = detail
  }
}

export async function apiRequest(path, { redirectOnUnauthorized = true, ...options } = {}) {
  if (apiConfigurationError) throw new Error(apiConfigurationError)

  const response = await fetch(`${apiBaseUrl}${path}`, {
    ...options,
    credentials: path.startsWith('/api/public/') ? 'omit' : 'include',
    headers: {
      ...(!path.startsWith('/api/public/') && !['GET', 'HEAD', 'OPTIONS'].includes((options.method || 'GET').toUpperCase())
        ? { 'X-CRM-Request': '1' } : {}),
      ...(options.body && !(options.body instanceof FormData) ? { 'Content-Type': 'application/json' } : {}),
      ...options.headers,
    },
  })

  if (!response.ok) {
    if (redirectOnUnauthorized && response.status === 401 && !path.startsWith('/api/public/') && path !== '/api/auth/login') window.location.replace('/staff/login')
    let detail = ''
    const type = response.headers.get('content-type') || ''
    if (type.includes('json')) {
      const problem = await response.json().catch(() => null)
      if (problem?.errors) {
        const error = new ApiError(response.status, Object.values(problem.errors).flat().join(' '))
        error.fields = problem.errors
        throw error
      }
      detail = typeof problem === 'string' ? problem : problem?.detail
    } else if (type.includes('text/plain') && response.status < 500) {
      detail = await response.text()
    }
    throw new ApiError(response.status, detail)
  }

  if (response.status === 204) return null
  return response.json()
}
