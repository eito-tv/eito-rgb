'use strict';
// Perfiles del editor web, en el almacenamiento del navegador. La aplicación de Windows usa sus propios archivos.
const $=id=>document.getElementById(id);
const storeKey='eito-r82-editor-v2';
const profiles=new Map(), historyEdits=[];
let selected='',design=defaults(),savedJSON=JSON.stringify(design),storageOK=true;
const say=text=>$('msg').textContent=text;
try{
  const data=JSON.parse(localStorage.getItem(storeKey));
  if(data){
    for(const [name,p] of data.list){
      if(!validName(name))throw Error();
      profiles.set(name,parseProfile(p));
    }
    if(profiles.has(data.selected)){
      selected=data.selected;design=structuredClone(profiles.get(selected));savedJSON=JSON.stringify(design);
    }
  }
}catch{storageOK=false;say('No hay almacenamiento local fiable. Usa Exportar JSON.')}
const dirty=()=>JSON.stringify(design)!==savedJSON;
function persist(list,name){
  try{
    if(!storageOK)throw Error();
    localStorage.setItem(storeKey,JSON.stringify({selected:name,list:[...list]}));
    return true;
  }catch{say('No se pudo guardar en este navegador. Exporta un JSON.');return false}
}
function options(){
  $('profiles').replaceChildren(new Option('Diseño inicial',''));
  for(const name of profiles.keys())$('profiles').add(new Option(name,name));
  $('profiles').value=selected;
}
function activate(name){
  selected=name;design=name?structuredClone(profiles.get(name)):defaults();
  savedJSON=JSON.stringify(design);historyEdits.length=0;phase=signaturePhase=0;editingOrder=false;
  options();refresh(name?'Perfil abierto en el editor.':'Diseño inicial activo.');
}
function saveAs(name){
  const next=new Map(profiles).set(name,structuredClone(design));
  if(!persist(next,name))return;
  profiles.set(name,next.get(name));selected=name;savedJSON=JSON.stringify(design);
  options();refresh('Perfil «'+name+'» guardado en este navegador.');
}
$('profiles').onchange=()=>{
  const name=$('profiles').value;
  if(dirty()&&!confirm('¿Descartar los cambios sin guardar?')){$('profiles').value=selected;return}
  activate(name);persist(profiles,name);
};
$('copy').onclick=()=>{
  $('name').value=selected?(selected.slice(0,32)+' copia'):'';
  $('error').textContent='';$('naming').showModal();$('name').select();
};
$('cancel').onclick=()=>$('naming').close();
$('naming').querySelector('form').onsubmit=e=>{
  e.preventDefault();const n=$('name').value.trim();
  if(!validName(n)||['diseño inicial',...[...profiles.keys()].map(k=>k.toLowerCase())].includes(n.toLowerCase())){
    $('error').textContent='Escribe otro nombre que esté disponible.';return
  }
  $('naming').close();saveAs(n);
};
$('save').onclick=()=>selected?saveAs(selected):$('copy').click();
$('delete').onclick=()=>{
  if(!selected||!confirm('¿Eliminar «'+selected+'» del navegador y descartar sus cambios?'))return;
  const next=new Map(profiles);next.delete(selected);
  if(persist(next,'')){profiles.delete(selected);activate('')}
};
function download(name,data){
  const a=document.createElement('a');a.download=name+'.json';
  a.href=URL.createObjectURL(new Blob([JSON.stringify(data,null,2)],{type:'application/json'}));
  a.click();setTimeout(()=>URL.revokeObjectURL(a.href),2000);
}
$('export').onclick=()=>download('EITO-'+(selected||'R82HE'),design);
$('load').onclick=()=>$('input').click();
$('input').onchange=async()=>{
  const f=$('input').files[0];if(!f)return;
  try{
    if(f.size>32000)throw Error();
    const d=parseProfile(JSON.parse(await f.text()));
    if(dirty()&&!confirm('¿Reemplazar los cambios sin guardar por el archivo?'))return;
    activate('');design=d;savedJSON='';refresh('Diseño importado. Guarda un perfil para conservarlo.');
  }catch{say('JSON incompatible. Se conservó el diseño actual.')}
  finally{$('input').value=''}
};
window.addEventListener('beforeunload',e=>{if(dirty()){e.preventDefault();e.returnValue=true}});
function profileButtons(){
  $('delete').disabled=!selected;
  $('save').textContent=(selected?'Guardar':'Guardar perfil')+(dirty()?' *':'');
}
$('prepare').onclick=()=>{
  if(dirty()){
    say('Guarda tus cambios antes de preparar la copia fija de EITO.');
    $('copy').focus();return;
  }
  const preset=eitoStill(), base='EITO fijo';
  let name=base;
  for(let n=2;profiles.has(name)&&JSON.stringify(profiles.get(name))!==JSON.stringify(preset);n++){
    name=base+' '+n;
  }
  const next=new Map(profiles).set(name,preset);
  if(!persist(next,name))return;
  profiles.set(name,preset);activate(name);
  $('hardware').open=true;
  say('Copia fija guardada en el navegador. El teclado aún no ha cambiado.');
  $('hardware').scrollIntoView({block:'nearest'});
  $('inspect').focus({preventScroll:true});
};
