// Build with an empty VITE_API_URL first. Uses real HTTP requests and an isolated Chrome profile.
import http from 'node:http'
import fs from 'node:fs'
import path from 'node:path'
import { spawn } from 'node:child_process'
import assert from 'node:assert/strict'

const user = { userId: '12345678-1234-1234-1234-123456789abc', companyId: '23456789-1234-1234-1234-123456789abc', role: 'Owner' }
let mode = 'success', loginCalls = 0, sessionChecks = 0, releaseSession
const requests = []
const server = http.createServer(async (req, res) => {
  const url = new URL(req.url, 'http://localhost')
  if (url.pathname.startsWith('/api/')) {
    requests.push({ path: url.pathname, cookie: req.headers.cookie, marker: req.headers['x-crm-request'] })
    res.setHeader('Content-Type', 'application/json')
    res.setHeader('Cache-Control', 'no-store')
    if (url.pathname === '/api/auth/login') {
      loginCalls++
      if (mode === 'password') { res.writeHead(401).end('{}'); return }
      if (mode === 'csrf') { res.writeHead(403).end('{}'); return }
      // Chromium accepts Secure cookies on loopback. This is not an iOS/TLS acceptance test.
      if (mode === 'success' || mode === 'slow') res.setHeader('Set-Cookie', 'test_session=valid; HttpOnly; Secure; SameSite=Lax; Path=/')
      res.end(JSON.stringify({ expiresAt: new Date(Date.now() + 3600000) }))
    } else if (url.pathname === '/api/auth/me') {
      sessionChecks++
      if (mode === 'slow') await new Promise(resolve => { releaseSession = resolve })
      const status = mode === 'unavailable' ? 503 : req.headers.cookie?.includes('test_session=valid') ? 200 : 401
      res.writeHead(status).end(JSON.stringify(user))
    } else if (url.pathname === '/api/branches') res.end('[]')
    else res.end(JSON.stringify({ items: [], totalCount: 0, page: 1, pageSize: 20 }))
    return
  }
  const name = path.join('frontend/dist', url.pathname)
  const file = fs.existsSync(name) && fs.statSync(name).isFile() ? name : 'frontend/dist/index.html'
  res.setHeader('Content-Type', ({ '.js': 'application/javascript', '.html': 'text/html', '.css': 'text/css', '.webmanifest': 'application/manifest+json' })[path.extname(file)] || 'application/octet-stream')
  fs.createReadStream(file).pipe(res)
})
await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
const origin = 'http://127.0.0.1:' + server.address().port
const chrome = spawn(process.env.CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe', [
  '--headless', '--disable-gpu', '--remote-debugging-port=0',
  '--user-data-dir=' + path.resolve('.tmp/auth-browser-' + Date.now()), 'about:blank',
], { windowsHide: true })
let ws
try {
  const wsurl = await new Promise((resolve, reject) => {
    chrome.stderr.on('data', data => { const match = String(data).match(/DevTools listening on (ws:\/\/[^\s]+)/); if (match) resolve(match[1]) })
    chrome.once('error', reject)
    chrome.once('exit', () => reject(Error('Chrome exited')))
  })
  const tabs = await (await fetch('http://' + new URL(wsurl).host + '/json/list')).json()
  ws = new WebSocket(tabs.find(tab => tab.type === 'page').webSocketDebuggerUrl)
  await new Promise(resolve => { ws.onopen = resolve })
  let id = 0
  const pending = new Map()
  ws.onmessage = event => {
    const message = JSON.parse(event.data)
    if (!message.id) return
    const call = pending.get(message.id)
    pending.delete(message.id)
    if (message.error) call.reject(Error(JSON.stringify(message.error)))
    else call.resolve(message.result)
  }
  const send = (method, params = {}) => new Promise((resolve, reject) => {
    pending.set(++id, { resolve, reject })
    ws.send(JSON.stringify({ id, method, params }))
  })
  const ev = async expression => {
    const result = await send('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true })
    if (result.exceptionDetails) throw Error(JSON.stringify(result.exceptionDetails))
    return result.result?.value
  }
  async function wait(expression) {
    for (let n = 0; n < 160; n++) {
      if (await ev(expression)) return
      await new Promise(resolve => setTimeout(resolve, 50))
    }
    throw Error('UI condition failed: ' + expression + ' ' + await ev('location.href + " " + document.body.innerText.slice(0, 500)'))
  }
  await send('Page.enable')
  await send('Network.enable')
  for (const scenario of ['success', 'missing', 'unavailable', 'password', 'csrf', 'slow']) {
    mode = scenario
    loginCalls = 0
    sessionChecks = 0
    releaseSession = undefined
    requests.length = 0
    await send('Network.clearBrowserCookies')
    await send('Page.navigate', { url: origin + '/staff/login' })
    await wait("location.pathname === '/staff/login' && document.readyState === 'complete' && !!document.querySelector('#email')")
    for (const [id, value] of [['email', 'staff@example.test'], ['password', 'password']]) {
      await ev(`(() => { const input = document.getElementById(${JSON.stringify(id)}); Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(input, ${JSON.stringify(value)}); input.dispatchEvent(new Event('input', { bubbles: true })); })()`)
    }
    await ev("document.querySelector('form').requestSubmit()")
    if (scenario === 'slow') {
      await wait("document.querySelector('.login-submit').disabled")
      for (let n = 0; n < 160 && !releaseSession; n++) await new Promise(resolve => setTimeout(resolve, 25))
      assert(releaseSession, 'session verification request arrived')
      assert.equal(await ev('location.pathname'), '/staff/login')
      await ev("document.querySelector('form').requestSubmit()")
      assert.equal(loginCalls, 1, 'duplicate submission blocked while verifying session')
      mode = 'success'
      releaseSession()
    }
    if (scenario === 'success' || scenario === 'slow') {
      await wait("location.pathname === '/staff/requests' && document.readyState === 'complete'")
      assert(sessionChecks >= 1)
      const me = requests.find(request => request.path === '/api/auth/me')
      assert(me.cookie?.includes('test_session=valid'), 'browser sent HttpOnly cookie to /me')
      assert.equal(await ev("document.cookie.includes('test_session')"), false, 'HttpOnly cookie is unavailable to JavaScript')
      const cookie = (await send('Network.getCookies', { urls: [origin] })).cookies.find(cookie => cookie.name === 'test_session')
      assert(cookie.httpOnly && cookie.secure && cookie.sameSite === 'Lax')
    } else {
      const expected = scenario === 'password' ? 'Неверный email или пароль' : scenario === 'csrf' ? 'Запрос входа заблокирован' : 'сессия не подтверждена'
      await wait(`document.querySelector('#login-error')?.textContent.includes(${JSON.stringify(expected)}) && !document.querySelector('.login-submit').disabled`)
      assert.equal(await ev('location.pathname'), '/staff/login')
      assert.equal(sessionChecks, ['password', 'csrf'].includes(scenario) ? 0 : 1)
    }
    assert.equal(loginCalls, 1)
    assert.equal(requests[0].path, '/api/auth/login')
    assert.equal(requests[0].marker, '1')
  }
  console.log('PASS relative API requests; HttpOnly/Secure/Lax cookie round trip; verified login; missing session; unavailable API; password/CSRF errors; pending session and duplicate submit')
} finally {
  releaseSession?.()
  ws?.close()
  chrome.kill()
  server.closeAllConnections()
  server.close()
}
