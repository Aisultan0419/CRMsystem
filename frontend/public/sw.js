// Only document navigations use this fallback. No request or response is persisted.
self.addEventListener('activate', event => event.waitUntil(self.clients.claim()))

self.addEventListener('fetch', event => {
  const request = event.request
  if (request.mode !== 'navigate' || request.method !== 'GET') return
  const url = new URL(request.url)
  if (url.origin !== self.location.origin ||
      !/^\/(?:$|(?:staff|client|start|my-requests|requests|branches|employees|dashboard|services|profile|forgot-password)(?:\/|$))/.test(url.pathname)) return

  event.respondWith(fetch(request, { cache: 'no-store' }).catch(() => new Response(
    `<!doctype html><html lang="ru"><meta charset="utf-8">
    <meta name="viewport" content="width=device-width, initial-scale=1">
    <title>Boxlane · Нет соединения</title>
    <style>
      body{margin:0;min-height:100dvh;display:grid;place-items:center;background:#f5f6f7;color:#25292f;font:1rem/1.5 "Segoe UI",system-ui,sans-serif}
      main{box-sizing:border-box;width:min(432px,100% - 32px);padding:clamp(20px,4vw,36px);background:white;border:1px solid #dfe3e7;border-radius:12px}
      strong{font-size:1.375rem;letter-spacing:-.035em}
      h1{margin:24px 0 8px;font-size:1.625rem;font-weight:600;line-height:1.25;letter-spacing:-.02em}
      p{margin:0 0 24px;color:#59636f;font-size:.875rem}
      a{display:grid;place-items:center;min-height:44px;background:#f59e0b;color:inherit;border-radius:8px;font-size:.875rem;font-weight:600;text-decoration:none}
      a:focus-visible{outline:2px solid #a55a00;outline-offset:3px}
    </style>
    <main><strong>Boxlane</strong><h1>Нет соединения с сервером</h1>
    <p>Проверьте подключение к интернету и попробуйте снова.</p><a href="">Повторить</a></main></html>`,
    { status: 503, headers: { 'Content-Type': 'text/html; charset=utf-8', 'Cache-Control': 'no-store', 'Referrer-Policy': 'no-referrer' } }
  )))
})
