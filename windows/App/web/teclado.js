'use strict';
// Zona del teclado real. Solo lo cambian los botones de abajo y el aviso de guardar o recuperar, siempre con un clic de la persona.
let kb={conexion:'unknown',luz:'unknown',vivo:'off'},checking=false,working='',changedWhileBusy=false;
let live=null; // Qué está mostrando la luz en vivo: {tab, name, leds}.
const reduced=matchMedia('(prefers-reduced-motion: reduce)').matches;

const shownSlot=()=>kb.modo?.[0]===13?kb.modo[3]>>4:-1;
const lightName=mode=>mode?modeName(mode):'la luz de antes';
function modeLeds(mode){
  if(!mode)return [];
  const {id,brillo,opcion,color}=readMode(mode),effect=effectOf(id);
  if(id===13)return pictures()?ledsFrom(asSeen(pictures()[opcion])):[];
  return effect?ledsFrom(effectStill(effect,{brillo,opcion:effect.options?opcion:0,color:effect.color===false?null:color})):[];
}

const texts={
  original:s=>[lightName(s.modo),'Es la luz que ya tenía tu teclado.'],
  ours:s=>[lightName(s.modo),'Se queda puesta aunque cierres la app o apagues la PC.'],
  chosenOutside:s=>[lightName(s.modo),'La elegiste con el teclado o con GearHub.'],
  alreadyRestored:s=>[lightName(s.modo),'Ya es la luz de antes. Pulsa Volver a la luz de antes para terminar.'],
  incomplete:()=>['Una foto se quedó a medias','Pulsa Volver a la luz de antes para recuperar todo.'],
  unsupportedMode:()=>['No se puede copiar la luz actual','Después no se podría recuperar. Cambia de efecto con el teclado y pulsa Comprobar.'],
  otherProfile:s=>['La copia es de otro perfil','Se hizo en el perfil '+(s.respaldo?.perfil??'anterior')+' y ahora usas el '+s.perfil+'. Vuelve a ese perfil y pulsa Comprobar.'],
  damagedBackup:()=>['No se puede leer tu copia','No se cambiará nada en el teclado. Si tienes una copia, ábrela con Importar.'],
  unverified:s=>['No se sabe si funcionó',s.problema+' Tu copia sigue guardada. Pulsa Comprobar.']
};
const troubles={absent:'Sin teclado',multiple:'Hay más de un teclado',incompatible:'Teclado no compatible',busy:'El teclado está ocupado',failed:'No se pudo completar'};
// Título, explicación y tono de lo que pasa ahora.
function stateNow(){
  const s=kb;
  if(working)return [working,'No desconectes el cable.','busy'];
  if(checking)return ['Comprobando el teclado','Solo lo mira. No cambia nada.','busy'];
  if(inKeys()&&s.vivo!=='left'){const own=keysState();if(own)return own}
  if(s.vivo==='waiting')return ['En vivo, esperando al teclado','Conecta el cable y seguirá solo.','warn'];
  if(s.vivo==='left')return ['El teclado se quedó esperando una luz en vivo','La app se cerró antes de tiempo. Pulsa el botón y vuelve: '+lightName(s.modo)+'.','warn'];
  if(s.vivo==='on'&&live)return [live.name,'Puedes minimizar la app. Al detener o cerrar vuelve: '+lightName(s.modo)+'.','live'];
  if(s.conexion==='absent')return ['Sin teclado','Conéctalo con el cable. Mientras, puedes probar todo en el dibujo.','off'];
  if(s.conexion==='ready'||s.luz==='unverified')return [...texts[s.luz](s),{ours:'ok',original:'ready',chosenOutside:'ready',alreadyRestored:'ready'}[s.luz]??'warn'];
  return [troubles[s.conexion]??'Teclado sin comprobar',s.problema??'',s.conexion==='unknown'?'off':'warn'];
}
const effectBytes=()=>{
  const e=effectOf(prefs.efecto.id),{velocidad,brillo,opcion,color}=prefs.efecto,single=e.color!==false&&!prefs.efecto.arcoiris;
  return {id:e.id,velocidad,brillo,opcion:e.options?opcion:0,color:single?toLight(color):null};
};
// Los 80 colores de un diseño, como cantidad de luz.
const lightOf=leds=>Uint8Array.from(leds.flatMap(([,c])=>rgb(toLight(c))));
function alreadyThere(){
  if(!kb.modo||kb.vivo!=='off')return false;
  if(inGradient())return shownSlot()>0&&Boolean(pictures())&&equal(pictures()[shownSlot()],lightOf(gradientLeds(prefs.efecto)));
  if(tab==='memoria')return shownSlot()===memorySlot;
  const m=effectBytes(),speed=effectOf(m.id).speed===false?kb.modo[1]:4-m.velocidad,light=!m.color||m.color==='#ffffff'?[250,255,250]:rgb(m.color);
  return tab==='efectos'&&[m.id,speed,m.brillo,m.opcion<<4|(m.color?7:8),...light].every((v,i)=>v===kb.modo[i]);
}
function showKeyboard(){
  const [title,text,tone]=stateNow(),free=!checking&&!working,on=kb.vivo==='on'||kb.vivo==='waiting',mine=on&&live?.tab===tab;
  document.querySelector('footer').dataset.tone=tone;
  $('stateTitle').textContent=title;$('stateText').textContent=text;$('stateText').title=text;
  drawLeds($('shown'),on&&live?live.leds:modeLeds(kb.modo),128);
  $('check').disabled=!free;
  show('restore',Boolean(kb.respaldo)&&!on);$('restore').disabled=!free||!kb.puedeRestaurar;
  if(inKeys()||tab==='probar')show('restore',false);
  show('restoreKeys',inKeys()&&Boolean(keysBackup()));$('restoreKeys').disabled=!free;
  show('similar',tab==='disenos'&&(animated()||design.backdrop&&design.effect==='mix'||!dirty()&&Boolean(moves[selected])));
  show('stop',kb.vivo!=='off');$('stop').disabled=!free;$('stop').textContent=kb.vivo==='left'?'Recuperar la luz':'Detener';
  if(tab==='probar'){show('apply',false);$('apply').disabled=true;return}
  if(tab==='perfiles'||tab==='macros'){
    const here=tab==='perfiles'&&profileNow()===kb.perfil,n=pending();
    show('apply',true);$('apply').textContent=tab==='macros'?(n>1?'Guardar '+n+' macros':'Guardar'):here?'Ya está puesto':'Usar este perfil';
    $('apply').disabled=!free||kb.conexion!=='ready'||here||(tab==='macros'&&(!macros||!n||Boolean(recording)));
    return;
  }
  if(inKeys()){
    const n=pending(),wrong=tab==='pulsacion'&&[...drafts.pulsacion.values()].some(trouble);
    show('apply',true);$('apply').textContent=n>1?'Guardar '+n+' teclas':'Guardar';
    $('apply').disabled=!free||!keys||!n||wrong||kb.conexion!=='ready';
    return;
  }
  const there=alreadyThere(),empty=tab==='memoria'&&(!pictures()||isDark(pictures()[memorySlot]));
  show('apply',!mine);
  $('apply').textContent=tab==='efectos'?(there?'Ya está puesto':inGradient()?'Guardar en el teclado…':'Poner este efecto'):tab==='memoria'?(there?'Se está mostrando':'Mostrar en el teclado'):tab==='disenos'?'Guardar en el teclado…':'Poner en el teclado';
  $('apply').disabled=!free||!kb.puedeEscribir||there||empty;
}
// Tras leer el teclado también cambian las miniaturas de Memoria.
function showAll(){
  showKeyboard();
  if(tab==='memoria'||tab==='perfiles')renderList();
  if(tab==='memoria')changed();
  if(inKeys())changed();
}
async function check(){
  if(checking||working||$('operation').open){changedWhileBusy=true;return}
  stopRecording(); // Con el teclado fuera, lo grabado se queda como cambio sin guardar.
  checking=true;showKeyboard();
  try{kb=await call('teclado.consultar')}
  catch(e){kb={conexion:'failed',luz:'unknown',vivo:kb.vivo,problema:e.message}}
  finally{checking=false;settleLive();keys=macros=null;keysProblem=macrosProblem='';showAll()}
  await loadKeys();
  again();
}
// Al terminar algo: vuelve a leer si hubo cambios, o lee lo que pide la pestaña que se abrió entre tanto. Un fallo no se repite solo.
const again=()=>{
  if(changedWhileBusy){changedWhileBusy=false;check()}
  else if(!(tab==='macros'?macrosProblem:keysProblem))loadKeys();
};
function settleLive(){
  if(kb.vivo==='off'||kb.vivo==='left')live=null;
  else live??={tab:'',name:'Luz en vivo',leds:[]};
}
$('check').onclick=check;
document.addEventListener('backupchange',check);
on('conexion',check);

// Una orden al teclado que no necesita aviso: un efecto, una imagen ya guardada o la luz en vivo.
async function order(label,op,data){
  working=label;showKeyboard();
  try{kb=await call(op,data)}
  catch(e){kb={...kb,conexion:'failed',luz:'unknown',problema:e.message}}
  finally{working='';settleLive();showAll()}
  again();
}

// Luz en vivo: movimiento, música o pantalla. Mientras el teclado muestra esta pestaña, cada cambio que haces aquí se ve también en él.
const liveNow=()=>({tab,name:'En vivo: '+view().list.toLowerCase()+', '+itemName().toLowerCase(),
  leds:ledsFrom(stillNow())});
let pushing=null;
function pushLive(){
  if(!live||live.tab!==tab||working)return;
  live=liveNow();showKeyboard();
  pushing??=setTimeout(async()=>{
    pushing=null;
    if(live?.tab!==tab)return;
    try{await call('vivo.cambiar',view().content())}catch(e){say(e.message)}
  },50);
}
async function startLive(){
  const next=liveNow();
  live=next;
  await order('Empezando la luz en vivo','vivo.empezar',view().content());
  if(!live)return;
  live=next;showKeyboard();$('stop').focus();
  pushLive(); // Lo que hayas cambiado mientras empezaba.
}
on('vivo',({estado,motivo})=>{
  if(motivo)say(motivo);
  if(working)return; // La respuesta de la orden en curso trae el estado completo.
  kb.vivo=estado;settleLive();showKeyboard();
  if(estado==='off')check();
});
$('apply').onclick=e=>{
  if(!e.isTrusted)return;
  if(inKeys())({macros:saveMacros,perfiles:useProfile}[tab]??saveKeys)();
  else if(tab==='disenos'||inGradient())openOperation(false);
  else if(tab==='efectos')order('Poniendo el efecto','teclado.efecto',effectBytes());
  else if(tab==='memoria')order('Mostrando la foto '+(memorySlot+1),'teclado.mostrar',{patron:memorySlot});
  else startLive();
};
$('stop').onclick=e=>{if(e.isTrusted)order(kb.vivo==='left'?'Recuperando la luz':'Deteniendo la luz en vivo','vivo.detener')};
document.addEventListener('designchange',()=>{if(tab==='disenos')showKeyboard()});
$('restoreKeys').onclick=e=>{if(e.isTrusted)(tab==='macros'?restoreMacros:restoreKeys)()};
// Lo que más se parece al diseño y sí se mueve en el teclado: con fondo arcoíris, el efecto propio; con otros, sus colores en Movimiento.
$('similar').onclick=()=>{
  const {effect,direction,mix}=design,own=dirty()?null:moves[selected];
  if(own){
    Object.assign(prefs.movimiento,{estilo:own[0],arcoiris:false,colores:own[1],wasd:Boolean(own[2]),velocidad:own[3]??5});
    motionLooks=new Map();openTab('movimiento');say('Es lo que más se parece a tu diseño y sí se mueve. Pulsa Poner en el teclado.');return;
  }
  if(effect==='mix')moveColors(mix.colors,'Son los colores de tu diseño, moviéndose en todo el teclado. Pulsa Poner en el teclado.');
  else if(['rainbow','rings','spiral'].includes(effect)){
    const fx=prefs.efecto;fx.mezcla=null;
    fx.id={rings:11,spiral:15}[effect]??4;fx.opcion=direction==='left'?1:0;fx.arcoiris=true;
    openTab('efectos');say('Este efecto mueve todo el teclado y se queda aunque cierres la app. Pulsa Poner este efecto.');
  }else{
    prefs.movimiento.estilo=effect==='pulse'?'respirar':'mezcla';
    openTab('movimiento');$('moDesign').onclick();say('Son los colores de tu diseño, moviéndose en todo el teclado. Pulsa Poner en el teclado.');
  }
};
$('restore').onclick=()=>openOperation(true);
$('folder').onclick=()=>call('carpeta.abrir').catch(failed);
$('memStore').onclick=()=>openOperation(false,memorySlot);
$('memEdit').onclick=()=>{
  const seen=ledsFrom(asSeen(pictures()[memorySlot])),name=slotName(memorySlot).toLowerCase();
  openTab('disenos');
  change(()=>{
    design.brightness=100;design.signature.enabled=false;design.paint=true;
    design.fixed=Object.fromEntries(items.map((k,i)=>[k.code,seen[i][1]]));
  },'Ya puedes retocar la '+name+'. Tu teclado sigue igual.');
};

// Aviso para guardar una imagen o volver a la luz de antes. Lee el teclado, pide un permiso y espera el clic.
let permit=null,pixels=null,opRun=0,opSlot=4;
let opWhat=null; // Lo que se guarda: el diseño abierto o el degradado de Efectos, con su nombre, y si en la pantalla se mueve.
const line=text=>{const li=document.createElement('li');li.textContent=text;return li};
function preview(){
  const leds=ledsOf(stillOf(opWhat.design,$('opPhase').value/100));
  pixels=lightOf(leds);
  show('opMoment',opWhat.design===design&&movingBackground());
  drawLeds($('opImage'),leds,Math.min(560,innerWidth-140));
}
$('opPhase').oninput=preview;
function showSlots(){
  const all=pictures();
  $('opSlots').replaceChildren(...all.map((picture,n)=>{
    const b=document.createElement('button'),label=document.createElement('span');
    label.textContent=n+1+(n===0?', no se cambia':isDark(picture)?', vacía':'');
    b.setAttribute('role','radio');b.setAttribute('aria-checked',n===opSlot);b.disabled=n===0;b.title=slotName(n);
    b.append(thumb(ledsFrom(asSeen(picture)),88),label);
    b.onclick=()=>{opSlot=n;showSlots();$('opSlots').children[n].focus()};
    return b;
  }));
  const dark=isDark(pixels),ours=kb.respaldo?.patrones.some(p=>p.patron===opSlot),empty=isDark(all[opSlot]);
  $('opNote').textContent=dark?'Está todo apagado. Sube el brillo o elige otros colores.':
    opWhat.moves?'En el teclado queda quieto, como esta foto. Si lo quieres con movimiento, usa Movimiento o Efectos.':'Así quedará en tu teclado.';
  $('opList').replaceChildren(
    line(empty?'La foto '+(opSlot+1)+' está vacía.':ours?'Cambia la foto '+(opSlot+1)+', que guardaste antes.':
      'La foto '+(opSlot+1)+' ya tiene algo. Primero se guarda una copia en tu PC.'),
    line('Si no te gusta, pulsa Volver a la luz de antes.'),
    line('Cierra GearHub y no desconectes el cable. Tarda unos segundos.'));
  $('opConfirm').disabled=dark||!permit;
}
async function openOperation(restoring,slot=4){
  const run=++opRun,dialog=$('operation'),confirm=$('opConfirm');
  opWhat=inGradient()?{name:gradientName(),design:gradientOf(prefs.efecto),moves:false}:{name:nameOf(selected),design,moves:!isStill(design)&&animated()};
  permit=null;opSlot=slot;confirm.dataset.restoring=restoring?'1':'';
  $('opTitle').textContent=restoring?'Volver a la luz de antes':'Guardar «'+opWhat.name+'» en el teclado';
  $('opResult').textContent='';$('opNote').textContent='Leyendo el teclado…';$('opList').replaceChildren();$('opSlots').replaceChildren();
  show('opChoice',false);show('opProgress',false);show('opImage',!restoring);show('opMoment',false);show('opConfirm',true);show('opSlots',!restoring);
  confirm.disabled=true;confirm.textContent=restoring?'Volver a la luz de antes':'Guardar';
  $('opCancel').disabled=false;$('opCancel').textContent='Cancelar';
  if(!restoring){$('opPhase').value=Math.round((running||!phase?stillPhase:phase)*100)%100;preview()}
  if(!dialog.open)dialog.showModal();
  working='Leyendo el teclado';showKeyboard();
  let r;
  try{r=await call('teclado.preparar',{restaurar:restoring})}
  catch(e){r={estado:{conexion:'failed',luz:'unknown',vivo:kb.vivo,problema:e.message}}}
  kb=r.estado;working='';settleLive();showKeyboard();
  if(run!==opRun||!dialog.open)return;
  if(!r.permiso){
    const [title,text]=kb.conexion==='ready'?texts[kb.luz](kb):[troubles[kb.conexion]??'No se pudo comprobar',kb.problema];
    $('opNote').textContent=title+'. '+text;show('opConfirm',false);show('opSlots',false);$('opCancel').textContent='Cerrar';
    return;
  }
  permit=r.permiso;
  if(!restoring)showSlots();
  else{
    const {modo,patrones}=kb.respaldo,outside=kb.luz==='chosenOutside';
    $('opNote').textContent=outside?'':'Vuelve: '+lightName(modo)+'.';
    show('opChoice',outside);
    $('opKeepText').textContent='Dejar el que tienes ahora: '+lightName(kb.modo);$('opOriginalText').textContent='Volver al de antes: '+lightName(modo);
    $('opList').replaceChildren(...patrones.map(p=>line('Foto '+(p.patron+1)+': '+(isDark(decode(p.antes))?'queda vacía, como estaba.':'vuelve la que tenía.'))),
      line('Cierra GearHub y no desconectes el cable. Tarda unos segundos.'));
    confirm.disabled=false;
  }
  if(!confirm.disabled)confirm.focus();
}
function closeOperation(){
  if($('opCancel').disabled)return;
  opRun++;permit=null;$('operation').close();
  call('teclado.cancelar').catch(()=>{});showAll();again();
}
$('opCancel').onclick=closeOperation;
$('operation').oncancel=e=>{e.preventDefault();closeOperation()};
$('opConfirm').onclick=async e=>{
  if(!e.isTrusted||!permit)return;
  const restoring=Boolean($('opConfirm').dataset.restoring),permiso=permit;
  permit=null;$('opConfirm').disabled=$('opCancel').disabled=true;
  $('opNote').textContent='No desconectes el cable.';$('opList').replaceChildren();$('opResult').textContent='';
  show('opChoice',false);show('opMoment',false);show('opSlots',false);show('opProgress',true);
  $('opProgress').querySelector('progress').value=0;$('opProgress').querySelector('span').textContent='';
  working=restoring?'Recuperando la luz de antes':'Guardando la foto';showKeyboard();
  try{
    kb=await call(restoring?'teclado.restaurar':'teclado.guardar',
      restoring?{permiso,conservarModo:$('opKeep').checked}:{permiso,patron:opSlot,colores:encode(pixels)});
  }catch(e){kb={conexion:'failed',luz:'unverified',vivo:'off',problema:e.message}}
  working='';settleLive();
  const good=kb.conexion==='ready'&&(restoring?!kb.respaldo:shownSlot()===opSlot);
  const [title,text]=kb.conexion==='ready'||kb.luz==='unverified'?texts[kb.luz](kb):[troubles[kb.conexion]??'No se pudo completar',kb.problema];
  $('opTitle').textContent=good?(restoring?'Volvió la luz de antes':'Listo, ya está en tu teclado'):title;
  $('opNote').textContent=good?(restoring?'Ahora está: '+lightName(kb.modo)+'.':'Quedó en la foto '+(opSlot+1)+'.'):text;
  show('opProgress',false);show('opConfirm',false);show('opImage',good&&!restoring);
  if(good&&!restoring)drawLeds($('opImage'),modeLeds(kb.modo),Math.min(560,innerWidth-140));
  $('opCancel').disabled=false;$('opCancel').textContent='Cerrar';$('opCancel').focus();showKeyboard();
};
on('progreso',p=>{
  const bar=$('opProgress').querySelector('progress');bar.max=p.total;bar.value=p.paso-.5;
  $('opProgress').querySelector('span').textContent=p.texto;
});
on('ocupado',()=>{
  const text='Espera a que termine. Cerrar ahora dejaría la luz a medias.';
  if($('operation').open)$('opResult').textContent=text;else say(text);
});
$('pause').addEventListener('click',()=>{playing=prefs.animar=running;keepPrefs()});

// Arranque: carga los archivos, abre la última pestaña y el último diseño, y consulta el teclado una vez.
(async()=>{
  let first=true;
  try{
    const r=await call('inicio');
    const broken=[...r.danados];
    for(const {nombre,texto} of r.perfiles){
      try{profiles.set(nombre,parseProfile(JSON.parse(texto)))}catch{broken.push(nombre)}
    }
    $('simulated').hidden=!r.simulador;$('guide').hidden=r.guiaVista;
    $('version').textContent='Versión '+r.version;
    first=!r.pagina;readPrefs(r.pagina);
    running=playing=prefs.animar??!reduced;
    selected=presets.has(r.ultimo)||profiles.has(r.ultimo)?r.ultimo:':fijo';
    design=presets.get(selected)?.[1]()??structuredClone(profiles.get(selected));
    savedJSON=JSON.stringify(design);
    options();openTab(prefs.tab);
    say(broken.length?'No se pudieron leer: '+broken.join(', ')+'. Siguen en la carpeta sin cambios.':tab==='disenos'?pausedNote():'');
  }catch(e){openTab('disenos');say('No se pudieron cargar los diseños. '+e.message)}
  document.body.classList.remove('loading');
  await check();
  // La primera vez, Efectos empieza por el que ya usabas.
  const known=[kb.modo,kb.respaldo?.modo].find(m=>m&&effectOf(m[0]));
  if(first&&known){
    const {id,velocidad,brillo,opcion,color:own}=readMode(known);
    Object.assign(prefs.efecto,{id,mezcla:null,velocidad,brillo,opcion:Math.min(opcion,(effectOf(id).options?.length??1)-1),arcoiris:!own},own?{color:own}:{});
    keepPrefs();
  }
})();
