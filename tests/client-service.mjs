import fs from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'

const moduleUrl = source => 'data:text/javascript;base64,' + Buffer.from(source).toString('base64')
const client = moduleUrl((await fs.readFile('frontend/src/api/client.js', 'utf8')).replaceAll('import.meta.env', '{DEV:false}'))
const source = await fs.readFile('frontend/src/clientService.js', 'utf8')
const context = await import(moduleUrl(source.replace("'./api/client'", JSON.stringify(client))))
const a = '12345678-1234-1234-1234-123456789abc', b = '23456789-1234-1234-1234-123456789abc'
const stored = new Map()
globalThis.location = { origin: 'https://app.example.test', search: '' }
globalThis.localStorage = { getItem: key => stored.get(key) ?? null, setItem: (key, value) => stored.set(key, value) }

await test('only same-origin public intake links select a service; secrets and foreign links are rejected', () => {
  for (const path of [`/services/${a}/request`, `/client/services/${a.toUpperCase()}/request/`])
    assert.equal(context.parseServiceLink(location.origin + path), a)
  for (const link of [`https://foreign.test/services/${a}/request`, `${location.origin}/client/services/${a}/requests/${b}#token=secret`,
    `${location.origin}/services/${a}/request?next=other`, `${location.origin}/services/${a}/request#token=secret`,
    `${location.origin}/services/not-a-guid/request`, `${location.origin}/services/00000000-0000-0000-0000-000000000000/request`,
    `https://user:pass@app.example.test/services/${a}/request`, '/services/' + a + '/request'])
    assert.equal(context.parseServiceLink(link), null)
})

await test('install bootstrap works with empty storage and never overrides a later explicit choice', () => {
  stored.clear()
  location.search = '?service=' + a
  assert.equal(context.initialService(), a)
  stored.set('boxlane.customerRequests.v1', 'saved requests')
  assert.equal(context.rememberService(b), true)
  assert.equal(context.initialService(), b)
  assert.equal(stored.get('boxlane.customerRequests.v1'), 'saved requests')
  assert.equal(context.initialService(a), a, 'a direct public link remains explicit')
  location.search = '?service=invalid'
  assert.equal(context.initialService(), null, 'invalid explicit hint must not silently choose another service')
  location.search = '?service=' + a + '&service=' + b
  assert.equal(context.initialService(), null)
})

await test('corrupt or unavailable storage has a usable recovery path', () => {
  location.search = ''
  stored.set(context.serviceStorageKey, 'broken')
  assert.equal(context.initialService(), null)
  const storage = globalThis.localStorage
  globalThis.localStorage = { getItem() { throw Error('denied') }, setItem() { throw Error('denied') } }
  assert.equal(context.initialService(), null)
  location.search = '?service=' + a
  assert.equal(context.initialService(), a)
  assert.equal(context.rememberService(a), false)
  globalThis.localStorage = storage
})

await test('manifest location contains only a validated public service ID; API validation uses public uncached requests', async () => {
  assert.equal(context.clientManifest(a), '/api/public/services/' + a + '/client.webmanifest')
  assert.equal(context.clientManifest('invalid#token=secret'), '/client.webmanifest')
  globalThis.fetch = async (url, options) => {
    assert.equal(url, '/api/public/services/' + a)
    assert.equal(options.credentials, 'omit')
    assert.equal(options.cache, 'no-store')
    assert.equal(options.headers.Authorization, undefined)
    return new Response(JSON.stringify({ name: 'Test', branches: [] }), { headers: { 'Content-Type': 'application/json' } })
  }
  assert.equal((await context.loadService(a)).name, 'Test')
})
