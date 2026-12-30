'use strict';
// Mensajes con la aplicación de Windows. Cada llamada recibe una respuesta o un error con texto legible.
const waiting=new Map(), listeners=new Map();
let lastCall=0;
function call(op,datos={}){
  return new Promise((resolve,reject)=>{
    waiting.set(++lastCall,{resolve,reject});
    chrome.webview.postMessage({id:lastCall,op,datos});
  });
}
const on=(name,fn)=>listeners.set(name,fn);
chrome.webview.addEventListener('message',({data})=>{
  if(data.evento){listeners.get(data.evento)?.(data.datos);return}
  const w=waiting.get(data.id);waiting.delete(data.id);
  if(data.ok)w?.resolve(data.datos);else w?.reject(Error(data.error));
});
