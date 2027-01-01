'use strict';
// La pestaña Teclas: qué hace cada tecla, sola o con Fn. Los símbolos y las teclas para elegir están en simbolos.js.
// Números de tecla de USB, con el nombre que se enseña.
const usages=new Map([
  ...Array.from('ABCDEFGHIJKLMNOPQRSTUVWXYZ',(c,i)=>[4+i,c]),...Array.from('1234567890',(c,i)=>[30+i,c]),
  [41,'Esc'],[40,'Enter'],[42,'Borrar'],[43,'Tab'],[44,'Espacio'],[57,'Bloq Mayús'],[73,'Insert'],[76,'Supr'],[74,'Inicio'],[77,'Fin'],[75,'Re Pág'],[78,'Av Pág'],
  [70,'Impr Pant'],[71,'Bloq Despl'],[72,'Pausa'],[101,'Menú'],[82,'↑'],[81,'↓'],[80,'←'],[79,'→'],
  ...Array.from({length:12},(_,i)=>[58+i,'F'+(i+1)]),...Array.from({length:12},(_,i)=>[104+i,'F'+(i+13)]),
  [45,'-'],[46,'='],[47,'['],[48,']'],[49,'\\'],[51,';'],[52,"'"],[53,'~'],[54,','],[55,'.'],[56,'/'],
  [224,'Ctrl'],[225,'Shift'],[226,'Alt'],[227,'Win'],[228,'Ctrl der.'],[229,'Shift der.'],[230,'Alt Gr'],[231,'Win der.'],
  [83,'Bloq Num'],[84,'Num /'],[85,'Num *'],[86,'Num -'],[87,'Num +'],[88,'Num Enter'],...Array.from('1234567890',(c,i)=>[89+i,'Num '+c]),[99,'Num .']
]);
const usageOf={Escape:41,Enter:40,Backspace:42,Tab:43,Space:44,Minus:45,Equal:46,BracketLeft:47,BracketRight:48,Backslash:49,Semicolon:51,Quote:52,Backquote:53,Comma:54,
  Period:55,Slash:56,CapsLock:57,PrintScreen:70,ScrollLock:71,Pause:72,Insert:73,Home:74,PageUp:75,Delete:76,End:77,PageDown:78,ArrowRight:79,ArrowLeft:80,ArrowDown:81,
  ArrowUp:82,NumLock:83,ContextMenu:101,ControlLeft:224,ShiftLeft:225,AltLeft:226,MetaLeft:227,ControlRight:228,ShiftRight:229,AltRight:230,MetaRight:231};
const usageFrom=code=>usageOf[code]??(/^Key[A-Z]$/.test(code)?code.charCodeAt(3)-61:/^Digit\d$/.test(code)?(code[5]==='0'?39:29+Number(code[5])):
  /^F([1-9]|1[0-2])$/.test(code)?57+Number(code.slice(1)):null);
const media=n=>[3,0,n&255,n>>8];
// Acciones listas para usar: [tema, [nombre, nombre corto, acción], {nota, ficha}].
const ready=[
  ['La laptop',[['Suspender la laptop','Suspender',[2,130,0,0]],['Apagar la laptop','Apagar',[2,129,0,0]],['Bloquear la sesión','Sesión',[0,227,15,0]]],{note:'Apagar o suspender',icon:['apagar','rojo']}],
  ['Sonido',[['Subir volumen','Vol +',media(0xE9)],['Bajar volumen','Vol −',media(0xEA)],['Silenciar','Mudo',media(0xE2)],['Reproducir o pausar','Play',media(0xCD)],
    ['Canción siguiente','Sig.',media(0xB5)],['Canción anterior','Ant.',media(0xB6)],['Detener la música','Stop',media(0xB7)]],{note:'Volumen y pausa',icon:['sonido','turquesa']}],
  ['Atajos',[['Copiar','Copiar',[0,224,6,0]],['Pegar','Pegar',[0,224,25,0]],['Cortar','Cortar',[0,224,27,0]],['Deshacer','Deshacer',[0,224,29,0]],['Rehacer','Rehacer',[0,224,28,0]],['Guardar','Guardar',[0,224,22,0]],['Seleccionar todo','Todo',[0,224,4,0]],['Buscar','Buscar',[0,224,9,0]],
    ['Recortar la pantalla','Recorte',[0,227,225,22]],['Ver el escritorio','Escritorio',[0,227,7,0]],['Cambiar de ventana','Alt Tab',[0,226,43,0]],
    ['Cerrar la ventana','Cerrar',[0,226,61,0]],['Abrir tus archivos','Archivos',[0,227,8,0]],['Lo último que copiaste','Portapapeles',[0,227,25,0]],['Emojis','Emojis',[0,227,55,0]],
    ['Abrir otra vez la pestaña cerrada','Pestaña',[0,224,225,23]],['Administrador de tareas','Tareas',[0,224,225,41]]],{note:'Copiar, pegar, recortar',icon:['copiar','violeta']}],
  ['Más controles',[['Siguiente perfil','Perfil',[8,0,3,0]],['Calculadora','Calc.',media(0x192)],['Navegador','Web',media(0x223)],['Reproductor','Música',media(0x183)],['Subir brillo de pantalla','Brillo +',media(0x6F)],['Bajar brillo de pantalla','Brillo −',media(0x70)]],{note:'Brillo, perfil, web',icon:['mas','gris']}]
];
const readyList=[...ready.flatMap(([,list])=>list),...mouseKeys];
// Lo que ya trae el teclado con Fn. No se ofrece para otras teclas, pero se le pone nombre.
const builtIn=[['Restablecer el teclado','Reset',[10,2,0,0]],['Bloquear la tecla Win','Bloq Win',[10,3,0,0]],['Ahorro de energía','Ahorro',[10,12,0,0]],['Cambiar de efecto','Efecto',[13,1,0,0]],
  ['Subir brillo de las luces','Luz +',[13,2,1,0]],['Bajar brillo de las luces','Luz −',[13,2,2,0]],['Luces más rápidas','Rápido',[13,3,1,0]],['Luces más lentas','Lento',[13,3,2,0]],
  ['Cambiar color de las luces','Color',[13,5,1,0]]];
const isPower=a=>a[0]===2,isMacro=a=>a[0]===9;
// Un programa es Ctrl + Alt + una tecla de F13 a F24 (Programs.cs).
const isProgram=a=>a[0]===0&&a[1]===224&&a[2]===226&&a[3]>=104&&a[3]<=115;
const shortUsage=new Map([[57,'Mayús'],[70,'Impr'],[71,'Despl']]); // Para que quepan encima de una tecla.
function actionName(a,short=false){
  if(equal(a,[0,0,0,0]))return 'Nada';
  const known=[...readyList,...builtIn].find(([,,b])=>equal(a,b));
  if(known)return known[short?1:0];
  if(isProgram(a)){const p=programs.find(p=>p.tecla===a[3]-104);return p?(short?'':'Abrir ')+p.nombre:short?'Programa':'Abrir un programa que ya no está'}
  if(isMacro(a))return macroName(a[2])+(short?'':['',', hasta volver a pulsarla',', mientras la mantienes'][a[1]]??'');
  const sign=signNamed(a);if(sign)return sign.c;
  if(a[0]===0)return a.slice(1).filter(Boolean).map(u=>(short?shortUsage.get(u):null)??usages.get(u)??'tecla '+u).join(short?' ':' + ');
  return a[0]===10&&a[1]===1?'Fn':short?'Especial':a[0]===3?'Control del PC':'Función especial';
}
// Si en el teclado esta tecla ya no hace lo de siempre.
const changedKey=k=>Boolean(keys)&&!equal(keys.acciones[k.slot],whole(keys.fabrica[k.slot]));
const isFactory=slot=>equal(duty(slot),factoryDuty(slot));
function dutyText(v,short=false){
  const a=actionName(v.slice(0,4),short),tap=v.slice(4,8);
  return {[BOTH]:short?actionName(tap,true)+' / '+a:'al tocarla, '+actionName(tap)+'; al mantenerla, '+a,
    [LATCH]:a+(short?' fija':', y se queda pulsada'),[REPEAT]:a+(short?' rep.':', y se repite sola')}[v[ROLE]]??a;
}
const dutyName=(slot,short)=>dutyText(duty(slot),short);

views.teclas={
  pick:()=>{const [slot]=chosen;return placing!==null?'¿En qué tecla la pongo?':slot===undefined?'Primero toca una tecla':'¿Qué hace '+(onFn?'Fn + ':'')+keyName(bySlot.get(slot))+'?'},
  guide:()=>[['Toca una tecla','Elige qué hace','Guarda'],pending()?2:chosen.size?1:0],
  // Cada tema dice con un ejemplo lo que hay dentro. Los símbolos y las teclas se ven dibujados.
  items:()=>[['',[{id:'fabrica',icon:['volver','gris'],name:'Lo de siempre',note:'Como vino de fábrica'},{id:'nada',icon:['nada','gris'],name:'Nada',note:'Para no pulsarla sin querer'}]],
    ...keyThemes(),
    ['Abrir un programa',[...programs.map(p=>({id:programAction(p).join(),name:p.nombre})),{id:'programa',name:'Elegir un programa…'}],{note:'Discord, Steam, tu editor',icon:['abrir','naranja']}],
    ['Usar una macro',[...prefs.llenas.flatMap((full,n)=>full?[{id:'macro-'+n,name:macroName(n)}]:[]),{id:'macro',name:'Crear una macro…'}],{note:'Varias teclas en una',icon:['macro','rosa']}],
    ...ready.map(([group,list,look])=>[group,list.map(([name,,a])=>({id:a.join(),name})),look]),
    ...(onFn?[]:[['Dos cosas en una tecla',recipes,{note:'Al tocar y al mantener',icon:['doble','verde']}]])],
  current:()=>{
    const [slot]=chosen;if(!keys||slot===undefined)return null;
    if(isMacro(action(slot)))return 'macro-'+action(slot)[2];
    const recipe=recipes.find(r=>equal(duty(slot),r.make(slot)));if(recipe)return recipe.id;
    return equal(action(slot),factoryOf(slot))?'fabrica':equal(action(slot),NOTHING)?'nada':action(slot).join();
  },
  choose:id=>{
    if(id==='programa'){pickProgram();return}
    if(id==='macro'){openTab('macros');return}
    const recipe=recipes.find(r=>r.id===id);
    if(recipe)changeDuty(recipe.make);
    else assign(slot=>id==='fabrica'?factoryOf(slot):id==='nada'?NOTHING:id.startsWith('macro-')?[9,macroMode(Number(id.slice(6))),Number(id.slice(6)),0]:id.split(',').map(Number));
  },
  title:()=>onFn?'Teclas con Fn':'Teclas',text:()=>''
};

// Por qué no se puede cambiar esta tecla, o nada.
function locked(slot){
  if(slot===fnSlot)return 'Fn no se cambia: sin ella perderías las funciones del teclado, como los efectos de luz.';
  const known=[held(slot),tapped(slot)].every(a=>[0,1,2,3,8,9].includes(a[0]));
  return [NORMAL,BOTH,LATCH,REPEAT].includes(role(slot))&&(known||role(slot)===NORMAL)?'':'Esta tecla tiene una función especial puesta con GearHub. Quítala allí para poder cambiarla aquí.';
}
const snapped=slot=>keys.ajustes[slot][PARTNER]>=0||setting(slot)[PARTNER]>=0;
// Cambia todo lo que hace la tecla elegida, si se puede.
function changeDuty(make){
  const [slot]=chosen;
  if(!keys)return;
  if(slot===undefined){say('Primero pulsa en el dibujo la tecla que quieres cambiar.');return}
  if(locked(slot)){say(locked(slot));return}
  let v=make(slot);
  if(onFn)v=whole(v.slice(0,4));
  const plain=v[0]===0&&!equal(v.slice(0,4),NOTHING)&&!isProgram(v);
  if(v[ROLE]===BOTH&&isPower(v.slice(4))){say('Apagar o suspender solo puede ir en Mantener, para que no pase por un roce.');return}
  if(v[ROLE]===BOTH&&equal(v.slice(0,8),[...NOTHING,...NOTHING])){say('Una de las dos funciones tiene que hacer algo.');return}
  say('');
  if([LATCH,REPEAT].includes(v[ROLE])&&!plain){v[ROLE]=NORMAL;say('Eso no puede quedarse pulsado, así que la tecla funciona de forma normal.')}
  // Una macro usa la tecla entera. Apagar o suspender, al revés: con la tecla sola hay que mantenerla.
  if(!onFn&&v[ROLE]===BOTH&&(isMacro(v)||isMacro(v.slice(4))))v=whole(isMacro(v)?v.slice(0,4):v.slice(4,8));
  if(!onFn&&isPower(v)){
    if(v[ROLE]!==BOTH){v=[...v.slice(0,4),...keys.fabrica[slot],BOTH,1000];half='held';say('Hay que mantenerla 1 segundo, para que no pase por un roce. Al tocarla sigue haciendo lo de siempre.')}
    v[TIME]=Math.max(500,v[TIME]);
  }
  if(v[ROLE]!==NORMAL&&snapped(slot)){say('Esta tecla usa SnapKey. Quítaselo y guarda en Pulsación, y después dale otra función.');return}
  if(v[ROLE]!==BOTH){v.splice(4,4,...NOTHING);v[TIME]=0}else v[TIME]=Math.min(1000,Math.max(100,v[TIME]||200));
  put('teclas',slot,v);
}
// Cambia la acción que se está eligiendo.
const assign=make=>changeDuty(slot=>{const v=[...duty(slot)];v.splice(start(slot),4,...make(slot));return v});
const recipes=[
  {id:'mantener',name:'Solo si la mantienes',note:'Un roce no hace nada',make:slot=>[...keys.fabrica[slot],...NOTHING,BOTH,200]},
  {id:'escctrl',name:'Esc y Ctrl',note:'Tocar: Esc. Mantener: Ctrl',make:()=>[0,0,224,0,0,0,41,0,BOTH,200]}
];

// Abre el tema de la lista donde está lo que hace ahora la tecla.
function openCurrent(){const box=$('list').querySelector('[aria-current=true]')?.closest('details');if(box)box.open=true}

function showDuty(){
  const [slot]=chosen,on=Boolean(keys)&&slot!==undefined,k=bySlot.get(slot),free=on&&!locked(slot),a=on?action(slot):NOTHING,r=on?role(slot):NORMAL;
  const macro=on&&isMacro(held(slot)),program=on&&isProgram(a)&&programs.find(p=>p.tecla===a[3]-104);
  $('taAlone').setAttribute('aria-checked',!onFn);$('taWithFn').setAttribute('aria-checked',onFn);
  $('taWithFn').disabled=!keys?.fn;$('taWithFn').title=keys&&!keys.fn?'Tu teclado está en modo Mac. Pásalo a Windows para cambiar esto.':'';
  show('taEmpty',!on);show('taIdeas',Boolean(keys));
  for(const b of $('taIdeas').children)b.hidden=b.dataset.fn==='1'?!keys?.fn||!writing.signos.length:onFn;
  for(const part of document.querySelectorAll('.needsKey'))part.hidden=!on;
  $('taFirst').textContent=keys?'Toca en el dibujo la tecla que quieres cambiar':working?'Leyendo tus teclas':'Conecta el teclado para cambiar sus teclas';
  $('taThen').textContent=keys?'Después eliges a la izquierda qué hace. Nada cambia en tu teclado hasta que pulses Guardar.':working?'':'Usa el cable y pulsa Comprobar, abajo a la derecha.';
  const both=r===BOTH&&!macro,outs=!on?[]:both?[tapped(slot),held(slot)].map(a=>actionName(a,true)):[dutyName(slot,true)||keyName(k)];
  $('taShow').replaceChildren(...on?turnsInto((onFn?'Fn + ':'')+keyName(k),outs[0]):[],...(both?[keycap(outs[1],'new')]:[]));
  setExample('taShow',on?keyMoments(macro?macroModes.findIndex(m=>m[0]===a[1])+10:r):[]);
  $('taShow').classList.toggle('same',on&&isFactory(slot));
  $('taName').textContent=on?(onFn?'Fn + ':'Tecla ')+keyName(k):'';
  show('taDrop',Boolean(program));showModes(macro?macroModes:onFn?[]:keyModes,macro?held(slot)[1]:r,free&&(macro||!snapped(slot)));
  $('taNow').textContent=!on?'':locked(slot)||(r===BOTH?'Al tocarla: '+actionName(tapped(slot))+'. Al mantenerla: '+actionName(held(slot))+'.':'Hace: '+dutyName(slot)+(isFactory(slot)?', lo de siempre.':'.'));
  show('taHalves',r===BOTH);show('taHoldRow',r===BOTH);show('taRoleNote',r!==BOTH);
  if(r===BOTH){
    $('taTap').textContent='Tocar: '+actionName(tapped(slot),true);$('taHeld').textContent='Mantener: '+actionName(held(slot),true);
    $('taTap').setAttribute('aria-checked',half==='tap');$('taHeld').setAttribute('aria-checked',half==='held');
    $('taHold').value=duty(slot)[TIME];$('taHoldText').textContent=duty(slot)[TIME]+' ms';
    for(const id of ['taTap','taHeld','taHold'])$(id).disabled=!free;
  }
  $('taRoleNote').textContent=macro?(prefs.tipos[a[2]]==='repetir'&&a[1]!==2?'Esta macro repite una tecla: va mejor Mientras la mantienes.':'Los pasos se cambian en la pestaña Macros.'):onFn?(on&&equal(a,[10,2,0,0])?'Borra los ajustes del teclado. Si te preocupa pulsarla sin querer, ponle Nada.':'Con Fn, la tecla funciona mientras la pulsas.'):on&&snapped(slot)?'Usa SnapKey. Para darle otra función, quítaselo primero en Pulsación.':
    {[LATCH]:'Un toque la deja pulsada y otro la suelta. Sirve para correr o agacharte sin sostenerla.',[REPEAT]:'Un toque la deja repitiendo y otro la para. Algunos juegos no lo permiten.'}[r]??'Funciona mientras la pulsas.';
  const parts=a[0]===0?a.slice(1).filter(Boolean):[],last=parts.at(-1),mods=parts.slice(0,-1);
  for(const [id,usage] of modifiers){$(id).checked=mods.includes(usage);$(id).disabled=!free||!last||(mods.length>=2&&!mods.includes(usage))}
  $('taCatch').disabled=!free;
  $('taTyping').textContent=writing.idioma?'Los símbolos son los de tu Windows: '+writing.idioma+'.':'';
  $('taReset').disabled=!free||isFactory(slot);
  $('taCatch').textContent=catching?'Pulsa ahora la tecla…':'Elegir pulsándola';$('taCatch').setAttribute('aria-pressed',catching);
}
// Cómo se porta la tecla, para el dibujo de arriba. Con una macro: mientras se mantiene, una vez o hasta otro toque.
function keyMoments(way){
  const blink=(held,text)=>Array.from({length:5},()=>[[130,held+'out',text],[110,held,text]]).flat();
  return {
    [BOTH]:[[700,'',''],[260,'press first','La tocas'],[700,'first','La tocas'],[500,'',''],[600,'press','La mantienes'],[1100,'press second','La mantienes'],[600,'','']],
    [LATCH]:[[700,'',''],[220,'press out','Un toque y se queda'],[1300,'out','Un toque y se queda'],[220,'press','Otro y se suelta'],[900,'','Otro y se suelta']],
    [REPEAT]:[[700,'',''],[130,'press out','Un toque y se repite'],...blink('','Un toque y se repite'),[220,'press','Otro y para'],[900,'','Otro y para']],
    10:[[700,'',''],...blink('press ','Mientras la mantienes'),[1000,'','La sueltas y para']],
    11:[[700,'',''],[220,'press out','Un toque'],[500,'out','Un toque'],[1000,'','']],
    12:[[700,'',''],[130,'press out','Un toque y no para'],...blink('','Un toque y no para'),[220,'press','Otro y para'],[900,'','Otro y para']]
  }[way]??[[700,'',''],[700,'press out',''],[1000,'','']];
}
addExample('taShow','teclas');
const modifiers=[['taCtrl',224],['taShift',225],['taAlt',226],['taWin',227]];
function useKey(usage,mods){
  mods=mods.filter(m=>m!==usage);
  const list=usage>=224&&mods.length>1?mods.slice(0,1):mods.slice(0,2);
  assign(()=>list.length===2?[0,...list,usage]:[0,list[0]??0,usage,0]);
  changed();
}
// Ctrl, Shift, Alt y Win se suman a la tecla que ya hace. Alt Gr se conserva: es parte de algunos símbolos.
for(const [id] of modifiers)$(id).onchange=()=>{
  const parts=action([...chosen][0]).slice(1).filter(Boolean),last=parts.pop();
  if(last)useKey(last,[...modifiers.filter(m=>$(m[0]).checked).map(m=>m[1]),...parts.filter(u=>!modifiers.some(m=>m[1]===u))]);
};
$('taReset').onclick=()=>{changeDuty(factoryDuty);changed()};
// Cómo funciona la tecla o su macro: [valor, nombre, ficha].
const keyModes=[[NORMAL,'Normal',['tecla','gris']],[BOTH,'Tocar y mantener',['doble','verde']],[LATCH,'Se queda pulsada',['fija','oro']],[REPEAT,'Se repite sola',['bucle','naranja']]];
const macroModes=[[2,'Mientras la mantienes',['bucle','oro']],[0,'Una vez por toque',['tecla','gris']],[1,'Hasta otro toque',['fija','rosa']]];
function showModes(list,now,free){
  const focused=$('taModes').contains(document.activeElement);
  $('taModes').replaceChildren(...list.map(([value,name,icon])=>{
    const b=makeButton('',()=>pickMode(value),'option');b.append(tile(...icon),name);b.dataset.value=value;b.disabled=!free;
    b.setAttribute('role','radio');b.setAttribute('aria-checked',value===now);return b;
  }));
  if(focused)$('taModes').querySelector('[aria-checked=true]')?.focus();
}
function pickMode(r){
  const [slot]=chosen;
  if(isMacro(held(slot))){changeDuty(()=>whole([9,r,held(slot)[2],0]));changed();return}
  // Al pasar a dos funciones, lo de ahora queda para tocarla y falta elegir lo de mantenerla.
  changeDuty(slot=>{const now=duty(slot),a=now[ROLE]===BOTH&&r!==BOTH?tapped(slot):held(slot);return r===BOTH?[0,0,224,0,...a,BOTH,200]:[...a,...NOTHING,r,0]});
  half=r===BOTH?'held':'tap';
  if(r===BOTH&&role(slot)===BOTH)say('Elige en la lista qué hace al mantenerla.');
  changed();
}
// Ideas para empezar: la tecla y lo que haría. Un clic lo deja preparado, sin guardar.
const ideas=[['Digit2','@',true],['Comma','<',true],['Period','>',true],['CapsLock',[0,0,224,0]],['F9',media(0xE2)],['F10',[0,227,225,22]]];
function useIdea(code,act,fn=false){
  seeLayer(fn);toggleKey(items.find(k=>k.code===code));assign(()=>typeof act==='string'?signAction(signOf.get(act)):act);changed();openCurrent();
  if(pending())say('Preparado. Pulsa Guardar si te gusta, o Descartar cambios.');
}
function showIdeas(){
  const printedOnes=$('taPrinted');
  $('taIdeas').replaceChildren(...ideas.filter(([,act])=>typeof act!=='string'||signOf.has(act)).map(([code,act,fn])=>{
    const b=makeButton('',()=>useIdea(code,act,fn));
    b.append(...turnsInto((fn?'Fn + ':'')+keyName(items.find(k=>k.code===code)),typeof act==='string'?act:actionName(act)));b.dataset.fn=fn?1:0;return b;
  }),printedOnes);
}
// Con Fn, cada tecla escribe lo que trae dibujado. Solo usa las que están libres.
function usePrinted(){
  seeLayer(true);if(!keys?.fn)return;
  const free=printedSigns().filter(([slot])=>!locked(slot)&&equal(held(slot),NOTHING));
  for(const [slot,act] of free)put('teclas',slot,whole(act));
  changed();say(free.length?'Preparadas '+free.length+' teclas. Mira el dibujo: con Fn, cada una escribe ese símbolo. Pulsa Guardar si te gusta.':'Esas teclas ya hacen algo con Fn, así que no cambié ninguna.');
}
$('taPrinted').onclick=usePrinted;
const seeLayer=fn=>{if(onFn===fn||fn&&!keys?.fn)return;onFn=fn;catching=false;half='tap';say('');renderList();changed()};
$('taAlone').onclick=()=>seeLayer(false);
$('taWithFn').onclick=()=>seeLayer(true);
$('taTap').onclick=()=>{half='tap';changed()};
$('taHeld').onclick=()=>{half='held';changed()};
$('taHold').oninput=()=>{const n=Number($('taHold').value);changeDuty(slot=>{const v=[...duty(slot)];v[TIME]=n;return v});changed()};
// Solo escucha esta ventana y solo mientras el botón está activo. No guarda lo que se pulsa.
let catching=false;
$('taCatch').onclick=()=>{catching=!catching;changed()};
addEventListener('keydown',e=>{
  if(!catching||tab!=='teclas')return;
  e.preventDefault();e.stopImmediatePropagation();
  const usage=usageFrom(e.code);
  if(usage===null||usage>=224)return; // Ctrl, Shift, Alt y Win esperan a la otra tecla o a soltarse.
  catching=false;
  const sign=e.getModifierState('AltGraph'); // Windows cuenta Alt Gr como Ctrl y Alt a la vez.
  useKey(usage,[[sign,230],[e.ctrlKey&&!sign,224],[e.shiftKey,225],[e.altKey&&!sign,226],[e.metaKey,227]].filter(m=>m[0]).map(m=>m[1]));
},true);
addEventListener('keyup',e=>{
  if(!catching||tab!=='teclas')return;
  e.preventDefault();const usage=usageFrom(e.code);
  if(usage>=224){catching=false;useKey(usage,[])}
},true);

