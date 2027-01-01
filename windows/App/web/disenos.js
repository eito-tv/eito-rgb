'use strict';
// Diseños en archivos de %LOCALAPPDATA%\EITO RGB\Perfiles. Elegir, importar o guardar nunca escribe en el teclado.
const $=id=>document.getElementById(id);
const pausedIsStill=true;
// Diseños incluidos. El fondo va más bajo que las letras para que EITO resalte también guardado en el teclado.
const starter=(more,{colors='gold',wasd='#ff182e',fixed={}}={})=>{
  const d={...defaults(),background:65,...more};
  d.signature.colors=[...palettes[colors]];
  d.fixed={...Object.fromEntries(Array.from('WASD',l=>['Key'+l,wasd])),...fixed};
  return d;
};
// Pintados tecla por tecla: at(k) dice en qué punto de los colores va cada una, de 0 a 1.
const painted=(stops,at,own={})=>{
  const d={...defaults(),background:100};
  d.signature.enabled=false;
  d.fixed=Object.fromEntries(items.map(k=>[k.code,blend(stops,at(k))]));
  for(const [group,value] of Object.entries(own))for(const code of paintGroups[group]??[group])d.fixed[code]=value;
  return d;
};
const paintGroups={wasd:['KeyW','KeyA','KeyS','KeyD'],flechas:['ArrowUp','ArrowDown','ArrowLeft','ArrowRight']};
const presets=new Map([
  [':fijo',['EITO fijo',()=>stillOf(starter({}))]],
  [':animado',['EITO animado',()=>starter({})]],
  [':competitivo',['Competitivo',()=>starter({effect:'solid',first:'#3d5bff',background:50},{fixed:{KeyQ:'#ff9030',KeyR:'#ff9030',KeyF:'#ff9030',ShiftLeft:'#ffffff',ControlLeft:'#ffffff',Space:'#ffffff'}})]],
  [':infectados',['Infectados',()=>starter({effect:'aurora',first:'#2bff3a',second:'#0c9a35',background:70})]],
  [':fuego',['Fuego',()=>starter({effect:'two',first:'#ff2a00',second:'#ffb000',background:70},{colors:'fire',wasd:'#ffffff'})]],
  [':hielo',['Hielo',()=>starter({effect:'two',first:'#0066ff',second:'#00e5ff',background:60},{colors:'ice',wasd:'#ff3bd4'})]],
  [':neon',['Neón',()=>starter({effect:'two',first:'#8a2bff',second:'#ff00b8',background:65},{colors:'neon',wasd:'#ffe100'})]],
  [':aurora',['Aurora',()=>starter({effect:'aurora',first:'#00ff9d',second:'#2a3bff',background:75,periodSeconds:10},{colors:'ice'})]],
  [':anochecer',['Anochecer',()=>painted(['#1420ff','#3a2bff','#8a2bff','#ff3b8a','#ff7a3a'],k=>k.row/5+(speck(k,1)-.5)*.08,{wasd:'#ff182e',Escape:'#ffffff',F4:'#ffffff',F9:'#ffffff',Digit6:'#ffffff',BracketLeft:'#ffffff'})]],
  [':atardecer',['Atardecer',()=>painted(['#5a2bff','#c02bff','#ff2e7e','#ff6a1f','#ffcb47'],k=>k.row/5,{wasd:'#ffffff'})]],
  [':lava',['Lava',()=>painted(['#8a0a00','#ff2200','#ff7a00','#ffd23a'],k=>.15+k.row*.09+speck(k,3)*.42,{wasd:'#ffffff'})]],
  [':toxina',['Toxina',()=>painted(['#0a6e22','#12b83a','#2bff3a','#b6ff2e'],k=>speck(k,5),{wasd:'#ff182e'})]],
  [':oceano',['Océano',()=>starter({effect:'aurora',first:'#0036ff',second:'#00ffd0',background:75,periodSeconds:12},{colors:'ice',wasd:'#ff7a18'})]],
  [':galaxia',['Galaxia',()=>painted(['#2a12b8','#6a1fff','#c02bff','#ff5bc4'],k=>.5+.5*Math.sin(k.pos*7+k.row*.7),{wasd:'#00e5ff',F2:'#ffffff',F7:'#ffffff',Digit5:'#ffffff',Minus:'#ffffff',KeyO:'#ffffff',KeyJ:'#ffffff',KeyB:'#ffffff',Period:'#ffffff',Tab:'#ffffff'})]],
  [':ciberpunk',['Ciberpunk',()=>painted(['#00e5ff','#2a6bff','#c02bff','#ff00b8'],k=>k.pos,{wasd:'#ffe100',Space:'#ffe100',Escape:'#ffe100',flechas:'#ffe100'})]],
  [':sakura',['Sakura',()=>painted(['#ff2e7e','#ff6fae','#ffb3d6','#ffffff'],k=>speck(k,8)*.95,{wasd:'#7a2bff'})]],
  [':oro',['Oro y rojo',()=>starter({effect:'two',first:'#ff182e',second:'#ff9d2e',background:55})]],
  [':noche',['Solo lo que usas',()=>painted(['#3c3c46','#3c3c46'],()=>0,{wasd:'#ff182e',KeyQ:'#ffcb47',KeyE:'#ffcb47',KeyR:'#ffcb47',KeyF:'#ffcb47',KeyG:'#ffcb47',Digit1:'#ff7a18',Digit2:'#ff7a18',Digit3:'#ff7a18',Digit4:'#ff7a18',Digit5:'#ff7a18',ShiftLeft:'#ffffff',ControlLeft:'#ffffff',Space:'#ffffff'})]],
  [':tropical',['Tropical',()=>starter({effect:'mix',mix:{colors:['#ff2e7e','#ffcb47','#00d5a0'],shape:'diagonal',times:1},background:75},{colors:'fire',wasd:'#ffffff'})]],
  [':algodon',['Algodón de azúcar',()=>starter({effect:'mix',mix:{colors:['#ff6fb5','#a06bff','#4fc3ff'],shape:'patches',times:1},background:80},{colors:'ice',wasd:'#ffffff'})]],
  [':prisma',['Prisma',()=>{const d={...defaults(),effect:'spiral',background:100};d.signature.enabled=false;d.fixed={};return d}]]
]);
// Cómo se mueve cada diseño al pulsar Darle movimiento: estilo de Movimiento, colores y si WASD se queda siempre encendida.
const moves={
  ':infectados':['horda',['#2bff3a'],true],':fuego':['llamas',['#ff4a00'],true],':hielo':['marea',['#00b7ff'],true],':neon':['disco',['#ff00b8','#00e5ff','#8a2bff']],
  ':competitivo':['escaner',['#3d5bff'],true],':aurora':['aurora',['#00ff9d','#00b7ff','#2a3bff','#7a4dff']],':anochecer':['aurora',['#1b2bff','#7a2bff','#ff3b8a','#ff7a3a']],
  ':atardecer':['mezcla',['#ffcb47','#ff6a1f','#ff2e7e','#8a2bff'],false,4],':lava':['brasas',['#ff2200','#ff7a00','#ffd23a']],':toxina':['aurora',['#0c9a35','#2bff3a','#b6ff2e']],
  ':oceano':['ola',['#00c2ff'],true],':galaxia':['aurora',['#2a12ff','#8a2bff','#ff5bc4']],':ciberpunk':['disco',['#00e5ff','#ff00b8','#ffe100']],
  ':sakura':['respirar',['#ff2e7e','#ff8ac0']],':oro':['latido',['#ff182e','#ff9d2e']],':noche':['huella',['#ff182e'],true]
};
const profiles=new Map(), historyEdits=[];
let selected=':fijo',design=eitoStill(),savedJSON=JSON.stringify(design),toldDirty=false;
const say=text=>$('msg').textContent=text;
const dirty=()=>JSON.stringify(design)!==savedJSON;
const nameOf=id=>presets.get(id)?.[0]??id;
const taken=name=>[...presets.keys()].some(id=>same(nameOf(id),name))||[...profiles.keys()].some(k=>same(k,name));
const same=(a,b)=>a.toLocaleLowerCase('es')===b.toLocaleLowerCase('es');
function freeName(base){
  base=base.replace(/[\x00-\x1f]/g,' ').trim().slice(0,36).trim()||'Diseño';
  let name=base;
  for(let n=2;taken(name);n++)name=base+' '+n;
  return name;
}

// Dibujo pequeño del teclado con pares [posición, color]. Las teclas sin luz se ven grises, como el plástico.
const unlit=c=>!c||c==='#000000'?'#bdb8b1':c;
function drawLeds(canvas,leds,width){
  const scale=Math.min(2,devicePixelRatio),u=width/64,row=u*4,gap=Math.max(1,u*.45);
  canvas.width=Math.round(width*scale);canvas.height=Math.round(row*6*scale);
  canvas.style.width=width+'px';canvas.style.height=row*6+'px';
  const c=canvas.getContext('2d'),colors=new Map(leds);
  c.scale(scale,scale);
  for(const k of items){
    c.fillStyle=unlit(colors.get(k.slot));
    c.beginPath();c.roundRect(k.x*u+gap/2,k.row*row+gap/2,k.w*u-gap,row-gap,Math.max(1,u*.8));c.fill();
  }
}

function options(){
  const heading=text=>Object.assign(document.createElement('h3'),{textContent:text});
  const row=id=>{
    const b=document.createElement('button'),thumb=document.createElement('canvas'),label=document.createElement('span'),d=presets.get(id)?.[1]()??profiles.get(id);
    drawLeds(thumb,ledsOf(stillOf(d)),64);
    label.textContent=nameOf(id);b.title=nameOf(id);b.dataset.id=id;
    b.append(thumb,label);b.onclick=()=>choose(id);
    return b;
  };
  const own=[...profiles.keys()];
  $('designs').replaceChildren(...(own.length?[heading('Hechos por ti'),...own.map(row)]:[]),heading('Listos para usar'),...[...presets.keys()].map(row));
  markSelected();
}
function markSelected(){
  for(const b of $('designs').querySelectorAll('button')){
    const current=b.dataset.id===selected;
    b.setAttribute('aria-current',current);
    if(current)b.scrollIntoView({block:'nearest'});
  }
}
function profileButtons(){
  const own=profiles.has(selected),pending=dirty();
  $('title').textContent=nameOf(selected);
  $('kind').textContent=pending?'Cambios sin guardar':'';
  $('rename').disabled=$('delete').disabled=!own;
  $('save').disabled=!pending;$('save').textContent=own||!pending?'Guardar':'Guardar como…';
  tellDirty();
}
// Al cerrar la ventana se pregunta si queda algo sin guardar, también en las teclas.
let keysDirty=false;
function tellDirty(){
  const any=dirty()||keysDirty;
  if(any!==toldDirty){toldDirty=any;call('ventana.cambios',{pendientes:any})}
}
// Windows puede tener las animaciones desactivadas: se respeta, pero se explica.
const pausedNote=()=>!running&&animated()&&matchMedia('(prefers-reduced-motion: reduce)').matches?
  'Windows tiene desactivadas las animaciones. Pulsa Ver con movimiento para verlo moverse.':'';
function activate(id,message){
  selected=id;design=presets.get(id)?.[1]()??structuredClone(profiles.get(id));
  savedJSON=JSON.stringify(design);historyEdits.length=0;phase=signaturePhase=0;editingOrder=false;
  markSelected();refresh(message??'');if(!message)say(pausedNote());
  call('ajustes.ultimo',{nombre:id}).catch(()=>{}); // Solo recuerda cuál estaba abierto.
}

// Pregunta con botones [texto, valor, principal]. Escape equivale a cancelar.
let answering=null;
function ask({title,text='',input=null,validate,buttons}){
  answering?.(null);stopRecording();
  return new Promise(resolve=>{
    const dialog=$('question'),form=dialog.querySelector('form'),field=$('qInput');
    $('qTitle').textContent=title;$('qText').textContent=text;$('qError').textContent='';
    $('qField').hidden=input===null;field.value=input??'';
    const finish=value=>{if(!answering)return;answering=null;dialog.close();resolve(value)};
    answering=finish;
    $('qButtons').replaceChildren(...buttons.map(([label,value,main])=>{
      const b=document.createElement('button');b.textContent=label;
      b.type=main?'submit':'button';if(main)b.className='primary';else b.onclick=()=>finish(value);
      return b;
    }));
    form.onsubmit=e=>{
      e.preventDefault();
      const main=buttons.find(b=>b[2])[1];
      if(input===null)return finish(main);
      const error=validate(field.value.trim());
      if(error){$('qError').textContent=error;field.focus();return}
      finish(field.value.trim());
    };
    dialog.oncancel=e=>{e.preventDefault();finish(null)};
    dialog.showModal();
    if(input!==null)field.select();
  });
}
const askName=(title,initial,action,except)=>ask({title,input:initial,buttons:[['Cancelar',null],[action,true,true]],
  validate:n=>!validName(n)?'Escribe un nombre de hasta 40 caracteres.':taken(n)&&!(except&&same(n,except))?'Ya hay un diseño con ese nombre.':''});

async function store(name,data,replace){
  await call('perfil.guardar',{nombre:name,texto:JSON.stringify(data,null,2),reemplazar:replace});
  profiles.set(name,structuredClone(data));
  const sorted=[...profiles].sort((a,b)=>a[0].localeCompare(b[0],'es',{sensitivity:'base'}));
  profiles.clear();for(const [n,d] of sorted)profiles.set(n,d);
}
const failed=e=>{say(e.message);return false};
async function save(){
  let name=selected;
  if(presets.has(selected)){
    name=await askName('Guardar diseño',freeName('Mi diseño'),'Guardar');
    if(!name)return false;
  }
  try{await store(name,design,profiles.has(name))}catch(e){return failed(e)}
  selected=name;savedJSON=JSON.stringify(profiles.get(name));options();refresh('Diseño guardado.');
  call('ajustes.ultimo',{nombre:name}).catch(()=>{});
  return true;
}
// Verdadero si se puede dejar el diseño actual.
async function settle(){
  if(!dirty())return true;
  const answer=await ask({title:'¿Guardar los cambios de «'+nameOf(selected)+'»?',buttons:[['Cancelar',null],['Descartar','no'],['Guardar','si',true]]});
  return answer==='si'?save():answer==='no';
}
async function choose(id){
  if(id===selected||!await settle())return;
  activate(id);
}
$('save').onclick=save;
$('new').onclick=async()=>{
  if(!await settle())return;
  const name=await askName('Nuevo diseño',freeName('Mi diseño'),'Crear');
  if(!name)return;
  try{await store(name,defaults(),false)}catch(e){return failed(e)}
  options();activate(name,'Diseño creado. Cambia lo que quieras y guarda.');
};
$('copy').onclick=async()=>{
  const name=await askName('Duplicar diseño',freeName(nameOf(selected).slice(0,30)+' copia'),'Duplicar');
  if(!name)return;
  try{await store(name,design,false)}catch(e){return failed(e)}
  options();activate(name,'Copia creada con lo que ves en pantalla.');
};
$('rename').onclick=async()=>{
  const old=selected,name=await askName('Cambiar nombre',old,'Cambiar',old);
  if(!name||name===old)return;
  try{await call('perfil.renombrar',{de:old,a:name})}catch(e){return failed(e)}
  const list=[...profiles].map(([n,d])=>[n===old?name:n,d]).sort((a,b)=>a[0].localeCompare(b[0],'es',{sensitivity:'base'}));
  profiles.clear();for(const [n,d] of list)profiles.set(n,d);
  selected=name;options();refresh('Nombre cambiado.');
  call('ajustes.ultimo',{nombre:name}).catch(()=>{});
};
$('delete').onclick=async()=>{
  const name=selected;
  if(!await ask({title:'¿Eliminar «'+name+'»?',text:'El archivo irá a la Papelera de reciclaje. El teclado no cambia.',buttons:[['Cancelar',null],['Eliminar',true,true]]}))return;
  try{await call('perfil.borrar',{nombre:name})}catch(e){return failed(e)}
  profiles.delete(name);selected=':fijo';options();activate(':fijo','Diseño eliminado.');
};
$('export').onclick=async()=>{
  try{
    const file=await call('archivo.exportar',{nombre:nameOf(selected),texto:JSON.stringify(design,null,2)});
    if(file)say('Exportado como '+file+'.');
  }catch(e){failed(e)}
};

// Diseños v1, v2 y v3, y respaldos de iluminación. Los respaldos piden confirmación aparte.
async function importFiles(files){
  const added=[],rejected=[];
  for(const {nombre,texto} of files){
    let data;
    try{data=JSON.parse(texto)}catch{}
    if(typeof data?.format==='string'&&data.format.startsWith('eito-r82-')){await importBackup(texto);continue}
    try{
      const name=freeName(nombre.replace(/^EITO-/,'')),parsed=parseProfile(data);
      await store(name,parsed,false);added.push(name);
    }catch{rejected.push(nombre)}
  }
  if(!added.length&&!rejected.length)return;
  options();
  const text=[added.length?(added.length===1?'Se importó «'+added[0]+'».':'Se importaron '+added.length+' diseños.'):'',
    rejected.length?'No son diseños EITO válidos: '+rejected.join(', ')+'.':''].join(' ').trim();
  if(added.length&&tab!=='disenos')openTab('disenos');
  if(added.length&&!dirty())activate(added.at(-1),text);else say(text);
}
async function importBackup(text){
  if(!await ask({title:'¿Abrir esta copia de tus luces?',text:'Úsala solo si es de este mismo teclado. Sirve para volver a la luz de antes. Todavía no cambia nada.',
    buttons:[['Cancelar',null],['Abrir copia',true,true]]}))return;
  try{
    const r=await call('respaldo.importar',{texto:text});
    say('Copia abierta. Pulsa Volver a la luz de antes cuando quieras.');
    document.dispatchEvent(new Event('backupchange'));
  }catch(e){failed(e)}
}
$('import').onclick=async()=>{try{await importFiles(await call('archivo.importar'))}catch(e){failed(e)}};
addEventListener('dragover',e=>e.preventDefault());
addEventListener('drop',async e=>{
  e.preventDefault();
  const files=[...e.dataTransfer.files].slice(0,50);
  importFiles(await Promise.all(files.map(async f=>({nombre:f.name.replace(/\.json$/i,''),texto:f.size<=32000?await f.text():null}))));
});
$('guideDone').onclick=()=>{$('guide').hidden=true;call('ajustes.guia').catch(()=>{})};
$('help').onclick=()=>{stopRecording();$('about').showModal()};
addEventListener('keydown',e=>{
  if(!e.ctrlKey||e.altKey||tab!=='disenos'||document.querySelector('dialog[open]'))return;
  const button={s:'save',z:'undo'}[e.key.toLowerCase()];
  if(button){e.preventDefault();if(!$(button).disabled)$(button).click()}
});
on('cerrar',async()=>{
  call('ventana.preguntando');stopRecording();
  if($('question').open)return;
  $('about').close();if($('operation').open)closeOperation();
  if(!await settle())return;
  if(!keysDirty||await ask({title:'¿Cerrar sin guardar?',text:'Hay cambios en Pulsación, en Teclas o en Macros que todavía no están en el teclado.',buttons:[['Cancelar',null],['Cerrar sin guardar',true,true]]}))call('ventana.cerrar');
});
