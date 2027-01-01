'use strict';
// Las pestañas Pulsación (cuánto hay que pulsar cada tecla) y Teclas (qué hace cada una, sola o con Fn).
// Macros y Perfiles usan la misma barra de abajo: están en macros.js y perfiles.js.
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
const usageGroups=[['Letras',4,29],['Números',30,39],['Teclas especiales',40,44],['Teclas especiales',57,57],['Teclas especiales',70,82],['Teclas especiales',101,101],
  ['F1 a F12',58,69],['F13 a F24, para atajos de programas',104,115],['Signos',45,56],['Ctrl, Shift, Alt y Win',224,231],['Teclado numérico',83,99]];
const usageOf={Escape:41,Enter:40,Backspace:42,Tab:43,Space:44,Minus:45,Equal:46,BracketLeft:47,BracketRight:48,Backslash:49,Semicolon:51,Quote:52,Backquote:53,Comma:54,
  Period:55,Slash:56,CapsLock:57,PrintScreen:70,ScrollLock:71,Pause:72,Insert:73,Home:74,PageUp:75,Delete:76,End:77,PageDown:78,ArrowRight:79,ArrowLeft:80,ArrowDown:81,
  ArrowUp:82,NumLock:83,ContextMenu:101,ControlLeft:224,ShiftLeft:225,AltLeft:226,MetaLeft:227,ControlRight:228,ShiftRight:229,AltRight:230,MetaRight:231};
const usageFrom=code=>usageOf[code]??(/^Key[A-Z]$/.test(code)?code.charCodeAt(3)-61:/^Digit\d$/.test(code)?(code[5]==='0'?39:29+Number(code[5])):
  /^F([1-9]|1[0-2])$/.test(code)?57+Number(code.slice(1)):null);
const media=n=>[3,0,n&255,n>>8];
// Acciones listas para usar: [nombre, nombre corto, acción].
const ready=[
  ['La laptop',[['Suspender la laptop','Suspender',[2,130,0,0]],['Apagar la laptop','Apagar',[2,129,0,0]],['Bloquear la sesión','Sesión',[0,227,15,0]]],'Apagar o suspender',['apagar','rojo']],
  ['Sonido',[['Subir volumen','Vol +',media(0xE9)],['Bajar volumen','Vol −',media(0xEA)],['Silenciar','Mudo',media(0xE2)],['Reproducir o pausar','Play',media(0xCD)],
    ['Canción siguiente','Sig.',media(0xB5)],['Canción anterior','Ant.',media(0xB6)],['Detener la música','Stop',media(0xB7)]],'Volumen y pausa',['sonido','turquesa']],
  ['Atajos',[['Copiar','Copiar',[0,224,6,0]],['Pegar','Pegar',[0,224,25,0]],['Cortar','Cortar',[0,224,27,0]],['Deshacer','Deshacer',[0,224,29,0]],['Guardar','Guardar',[0,224,22,0]],
    ['Recortar la pantalla','Recorte',[0,227,225,22]],['Ver el escritorio','Escritorio',[0,227,7,0]],['Cambiar de ventana','Alt Tab',[0,226,43,0]],
    ['Administrador de tareas','Tareas',[0,224,225,41]]],'Copiar, pegar, recortar',['copiar','violeta']],
  ['Más controles',[['Siguiente perfil','Perfil',[8,0,3,0]],['Calculadora','Calc.',media(0x192)],['Navegador','Web',media(0x223)],['Reproductor','Música',media(0x183)],['Subir brillo de pantalla','Brillo +',media(0x6F)],['Bajar brillo de pantalla','Brillo −',media(0x70)]],'Brillo, perfil, web',['mas','gris']]
];
const readyList=ready.flatMap(([,list])=>list);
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
views.teclas={
  pick:()=>{const [slot]=chosen;return placing!==null?'¿En qué tecla la pongo?':slot===undefined?'Primero toca una tecla':'¿Qué hace '+(onFn?'Fn + ':'')+keyName(bySlot.get(slot))+'?'},
  guide:()=>[['Toca una tecla','Elige qué hace','Guarda'],pending()?2:chosen.size?1:0],
  // Cada tema dice con un ejemplo lo que hay dentro.
  items:()=>[['',[{id:'otra',icon:['tecla','oro'],name:'Ser otra tecla',note:'Por ejemplo, Caps como Ctrl'},{id:'fabrica',icon:['volver','gris'],name:'Lo de siempre',note:'Como vino de fábrica'},{id:'nada',icon:['nada','gris'],name:'Nada',note:'Para no pulsarla sin querer'}]],
    ['Abrir un programa',[...programs.map(p=>({id:programAction(p).join(),name:p.nombre})),{id:'programa',name:'Elegir un programa…'}],'Discord, Steam, tu editor',['abrir','naranja']],
    ['Usar una macro',[...prefs.llenas.flatMap((full,n)=>full?[{id:'macro-'+n,name:macroName(n)}]:[]),{id:'macro',name:'Crear una macro…'}],'Varias teclas en una',['macro','rosa']],
    ...ready.map(([group,list,...more])=>[group,list.map(([name,,a])=>({id:a.join(),name})),...more]),
    ...(onFn?[]:[['Dos cosas en una tecla',recipes,'Al tocar y al mantener',['doble','verde']]])],
  current:()=>{
    const [slot]=chosen;if(!keys||slot===undefined)return null;
    if(isMacro(action(slot)))return 'macro-'+action(slot)[2];
    const recipe=recipes.find(r=>equal(duty(slot),r.make(slot)));if(recipe)return recipe.id;
    return equal(action(slot),factoryOf(slot))?'fabrica':equal(action(slot),NOTHING)?'nada':action(slot).join();
  },
  choose:id=>{
    if(id==='programa'){pickProgram();return}
    if(id==='macro'){openTab('macros');return}
    if(id==='otra'){const [slot]=chosen;if(slot===undefined||locked(slot))changeDuty(duty);else{catching=true;say('Pulsa ahora en tu teclado la tecla que quieres que escriba, o búscala abajo.')}return}
    const recipe=recipes.find(r=>r.id===id);
    if(recipe)changeDuty(recipe.make);
    else assign(slot=>id==='fabrica'?factoryOf(slot):id==='nada'?NOTHING:id.startsWith('macro-')?[9,isMacro(action(slot))?action(slot)[1]:0,Number(id.slice(6)),0]:id.split(',').map(Number));
  },
  title:()=>onFn?'Teclas con Fn':'Teclas',text:()=>''
};

// Por qué no se puede cambiar esta tecla, o nada.
function locked(slot){
  if(slot===fnSlot)return 'Fn no se cambia: sin ella perderías las funciones del teclado, como los efectos de luz.';
  const known=[held(slot),tapped(slot)].every(a=>[0,2,3,8,9].includes(a[0]));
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

function toggleKey(k){
  if(tab==='macros'){tapMacro(k);return}
  if(tab==='perfiles')return;
  if(!keys){say('Primero hay que leer tus teclas. Pulsa Comprobar.');return}
  if(tab==='teclas'){
    chosen.clear();chosen.add(k.slot);half='tap';catching=false;say('');
    if(placing!==null){
      const n=placing;placing=null;assign(()=>[9,0,n,0]);
      if(pending())say('«'+macroName(n)+'» va en '+keyName(k)+'. Pulsa Guardar.');
    }
    changed();
    openCurrent();return;
  }
  if(!chosen.delete(k.slot))chosen.add(k.slot);
  changed();
}

// Abre el tema de la lista donde está lo que hace ahora la tecla.
function openCurrent(){const box=$('list').querySelector('[aria-current=true]')?.closest('details');if(box)box.open=true}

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
function showDuty(){
  const [slot]=chosen,on=Boolean(keys)&&slot!==undefined,k=bySlot.get(slot),free=on&&!locked(slot),a=on?action(slot):NOTHING,r=on?role(slot):NORMAL;
  const macro=on&&isMacro(held(slot)),program=on&&isProgram(a)&&programs.find(p=>p.tecla===a[3]-104);
  $('taAlone').setAttribute('aria-checked',!onFn);$('taWithFn').setAttribute('aria-checked',onFn);
  $('taWithFn').disabled=!keys?.fn;$('taWithFn').title=keys&&!keys.fn?'Tu teclado está en modo Mac. Pásalo a Windows para cambiar esto.':'';
  show('taEmpty',!on);show('taIdeas',Boolean(keys)&&!onFn);for(const part of document.querySelectorAll('.needsKey'))part.hidden=!on;
  $('taFirst').textContent=keys?'Toca en el dibujo la tecla que quieres cambiar':working?'Leyendo tus teclas':'Conecta el teclado para cambiar sus teclas';
  $('taThen').textContent=keys?'Después eliges a la izquierda qué hace. Nada cambia en tu teclado hasta que pulses Guardar.':working?'':'Usa el cable y pulsa Comprobar, abajo a la derecha.';
  $('taShow').replaceChildren(...on?turnsInto((onFn?'Fn + ':'')+keyName(k),dutyName(slot,true)||keyName(k)):[]);
  $('taShow').classList.toggle('same',on&&isFactory(slot));
  $('taName').textContent=on?(onFn?'Fn + ':'Tecla ')+keyName(k):'';
  show('taDrop',Boolean(program));show('taRole',!macro&&!onFn);show('taMacro',macro);
  $('taMacro').disabled=!free;if(macro)$('taMacro').value=held(slot)[1];
  $('taNow').textContent=!on?'':locked(slot)||(r===BOTH?'Al tocarla: '+actionName(tapped(slot))+'. Al mantenerla: '+actionName(held(slot))+'.':'Hace: '+dutyName(slot)+(isFactory(slot)?', lo de siempre.':'.'));
  $('taRole').disabled=!free||snapped(slot);$('taRole').value=r;
  show('taHalves',r===BOTH);show('taHoldRow',r===BOTH);show('taRoleNote',r!==BOTH);
  if(r===BOTH){
    $('taTap').textContent='Tocar: '+actionName(tapped(slot),true);$('taHeld').textContent='Mantener: '+actionName(held(slot),true);
    $('taTap').setAttribute('aria-checked',half==='tap');$('taHeld').setAttribute('aria-checked',half==='held');
    $('taHold').value=duty(slot)[TIME];$('taHoldText').textContent=duty(slot)[TIME]+' ms';
    for(const id of ['taTap','taHeld','taHold'])$(id).disabled=!free;
  }
  $('taRoleNote').textContent=macro?'Las veces y los pasos se cambian en la pestaña Macros.':onFn?(on&&equal(a,[10,2,0,0])?'Borra los ajustes del teclado. Si te preocupa pulsarla sin querer, ponle Nada.':'Con Fn, la tecla funciona mientras la pulsas.'):on&&snapped(slot)?'Usa SnapKey. Para darle otra función, quítaselo primero en Pulsación.':
    {[LATCH]:'Un toque la deja pulsada y otro la suelta. Sirve para correr o agacharte sin sostenerla.',[REPEAT]:'Un toque la deja repitiendo y otro la para. Algunos juegos no lo permiten.'}[r]??'Funciona mientras la pulsas.';
  const parts=a[0]===0?a.slice(1).filter(Boolean):[],last=parts.at(-1),mods=parts.slice(0,-1);
  $('taKey').value=last??'';
  for(const [id,usage] of modifiers){$(id).checked=mods.includes(usage);$(id).disabled=!free||!last||(mods.length>=2&&!mods.includes(usage))}
  for(const id of ['taKey','taCatch'])$(id).disabled=!free;
  $('taReset').disabled=!free||isFactory(slot);
  $('taCatch').textContent=catching?'Pulsa ahora la tecla…':'Elegir pulsándola';$('taCatch').setAttribute('aria-pressed',catching);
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
    button.title=on?'Quitar SnapKey de estas dos teclas':'Usar SnapKey con estas dos teclas';button.onclick=()=>togglePair(a,b);
    return button;
  }));
  const two=[...chosen];
  $('snapJoin').disabled=!keys||two.length!==2||joined(...two);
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
quickValues('kpRapidQuick',[['Máximo',20,tints.rojo],['Medio',40,tints.naranja],['Suave',80,tints.oro]],value=>{rapidApart=false;edit(v=>{v[DOWN]=v[UP]=value})});
$('kpRapid').onchange=()=>{const on=$('kpRapid').checked;edit(v=>{v[RAPID]=on?1:0;if(on&&v[DOWN]<2)v[DOWN]=30;if(on&&v[UP]<2)v[UP]=v[DOWN]})};
$('kpApart').onchange=()=>{apart=$('kpApart').checked;if(apart)changed();else edit(v=>{v[RELEASE]=v[PRESS]})};
$('kpRapidApart').onchange=()=>{rapidApart=$('kpRapidApart').checked;if(rapidApart)changed();else edit(v=>{v[UP]=v[DOWN]})};
$('keysNone').onclick=()=>{chosen.clear();apart=rapidApart=false;changed()};
$('keysDiscard').onclick=()=>{stopRecording();drafts[tab].clear();if(tab==='teclas')drafts.fn.clear();apart=rapidApart=false;renderList();changed();say('Cambios descartados. El teclado sigue igual.')};

const modifiers=[['taCtrl',224],['taShift',225],['taAlt',226],['taWin',227]];
$('taKey').append(new Option('Elige una tecla',''),...[...new Set(usageGroups.map(g=>g[0]))].map(name=>{
  const group=document.createElement('optgroup');group.label=name;
  for(const [n,from,to] of usageGroups)if(n===name)for(const [u,label] of usages)if(u>=from&&u<=to)group.append(new Option(label,u));
  return group;
}));
function useKey(usage,mods){
  mods=mods.filter(m=>m!==usage);
  const list=usage>=224&&mods.length>1?mods.slice(0,1):mods.slice(0,2);
  assign(()=>list.length===2?[0,...list,usage]:[0,list[0]??0,usage,0]);
  changed();
}
const checkedMods=()=>modifiers.filter(m=>$(m[0]).checked).map(m=>m[1]);
$('taKey').onchange=()=>{if($('taKey').value)useKey(Number($('taKey').value),checkedMods())};
for(const [id] of modifiers)$(id).onchange=()=>{if($('taKey').value)useKey(Number($('taKey').value),checkedMods())};
$('taReset').onclick=()=>{changeDuty(factoryDuty);changed()};
$('taRole').onchange=()=>{
  const r=Number($('taRole').value);
  // Al pasar a dos funciones, lo de ahora queda para tocarla y falta elegir lo de mantenerla.
  changeDuty(slot=>{const now=duty(slot),a=now[ROLE]===BOTH&&r!==BOTH?tapped(slot):held(slot);return r===BOTH?[0,0,224,0,...a,BOTH,200]:[...a,...NOTHING,r,0]});
  half=r===BOTH?'held':'tap';
  if(r===BOTH&&role([...chosen][0])===BOTH)say('Elige en la lista qué hace al mantenerla.');
  changed();
};
// Ideas para empezar: la tecla y lo que haría. Un clic lo deja preparado, sin guardar.
const ideas=[['CapsLock',[0,0,224,0]],['F9',media(0xE2)],['F10',[0,227,225,22]],['F12',media(0x192)]];
for(const [code,act] of ideas){
  const b=document.createElement('button'),k=items.find(k=>k.code===code);b.append(...turnsInto(keyName(k),actionName(act)));
  b.onclick=()=>{toggleKey(k);assign(()=>act);changed();openCurrent();if(pending())say('Preparado. Pulsa Guardar si te gusta, o Descartar cambios.')};
  $('taIdeas').append(b);
}
const seeLayer=fn=>{if(onFn===fn)return;onFn=fn;catching=false;half='tap';say('');renderList();changed()};
$('taAlone').onclick=()=>seeLayer(false);
$('taWithFn').onclick=()=>seeLayer(true);
$('taMacro').onchange=()=>{changeDuty(slot=>whole([9,Number($('taMacro').value),held(slot)[2],0]));changed()};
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
  useKey(usage,[[e.ctrlKey,224],[e.shiftKey,225],[e.altKey,226],[e.metaKey,227]].filter(m=>m[0]).map(m=>m[1]));
},true);
addEventListener('keyup',e=>{
  if(!catching||tab!=='teclas')return;
  e.preventDefault();const usage=usageFrom(e.code);
  if(usage>=224){catching=false;useKey(usage,[])}
},true);

// Teclado real: leer, guardar y volver atrás.
async function loadKeys(){
  if(tab==='macros'){loadMacros();return}
  if(!(inKeys()||tab==='probar')||keys||working||checking||kb.conexion!=='ready')return; // Probar mira qué teclas cambiaste.
  working='Leyendo tus teclas';keysProblem='';showKeyboard();
  try{takeKeys(await call('teclas.consultar'))}catch(e){keysProblem=e.message}
  finally{working='';if(inKeys()||tab==='probar')changed();else showKeyboard()}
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
