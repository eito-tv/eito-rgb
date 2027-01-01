'use strict';
// La pestaña Pulsación, cuánto hay que pulsar cada tecla, y lo que comparte con Teclas, Macros y Perfiles:
// los borradores, el dibujo, la barra de abajo y leer o guardar. Lo que hace cada tecla está en funciones.js.
// Todo se prepara aquí en un borrador. Al teclado solo llega al pulsar Guardar y confirmarlo.
let keys=null; // Lo leído del teclado, o null si falta leerlo.
let keysProblem='';
const chosen=new Set(),drafts={pulsacion:new Map(),teclas:new Map(),fn:new Map(),macros:new Map()};
const inKeys=()=>['pulsacion','teclas','macros','perfiles'].includes(tab);
const bySlot=new Map(items.map(k=>[k.slot,k]));
const fnSlot=59;
const mm=v=>(v/200).toLocaleString('es',{minimumFractionDigits:2,maximumFractionDigits:3});
const equal=(a,b)=>a.length===b.length&&a.every((v,i)=>v===b[i]);
const keyName=k=>['Shift','Ctrl'].includes(k.label)?k.label+(k.x?' der.':' izq.'):k.label;
const inOrder=slots=>items.filter(k=>slots.has(k.slot));
const pending=()=>tab==='teclas'?drafts.teclas.size+drafts.fn.size:drafts[tab]?.size??0;

// Valores de una tecla: [pulsar, soltar, rápido, rápido al pulsar, rápido al soltar, zona arriba, zona abajo], en pasos de 0,005 mm,
// y la posición de su pareja de SnapKey, o -1.
const [PRESS,RELEASE,RAPID,DOWN,UP,TOP,BOTTOM,PARTNER]=[0,1,2,3,4,5,6,7];
const setting=slot=>drafts.pulsacion.get(slot)??keys.ajustes[slot];
// Lo que hace una tecla: cuatro números de la acción (con dos funciones, al mantenerla), cuatro de lo que hace al tocarla,
// la función y los milisegundos a partir de los que cuenta como mantenida.
const ROLE=8,TIME=9,NORMAL=0,BOTH=3,LATCH=4,REPEAT=5,NOTHING=[0,0,0,0];
let onFn=false; // Se está viendo lo que hace cada tecla con Fn. Es lo mismo en los cuatro perfiles y no tiene dos funciones.
const layerDrafts=()=>onFn?drafts.fn:drafts.teclas;
const whole=a=>[...a,...NOTHING,NORMAL,0];
const savedDuty=slot=>onFn?whole(keys.fn[slot]):keys.acciones[slot];
const duty=slot=>layerDrafts().get(slot)??savedDuty(slot);
const held=slot=>duty(slot).slice(0,4),tapped=slot=>duty(slot).slice(4,8),role=slot=>duty(slot)[ROLE];
let placing=null; // La macro que espera a que toques la tecla donde va.
let half='tap'; // Con dos funciones, cuál de las dos se está eligiendo.
const start=slot=>role(slot)===BOTH&&half==='tap'?4:0;
const action=slot=>duty(slot).slice(start(slot),start(slot)+4);
const factoryOf=slot=>keys[onFn?'fabricaFn':'fabrica'][slot],factoryDuty=slot=>whole(factoryOf(slot));
function put(kind,slot,value){
  const [saved,draft]=kind==='pulsacion'?[keys.ajustes[slot],drafts.pulsacion]:[savedDuty(slot),layerDrafts()];
  // Mientras se guarda, lo de antes está a punto de cambiar: deshacer también cuenta.
  if(equal(value,saved)&&!working)draft.delete(slot);else draft.set(slot,value);
}
// Los mismos límites que KeyTable.cs, en palabras.
function trouble(v){
  if(v[PRESS]<=v[TOP])return '«No contar al inicio» tiene que ser menor que lo que la hundes.';
  if(Math.max(v[PRESS],v[RELEASE])+v[BOTTOM]>660)return 'Queda demasiado al fondo. Baja ese número o el de «No contar al fondo».';
  return '';
}

// Grupos de teclas para elegir de una vez.
const groupOf=(name,test,note)=>({name,note,slots:items.filter(test).map(k=>k.slot)});
const code=list=>k=>list.includes(k.code);
const keyGroups=[
  groupOf('Todas',()=>true),groupOf('WASD',code(['KeyW','KeyA','KeyS','KeyD']),'Moverse'),
  groupOf('Juego',code(['KeyW','KeyA','KeyS','KeyD','KeyQ','KeyE','KeyR','KeyF','ShiftLeft','ControlLeft','Space']),'Las 11 más usadas'),
  groupOf('Letras',k=>/^Key/.test(k.code)),groupOf('Números',k=>/^Digit/.test(k.code)),groupOf('Flechas',k=>/^Arrow/.test(k.code)),groupOf('F1 a F12',k=>/^F\d/.test(k.code)),
  groupOf('Espacio',code(['Space']))
];
// Ajustes listos, para todo el teclado de una vez. Cada grupo: [milímetros, sensibilidad de Rapid Trigger o nada], en pasos de 0,005 mm.
const moving=code(['KeyW','KeyA','KeyS','KeyD']);
const acting=code([...'QERFGCVXZ'].map(c=>'Key'+c).concat([...'12345'].map(c=>'Digit'+c),['ShiftLeft','ControlLeft','Space','Tab']));
const readySets=[
  {id:'competitivo',name:'Jugar competitivo',icon:['rayo','rojo'],note:'Responde casi al tocarla',move:[60,20],act:[90,30],rest:[120],
    text:'WASD responde casi al tocarla y se suelta al instante. Las demás, un poco más firmes.'},
  {id:'equilibrado',name:'Jugar tranquilo',icon:['mando','naranja'],note:'Rápido y con menos errores',move:[100,40],act:[140],rest:[200],
    text:'Rápido para jugar, pero perdona más los roces.'},
  {id:'programar',name:'Programar',icon:['codigo','turquesa'],note:'Un roce no escribe nada',move:[360],act:[360],rest:[360],own:{CapsLock:[500],Space:[300],Backspace:[300],Enter:[300]},
    text:'Hay que hundirlas más de la mitad, así no se te van letras. Bloq Mayús, todavía más.'},
  {id:'escribir',name:'Escribir',icon:['lapiz','verde'],note:'Más suave que Programar',move:[300],act:[300],rest:[300],text:'Puedes apoyar los dedos sin que se escriba nada.'}
];
function presetValue(p,k,now=setting(k.slot)){
  const [press,rapid]=p.own?.[k.code]??(moving(k)?p.move:acting(k)?p.act:p.rest);
  return [press,press,rapid?1:0,rapid??now[DOWN],rapid??now[UP],0,Math.min(now[BOTTOM],100),now[PARTNER]];
}
const presetOf=valueOf=>readySets.find(p=>items.every(k=>equal(valueOf(k.slot),presetValue(p,k,valueOf(k.slot)))));
const presetNow=()=>keys&&presetOf(setting);
const sameSet=(set,list)=>set.size===list.length&&list.every(v=>set.has(v));

views.pulsacion={
  list:'¿Para qué lo usas?',
  guide:()=>[['Elige un ajuste o toca teclas','Cámbialo a tu gusto','Guarda'],drafts.pulsacion.size?2:chosen.size?1:0],
  items:()=>[['Ajustes listos',readySets],['Elegir solo unas teclas',keyGroups.map((g,i)=>({id:i,name:g.name,note:g.note,leds:()=>items.map(k=>[k.slot,g.slots.includes(k.slot)?'#ff9a1f':'#000000'])}))]],
  current:()=>chosen.size?keyGroups.findIndex(g=>sameSet(chosen,g.slots)):presetNow()?.id,
  choose:id=>{
    chosen.clear();
    const p=readySets.find(p=>p.id===id);
    if(!p){keyGroups[id].slots.forEach(s=>chosen.add(s));return}
    if(!keys){say('Primero hay que leer tus teclas. Pulsa Comprobar.');return}
    apart=rapidApart=false;for(const k of items)put('pulsacion',k.slot,presetValue(p,k));
    say(drafts.pulsacion.size?'':'Tu teclado ya está así.');
  },
  title:()=>'Pulsación',text:()=>''
};
function toggleKey(k){
  if(tab==='macros'){tapMacro(k);return}
  if(tab==='perfiles')return;
  if(!keys){say('Primero hay que leer tus teclas. Pulsa Comprobar.');return}
  if(tab==='teclas'){
    chosen.clear();chosen.add(k.slot);half='tap';catching=false;say('');
    if(placing!==null){
      const n=placing;placing=null;assign(()=>[9,macroMode(n),n,0]);
      if(pending())say('«'+macroName(n)+'» va en '+keyName(k)+'. Pulsa Guardar.');
    }
    changed();
    openCurrent();return;
  }
  if(!chosen.delete(k.slot))chosen.add(k.slot);
  changed();
}

const nameAt=slot=>bySlot.has(slot)?keyName(bySlot.get(slot)):'otra tecla';
const depthColor=v=>blend(depth,Math.sqrt(Math.max(0,v-20)/480));
const depth=['#fff0a8','#ffcb47','#ff7a2a','#e8263c','#8f1438','#4a1026'];
function drawKeys(){
  if(tab==='macros'){drawMacro();return}
  for(const k of items){
    const slot=k.slot,b=k.b;
    let note='';k.display='#000000';b.dataset.rapid=b.dataset.snap='';
    if(tab==='perfiles'&&!showsProfile()){b.dataset.note='';b.title=k.label;continue}
    if(keys&&tab!=='teclas'){
      const v=tab==='perfiles'?keys.ajustes[slot]:setting(slot);note=mm(v[PRESS]).replace(/(,\d\d)0$/,'$1');
      k.display=depthColor(v[PRESS]);
      b.dataset.rapid=v[RAPID]?'1':'';b.dataset.snap=v[PARTNER]>=0?'1':'';
    }else if(keys&&!isFactory(slot)){note=dutyName(slot,true);k.display=role(slot)===NORMAL&&equal(held(slot),NOTHING)?'#7a0010':'#ffcb47'}
    else if(keys&&onFn&&!equal(held(slot),NOTHING)){note=actionName(held(slot),true);k.display='#7a6330'}
    b.dataset.note=note;b.classList.toggle('chosen',chosen.has(slot));b.classList.toggle('draft',Boolean((tab==='teclas'?layerDrafts():drafts[tab])?.has(slot)));
    b.title=!keys?k.label:(onFn?'Fn + ':'')+keyName(k)+(tab!=='teclas'?': responde a '+mm(setting(slot)[PRESS])+' mm'+(setting(slot)[RAPID]?', con Rapid Trigger':'')+(setting(slot)[PARTNER]>=0?', SnapKey con '+nameAt(setting(slot)[PARTNER]):''):': '+dutyName(slot));
  }
  painter.paint();
}

// Controles.
const sliders={kpPress:PRESS,kpDown:DOWN,kpUp:UP,kpRelease:RELEASE,kpTop:TOP,kpBottom:BOTTOM};
let apart=false,rapidApart=false; // Si se pide un punto distinto para soltar.
const common=(slots,i)=>{const values=new Set(slots.map(s=>setting(s)[i]));return values.size===1?[...values][0]:null};
function edit(fn){
  for(const slot of chosen){const v=[...setting(slot)];fn(v);put('pulsacion',slot,v)}
  changed();
}
function showKeyControls(){
  if(tab==='macros'){showMacro();return}
  if(tab==='perfiles'){showProfile();return}
  if(tab==='pulsacion')showPress();else showDuty();
  $('keysNone').disabled=!chosen.size;$('keysDiscard').disabled=!pending();
}
// Qué significa cada número, para quien solo quiere jugar o escribir mejor.
const pressWords=[[80,'Casi al tocarla','Lo mejor para moverte en juegos.'],[170,'Rápida','Va bien en casi todos los juegos.'],[260,'Normal','Sirve para todo.'],
  [420,'Firme','Para escribir y programar sin errores.'],[660,'Muy firme','Hay que llegar casi al fondo.']];
function showPress(){
  const slots=keys?inOrder(chosen).map(k=>k.slot):[],on=slots.length>0,first=on?setting(slots[0]):[0,0,0,0,0,0,0,-1];
  const differ=slots.some(s=>setting(s)[PRESS]!==setting(s)[RELEASE])||apart,rapid=slots.some(s=>setting(s)[RAPID]);
  const rapidDiffer=slots.some(s=>setting(s)[RAPID]&&setting(s)[DOWN]!==setting(s)[UP])||rapidApart;
  for(const [id,i] of Object.entries(sliders)){
    const value=on?common(slots,i):null;
    $(id).disabled=!on;$(id).value=value??first[i];$(id+'Text').textContent=!on?'':value===null?'Varios':mm(value)+' mm';
  }
  const press=on?common(slots,PRESS):null,quick=on&&rapid?common(slots,DOWN):null;
  for(const [id,value,free] of [['kpQuick',press,on],['kpRapidQuick',quick,on&&rapid]])
    for(const b of $(id).children){b.disabled=!free;b.setAttribute('aria-checked',value===Number(b.dataset.value))}
  $('kpRapid').disabled=!on;$('kpRapid').checked=rapid;$('kpRapid').indeterminate=rapid&&slots.some(s=>!setting(s)[RAPID]);
  $('kpDown').disabled=!on||!rapid;$('kpUp').disabled=!on||!rapid||!rapidDiffer;$('kpRapidApart').disabled=!on||!rapid;$('kpRapidApart').checked=rapid&&rapidDiffer;
  $('kpApart').disabled=!on;$('kpApart').checked=on&&differ;$('kpRelease').disabled=!on||!differ;
  // La tecla dibujada baja hasta donde responde.
  const [,word,use]=pressWords.find(([top])=>(press??0)<=top);
  $('kpDraw').style.setProperty('--down',(press??0)/660);$('kpDraw').style.setProperty('--glow',press===null?'#57524c':depthColor(press));
  $('kpWord').textContent=!on?'Ninguna tecla elegida':press===null?'Cada una tiene el suyo':word;
  $('kpSay').textContent=!on?'Elige un grupo o toca teclas.':press===null?'Mueve la barra para igualarlas.':use;
  $('kpRapidSay').textContent=on&&!rapid?'Apagado: la tecla se suelta hasta que sube del todo.':'Levantas apenas el dedo y la tecla ya se soltó. Frenas en seco y repites más rápido.';
  showPairs();
}
function keysNote(){
  if(!keys)return '';
  const wrong=tab==='pulsacion'&&[...drafts.pulsacion].find(([,v])=>trouble(v));
  if(wrong)return keyName(bySlot.get(wrong[0]))+': '+trouble(wrong[1]);
  const list=inOrder(chosen);
  if(tab==='teclas')return placing!==null?'Toca en el dibujo la tecla que va a usar «'+macroName(placing)+'».':'';
  if(tab==='macros'||tab==='perfiles')return tab==='macros'?macroHelp():showsProfile()?'El número es cuánto baja cada tecla para responder. Se cambia en Pulsación.':'Para ver y cambiar sus teclas, úsalo.';
  const preset=!list.length&&presetNow();
  if(preset)return preset.name+': '+preset.text;
  if(!list.length)return 'El número de cada tecla es cuánto baja para responder. Menos es más rápido.';
  return (list.length===1?'1 tecla elegida: ':list.length+' teclas elegidas: ')+list.slice(0,12).map(keyName).join(', ')+(list.length>12?'…':'');
}

// SnapKey: dos teclas unidas. Al pulsar una, el teclado suelta la otra.
const slotOf=c=>items.find(k=>k.code===c).slot;
const usualPairs=[['KeyA','KeyD'],['KeyW','KeyS']].map(p=>p.map(slotOf));
const joined=(a,b)=>setting(a)[PARTNER]===b&&setting(b)[PARTNER]===a;
function setPartner(slot,partner){const v=[...setting(slot)];v[PARTNER]=partner;put('pulsacion',slot,v)}
function unjoin(slot){
  const other=setting(slot)[PARTNER];if(other<0)return;
  setPartner(slot,-1);if(bySlot.has(other)&&setting(other)[PARTNER]===slot)setPartner(other,-1);
}
const cannotJoin=slot=>slot===fnSlot||keys.acciones[slot][ROLE]!==NORMAL||role(slot)!==NORMAL;
function togglePair(a,b){
  if(joined(a,b))unjoin(a);
  else{
    const busy=[a,b].find(cannotJoin);
    if(busy!==undefined){say(nameAt(busy)+(busy===fnSlot?' no puede usar SnapKey.':' tiene otra función en Teclas. Vuelve a ponerla en Normal y guarda para usar SnapKey.'));return}
    unjoin(a);unjoin(b);setPartner(a,b);setPartner(b,a);
  }
  say('');changed();
}
function showPairs(){
  const others=keys?items.map(k=>[k.slot,setting(k.slot)[PARTNER]]).filter(([a,b])=>a<b&&bySlot.has(b)&&joined(a,b)&&!usualPairs.some(p=>p.includes(a)&&p.includes(b))):[];
  $('snapPairs').replaceChildren(...[...usualPairs,...others].map(([a,b])=>{
    const button=document.createElement('button'),on=Boolean(keys&&joined(a,b));
    button.textContent=nameAt(a)+' + '+nameAt(b);button.disabled=!keys;button.setAttribute('aria-pressed',on);
    button.title=on?'Quitar SnapKey de estas dos teclas':'Usar SnapKey con estas dos teclas';button.onclick=()=>{togglePair(a,b);playExample('snDraw')};
    return button;
  }));
  const two=[...chosen];
  $('snapJoin').disabled=!keys||two.length!==2||joined(...two);show('snapJoin',!$('snapJoin').disabled);
  const any=keys&&items.some(k=>setting(k.slot)[PARTNER]>=0);
  $('snapNote').textContent=any?'Apágalo para jugar Counter-Strike 2: sus servidores te sacan de la partida.':'¿Otra pareja? Elige dos teclas en el dibujo y únelas.';
  $('snapNote').classList.toggle('warn',Boolean(any));
}
$('snapJoin').onclick=()=>togglePair(...chosen);
$('kpFine').onclick=()=>openNear($('fine'),$('kpFine'));
for(const [id,i] of Object.entries(sliders))$(id).oninput=()=>{
  const n=Number($(id).value),split=$('kpApart').checked,rapidSplit=$('kpRapidApart').checked;
  edit(v=>{v[i]=n;if(i===PRESS&&!split)v[RELEASE]=n;if(i===DOWN&&!rapidSplit)v[UP]=n});
};
// Valores de un clic: [nombre, pasos de 0,005 mm, color].
function quickValues(id,list,use){
  for(const [name,value,tone] of list){
    const b=document.createElement('button');b.className='chip';b.setAttribute('role','radio');b.dataset.value=value;b.textContent=name;b.title=mm(value)+' mm';
    b.style.setProperty('--chip',tone);b.onclick=()=>use(value);$(id).append(b);
  }
}
quickValues('kpQuick',[['Rápida',60],['Media',200],['Firme',400]].map(q=>[...q,depthColor(q[1])]),value=>{apart=false;edit(v=>{v[PRESS]=v[RELEASE]=value})});
quickValues('kpRapidQuick',[['Máximo',20,tints.rojo],['Medio',40,tints.naranja],['Suave',80,tints.oro]],value=>{rapidApart=false;edit(v=>{v[DOWN]=v[UP]=value});playExample('rtDraw')});
$('kpRapid').onchange=()=>{const on=$('kpRapid').checked;edit(v=>{v[RAPID]=on?1:0;if(on&&v[DOWN]<2)v[DOWN]=30;if(on&&v[UP]<2)v[UP]=v[DOWN]});playExample('rtDraw')};
$('kpApart').onchange=()=>{apart=$('kpApart').checked;if(apart)changed();else edit(v=>{v[RELEASE]=v[PRESS]})};
$('kpRapidApart').onchange=()=>{rapidApart=$('kpRapidApart').checked;if(rapidApart)changed();else edit(v=>{v[UP]=v[DOWN]})};
$('keysNone').onclick=()=>{chosen.clear();apart=rapidApart=false;changed()};
$('keysDiscard').onclick=()=>{stopRecording();drafts[tab].clear();if(tab==='teclas')drafts.fn.clear();apart=rapidApart=false;renderList();changed();say('Cambios descartados. El teclado sigue igual.')};

// Teclado real: leer, guardar y volver atrás. Leer no cambia nada.
let afterRead=null; // Lo que espera a que se lean las teclas o las macros de la pestaña abierta.
const isRead=()=>Boolean(tab==='macros'?macros:keys);
const whenRead=use=>{if(!inKeys()||isRead())use();else afterRead=use};
function runAfterRead(){if(afterRead&&isRead()){const use=afterRead;afterRead=null;use()}}
async function loadKeys(){
  if(tab==='macros'){loadMacros();return}
  if(inKeys()||tab==='probar')await readKeys(); // Probar mira qué teclas cambiaste.
}
async function readKeys(){
  if(keys||working||checking||kb.conexion!=='ready')return;
  working='Leyendo tus teclas';keysProblem='';showKeyboard();
  try{takeKeys(await call('teclas.consultar'))}catch(e){keysProblem=e.message}
  finally{working='';if(inKeys()||tab==='probar')changed();else showKeyboard()}
  runAfterRead();
  again();
}
let lastProfile=null; // El perfil de lo que hay sin guardar.
function takeKeys(r){
  if(r.perfil&&r.perfil!==lastProfile){
    if(lastProfile&&lostWithProfile()){forgetDrafts();say('Ahora el teclado usa '+profileTitle(r.perfil)+'. Lo que no guardaste era para el otro perfil, así que se descartó.')}
    lastProfile=r.perfil;
  }
  keysProblem=r.problema?(r.sinVerificar?'No se pudo comprobar el resultado. ':'')+r.problema+(r.sinVerificar?' La copia de antes sigue guardada. Pulsa Comprobar.':''):'';
  // Un fallo no trae el perfil ni las copias: siguen siendo los de antes.
  const known=r.problema&&Object.fromEntries(['perfil','respaldoAjustes','respaldoAcciones','respaldoFn','frecuenciaAntes'].map(k=>[k,keys?.[k]??null]));
  keys=r.ajustes&&r.acciones?{...r,...known,perfil:r.perfil??lastProfile}:null;
  if(keys&&!keys.fn){onFn=false;drafts.fn.clear()}
  // Lo que ya está igual en el teclado no queda sin guardar.
  if(keys)for(const [draft,saved] of [[drafts.pulsacion,k=>keys.ajustes[k]],[drafts.teclas,k=>keys.acciones[k]],[drafts.fn,k=>whole(keys.fn[k])]])
    for(const [k,v] of draft)if(equal(v,saved(k)))draft.delete(k);
}
const lostWithProfile=()=>drafts.pulsacion.size+drafts.teclas.size;
function forgetDrafts(){drafts.pulsacion.clear();drafts.teclas.clear();apart=rapidApart=false}
const keysBackup=()=>tab==='macros'?macrosBackup:tab==='perfiles'?null:keys&&(tab==='pulsacion'?keys.respaldoAjustes:onFn?keys.respaldoFn:keys.respaldoAcciones);
function summary(){
  const lines=new Map();
  for(const [draft,prefix] of tab==='teclas'?[[drafts.teclas,''],[drafts.fn,'Fn + ']]:[[drafts[tab],'']])for(const k of inOrder(draft)){
    const v=draft.get(k.slot);
    const text=tab==='teclas'?(equal(v,whole(keys[prefix?'fabricaFn':'fabrica'][k.slot]))?'lo de siempre':dutyText(v)):mm(v[PRESS])+' mm'+(v[RELEASE]!==v[PRESS]?', se suelta a '+mm(v[RELEASE]):'')+
      (v[RAPID]?', Rapid Trigger '+mm(v[DOWN])+(v[UP]!==v[DOWN]?' y '+mm(v[UP]):''):', sin Rapid Trigger')+
      (v[PARTNER]!==keys.ajustes[k.slot][PARTNER]?(v[PARTNER]<0?', sin SnapKey':', SnapKey con '+nameAt(v[PARTNER])):'');
    lines.set(text,[...(lines.get(text)??[]),prefix+keyName(k)]);
  }
  const all=[...lines].map(([text,names])=>(names.length>10?names.slice(0,8).join(', ')+' y '+(names.length-8)+' más':names.join(', '))+': '+text+'.');
  return [...all.slice(0,7),...(all.length>7?['Y '+(all.length-7)+' grupos más.']:[]),'','Antes se guarda una copia de cómo están ahora. Cierra GearHub y no desconectes el cable.'].join('\n');
}
// Lo enviado ya no está sin guardar, salvo lo que se cambió mientras tanto.
const settleDraft=(draft,sent)=>{for(const [k,v] of sent)if(JSON.stringify(draft.get(k)??null)===JSON.stringify(v))draft.delete(k)};
// Devuelve si salió bien.
async function sendKeys(label,op,data,done,draft){
  const sent=new Map(draft);
  working=label;showKeyboard();
  let r;
  try{r=await call(op,data)}catch(e){r={problema:e.message,sinVerificar:true}}
  const before=keys;takeKeys(r);working='';
  if(!r.problema){if(draft)settleDraft(draft,sent);apart=rapidApart=false;say(done)}
  else{say('');if(!keys&&!r.sinVerificar)keys=before}
  if(inKeys())changed();else showKeyboard();
  again();
  return !r.problema;
}
async function saveKeys(){
  const n=pending(),jobs=(tab==='pulsacion'?[['teclas.ajustar','pulsacion']]:[['teclas.asignar','teclas'],['teclas.fn','fn']]).filter(([,kind])=>drafts[kind].size);
  if(!n)return;
  const where=tab==='pulsacion'||drafts.teclas.size?' en '+profileTitle(keys.perfil):'';
  if(!await ask({title:(n===1?'¿Guardar esta tecla':'¿Guardar estas '+n+' teclas')+where+'?',text:summary(),buttons:[['Cancelar',null],['Guardar en el teclado',true,true]]}))return;
  for(const [op,kind] of jobs)
    if(!await sendKeys('Guardando las teclas',op,{teclas:Object.fromEntries([...drafts[kind]].map(([slot,v])=>[slot,kind==='fn'?v.slice(0,4):v]))},'Guardado y comprobado. Ya puedes probarlo.',drafts[kind]))return;
}
async function restoreKeys(){
  const what=tab==='pulsacion'?'la pulsación y SnapKey de todas las teclas':'lo que hacía cada tecla'+(onFn?' con Fn':'');
  if(!await ask({title:'¿Volver a como estaban?',text:'Recupera '+what+' como antes del primer cambio que hiciste con EITO RGB, el '+new Date(keysBackup()).toLocaleDateString('es',{day:'numeric',month:'long',year:'numeric'})+'.'+((tab==='pulsacion'?drafts.pulsacion:layerDrafts()).size?' Lo que tienes sin guardar se descarta.':''),
    buttons:[['Cancelar',null],['Volver a como estaban',true,true]]}))return;
  await sendKeys('Recuperando tus teclas','teclas.restaurar',{que:tab==='pulsacion'?'ajustes':onFn?'fn':'acciones'},'Tus teclas vuelven a estar como antes.',tab==='pulsacion'?drafts.pulsacion:layerDrafts());
}
// Lo que se lee en la barra de abajo en estas pestañas.
function keysState(){
  if(kb.conexion!=='ready')return null;
  if(tab==='macros')return macrosState();
  if(keysProblem)return ['No se pudo completar',keysProblem,'warn'];
  if(!keys)return ['Falta leer tus teclas','Pulsa Comprobar.','off'];
  if(tab==='perfiles')return ['Usas '+profileTitle(keys.perfil),keys.frecuencia+' veces por segundo. Funciona aunque cierres EITO RGB.','ok'];
  const n=pending();
  return n?[n===1?'1 tecla sin guardar':n+' teclas sin guardar','Pulsa Guardar para llevarlo al teclado.','live']:
    onFn?['Funciones de Fn guardadas','Son las mismas en los cuatro perfiles y funcionan aunque cierres EITO RGB.','ok']:
    ['Teclas guardadas en '+profileTitle(keys.perfil),'Funcionan aunque cierres EITO RGB.','ok'];
}
