// Exercise the real API modules with Vite's import.meta.env values substituted.
import fs from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'

const clientSource = await fs.readFile('frontend/src/api/client.js', 'utf8')
const authSource = await fs.readFile('frontend/src/api/auth.js', 'utf8')
let revision = 0
const moduleUrl = source => 'data:text/javascript;base64,' + Buffer.from(source).toString('base64')
async function modules(env) {
  const clientUrl = moduleUrl(clientSource.replaceAll('import.meta.env', JSON.stringify(env)) + `\n// ${++revision}`)
  return {
    client: await import(clientUrl),
    auth: await import(moduleUrl(authSource.replace("'./client'", JSON.stringify(clientUrl)))),
  }
}
const user = { userId: 'user', companyId: 'company', role: 'Owner' }
const json = (body, status = 200) => new Response(JSON.stringify(body), {
  status, headers: { 'Content-Type': 'application/json' },
})
const originalFetch = globalThis.fetch
const originalWindow = globalThis.window
test.after(() => { globalThis.fetch = originalFetch; globalThis.window = originalWindow })

await test('production supports absent, empty and whitespace API URL; absolute URL remains compatible', async () => {
  for (const configured of [undefined, '', '  ', 'https://api.example.test///']) {
    const { client } = await modules({ DEV: false, VITE_API_URL: configured })
    assert.equal(client.apiConfigurationError, null)
    globalThis.fetch = async (url, options) => {
      assert.equal(url, (configured?.trim() ? 'https://api.example.test' : '') + '/api/auth/me')
      assert.equal(options.credentials, 'include')
      return json(user)
    }
    assert.deepEqual(await client.apiRequest('/api/auth/me'), user)
  }
})

await test('development keeps /__crm_api and requires a valid proxy target', async () => {
  const { client } = await modules({ DEV: true, VITE_API_URL: 'https://localhost:7178' })
  globalThis.fetch = async url => { assert.equal(url, '/__crm_api/api/auth/me'); return json(user) }
  await client.apiRequest('/api/auth/me')
  for (const env of [{ DEV: true }, ...['/api', 'ftp://host', 'https://host?q=1', 'https://user:pass@host', 'https://host/#x'].map(VITE_API_URL => ({ DEV: false, VITE_API_URL }))]) {
    const { client: invalid } = await modules(env)
    assert(invalid.apiConfigurationError)
    globalThis.fetch = () => assert.fail('invalid configuration must not send a request')
    await assert.rejects(invalid.apiRequest('/api/auth/me'))
  }
})

await test('credentials, CSRF marker, JSON and public Bearer access are preserved', async () => {
  const { client } = await modules({ DEV: false })
  for (const method of ['POST', 'PUT', 'PATCH', 'DELETE']) {
    globalThis.fetch = async (url, options) => {
      assert.equal(url, '/api/profile')
      assert.equal(options.credentials, 'include')
      assert.equal(options.headers['X-CRM-Request'], '1')
      assert.equal(options.headers['Content-Type'], 'application/json')
      return json({})
    }
    await client.apiRequest('/api/profile', { method, body: '{}' })
  }
  const form = new FormData()
  form.append('vehicleMake', 'Test')
  globalThis.fetch = async (url, options) => {
    assert.equal(url, '/api/public/services/company/requests')
    assert.equal(options.credentials, 'omit')
    assert.equal(options.headers.Authorization, 'Bearer secret')
    assert.equal(options.headers['X-CRM-Request'], undefined)
    assert.equal(options.headers['Content-Type'], undefined)
    assert.equal(options.body, form)
    return json({})
  }
  await client.apiRequest('/api/public/services/company/requests', { method: 'POST', body: form, headers: { Authorization: 'Bearer secret' } })
})

await test('login waits for uncached /me, sends credentials and never reads the token', async () => {
  const { auth } = await modules({ DEV: false })
  let release, checked = false, settled = false
  const gate = new Promise(resolve => { release = resolve })
  const calls = []
  globalThis.window = { location: { replace: () => assert.fail('login must not redirect') } }
  globalThis.fetch = async (url, options) => {
    calls.push(url)
    assert.equal(options.credentials, 'include')
    if (url.endsWith('/login')) {
      assert.equal(options.headers['X-CRM-Request'], '1')
      assert.deepEqual(JSON.parse(options.body), { email: 'staff@example.test', password: 'password' })
      return json({ expiresAt: 'later' })
    }
    assert.equal(options.cache, 'no-store')
    checked = true
    await gate
    return json(user)
  }
  const pending = auth.login('staff@example.test', 'password').then(result => { settled = true; return result })
  while (!checked) await new Promise(resolve => setImmediate(resolve))
  assert.equal(settled, false)
  assert.deepEqual(calls, ['/api/auth/login', '/api/auth/me'])
  release()
  assert.deepEqual(await pending, { expiresAt: 'later' })
})

await test('failed password check remains ApiError; no session check follows', async () => {
  const { auth, client } = await modules({ DEV: false })
  for (const status of [401, 403, 429]) {
    let count = 0
    globalThis.fetch = async () => { count++; return json({}, status) }
    await assert.rejects(auth.login('email', 'password'), error => error instanceof client.ApiError && error.status === status)
    assert.equal(count, 1)
  }
})

await test('missing or unavailable session has a distinct error without redirect', async () => {
  const { auth } = await modules({ DEV: false })
  globalThis.window = { location: { replace: () => assert.fail('session verification must not redirect') } }
  for (const failure of [401, 403, 503, 'network', 'html', 'invalid']) {
    globalThis.fetch = async url => {
      if (url.endsWith('/login')) return json({ expiresAt: 'later' })
      if (failure === 'network') throw new TypeError('Network error')
      if (failure === 'html') return new Response('<html>SPA fallback</html>')
      if (failure === 'invalid') return json({})
      return json({}, failure)
    }
    await assert.rejects(auth.login('email', 'password'), error => error instanceof auth.SessionVerificationError && error.message.includes('сессия не подтверждена'))
  }
})

await test('regular private 401 still redirects; 403 and public 401 do not', async () => {
  const { client } = await modules({ DEV: false })
  for (const [url, status, expected] of [['/api/branches', 401, ['/staff/login']], ['/api/branches', 403, []], ['/api/public/services/company', 401, []]]) {
    const redirects = []
    globalThis.window = { location: { replace: path => redirects.push(path) } }
    globalThis.fetch = async () => json({}, status)
    await assert.rejects(client.apiRequest(url), error => error.status === status)
    assert.deepEqual(redirects, expected)
  }
})
