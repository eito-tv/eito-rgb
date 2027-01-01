'use strict';
// La pestaña Macros: pasos que el teclado repite solo. Se preparan aquí y al teclado solo llegan al guardar.
// Una macro es {veces, pasos}; null es vacía. Las clases de macro y cómo se leen están en recetas.js.
let macros=null,macrosBackup=null,macrosProblem='',macroSlot=0;
let recording=null; // Mientras se graba: los pasos, las teclas que siguen pulsadas y el momento del último.
let newKind=null,pieceAt=-1; // La clase recién elegida, si la macro todavía es de otra, y el paso que se está retocando.
const macroCount=8;
const macroName=n=>prefs.macros[n]||'Macro '+(n+1);
const macroNow=(n=macroSlot)=>drafts.macros.has(n)?drafts.macros.get(n):macros?.[n]??null;
const times=n=>n===1?'1 vez':n+' veces';
const waitText=ms=>ms<100?ms+' ms':(ms/1000).toLocaleString('es',{maximumFractionDigits:2})+' s';
function kindOf(n){
  const m=macroNow(n),chosen=prefs.tipos[n];
  if(!m||m.ajena)return m?'':chosen;
  const reads=id=>kinds.find(k=>k.id===id)?.read(m.pasos);
  return [chosen,'repetir','texto'].find(reads)??'pasos'; // «aaaaaaaa» también parece una tecla que se repite: manda lo que eligió.
}
const kindNow=()=>recording?'pasos':newKind??kindOf(macroSlot);
// Lo que se enseña: nada mientras la clase elegida sea otra que la de sus pasos.
const shownSteps=()=>recording?.pasos??(newKind?[]:macroNow()?.pasos??[]);
// Cómo conviene usarla: la que repite, mientras se mantiene. Las demás, una vez.
const macroMode=n=>prefs.tipos[n]==='repetir'?2:0;
function macroNote(n){
  const m=macroNow(n);
  if(!macros||!m)return macros?'Vacía':'';
  if(m.ajena)return 'De otro programa';
  const kind=kindOf(n),repeat=kind==='repetir'&&readRepeat(m.pasos),count=piecesOf(m.pasos).length;
  return (repeat?'Repite '+stepName(repeat.tecla)+', '+repeat.veces+' por segundo':kind==='texto'?'Escribe «'+readText(m.pasos).texto+'»':count===1?'1 paso':count+' pasos')+(m.veces>1?', '+times(m.veces):'');
}
const allSlots=[...Array(macroCount).keys()],isFree=n=>!macroNow(n)&&!drafts.macros.has(n)&&!prefs.macros[n];
// Las que tienen algo y un solo lugar libre, que es la nueva.
function macroRows(){
  const free=allSlots.filter(isFree),next=free.includes(macroSlot)?macroSlot:free[0];
  return [...allSlots.filter(n=>!free.includes(n)).map(n=>({id:n,icon:[n+1,macroNow(n)?'oro':'gris'],name:macroName(n),note:macroNote(n)})),
    ...(next===undefined?[]:[{id:next,icon:['mas','verde'],name:'Nueva macro',note:free.length===1?'Queda 1 lugar':'Quedan '+free.length+' lugares'}])];
}
views.macros={
  list:'Tus macros',items:()=>[['',macroRows()],...samples],
  guide:()=>[['Elige qué hace','Guarda','Ponla en una tecla'],!shownSteps().length||recording?0:drafts.macros.has(macroSlot)?1:2],
  current:()=>macroSlot,choose:id=>{stopRecording();stopTrial();newKind=null;pieceAt=-1;say('');if(typeof id==='string')useSample(id);else macroSlot=id},
  title:()=>isFree(macroSlot)?'Nueva macro':macroName(macroSlot),text:()=>''
};
const sampleOf=id=>samples.flatMap(([,list])=>list).find(s=>s.id===id);
function useSample(id){
  if(!macros){say('Primero hay que leer tus macros. Pulsa Comprobar.');return}
  const {name,tipo,pasos}=sampleOf(id),empty=[macroSlot,...allSlots].find(n=>!macroNow(n));
  if(empty===undefined){say('Tus ocho macros están llenas. Vacía una para probar esta.');return}
  macroSlot=empty;prefs.macros[empty]=name;prefs.tipos[empty]=tipo;
  putMacro({veces:1,pasos:pasos()});say('«'+name+'» está lista. Pulsa Probarla para ver si te convence, y después Guardar.');
}
function macroHelp(){
  const m=macroNow(),kind=kindNow();
  if(!macros)return '';
  if(recording)return 'Grabando: pulsa las teclas en orden y después Parar.';
  if(m?.ajena&&!newKind)return 'Esta la hizo otro programa. Usa otro lugar de la lista.';
  return {repetir:'Toca en el dibujo la tecla que se repite.',texto:'Escribe abajo el texto. El dibujo enseña las teclas que se pulsan.',pasos:'Graba, o toca las teclas en orden. Los números son ese orden.'}[kind]??'Elige abajo qué quieres que haga, o usa una que ya viene hecha.';
}
const sameMacro=(a,b)=>JSON.stringify(a&&[a.veces,a.pasos])===JSON.stringify(b&&[b.veces,b.pasos]);
function putMacro(next){
  stopTrial();
  const value=next?.pasos.length?next:null;
  if(!working&&sameMacro(value,macros[macroSlot]))drafts.macros.delete(macroSlot);else drafts.macros.set(macroSlot,value);
  renderList();changed();
}
// Pone otros pasos, si caben, y se queda con la clase que se estaba viendo.
function editMacro(change){
  if(!macros){say('Primero hay que leer tus macros. Pulsa Comprobar.');return}
  if(macroNow()?.ajena&&!newKind){changed();say(macroHelp());return}
  const kind=kindNow()||'pasos',next={veces:newKind?1:macroNow()?.veces??1,pasos:(recording?[]:shownSteps()).map(p=>[...p])};
  change(next);
  if(sizeOf(next.pasos)>macroRoom){changed();say('No cabe más en esta macro.');return}
  say('');prefs.tipos[macroSlot]=kind;newKind=null;putMacro(next);
}
// Cambia la clase. Lo que había no se pierde: sigue ahí hasta que pones algo nuevo.
function pickKind(id){
  stopRecording();stopTrial();pieceAt=-1;
  const m=macroNow(),fits=!m||!m.ajena&&kinds.find(k=>k.id===id).read(m.pasos);
  newKind=fits?null:id;if(fits)prefs.tipos[macroSlot]=id;
  $('maChat').checked=textStart.chat;$('maSend').checked=textStart.enviar; // Si ya hay un texto, se ve lo suyo.
  say('');renderList();changed();
}
const repeatNow=()=>readRepeat(shownSteps())??repeatStart;
const editRepeat=change=>{const next={...repeatNow(),...change};if(next.tecla!==null)editMacro(m=>{m.veces=1;m.pasos=buildRepeat(next)})};
const textNow=()=>readText(shownSteps())??textStart;
function editText(change){
  const next={...textNow(),chat:$('maChat').checked,enviar:$('maSend').checked,...change},wrong=unwritable(next.texto),asked=next.texto;
  next.texto=[...asked].filter(c=>!wrong.includes(c)).join('');
  while(sizeOf(buildText(next))>macroRoom)next.texto=[...next.texto].slice(0,-1).join('');
  editMacro(m=>{m.veces=1;m.pasos=next.texto.trim()?buildText(next):[]});
  if(wrong.length)say('Tu teclado no puede escribir '+wrong.map(c=>'«'+c+'»').join(', ')+'.');
  else if(next.texto!==asked)say('No cabe más: el teclado guarda unas 50 letras por macro.');
  return next.texto;
}
function tapMacro(k){
  if(recording)return;
  const code=usageFrom(k.code),kind=kindNow();
  if(code===null){say('Fn no se puede usar en una macro.');return}
  if(kind==='repetir')editRepeat({tecla:code});
  else if(kind==='texto')say('Escribe el texto en el cuadro de abajo.');
  else editMacro(m=>m.pasos.push(...tapOf(code)));
}

// Grabar. Solo escucha esta ventana y solo mientras el botón está activo.
function startRecording(){
  if(!macros||macroNow()?.ajena&&!newKind){say(macros?macroHelp():'Primero hay que leer tus macros. Pulsa Comprobar.');return}
  stopTrial();pieceAt=-1;recording={pasos:[],down:new Set(),at:0};say('');changed();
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
  if(pasos.length){newKind=newKind&&'pasos';prefs.tipos[macroSlot]='pasos';editMacro(m=>{m.pasos=pasos})}else changed();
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

const lineTime=2000; // Lo que se dibuja de una macro que repite, en milisegundos.
// Cuándo se pulsa y se suelta cada tecla, en milisegundos. La que repite se enseña como si la mantuvieras un rato.
function timeline(){
  const taps=[],open=new Map();let at=0;
  for(const [code,down,wait] of shownSteps()){
    if(down)open.set(code,at);else if(open.has(code)){taps.push({code,from:open.get(code),to:at});open.delete(code)}
    at+=wait;
  }
  const end=taps.at(-1)?.to??0,until=kindNow()==='repetir'?Math.min(end,lineTime):end;
  return {taps:taps.filter(t=>t.from<until),until};
}

// En el dibujo, cada tecla lleva el orden en que se pulsa. Al verla, se encienden las que tocan.
function drawMacro(down=null){
  const order=new Map(),repeat=readRepeat(shownSteps());let n=0;
  for(const [code,pressed] of shownSteps())if(pressed)order.set(code,[...(order.get(code)??[]),++n]);
  for(const k of items){
    const code=usageFrom(k.code),at=order.get(code),now=down?.includes(code);
    k.b.dataset.note=!at?'':repeat?repeat.veces+' /s':at.length>3?at.slice(0,2).join(' ')+'…':at.join(' ');
    k.display=now?'#ffcb47':down||!at?'#000000':'#b8862a';
    k.b.title=keyName(k)+(!at?'':repeat?': se repite '+repeat.veces+' veces por segundo':': se pulsa en el paso '+at.join(', '));k.b.classList.remove('chosen','draft');
  }
  painter.paint();
}
function showTimeline(){
  const {taps,until}=timeline(),repeat=readRepeat(shownSteps()),place=ms=>ms/Math.max(until,1)*100+'%';
  $('maLine').replaceChildren(...taps.map(t=>{
    const block=document.createElement('i');block.style.left=place(t.from);block.style.width=place(Math.max(t.to-t.from,until/90));block.title=stepName(t.code);return block;
  }));
  if(repeat?.espera){const gap=document.createElement('span');gap.style.left=place(taps[0].to);gap.style.width=place(repeat.espera);$('maLine').append(gap)}
  $('maLineText').textContent=!taps.length?'Aquí verás en qué momento se pulsa cada tecla.':
    repeat?'Un toque corto: una vez. Si la mantienes'+(repeat.espera?' más de '+waitText(repeat.espera):'')+', no para hasta que la sueltas.':'Tarda '+waitText(until)+'.';
}

for(const {id,name,note,icon} of kinds){
  const b=makeButton('',()=>pickKind(id),'option'),label=document.createElement('span');
  label.append(name,Object.assign(document.createElement('small'),{textContent:note}));b.append(tile(...icon),label);b.dataset.id=id;b.setAttribute('role','radio');$('maKinds').append(b);
}
function showPieces(pieces,free){
  const at=[...$('maSteps').children].indexOf(document.activeElement);
  if(pieceAt>=pieces.length)pieceAt=-1;
  $('maSteps').replaceChildren(...pieces.flatMap((p,i)=>{
    const b=makeButton(p.name,()=>{pieceAt=pieceAt===i?-1:i;changed()});b.title='Cambiar este paso';b.disabled=!free;b.setAttribute('aria-pressed',pieceAt===i);
    return p.wait>=longPause&&i<pieces.length-1?[b,Object.assign(document.createElement('span'),{textContent:waitText(p.wait)})]:[b];
  }));
  if(at>=0)($('maSteps').children[Math.min(at,$('maSteps').children.length-1)]??$('maRecord')).focus?.(); // Quien va con el teclado sigue donde estaba.
  if(recording)$('maSteps').scrollTop=$('maSteps').scrollHeight;
  const piece=pieces[pieceAt];show('maTools',Boolean(piece));
  $('maLeft').disabled=pieceAt<=0;$('maRight').disabled=pieceAt>=pieces.length-1;
  if(piece){$('maWait').value=piece.wait;$('maWaitText').textContent=waitText(piece.wait)}
}
function showMacro(){
  const m=macroNow(),pasos=shownSteps(),kind=kindNow(),busy=Boolean(recording),free=Boolean(macros)&&!busy&&(!m?.ajena||Boolean(newKind)),some=pasos.length>0;
  for(const b of $('maKinds').children){b.disabled=!macros||busy;b.setAttribute('aria-checked',b.dataset.id===kind)}
  for(const part of document.querySelectorAll('#maBody [data-kind]'))part.hidden=part.dataset.kind!==kind;
  show('maStart',!kind);show('maReady',Boolean(macros)&&!m?.ajena);$('maStartText').textContent=!macros?'Conecta el teclado y pulsa Comprobar.':m?.ajena?macroHelp():'Elige a la izquierda qué quieres que haga, o usa una que ya viene hecha:';
  if(document.activeElement!==$('maName'))$('maName').value=prefs.macros[macroSlot];
  $('maName').placeholder='Macro '+(macroSlot+1);
  if(kind==='repetir'){
    const now=repeatNow();
    $('maKey').textContent=now.tecla===null?'?':stepName(now.tecla);$('maKeyText').textContent=now.tecla===null?'Toca una tecla del dibujo.':'Para cambiarla, toca otra en el dibujo.';
    $('maClick').value=mouseNames.has(now.tecla)?now.tecla:'';$('maClick').disabled=!free;
    for(const id of ['maGrace','maRate'])$(id).disabled=!free||now.tecla===null;
    $('maGrace').value=now.espera;$('maGraceText').textContent=now.espera?waitText(now.espera):'Nada';$('maRate').value=now.veces;$('maRateText').textContent=now.veces+' por s';
  }else if(kind==='texto'){
    const now=textNow();
    if(document.activeElement!==$('maText'))$('maText').value=now.texto;
    if(some){$('maChat').checked=now.chat;$('maSend').checked=now.enviar}
    for(const id of ['maText','maChat','maSend'])$(id).disabled=!free;
    $('maRoom').value=sizeOf(pasos)/macroRoom;
  }else if(kind==='pasos'){
    $('maRecord').textContent=busy?'Parar':some?'Regrabar':'Grabar';$('maRecord').setAttribute('aria-pressed',busy);$('maRecord').disabled=!free&&!busy;
    $('maAdd').disabled=!free;$('maAdd').value='';$('maEven').disabled=!free||!some||pasos.every(p=>p[2]===usualPause);
    showPieces(piecesOf(pasos),free);
    show('maEmpty',!some||pieceAt<0);$('maEmpty').textContent=busy?'Te escucho. Pulsa Parar con el mouse cuando termines.':some?'Toca un paso para moverlo, quitarlo o cambiar su espera.':'Pulsa Grabar y haz las teclas, o tócalas en el dibujo.';
  }
  $('maClear').disabled=!free||!m||Boolean(newKind);
  showTimeline();
  const veces=m?.veces??1;show('maTimesRow',kind!=='repetir');$('maTimes').disabled=!free||!some;$('maTimes').value=veces;$('maTimesText').textContent=some?times(veces):'';
  // En qué teclas está, si ya se leyeron, y en cuál queda mejor: la que repite, en su misma tecla.
  const used=usedKeys().map(keyName),own=ownKey();
  const ready=Boolean(macros?.[macroSlot])&&!m?.ajena&&!drafts.macros.has(macroSlot)&&!newKind&&!busy;
  $('maUse').disabled=$('maOther').disabled=!ready;show('maOther',Boolean(own)&&!used.length);
  $('maUse').textContent=used.length?'Usarla en otra tecla':own?'Ponerla en '+keyName(own):'Ponerla en una tecla';
  $('maWhere').textContent=!some||busy?'':drafts.macros.has(macroSlot)?'Primero pulsa Guardar, abajo a la derecha.':used.length?'La usas con: '+used.slice(0,4).join(', ')+'.':keys?'Falta elegir con qué tecla se usa.':'';
  $('maUse').classList.toggle('primary',ready&&!used.length);showTrial();
  $('keysDiscard').disabled=!pending();
}
for(const s of samples[0][1]){
  const b=makeButton('',()=>chooseItem(s.id),'option');b.append(tile(...s.icon),s.name);$('maReady').append(b);
}
// Las teclas que ya la usan en el teclado, si se leyeron.
const usedKeys=()=>keys?items.filter(k=>[keys.acciones[k.slot],keys.fn?.[k.slot]].some(a=>a&&isMacro(a)&&a[2]===macroSlot)):[];
const ownKey=()=>{const repeat=readRepeat(shownSteps());return repeat&&items.find(k=>usageFrom(k.code)===repeat.tecla)};
$('maClick').append(new Option('o un clic',''),...[...mouseNames].map(([code,name])=>new Option(name,code)));
$('maClick').onchange=()=>{if($('maClick').value)editRepeat({tecla:Number($('maClick').value)})};
$('maGrace').oninput=()=>editRepeat({espera:Number($('maGrace').value)});
$('maRate').oninput=()=>editRepeat({veces:Number($('maRate').value)});
$('maText').oninput=()=>{const kept=editText({texto:$('maText').value});if(kept!==$('maText').value)$('maText').value=kept};
$('maChat').onchange=$('maSend').onchange=()=>{if(shownSteps().length)editText({})};
$('maRecord').onclick=()=>recording?stopRecording():startRecording();
$('maAdd').append(new Option('Añadir clic',''),...[...mouseNames].map(([code,name])=>new Option(name,code)));
$('maAdd').onchange=()=>{const code=Number($('maAdd').value);if(code)editMacro(m=>m.pasos.push(...tapOf(code)))};
$('maEven').onclick=()=>editMacro(m=>{for(const p of m.pasos)p[2]=usualPause});
// Cambia el orden o el contenido de los trozos y vuelve a unirlos.
function editPieces(change){
  editMacro(m=>{
    const parts=piecesOf(m.pasos).map(p=>m.pasos.slice(p.from,p.to));
    change(parts);m.pasos=parts.flat().map(p=>[...p]);
  });
}
const movePiece=by=>{const to=pieceAt+by;editPieces(parts=>{[parts[pieceAt],parts[to]]=[parts[to],parts[pieceAt]]});pieceAt=to;changed()};
$('maLeft').onclick=()=>movePiece(-1);$('maRight').onclick=()=>movePiece(1);
$('maTwice').onclick=()=>editPieces(parts=>parts.splice(pieceAt,0,parts[pieceAt]));
$('maCut').onclick=()=>{const at=pieceAt;pieceAt=-1;editPieces(parts=>parts.splice(at,1))};
$('maWait').oninput=()=>editPieces(parts=>{parts[pieceAt].at(-1)[2]=Number($('maWait').value)});
$('maName').oninput=()=>{prefs.macros[macroSlot]=$('maName').value.trim().slice(0,24);renderList();changed()};
$('maClear').onclick=()=>{pieceAt=-1;prefs.tipos[macroSlot]='';putMacro(null);say('Vacía. Pulsa Guardar para borrarla del teclado.')};
$('maTimes').oninput=()=>editMacro(m=>{m.veces=Number($('maTimes').value)});
// Lleva la macro a Teclas: directo a su tecla, o a la que se toque después.
function placeMacro(k){
  const n=macroSlot;openTab('teclas');placing=n;changed();
  if(k)whenRead(()=>toggleKey(k));
}
$('maUse').onclick=()=>{const own=ownKey();placeMacro($('maOther').hidden?null:own)};
$('maOther').onclick=()=>placeMacro(null);

// Teclado real: leer, guardar y volver atrás. Las mismas reglas que con las teclas.
async function loadMacros(){
  if(macros||working||checking||kb.conexion!=='ready')return;
  working='Leyendo tus macros';macrosProblem='';showKeyboard();
  try{takeMacros(await call('macros.consultar'))}catch(e){macrosProblem=e.message}
  finally{working='';if(tab==='macros'){renderList();changed()}else showKeyboard()}
  runAfterRead();again();
}
function takeMacros(r){
  macrosProblem=r.problema?(r.sinVerificar?'No se pudo comprobar el resultado. ':'')+r.problema+(r.sinVerificar?' La copia de antes sigue guardada. Pulsa Comprobar.':''):'';
  macros=r.macros??null;
  if(macros)for(const [n,m] of drafts.macros)if(sameMacro(m,macros[n]))drafts.macros.delete(n);
  if(!r.problema)macrosBackup=r.respaldo;
  if(macros){macros.forEach((m,n)=>{if(m&&!m.ajena&&!drafts.macros.has(n))prefs.tipos[n]=kindOf(n)});prefs.llenas=macros.map(m=>Boolean(m&&!m.ajena));keepPrefs()}
}
async function sendMacros(label,op,data,done){
  const sent=new Map(drafts.macros);
  working=label;showKeyboard();
  let r;
  try{r=await call(op,data)}catch(e){r={problema:e.message,sinVerificar:true}}
  const before=macros;takeMacros(r);working='';
  if(!r.problema){settleDraft(drafts.macros,sent);endTrial();say(done)} // Ya probada y guardada, toca ponerla en una tecla.
  else{say('');if(!macros&&!r.sinVerificar)macros=before}
  if(tab==='macros'){renderList();changed()}else showKeyboard();
  again();
}
async function saveMacros(){
  const list=[...drafts.macros].sort((a,b)=>a[0]-b[0]);
  const lines=list.map(([n,m])=>macroName(n)+': '+(m?macroNote(n)+'.':'queda vacía. Las teclas que la usan dejarán de hacer algo.'));
  if(!await ask({title:list.length===1?'¿Guardar esta macro?':'¿Guardar estas '+list.length+' macros?',buttons:[['Cancelar',null],['Guardar en el teclado',true,true]],
    text:[...lines,'','Algunos juegos en línea castigan las macros: úsalas donde se permitan. Antes se guarda una copia de las que hay ahora. Cierra GearHub y no desconectes el cable.'].join('\n')}))return;
  await sendMacros('Guardando las macros','macros.guardar',{macros:Object.fromEntries(list)},'Guardada en el teclado. Falta un paso: elegir con qué tecla se usa.');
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
