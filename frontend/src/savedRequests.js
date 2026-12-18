export const storageKey = 'boxlane.customerRequests.v1'
const guid = '[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}'
const route = new RegExp('^/(?:client/)?services/(' + guid + ')/requests/(' + guid + ')/?$', 'i')
const fragment = /^#token=([A-Za-z0-9_-]{42}[AEIMQUYcgkosw048])$/

export function parseTrackingLink(value) {
  try {
    const url = new URL(value)
    const path = route.exec(url.pathname)
    const secret = fragment.exec(url.hash)
    if (url.origin !== location.origin || url.username || url.password || url.search || !path || !secret) return null
    return { companyId: path[1].toLowerCase(), requestId: path[2].toLowerCase(), token: secret[1] }
  } catch { return null }
}

export function trackingPath({ companyId, requestId, token }) {
  return '/client/services/' + companyId + '/requests/' + requestId + '#token=' + token
}

export function savedRequests() {
  const items = JSON.parse(localStorage.getItem(storageKey) || '[]')
  return items.flatMap(item => {
    if (!item) return []
    const parsed = parseTrackingLink(location.origin + trackingPath(item))
    return parsed ? [parsed] : []
  })
}

export function sameRequest(a, b) {
  return a.companyId === b.companyId && a.requestId === b.requestId
}

export function saveRequest(item) {
  const parsed = parseTrackingLink(location.origin + trackingPath(item))
  if (!parsed) return false
  try {
    const items = savedRequests()
    if (items.some(i => sameRequest(i, parsed) && i.token === parsed.token)) return true
    localStorage.setItem(storageKey, JSON.stringify([parsed, ...items.filter(i => !sameRequest(i, parsed))]))
    return true
  } catch { return false }
}

export function removeRequest(item) {
  localStorage.setItem(storageKey, JSON.stringify(savedRequests().filter(i => !sameRequest(i, item))))
}
