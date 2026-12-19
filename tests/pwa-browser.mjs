// Run after `npm run build` in frontend. Uses an isolated Chromium profile.
import http from 'node:http'
import fs from 'node:fs'
import path from 'node:path'
import { spawn } from 'node:child_process'
import assert from 'node:assert/strict'

const company = '12345678-1234-1234-1234-123456789abc'
const request = '23456789-1234-1234-1234-123456789abc'
const branch = '34567890-1234-1234-1234-123456789abc'
const otherCompany = '45678901-1234-1234-1234-123456789abc'
const secondRequest = '56789012-1234-1234-1234-123456789abc'
const token = 'A'.repeat(43)
const legacyLink = `/services/${company}/requests/${request}#token=${token}`
const trackingLink = '/client' + legacyLink
const manifests = ['staff', 'client'].map(app => JSON.parse(fs.readFileSync(`frontend/dist/${app}.webmanifest`, 'utf8')))
assert.notEqual(manifests[0].id, manifests[1].id)
for (const manifest of manifests) {
  assert(manifest.start_url.startsWith(manifest.scope))
  assert(!manifests.find(other => other !== manifest && manifest.scope.startsWith(other.scope)))
}

let offline = false
const server = http.createServer((req, res) => {
  if (offline) { req.socket.destroy(); return }
  const pathname = new URL(req.url, 'http://localhost').pathname
  const contextualManifest = pathname.match(/^\/api\/public\/services\/([^/]+)\/client.webmanifest$/)
  if (contextualManifest) {
    res.setHeader('Content-Type', 'application/manifest+json')
    res.setHeader('Cache-Control', 'no-store')
    if (![company, otherCompany].includes(contextualManifest[1])) { res.writeHead(404).end('{}'); return }
    const origin = 'http://' + req.headers.host
    res.end(JSON.stringify({ ...manifests[1], id: origin + '/client/', scope: origin + '/client/',
      start_url: origin + '/client/?service=' + contextualManifest[1],
      icons: manifests[1].icons.map(icon => ({ ...icon, src: origin + icon.src })) }))
    return
  }
  const name = path.join('frontend/dist', pathname)
  const file = fs.existsSync(name) && fs.statSync(name).isFile() ? name : 'frontend/dist/index.html'
  res.setHeader('Content-Type', ({ '.js': 'application/javascript', '.html': 'text/html', '.css': 'text/css',
    '.webmanifest': 'application/manifest+json', '.png': 'image/png' })[path.extname(file)] || 'application/octet-stream')
  fs.createReadStream(file).pipe(res)
})
await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
const origin = 'http://127.0.0.1:' + server.address().port
const chrome = spawn(process.env.CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe', [
  '--headless', '--disable-gpu', '--remote-debugging-port=0',
  '--user-data-dir=' + path.resolve('.tmp/pwa-split-' + Date.now()), 'about:blank',
], { windowsHide: true })
let ws
try {
  const wsurl = await new Promise((resolve, reject) => {
    chrome.stderr.on('data', data => {
      const match = String(data).match(/DevTools listening on (ws:\/\/[^\s]+)/)
      if (match) resolve(match[1])
    })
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
    if (message.id) {
      const call = pending.get(message.id)
      pending.delete(message.id)
      if (message.error) call.reject(Error(JSON.stringify(message.error)))
      else call.resolve(message.result)
    }
  }
  const send = (method, params = {}) => new Promise((resolve, reject) => {
    pending.set(++id, { resolve, reject })
    ws.send(JSON.stringify({ id, method, params }))
  })
  const ev = async expression => (await send('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true }))?.result?.value
  async function wait(expression) {
    for (let n = 0; n < 160; n++) {
      if (await ev(expression)) return
      await new Promise(resolve => setTimeout(resolve, 50))
    }
    throw Error('UI condition failed: ' + expression + ' ' + await ev('location.href + " " + document.body.innerText.slice(0, 500)'))
  }
  async function goto(url, condition) {
    await send('Page.navigate', { url: origin + url })
    if (condition) await wait(`document.readyState === 'complete' && (${condition})`)
    else await wait(`location.href === ${JSON.stringify(origin + url)} && document.readyState === 'complete'`)
  }
  async function manifest(app) {
    await wait(`!!document.querySelector('link[rel=manifest]')?.href`)
    const href = await ev(`document.querySelector('link[rel=manifest]').href`)
    const result = await send('Page.getAppManifest')
    assert.equal(result.url, href)
    assert.deepEqual(result.errors, [])
    const data = JSON.parse(result.data)
    if (app === 'staff' || href === origin + '/client.webmanifest') {
      assert.equal(href, origin + '/' + app + '.webmanifest')
      assert.deepEqual(data, manifests[app === 'staff' ? 0 : 1])
    } else {
      assert.equal(data.id, origin + '/client/')
      assert.equal(data.scope, origin + '/client/')
      const id = new URL(href).pathname.split('/')[4]
      assert.equal(data.start_url, origin + '/client/?service=' + id)
      assert(!data.start_url.includes('token') && !data.start_url.includes('#'))
    }
    return data
  }
  const noStaffLinks = `![...document.querySelectorAll('a')].some(a => a.pathname.startsWith('/staff/') || a.textContent.includes('для сотрудников'))`
  const noClientLinks = `![...document.querySelectorAll('a')].some(a => a.pathname.startsWith('/client/'))`
  const emptyList = `document.body.innerText.includes('Пока нет сохранённых заявок')`
  await send('Page.enable')
  await send('Network.enable')
  // Mock API only: documents, manifests, icons and the SW are real built files.
  await send('Page.addScriptToEvaluateOnNewDocument', { source: `
    Object.defineProperty(navigator, 'standalone', {get: () => sessionStorage.standalone === '1'});
    // Chromium still emits its native event under an iPhone UA; Safari does not.
    window.addEventListener('beforeinstallprompt', event => {
      if (!event.testPrompt) { event.preventDefault(); event.stopImmediatePropagation(); }
    });
    const realFetch = window.fetch.bind(window);
    window.fetch = async (input, options = {}) => {
      const url = new URL(input, location.origin);
      if (!url.pathname.startsWith('/api/')) return realFetch(input, options);
      const p = url.pathname;
      const user = {userId: '${request}', companyId: '${company}', role: sessionStorage.staffRole || 'Owner'};
      let status = 200, data;
      if (p === '/api/auth/me') { status = sessionStorage.authError ? 503 : sessionStorage.staff ? 200 : 401; data = user; }
      else if (p === '/api/auth/login') { sessionStorage.staff = '1'; data = user; }
      else if (p === '/api/branches' || p === '/api/requests/branches') data = [{id:'${branch}',name:'Филиал',address:'Адрес'}];
      else if (p === '/api/requests') data = {items:[],totalCount:0,page:1,pageSize:20};
      else if (p === '/api/requests/${request}') data = {id:'${request}',number:42,customerName:'Клиент',customerPhone:'Test',vehicleMake:'Test',vehicleModel:'Car',description:'Описание',branch:{id:'${branch}',name:'Филиал'},branchAddress:'Адрес',status:1,createdAt:new Date(),photos:[],clientLinkVersion:sessionStorage.linkVersion || 'initial'};
      else if (p === '/api/requests/${request}/workflow') data = {status:1,assigned:[],bays:[],employees:[],events:[],holdsBay:false};
      else if (p === '/api/requests/${request}/client-link/reissue') {
        sessionStorage.reissueCalls = String(Number(sessionStorage.reissueCalls || 0) + 1);
        if (sessionStorage.reissueError) { status = Number(sessionStorage.reissueError); data = {}; }
        else {
          await new Promise(resolve => setTimeout(resolve, 150));
          sessionStorage.linkVersion = 'renewed';
          data = {token:'${'B'.repeat(42)}A',version:'renewed'};
        }
      }
      else if (p === '/api/public/services/${company}' || p === '/api/public/services/${otherCompany}') {
        status = sessionStorage.serviceMissing ? 404 : sessionStorage.serviceOffline ? 503 : 200;
        data = {name:p.includes('${otherCompany}')?'Другой автосервис':'Компания',branches:sessionStorage.noBranches?[]:[{id:'${branch}',name:'Филиал',address:'Адрес'}],maxPhotos:2,maxPhotoBytes:1000000};
      }
      else if (p === '/api/public/services/${company}/requests' || p === '/api/public/services/${otherCompany}/requests') {
        const created = JSON.parse(sessionStorage.createdRequests || '[]');
        created.push({path:p,branchId:options.body.get('branchId'),photos:options.body.getAll('photos').length});
        sessionStorage.createdRequests = JSON.stringify(created);
        data = {id:sessionStorage.nextRequest || '${request}',token:'${token}'};
      }
      else if (p.startsWith('/api/public/services/') && p.includes('/requests/')) {
        if (options.headers?.Authorization !== 'Bearer ${token}') status = 401;
        if (sessionStorage.revoked) status = 404;
        data = {company:p.includes('${otherCompany}')?'Другой автосервис':'Компания',branch:{id:'${branch}',name:'Филиал',address:'Адрес'},number:p.includes('${secondRequest}')?43:42,vehicleMake:'Test',vehicleModel:'Car',status:1,history:[],photos:[],employees:[],photosExpireAt:new Date(Date.now()+1800000),createdAt:new Date()};
      } else data = {};
      return new Response(JSON.stringify(data), {status,headers:{'content-type':'application/json'}});
    }` })

  await goto('/staff/', `location.pathname === '/staff/login' && !!document.querySelector('#email')`)
  await manifest('staff')
  assert(await ev(noClientLinks))
  await ev(`sessionStorage.staff = '1'`)
  await send('Page.navigate', { url: origin + '/staff/' })
  await wait(`location.pathname === '/staff/requests' && !!document.querySelector('.management')`)
  await manifest('staff')
  assert(await ev(noClientLinks))
  await goto('/client/my-requests', emptyList)
  await manifest('client')
  assert(await ev(noStaffLinks))
  await goto('/client/requests', `document.body.innerText.includes('Добавьте автосервис')`)
  assert(await ev(noStaffLinks), 'client scope never renders staff UI')
  await goto('/staff/services/' + company + '/request', `!!document.querySelector('#email')`)
  assert(await ev(noClientLinks), 'staff scope never renders client UI')

  // Legacy secret links and saved items keep the same company, request and token.
  await ev(`localStorage.setItem('boxlane.customerRequests.v1', JSON.stringify([{companyId:'${company}',requestId:'${request}',token:'${token}'}]))`)
  await send('Page.navigate', { url: origin + legacyLink })
  await wait(`location.pathname === '/client/services/${company}/requests/${request}' && location.hash === '#token=${token}' && document.body.innerText.includes('Заявка № 42')`)
  await manifest('client')
  assert(await ev(`document.body.innerText.includes('Филиал') && ${noStaffLinks}`))
  await goto('/client/my-requests', `document.body.innerText.includes('Заявка № 42')`)
  await ev(`sessionStorage.staff = '1'; sessionStorage.staffRole = 'Manager'`)
  const reissueButton = `[...document.querySelectorAll('button')].find(b => b.textContent.includes('Перевыпустить ссылку'))`
  await goto('/staff/requests/' + request, `!!(${reissueButton})`)
  await ev(`(${reissueButton}).click()`)
  await wait(`!!document.querySelector('dialog[open] form')`)
  assert(await ev(`document.querySelector('dialog').textContent.includes('Старая ссылка перестанет работать')`))
  await ev(`document.querySelector('dialog .actions button').click()`)
  assert.equal(await ev(`Number(sessionStorage.reissueCalls || 0)`), 0, 'cancel does not rotate link')
  await ev(`(${reissueButton}).click()`)
  await ev(`sessionStorage.reissueError = '409'; document.querySelector('dialog form').requestSubmit()`)
  await wait(`document.querySelector('dialog [role=alert]')?.textContent.includes('обновите заявку')`)
  await ev(`document.querySelector('dialog .actions button').click(); delete sessionStorage.reissueError`)
  await ev(`(${reissueButton}).click()`)
  await ev(`document.querySelector('dialog form').requestSubmit(); document.querySelector('dialog form').requestSubmit()`)
  await wait(`document.querySelector('dialog button[type=submit]')?.textContent.includes('Перевыпускаем')`)
  await wait(`!!document.querySelector('dialog textarea')`)
  assert.equal(await ev(`Number(sessionStorage.reissueCalls)`), 2, 'one conflict and one successful submission')
  assert.equal(await ev(`document.querySelector('dialog textarea').value`), origin + trackingLink.replace(token, 'B'.repeat(42) + 'A'))
  await ev(`Object.defineProperty(navigator, 'clipboard', {configurable:true,value:{writeText:async () => {throw new Error('Denied')}}}); document.querySelector('dialog .actions button').click()`)
  await wait(`document.querySelector('dialog').textContent.includes('скопируйте вручную')`)
  await ev(`Object.defineProperty(navigator, 'clipboard', {configurable:true,value:{writeText:async text => {window.copiedLink = text}}}); document.querySelector('dialog .actions button').click()`)
  await wait(`document.querySelector('dialog').textContent.includes('Ссылка скопирована')`)
  assert.equal(await ev(`window.copiedLink`), origin + trackingLink.replace(token, 'B'.repeat(42) + 'A'))
  for (const width of [390, 1440]) {
    await send('Emulation.setDeviceMetricsOverride', {width,height:900,deviceScaleFactor:1,mobile:width===390})
    assert(await ev(`document.documentElement.scrollWidth <= innerWidth && document.querySelector('dialog').scrollWidth <= document.querySelector('dialog').clientWidth`), 'link dialog has no overflow ' + width)
    const shot = await send('Page.captureScreenshot', {format:'png'})
    fs.mkdirSync('.tmp/client-link-shots', {recursive:true})
    fs.writeFileSync('.tmp/client-link-shots/' + width + '.png', Buffer.from(shot.data, 'base64'))
  }
  for (const role of ['Technician', 'ServiceAdvisor']) {
    await ev(`sessionStorage.staffRole = ${JSON.stringify(role)}`)
    await goto('/staff/requests/' + request, `document.body.innerText.includes('Описание проблемы')`)
    assert.equal(await ev(`!!(${reissueButton})`), false, 'button hidden for ' + role)
  }
  await ev(`sessionStorage.revoked = '1'`)
  await goto(trackingLink, `document.body.innerText.includes('Попросите у автосервиса новую ссылку')`)
  assert.equal(await ev(`!!document.querySelector('.client-record')`), false, 'revoked link hides request details')
  await goto('/client/my-requests', `document.body.innerText.includes('ссылка неверна или перевыпущена')`)
  console.log('PASS client link confirmation/cancel/conflict/loading/copy; role visibility; revoked saved links; 390/1440 layout')
  await ev(`delete sessionStorage.revoked; delete sessionStorage.staffRole`)
  assert.equal(await ev(`document.querySelector('a[href*="/services/"]').getAttribute('href')`), trackingLink)
  await ev(`document.querySelector('button.danger').click()`)
  await wait(emptyList)
  for (const link of [legacyLink, trackingLink]) {
    await ev(`(() => {const input = document.querySelector('input'); Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(input,${JSON.stringify(origin + link)}); input.dispatchEvent(new Event('input',{bubbles:true}));})()`)
    await ev(`document.querySelector('form').requestSubmit()`)
    await wait(`document.body.innerText.includes('Заявка сохранена.')`)
    assert.equal(await ev(`JSON.parse(localStorage.getItem('boxlane.customerRequests.v1')).length`), 1)
  }
  await goto(`/client/services/${company}/request`, `!!document.querySelector('[name=branchId]')`)
  await ev(`for (const el of document.querySelectorAll('form [name]')) el.value = el.tagName === 'SELECT' ? '${branch}' : 'test'; document.querySelector('form').requestSubmit()`)
  await wait(`location.hash === '#token=${token}' && document.body.innerText.includes('Заявка № 42')`)
  await manifest('client')

  await send('Page.navigate', { url: origin + '/requests?branchId=' + branch + '&page=2' })
  await wait(`location.pathname === '/staff/requests' && new URLSearchParams(location.search).get('branchId') === '${branch}'`)
  await ev(`delete sessionStorage.staff`)
  await goto('/staff/requests', `location.pathname === '/staff/login' && !!document.querySelector('#email')`)
  await ev(`sessionStorage.authError = '1'`)
  await goto('/staff/', `document.body.innerText.includes('Не удалось проверить вход')`)
  assert(await ev(noClientLinks), 'session failure stays in staff app')
  await ev(`delete sessionStorage.authError`)
  await send('Page.navigate', { url: origin + '/start' })
  await wait(`location.pathname === '/staff/login' && !!document.querySelector('#email')`)

  // Chromium device emulation checks routing/layout, not native OS installation.
  for (const [userAgent, width, ios] of [
    ['Mozilla/5.0 (Linux; Android 14) AppleWebKit/537.36 Chrome/131.0 Mobile Safari/537.36', 393, false],
    ['Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 Version/18.0 Mobile/15E148 Safari/604.1', 390, true],
    ['Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/131.0 Safari/537.36', 1440, false],
  ]) {
    await send('Network.setUserAgentOverride', { userAgent })
    await send('Emulation.setDeviceMetricsOverride', { width, height: 900, deviceScaleFactor: 1, mobile: width < 500 })
    for (const [app, url, condition] of [
      ['staff', '/staff/login', `!!document.querySelector('#email')`],
      ['client', '/client/my-requests', `!!document.querySelector('.client-site')`],
    ]) {
      await goto(url, condition)
      await manifest(app)
      assert(await ev('document.documentElement.scrollWidth <= innerWidth'), 'no horizontal overflow: ' + userAgent)
      if (ios) {
        await ev(`document.querySelector('.pwa-install button').click()`)
        await wait(`document.body.innerText.includes('На экран Домой')`)
      } else {
        await ev(`(() => {const e = new Event('beforeinstallprompt', {cancelable:true}); e.testPrompt = true; e.prompt = async () => {window.prompted = true}; window.dispatchEvent(e)})()`)
        await wait(`!!document.querySelector('.pwa-install button')`)
        await ev(`new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))`)
        await ev(`document.querySelector('.pwa-install button').click()`)
        assert(await ev('window.prompted'), 'deferred install prompt')
      }
    }
  }
  await ev(`sessionStorage.standalone = '1'`)
  for (const url of ['/staff/login', '/client/my-requests']) {
    await goto(url, `!!document.querySelector('main')`)
    assert(await ev(`!document.querySelector('.pwa-install')`), 'no install button in standalone app')
  }
  await ev(`delete sessionStorage.standalone`)
  await wait(`!!navigator.serviceWorker.controller`)
  assert.equal(await ev(`(async () => (await navigator.serviceWorker.getRegistrations()).length)()`), 1, 'existing single SW registration')
  offline = true
  for (const url of ['/staff/', '/client/my-requests', `/client/services/${company}/requests/${request}`]) {
    await send('Page.navigate', { url: origin + url })
    await wait(`document.body.innerText.includes('Нет соединения с сервером')`)
    assert(await ev(`!document.querySelector('a[href^="/staff"],a[href^="/client"]')`))
  }
  offline = false
  await goto('/client/my-requests', `document.body.innerText.includes('Заявка № 42')`)
  // New client journey: install context must survive an entirely empty PWA storage.
  await ev(`localStorage.clear(); delete sessionStorage.createdRequests; delete sessionStorage.nextRequest`)
  await goto('/client/', `document.body.innerText.includes('Добавьте автосервис')`)
  assert.equal(await ev(`!!document.querySelector('form [name=branchId]')`), false, 'no arbitrary company selected')
  await manifest('client')
  await goto('/client/my-requests', emptyList)
  assert(await ev(`!!document.querySelector('a.client-primary-link[href="/client/"]')`), 'empty state offers creation')
  await goto('/services/' + company + '/request', `!!document.querySelector('[name=branchId]')`)
  assert.equal(await ev(`localStorage.getItem('boxlane.clientService.v1')`), company, 'validated public service remembered')
  assert(await ev(`document.querySelector('.client-service-choice').textContent.includes('Компания')`))
  const installation = await manifest('client')
  assert.equal(installation.start_url, origin + '/client/?service=' + company)
  await ev(`localStorage.clear(); sessionStorage.standalone = '1'`)
  await goto(new URL(installation.start_url).pathname + new URL(installation.start_url).search, `!!document.querySelector('[name=branchId]')`)
  assert.equal(await ev(`localStorage.getItem('boxlane.clientService.v1')`), company, 'first standalone launch restores public ID from manifest')
  assert.equal(await ev(`!!document.querySelector('.pwa-install')`), false, 'standalone does not offer installation')
  await goto('/client/', `!!document.querySelector('[name=branchId]')`)
  // A choice made in another tab cannot retarget an already opened form or its photo upload.
  await ev(`localStorage.setItem('boxlane.clientService.v1', '${otherCompany}')`)
  assert(await ev(`document.querySelector('.client-service-choice').textContent.includes('Компания')`))
  await ev(`localStorage.setItem('boxlane.clientService.v1', '${company}')`)
  async function createRequest(id, withPhoto) {
    await ev(`sessionStorage.nextRequest = '${id}'`)
    await ev(`for (const el of document.querySelectorAll('form [name]')) {
      el.value = el.tagName === 'SELECT' ? '${branch}' : 'test';
      if (el.tagName === 'SELECT') el.dispatchEvent(new Event('change', {bubbles:true}));
    }`)
    if (withPhoto) await ev(`(() => {const transfer = new DataTransfer(); transfer.items.add(new File(['test-image'], 'test.png', {type:'image/png'})); const input = document.querySelector('#client-photos'); input.files = transfer.files; input.dispatchEvent(new Event('change',{bubbles:true}));})()`)
    if (withPhoto) await wait(`document.body.innerText.includes('test.png')`)
    await ev(`document.querySelector('form').requestSubmit(); document.querySelector('form').requestSubmit()`)
    await wait(`location.pathname.endsWith('/requests/${id}') && !!document.querySelector('.client-record')`)
  }
  await createRequest(request, true)
  assert.equal(await ev(`JSON.parse(localStorage.getItem('boxlane.customerRequests.v1')).length`), 1)
  await goto('/client/', `!!document.querySelector('[name=branchId]')`)
  await createRequest(secondRequest, false)
  await goto('/client/my-requests', `document.body.innerText.includes('Заявка № 43') && document.body.innerText.includes('Заявка № 42')`)
  assert.equal(await ev(`JSON.parse(localStorage.getItem('boxlane.customerRequests.v1')).length`), 2)
  const created = await ev(`JSON.parse(sessionStorage.createdRequests)`)
  assert.equal(created.length, 2, 'two creations, duplicate clicks blocked')
  assert(created.every(item => item.path === '/api/public/services/' + company + '/requests' && item.branchId === branch))
  assert.equal(created[0].photos, 1, 'existing photo upload retained')
  await goto('/client/', `!!document.querySelector('[name=branchId]')`)
  await ev(`[...document.querySelectorAll('button')].find(b => b.textContent === 'Сменить автосервис').click()`)
  await wait(`document.body.innerText.includes('Ранее сохранённые заявки останутся')`)
  await ev(`(() => {const input = document.querySelector('input[type=url]'); Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(input, '${origin}/services/${otherCompany}/request'); input.dispatchEvent(new Event('input',{bubbles:true}));})()`)
  await ev(`document.querySelector('form').requestSubmit()`)
  await wait(`location.pathname === '/client/services/${otherCompany}/request' && !!document.querySelector('[name=branchId]')`)
  assert.equal(await ev(`localStorage.getItem('boxlane.clientService.v1')`), otherCompany)
  assert.equal(await ev(`JSON.parse(localStorage.getItem('boxlane.customerRequests.v1')).length`), 2, 'changing company preserves old requests')
  await goto('/client/?service=' + company, `document.querySelector('.client-service-choice')?.textContent.includes('Другой автосервис')`)
  assert.equal(await ev(`localStorage.getItem('boxlane.clientService.v1')`), otherCompany, 'old install URL cannot undo a later choice')
  await ev(`sessionStorage.serviceMissing = '1'`)
  await goto('/client/', `document.body.innerText.includes('Автосервис не найден')`)
  assert.equal(await ev(`!!document.querySelector('form')`), false, 'missing saved company does not fall back to another')
  await ev(`delete sessionStorage.serviceMissing; sessionStorage.serviceOffline = '1'`)
  await goto('/client/', `document.body.innerText.includes('Не удалось загрузить форму')`)
  await ev(`delete sessionStorage.serviceOffline; sessionStorage.noBranches = '1'`)
  await goto('/client/', `document.body.innerText.includes('Сейчас нет филиалов')`)
  assert.equal(await ev(`!!document.querySelector('form')`), false)
  await ev(`delete sessionStorage.noBranches`)
  await goto('/client/', `!!document.querySelector('[name=branchId]')`)
  for (const width of [390, 1440]) {
    await send('Emulation.setDeviceMetricsOverride', {width,height:900,deviceScaleFactor:1,mobile:width===390})
    assert(await ev(`document.documentElement.scrollWidth <= innerWidth`), 'new request layout ' + width)
    const shot = await send('Page.captureScreenshot', {format:'png'})
    fs.mkdirSync('.tmp/client-pwa-shots', {recursive:true})
    fs.writeFileSync('.tmp/client-pwa-shots/' + width + '.png', Buffer.from(shot.data, 'base64'))
  }
  await goto(trackingLink, `document.body.innerText.includes('Заявка № 42')`)
  assert.equal(await ev(`localStorage.getItem('boxlane.clientService.v1')`), otherCompany, 'secret link opens its request without switching service')
  for (const [userAgent, ios] of [
    ['Mozilla/5.0 (Linux; Android 14) AppleWebKit/537.36 Chrome/131.0 Mobile Safari/537.36', false],
    ['Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 Version/18.0 Mobile/15E148 Safari/604.1', true],
  ]) {
    await send('Network.setUserAgentOverride', {userAgent})
    await send('Emulation.setDeviceMetricsOverride', {width:390,height:844,deviceScaleFactor:1,mobile:true})
    await ev(`localStorage.removeItem('boxlane.clientService.v1'); delete sessionStorage.standalone`)
    await goto('/client/services/' + company + '/request', `!!document.querySelector('[name=branchId]')`)
    const installedManifest = await manifest('client')
    if (ios) {
      await ev(`document.querySelector('.pwa-install button').click()`)
      await wait(`document.body.innerText.includes('После установки откроется новая заявка в «Компания»')`)
    }
    await ev(`localStorage.removeItem('boxlane.clientService.v1'); sessionStorage.standalone = '1'`)
    const start = new URL(installedManifest.start_url)
    await goto(start.pathname + start.search, `!!document.querySelector('[name=branchId]')`)
    assert.equal(await ev(`localStorage.getItem('boxlane.clientService.v1')`), company)
    assert(await ev(`document.documentElement.scrollWidth <= innerWidth`))
  }
  const deniedStorage = await send('Page.addScriptToEvaluateOnNewDocument', {source:`Object.defineProperty(window, 'localStorage', {value:{getItem(){throw Error('denied')},setItem(){throw Error('denied')}}});`})
  await goto('/client/?service=' + company, `document.body.innerText.includes('Не удалось запомнить автосервис') && !!document.querySelector('[name=branchId]')`)
  await goto('/client/', `document.body.innerText.includes('Добавьте автосервис')`)
  await send('Page.removeScriptToEvaluateOnNewDocument', {identifier:deniedStorage.identifier})
  await goto('/staff/login', `!!document.querySelector('#email')`)
  await manifest('staff')
  assert(await ev(noClientLinks))
  console.log('PASS client public service validation; manifest bootstrap with isolated storage; restored launch; multiple creations/photos/autosave; explicit company switch; unavailable company; client/staff isolation')
  console.log('PASS distinct valid manifests; staff session/401/failure; client isolation; legacy URLs/fragments/filters; saved links/import/creation/company/branch; Android/iOS/desktop emulation; install prompt/iOS instructions; shared SW/offline/recovery')
} finally {
  ws?.close()
  chrome.kill()
  server.closeAllConnections()
  server.close()
}
