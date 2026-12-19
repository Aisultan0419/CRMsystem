import { apiBaseUrl, apiRequest } from './api/client'

export const serviceStorageKey = 'boxlane.clientService.v1'
const guid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

export const validServiceId = value => typeof value === 'string' && guid.test(value) && !/^0{8}-0{4}-0{4}-0{4}-0{12}$/.test(value)

export function parseServiceLink(value) {
  try {
    const url = new URL(value)
    const match = url.pathname.match(/^\/(?:client\/)?services\/([^/]+)\/request\/?$/i)
    if (url.origin !== location.origin || url.username || url.password || url.search || url.hash || !match || !validServiceId(match[1])) return null
    return match[1].toLowerCase()
  } catch { return null }
}

export function savedServiceId() {
  const value = localStorage.getItem(serviceStorageKey)
  return validServiceId(value) ? value.toLowerCase() : null
}

export function rememberService(id) {
  if (!validServiceId(id)) return false
  try { localStorage.setItem(serviceStorageKey, id.toLowerCase()); return true }
  catch { return false }
}

export const loadService = (id, signal) => apiRequest('/api/public/services/' + encodeURIComponent(id), { cache: 'no-store', signal })

export function clientManifest(id) {
  return validServiceId(id) ? apiBaseUrl + '/api/public/services/' + id.toLowerCase() + '/client.webmanifest' : '/client.webmanifest'
}

export function initialService(explicitId) {
  if (explicitId !== undefined) return validServiceId(explicitId) ? explicitId.toLowerCase() : null
  // An installed start_url carries a bootstrap hint, not permission to override a later choice.
  const hints = new URLSearchParams(location.search).getAll('service')
  if (hints.length && (hints.length !== 1 || !validServiceId(hints[0]))) return null
  try {
    const saved = savedServiceId()
    if (saved) return saved
  } catch { /* A manifest hint still works when Safari/PWA storage is empty or unavailable. */ }
  return hints.length ? hints[0].toLowerCase() : null
}
