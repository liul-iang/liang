const {spawn} = require('node:child_process');
const {writeFileSync} = require('node:fs');
const [browser,url,screenshot] = process.argv.slice(2);
const child = spawn(browser, ['--headless','--no-sandbox','--disable-dev-shm-usage','--hide-scrollbars','--remote-debugging-pipe','--window-size=800,500','about:blank'], {stdio:['ignore','ignore','ignore','pipe','pipe']});
let pending = new Map(), counter=0, chunk='';
child.stdio[4].setEncoding('utf8');
child.stdio[4].on('data', data=>{
 chunk+=data; let stop;
 while((stop=chunk.indexOf('\0'))>=0){
   const msg=JSON.parse(chunk.slice(0,stop)); chunk=chunk.slice(stop+1);
   const item=pending.get(msg.id);
   if(item){pending.delete(msg.id); msg.error?item.reject(Error(msg.error.message)):item.resolve(msg.result);}
 }
});
function send(method,params={},sessionId) {
 const id=++counter;
 return new Promise((resolve,reject)=>{
   pending.set(id,{resolve,reject}); child.stdio[3].write(JSON.stringify({id,method,params,sessionId})+'\0');
 });
}
const timeout=setTimeout(()=>{console.error('Renderer timed out');child.kill();process.exitCode=1;},12000);
(async()=>{
 const targets=await send('Target.getTargets');
 const page=targets.targetInfos.find(x=>x.type==='page');
 const {sessionId:s}=await send('Target.attachToTarget',{targetId:page.targetId,flatten:true});
 await send('Emulation.setDeviceMetricsOverride',{width:800,height:500,deviceScaleFactor:1,mobile:false},s);
 await send('Page.navigate',{url},s);
 let result;
 for(let i=0;i<90;i++){
   const res=await send('Runtime.evaluate',{expression:"document.body?.dataset.result && [document.body.dataset.result, document.body.dataset.error]",returnByValue:true},s);
   result=res.result.value;
   if(result)break;
   await new Promise(r=>setTimeout(r,100));
 }
 if(result?.[0]!=='pass')throw Error(result?.[1]||'Fixture never finished');
 if(screenshot){
   const shot=await send('Page.captureScreenshot',{format:'png'},s);
   writeFileSync(screenshot,Buffer.from(shot.data,'base64'));
 }
})().catch(e=>{console.error(e.message);process.exitCode=1;}).finally(()=>{clearTimeout(timeout);child.kill()});
