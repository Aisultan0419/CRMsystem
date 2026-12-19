// Select the application before the browser discovers its manifest.
// Legacy URLs remain valid, including secret fragments and list filters.
(() => {
  const path = location.pathname
  let target
  if (path === '/') target = '/staff/login'
  else if (/^\/(?:start|forgot-password|requests|branches|employees|dashboard|profile)(?:\/|$)/.test(path)) {
    target = path === '/start' ? '/staff/' : '/staff' + path
  } else if (/^\/(?:my-requests|services)(?:\/|$)/.test(path)) target = '/client' + path
  else if (path === '/staff' || path === '/client') target = path + '/'
  else if (!path.startsWith('/staff/') && !path.startsWith('/client/')) target = '/staff/login'
  if (target) {
    location.replace(target + location.search + location.hash)
    return
  }

  const staff = path.startsWith('/staff/')
  const name = staff ? 'Boxlane · Сотрудники' : 'Boxlane · Клиент'
  // ClientSite attaches its manifest after validating the public service context.
  if (staff) {
    const manifest = document.createElement('link')
    manifest.rel = 'manifest'
    manifest.href = '/staff.webmanifest'
    document.head.appendChild(manifest)
  }
  document.querySelector('meta[name="apple-mobile-web-app-title"]').content = name
  document.title = name
})()
