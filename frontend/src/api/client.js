const configuredUrl = import.meta.env.VITE_API_URL?.trim()

export const apiConfigurationError = !configuredUrl
  ? 'Не задана VITE_API_URL. Укажите базовый URL API в настройках frontend и перезапустите приложение.'
  : !/^https?:\/\//i.test(configuredUrl) || !isValidUrl(configuredUrl)
    ? 'Некорректная VITE_API_URL. Укажите полный HTTP(S) URL сервера API без query-параметров и фрагмента.'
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
  constructor(status) {
    super(`API request failed: ${status}`)
    this.status = status
  }
}

export async function apiRequest(path, options = {}) {
  if (apiConfigurationError) throw new Error(apiConfigurationError)

  const response = await fetch(`${configuredUrl.replace(/\/+$/, '')}${path}`, {
    ...options,
    credentials: 'include',
    headers: {
      ...(options.body ? { 'Content-Type': 'application/json' } : {}),
      ...options.headers,
    },
  })

  if (!response.ok) {
    throw new ApiError(response.status)
  }

  if (response.status === 204) return null
  return response.json()
}
