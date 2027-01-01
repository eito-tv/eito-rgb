'use strict';
// La pestaña Macros: pasos que el teclado repite solo. Se graban aquí, dentro de esta ventana, y al teclado solo llegan al guardar.
// Una macro es {veces, pasos} y cada paso, [código, si se pulsa, milisegundos de espera después]. Null es vacía.
let macros=null,macrosBackup=null,macrosProblem='',macroSlot=0;
let recording=null; // Mientras se graba: los pasos, las teclas que siguen pulsadas y el momento del último.
const macroCount=8,macroRoom=250,usualPause=30,longPause=200;
const mouseNames=new Map([[240,'Clic izquierdo'],[241,'Clic derecho'],[242,'Clic central'],[243,'Botón atrás'],[244,'Botón adelante']]);
const stepName=code=>mouseNames.get(code)??usages.get(code)??'tecla '+code;
const macroName=n=>prefs.macros[n]||'Macro '+(n+1);
const macroNow=(n=macroSlot)=>drafts.macros.has(n)?drafts.macros.get(n):macros?.[n]??null;
const stepsOf=m=>recording?.pasos??m?.pasos??[];
const sizeOf=pasos=>pasos.reduce((n,[,,ms])=>n+(ms>0&&ms<128?2:4),0);
const taps=pasos=>pasos.filter(p=>p[1]).length;
const times=n=>n===1?'1 vez':n+' veces';
function macroNote(n){
  const m=macroNow(n);
  return !macros?'':!m?'Vacía':m.ajena?'De otro programa':(taps(m.pasos)===1?'1 pulsación':taps(m.pasos)+' pulsaciones')+(m.veces>1?', '+times(m.veces):'');
}
views.macros={
  list:'Tus macros',items:()=>[['',Array.from({length:macroCount},(_,n)=>({id:n,icon:[n+1,macroNow(n)?'oro':'gris'],name:macroName(n),note:macroNote(n)}))],['Ejemplos para empezar',macroSamples.map(([name,note,,icon],n)=>({id:'e'+n,name,note,icon}))]],
  guide:()=>{const m=macroNow();return [['Graba las teclas','Guarda','Ponla en una tecla'],recording||!m?.pasos.length?0:drafts.macros.has(macroSlot)?1:2]},
  current:()=>macroSlot,choose:id=>{stopRecording();if(String(id).startsWith('e'))useSample(Number(id.slice(1)));else macroSlot=id},
  title:()=>macroName(macroSlot),text:()=>''
};
// Ejemplos: [nombre, qué hace, teclas, ficha]. Un número solo es un toque; varios juntos se mantienen a la vez.
const macroSamples=[
  ['Escribir gg y enviar','Para el chat del juego',[10,10,40],['chat','verde']],['Copiar todo','Ctrl A y después Ctrl C',[[224,4],[224,6]],['copiar','violeta']],
  ['Línea nueva abajo','Fin y Enter. Para programar',[77,40],['enter','turquesa']],['Doble clic','Dos clics seguidos',[240,240],['raton','naranja']]
];
function useSample(n){
  if(!macros){say('Primero hay que leer tus macros. Pulsa Comprobar.');return}
  const [name,,keys]=macroSamples[n],empty=[macroSlot,...Array(macroCount).keys()].find(i=>!macroNow(i));
  if(empty===undefined){say('Tus ocho macros están llenas. Vacía una para probar un ejemplo.');return}
  macroSlot=empty;prefs.macros[empty]||=name;
  const pasos=keys.flatMap(k=>{const all=[k].flat();return [...all.map(c=>[c,1,usualPause]),...all.toReversed().map(c=>[c,0,usualPause])]});
  putMacro({veces:1,pasos});say('Ejemplo puesto en «'+macroName(empty)+'». Pulsa Guardar y después ponlo en una tecla.');
}
function macroHelp(){
  const m=macroNow();
  return recording?'Grabando: pulsa las teclas en orden y después Parar.':!macros?'':m?.ajena?'Esta la hizo otro programa. Usa otro lugar de la lista.':
    stepsOf(m).length?'Los números son el orden en que se pulsan.':'Está vacía. Pulsa Grabar, o elige un ejemplo de la izquierda.';
}
const sameMacro=(a,b)=>JSON.stringify(a&&[a.veces,a.pasos])===JSON.stringify(b&&[b.veces,b.pasos]);
function putMacro(next){
  const value=next?.pasos.length?next:null;
  if(!working&&sameMacro(value,macros[macroSlot]))drafts.macros.delete(macroSlot);else drafts.macros.set(macroSlot,value);
  renderList();changed();
}
// Cambia una copia de la macro, si cabe.
function editMacro(change){
  if(!macros){say('Primero hay que leer tus macros. Pulsa Comprobar.');return}
  const now=macroNow();if(now?.ajena){changed();say(macroHelp());return}
  const next={veces:now?.veces??1,pasos:(now?.pasos??[]).map(p=>[...p])};
  change(next);
  if(sizeOf(next.pasos)>macroRoom){changed();say('Ya no caben más pasos en esta macro.');return}
  say('');putMacro(next);
}
const addTap=code=>editMacro(m=>m.pasos.push([code,1,usualPause],[code,0,usualPause]));
function tapMacro(k){
  const usage=usageFrom(k.code);
  if(recording)return;
  if(usage===null){say('Fn no se puede usar en una macro.');return}
  addTap(usage);
}

// Grabar. Solo escucha esta ventana y solo mientras el botón está activo.
function startRecording(){
  if(!macros||macroNow()?.ajena){say(macros?macroHelp():'Primero hay que leer tus macros. Pulsa Comprobar.');return}
  recording={pasos:[],down:new Set(),at:0};say('');changed();
}
function recordStep(code,down){
  const {pasos}=recording,now=performance.now();
  if(pasos.length)pasos.at(-1)[2]=Math.min(60000,Math.max(1,Math.round(now-recording.at)));
  recording.at=now;pasos.push([code,down?1:0,usualPause]);
}
function stopRecording(why=''){
  if(!recording)return;
  for(const code of [...recording.down].reverse())recordStep(code,false); // Ninguna tecla se queda pulsada.
  const {pasos}=recording;recording=null;
  if(pasos.length)editMacro(m=>{m.pasos=pasos});else changed();
  if(why)say(why);
}
addEventListener('keydown',e=>{
  if(!recording)return;
  e.preventDefault();e.stopImmediatePropagation();
  const code=usageFrom(e.code);
  if(code===null||recording.down.has(code))return;
  // Siempre queda sitio para soltar lo que esté pulsado.
  if(sizeOf(recording.pasos)+4*(recording.down.size+3)>macroRoom){stopRecording('La macro está llena, así que dejé de grabar.');return}
  recording.down.add(code);recordStep(code,true);changed();
},true);
addEventListener('keyup',e=>{
  if(!recording)return;
  e.preventDefault();e.stopImmediatePropagation();
  const code=usageFrom(e.code);
  if(recording.down.delete(code)){recordStep(code,false);changed()}
},true);
addEventListener('blur',()=>stopRecording('Dejé de grabar porque saliste de esta ventana.'));

// En el dibujo, cada tecla lleva el orden en que se pulsa.
function drawMacro(){
  const order=new Map();let n=0;
  for(const [code,down] of stepsOf(macroNow()))if(down)order.set(code,[...(order.get(code)??[]),++n]);
  for(const k of items){
    const at=order.get(usageFrom(k.code));
    k.b.dataset.note=!at?'':at.length>3?at.slice(0,2).join(' ')+'…':at.join(' ');k.display=at?'#ffcb47':'#000000';
    k.b.title=keyName(k)+(at?': se pulsa en el paso '+at.join(', '):'');k.b.classList.remove('chosen','draft');
  }
  painter.paint();
}
// Una tecla que se pulsa y se suelta seguido es un solo paso. Si no, va aparte cuándo se pulsa y cuándo se suelta.
function showSteps(pasos){
  const chips=[],chip=(text,title,cut,kind='')=>{
    const b=document.createElement('button');b.textContent=text;b.title=title;b.className=kind;b.disabled=Boolean(recording);b.onclick=()=>editMacro(cut);chips.push(b);
  };
  pasos.forEach(([code,down,wait],i)=>{
    const next=pasos[i+1],whole=down&&next?.[0]===code&&!next[1];
    if(!down&&pasos[i-1]?.[0]===code&&pasos[i-1][1]){/* Ya salió con el anterior. */}
    else{
      const mate=down?pasos.findIndex((p,j)=>j>i&&p[0]===code&&!p[1]):pasos.findLastIndex((p,j)=>j<i&&p[0]===code&&p[1]);
      chip(stepName(code)+(whole?'':down?' ↓':' ↑'),'Quitar este paso',m=>{m.pasos=m.pasos.filter((_,j)=>j!==i&&j!==mate)});
    }
    if(wait>=longPause)chip((wait/1000).toLocaleString('es',{maximumFractionDigits:1})+' s','Quitar esta pausa',m=>{m.pasos[i][2]=usualPause},'pause');
  });
  const at=[...$('maSteps').children].indexOf(document.activeElement);
  $('maSteps').replaceChildren(...chips);
  if(at>=0)(chips[Math.min(at,chips.length-1)]??$('maRecord')).focus(); // Quien va con el teclado sigue donde estaba.
  if(recording)$('maSteps').scrollTop=$('maSteps').scrollHeight;
}
function showMacro(){
  const m=macroNow(),pasos=stepsOf(m),free=Boolean(macros)&&!m?.ajena,some=pasos.length>0;
  $('maRecord').textContent=recording?'Parar':some?'Grabar de nuevo':'Grabar';$('maRecord').setAttribute('aria-pressed',Boolean(recording));$('maRecord').disabled=!free;
  $('maAdd').disabled=!free||Boolean(recording);$('maAdd').value='';
  if(document.activeElement!==$('maName'))$('maName').value=prefs.macros[macroSlot];
  $('maName').placeholder='Macro '+(macroSlot+1);
  showSteps(pasos);show('maEmpty',!some);
  $('maEmpty').textContent=recording?'Te escucho. Pulsa Parar con el mouse cuando termines.':!macros?'Conecta el teclado y pulsa Comprobar.':macroHelp();
  $('maClear').disabled=!some||!free||Boolean(recording);
  const veces=m?.veces??1,waits=new Set(pasos.map(p=>p[2])),same=waits.size===1?[...waits][0]:null;
  for(const id of ['maTimes','maPause'])$(id).disabled=!some||!free||Boolean(recording);
  $('maTimes').value=veces;$('maTimesText').textContent=some?times(veces):'';
  $('maPause').value=same??usualPause;$('maPauseText').textContent=!some?'':same===null?'Varias':same+' ms';
  $('maUse').disabled=!macros?.[macroSlot]||m?.ajena||drafts.macros.has(macroSlot)||Boolean(recording);
  $('maUse').title=drafts.macros.has(macroSlot)?'Primero guarda la macro':'';
  // En qué teclas está, si ya se leyeron.
  const used=keys?items.filter(k=>[keys.acciones[k.slot],keys.fn?.[k.slot]].some(a=>a&&isMacro(a)&&a[2]===macroSlot)).map(keyName):[];
  $('maWhere').textContent=!some||recording?'':drafts.macros.has(macroSlot)?'Primero pulsa Guardar.':!keys?'':used.length?'La usas con: '+used.slice(0,4).join(', ')+'.':'Falta elegir con qué tecla se usa.';
  $('maUse').classList.toggle('primary',!$('maUse').disabled&&!used.length);
  $('keysDiscard').disabled=!pending();
}
$('maRecord').onclick=()=>recording?stopRecording():startRecording();
$('maAdd').append(new Option('Añadir',''),...[...mouseNames].map(([code,name])=>new Option(name,code)),new Option('Pausa de medio segundo','pausa'));
$('maAdd').onchange=()=>{
  const value=$('maAdd').value;if(!value)return;
  if(value!=='pausa')addTap(Number(value));
  else if(!macroNow()?.pasos.length){say('La pausa va después de una tecla. Añade primero la tecla.');changed()}
  else editMacro(m=>{const last=m.pasos.at(-1);last[2]=Math.min(60000,(last[2]<longPause?0:last[2])+500)});
};
$('maName').oninput=()=>{prefs.macros[macroSlot]=$('maName').value.trim().slice(0,24);renderList();changed()};
$('maClear').onclick=()=>editMacro(m=>{m.pasos=[]});
$('maTimes').oninput=()=>editMacro(m=>{m.veces=Number($('maTimes').value)});
$('maPause').oninput=()=>editMacro(m=>{for(const p of m.pasos)p[2]=Number($('maPause').value)});
$('maUse').onclick=()=>{const n=macroSlot;openTab('teclas');placing=n;changed();say('Toca en el dibujo la tecla que va a usar «'+macroName(n)+'».')};

// Teclado real: leer, guardar y volver atrás. Las mismas reglas que con las teclas.
async function loadMacros(){
  if(macros||working||checking||kb.conexion!=='ready')return;
  working='Leyendo tus macros';macrosProblem='';showKeyboard();
  try{takeMacros(await call('macros.consultar'))}catch(e){macrosProblem=e.message}
  finally{working='';if(tab==='macros'){renderList();changed()}else showKeyboard()}
  again();
}
function takeMacros(r){
  macrosProblem=r.problema?(r.sinVerificar?'No se pudo comprobar el resultado. ':'')+r.problema+(r.sinVerificar?' La copia de antes sigue guardada. Pulsa Comprobar.':''):'';
  macros=r.macros??null;
  if(macros)for(const [n,m] of drafts.macros)if(sameMacro(m,macros[n]))drafts.macros.delete(n);
  if(!r.problema)macrosBackup=r.respaldo;
  if(macros){prefs.llenas=macros.map(m=>Boolean(m&&!m.ajena));keepPrefs()}
}
async function sendMacros(label,op,data,done){
  const sent=new Map(drafts.macros);
  working=label;showKeyboard();
  let r;
  try{r=await call(op,data)}catch(e){r={problema:e.message,sinVerificar:true}}
  const before=macros;takeMacros(r);working='';
  if(!r.problema){settleDraft(drafts.macros,sent);say(done)}
  else{say('');if(!macros&&!r.sinVerificar)macros=before}
  if(tab==='macros'){renderList();changed()}else showKeyboard();
  again();
}
async function saveMacros(){
  const list=[...drafts.macros].sort((a,b)=>a[0]-b[0]);
  const lines=list.map(([n,m])=>macroName(n)+': '+(m?(taps(m.pasos)===1?'1 pulsación':taps(m.pasos)+' pulsaciones')+', '+times(m.veces)+'.':'queda vacía. Las teclas que la usan dejarán de hacer algo.'));
  if(!await ask({title:list.length===1?'¿Guardar esta macro?':'¿Guardar estas '+list.length+' macros?',buttons:[['Cancelar',null],['Guardar en el teclado',true,true]],
    text:[...lines,'','Algunos juegos en línea castigan las macros: úsalas donde se permitan. Antes se guarda una copia de las que hay ahora. Cierra GearHub y no desconectes el cable.'].join('\n')}))return;
  await sendMacros('Guardando las macros','macros.guardar',{macros:Object.fromEntries(list)},'Macro guardada. Falta un paso: pulsa Ponerla en una tecla.');
}
async function restoreMacros(){
  if(!await ask({title:'¿Volver a las macros de antes?',text:'Recupera las ocho como estaban antes del primer cambio que hiciste con EITO RGB, el '+new Date(macrosBackup).toLocaleDateString('es',{day:'numeric',month:'long',year:'numeric'})+'.'+(pending()?' Lo que tienes sin guardar se descarta.':''),
    buttons:[['Cancelar',null],['Volver a como estaban',true,true]]}))return;
  await sendMacros('Recuperando tus macros','macros.restaurar',{},'Tus macros vuelven a estar como antes.');
}
function macrosState(){
  if(macrosProblem)return ['No se pudo completar',macrosProblem,'warn'];
  if(!macros)return ['Falta leer tus macros','Pulsa Comprobar.','off'];
  if(recording)return ['Grabando','Solo se escucha esta ventana. Pulsa Parar al terminar.','live'];
  const n=pending();
  return n?[n===1?'1 macro sin guardar':n+' macros sin guardar','Pulsa Guardar para llevarla al teclado.','live']:
    ['Macros guardadas en el teclado','Funcionan aunque cierres la app, en los cuatro perfiles.','ok'];
}
