import http from 'node:http'
import fs from 'node:fs'
import path from 'node:path'
import {spawn} from 'node:child_process'
import assert from 'node:assert/strict'
const guid='12345678-1234-1234-1234-123456789abc', token='A'.repeat(43)
const url='/services/'+guid+'/requests/'+guid+'#token='+token
const server=http.createServer((req,res)=>{
 const name=path.join('frontend/dist',req.url.split('?')[0])
 const file=fs.existsSync(name)&&fs.statSync(name).isFile()?name:'frontend/dist/index.html'
 res.setHeader('Content-Type',({'.js':'application/javascript','.html':'text/html','.css':'text/css'})[path.extname(file)]||'application/octet-stream')
 fs.createReadStream(file).pipe(res)
})
await new Promise(r=>server.listen(0,'127.0.0.1',r))
const origin='http://127.0.0.1:'+server.address().port
const chrome=spawn('C:/Program Files/Google/Chrome/Application/chrome.exe',['--headless','--disable-gpu','--remote-debugging-port=0','--user-data-dir='+path.resolve('.tmp/pwa-browser-'+Date.now()),'about:blank'],{windowsHide:true})
try {
const wsurl=await new Promise((r,j)=>{chrome.stderr.on('data',d=>{const m=String(d).match(/DevTools listening on (ws:\/\/[^\s]+)/);if(m)r(m[1])});chrome.once('exit',()=>j(Error('Chrome exited')))})
const tabs=await (await fetch('http://'+new URL(wsurl).host+'/json/list')).json()
const ws=new WebSocket(tabs.find(t=>t.type==='page').webSocketDebuggerUrl)
await new Promise(r=>ws.onopen=r)
let id=0;const pending=new Map()
ws.onmessage=e=>{const m=JSON.parse(e.data);if(m.id) pending.get(m.id)?.(m.result)}
const send=(method,params={})=>new Promise(r=>{pending.set(++id,r);ws.send(JSON.stringify({id,method,params}))})
const ev=async expression=>(await send('Runtime.evaluate',{expression,returnByValue:true}))?.result?.value
async function wait(q){for(let n=0;n<100;n++){if(await ev(q))return;await new Promise(r=>setTimeout(r,50))}throw Error('UI condition failed: '+q+' '+await ev('location.pathname')+' '+await ev('document.body.innerText.slice(0,400)'))}
const goto=p=>send('Page.navigate',{url:origin+p})
await send('Page.enable');await send('Page.addScriptToEvaluateOnNewDocument',{source:`window.fetch=async(u,o={})=>{
const p=new URL(u,location.origin).pathname;
const data=p.endsWith('/me')?{}:p.endsWith('/requests')?{id:'${guid}',token:'${token}'}:p.endsWith('/request')?{}:p.endsWith('/services/${guid}')?{branches:[{id:'b',name:'Сервис',address:'Адрес'}],maxPhotos:2,maxPhotoBytes:1000000}:{company:'Сервис',branch:{name:'Филиал'},number:42,vehicleMake:'Test',vehicleModel:'Car',status:1,history:[],photos:[],employees:[],photosExpireAt:new Date(Date.now()+1800000),createdAt:new Date()};
return new Response(JSON.stringify(data),{status:p.endsWith('/me')&&!sessionStorage.staff?401:200,headers:{'content-type':'application/json'}})}`})
await goto('/start');await wait("location.pathname==='/my-requests' && document.body.innerText.includes('Пока нет')")
await goto('/services/'+guid+'/request');await wait("!!document.querySelector('[name=branchId]')")
await ev(`for(const el of document.querySelectorAll('form [name]'))el.value=el.tagName==='SELECT'?'b':'test';document.querySelector('form').requestSubmit()`)
await wait("document.body.innerText.includes('Заявка № 42')")
await wait("JSON.parse(localStorage.getItem('boxlane.customerRequests.v1')).length===1")
await goto('/my-requests');await wait("document.body.innerText.includes('Заявка № 42')")
await ev("Array.from(document.querySelectorAll('button')).find(b=>b.textContent.includes('Убрать с')).click()")
await wait("document.body.innerText.includes('Пока нет')")
await ev(`const i=document.querySelector('input');Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(i,location.origin+'${url}');i.dispatchEvent(new Event('input',{bubbles:true}));`)
await ev("document.querySelector('form').requestSubmit()");await wait("document.body.innerText.includes('Заявка сохранена')")
await ev("document.querySelector('a[href*=services]').click()");await wait("document.body.innerText.includes('История заявки')")
await wait("JSON.parse(localStorage.getItem('boxlane.customerRequests.v1')).length===1")
await ev("localStorage.clear()");await goto("/my-requests");await wait("document.body.innerText.includes('Пока нет')");await goto(url);await wait("JSON.parse(localStorage.getItem('boxlane.customerRequests.v1'))?.length===1")
await ev("sessionStorage.staff='1'");await goto('/start');await wait("location.pathname==='/requests'")
console.log('Verified creation, tracking import, list, local removal, manual import, deduplication and both startup redirects')
ws.close()
} finally {chrome.kill();server.close()}
