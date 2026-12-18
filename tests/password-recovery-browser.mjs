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
await send('Page.enable');
await send('Page.addScriptToEvaluateOnNewDocument',{source:`window.fetch=async(u,o)=>new Response(JSON.stringify(u.endsWith('/request')?{retryAfter:60,message:'???? ??????? ????????, ??? ????? ?????????.'}:{message:'?????? ???????'}),{status:200,headers:{'content-type':'application/json'}})`});
await goto('/'); await wait("!!document.querySelector('a[href=\"/staff/forgot-password\"]')");
await goto('/staff/forgot-password'); await wait("!!document.querySelector('#recovery-email')");
for(const width of [390,1440]) {
 await send('Emulation.setDeviceMetricsOverride',{width,height:900,deviceScaleFactor:1,mobile:width===390});
 assert(await ev('document.documentElement.scrollWidth <= innerWidth'),'no overflow '+width);
}
await ev(`(()=>{const input=document.querySelector('#recovery-email');Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(input,'test@example.com');input.dispatchEvent(new Event('input',{bubbles:true}));})()`);
await ev("document.querySelector('form').requestSubmit()"); await wait("!!document.querySelector('#recovery-code')");
assert(await ev("document.querySelector('button.recovery-action').disabled"),'resend cooldown');
assert(await ev("document.querySelector('#new-password').type==='password'"),'hidden password');
await ev("document.querySelector('.icon-button').click()");assert(await ev("document.querySelector('#new-password').type==='text'"),'show password');
for (const [id,value] of [['recovery-code','123456'],['new-password','newpassword'],['confirm-password','newpassword']]) {
 await ev(`(()=>{const input=document.getElementById('${id}');Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(input,'${value}');input.dispatchEvent(new Event('input',{bubbles:true}));})()`);
}
await ev("document.querySelector('form').requestSubmit()"); await wait("!document.querySelector('form')");
console.log('PASS login link, recovery steps, cooldown, password toggle, success, 390/1440 overflow');
ws.close();
} finally { chrome.kill(); server.close(); }
