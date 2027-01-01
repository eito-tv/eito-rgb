'use strict';
// La pestaña Probar. Escucha las teclas solo mientras se ve, y no guarda ni envía nada. Mide lo que le llega a Windows: no toca el teclado.
const phrases=['for i in range(10): print(i)','if (vida <= 0) return false;','const total = lista.length * 2;','git commit -m primer-cambio','El veloz teclado responde sin errores.','while (jugando) { mover(x, y); }'];
const opposite={KeyA:'KeyD',KeyD:'KeyA',KeyW:'KeyS',KeyS:'KeyW'};
const itemByCode=new Map(items.map(k=>[k.code,k]));
const inMs=n=>n===undefined||n===null?'—':Math.round(n)+' ms';
const average=list=>list.reduce((a,b)=>a+b,0)/list.length;
// Lo que pasa mientras pruebas. Se borra al cambiar de prueba o de pestaña.
let tr;
const freshTry=()=>({seen:new Set(),down:new Map(),up:new Map(),recent:[],held:null,most:0,bounces:0,sides:[],code:'',taps:[],record:0,gap:null,phrase:tr?.phrase??0,at:0,right:0,wrong:0,bad:false,from:0,time:0});
// La mejor marca de cada perfil en cada prueba, para compararlos. Dura hasta cerrar la app.
const marks={lado:new Map(),veloz:new Map(),escribir:new Map()};
const mark=(test,text)=>{if(kb.perfil)marks[test].set(kb.perfil,text)};
// Una tecla con otra función no responde con su nombre: no se espera por ella. Fn nunca avisa a Windows.
const awaited=()=>items.filter(k=>k.code!=='Fn'&&!changedKey(k));
const missing=()=>awaited().filter(k=>!tr.seen.has(k.code));

// Cada prueba: qué se hace al bajar y al soltar una tecla, qué cifras enseña y cómo pinta el dibujo.
const tries=[
  {id:'todas',icon:['tecla','verde'],name:'¿Funcionan todas?',note:'Pulsa cada tecla una vez',text:'Pulsa todas las teclas, una por una o varias a la vez. En el dibujo ves cuáles ya respondieron.',
    hint:()=>!missing().length?'Todas responden.':missing().length<9?'Te faltan: '+missing().map(keyName).join(', ')+'.':'Te escucho. Pulsa teclas en tu teclado.',
    stats:()=>[[awaited().length-missing().length+' de '+awaited().length,'Ya respondieron'],[tr.most||'—','Más teclas a la vez'],[inMs(tr.held),'Duró la última'],
      [tr.bounces,'Dobles sin querer']],
    paint:k=>tr.seen.has(k.code)?'#1fae5c':changedKey(k)?'#5d3f8f':''},
  {id:'lado',icon:['cambio','rojo'],name:'Frenar y cambiar de lado',note:'A y D, o W y S',text:'Mantén A y pasa a D lo más rápido que puedas, varias veces. Cuanto más cerca de 0 ms, antes frenas. Aquí se notan Rapid Trigger y SnapKey.',
    hint:()=>'Te escucho. Usa A y D, o W y S.',
    down(code,now){
      const other=opposite[code];if(!other||tr.down.has(other))return;
      const gap=now-(tr.up.get(other)??-Infinity);if(gap<400)this.add(-gap);
    },
    // Se suelta una con la contraria ya pulsada: ese rato estuvieron las dos.
    up(code,now,from){const other=tr.down.get(opposite[code]);if(other!==undefined&&from<other)this.add(now-other)},
    add(ms){tr.sides=[...tr.sides,ms].slice(-10);if(tr.sides.length>4)mark('lado',inMs(average(tr.sides.map(Math.abs)))+' de promedio')},
    stats(){
      const last=tr.sides.at(-1),size=tr.sides.map(Math.abs);
      return [[inMs(last===undefined?null:Math.abs(last)),'Último cambio',last===undefined?'':Math.abs(last)<1?'Perfecto':last>0?'Las dos pulsadas a la vez':'Ninguna pulsada en medio'],
        [inMs(size.length?average(size):null),'Promedio de '+(size.length||10)],[inMs(size.length?Math.min(...size):null),'El mejor']];
    },
    paint:k=>opposite[k.code]?'#7a1526':''},
  {id:'veloz',icon:['rayo','oro'],name:'Velocidad',note:'Repite una tecla',text:'Repite la misma tecla lo más rápido que puedas durante unos segundos.',
    hint:()=>'Te escucho. Repite una tecla.',
    down(code,now){
      if(code!==tr.code){tr.code=code;tr.taps=[]}
      else if(tr.up.has(code))tr.gap=Math.min(tr.gap??Infinity,now-tr.up.get(code));
      tr.taps=[...tr.taps.filter(t=>now-t<1000),now];
      if(tr.taps.length>tr.record){tr.record=tr.taps.length;mark('veloz',tr.record+' por segundo')}
    },
    stats:()=>[[tr.taps.length,'Toques en un segundo'],[tr.record,'Tu récord'],[inMs(tr.gap),'Lo mínimo entre dos toques']],
    paint:k=>k.code===tr.code?'#7a5a10':''},
  {id:'escribir',icon:['codigo','turquesa'],name:'Escribir sin errores',note:'Ideal para programar',text:'Escribe esta línea tal cual. Hazlo con cada perfil y quédate con el que menos falle.',
    hint:()=>'Te escucho. Escribe la línea de abajo.',
    down(code,now,letter){
      if(letter.length!==1)return;
      if(!tr.right&&!tr.wrong)tr.from=now;
      tr.time=now;tr.bad=letter!==phrases[tr.phrase][tr.at];
      if(tr.bad){tr.wrong++;return}
      tr.right++;tr.at++;
      if(tr.at===phrases[tr.phrase].length){tr.at=0;tr.phrase=(tr.phrase+1)%phrases.length;mark('escribir',this.exact()+' sin error')}
    },
    exact:()=>tr.right+tr.wrong?Math.round(100*tr.right/(tr.right+tr.wrong))+' %':'—',
    stats(){
      const minutes=(tr.time-tr.from)/60000;
      return [[this.exact(),'Sin error'],[tr.wrong,'Errores'],[tr.right>4&&minutes>.04?Math.round(tr.right/5/minutes):'—','Palabras por minuto']];
    },
    paint:()=>''}
];
let tryId='todas';
const tryNow=()=>tries.find(t=>t.id===tryId);
views.probar={list:'Elige una prueba',items:()=>[['',tries]],current:()=>tryId,choose:id=>{tryId=id;startTry()},title:()=>tryNow().name,text:()=>''};
function startTry(){tr=freshTry()}
startTry();
const tryNote=()=>document.hasFocus()?tryNow().hint():'Haz clic en esta ventana para que te escuche.';

function showTry(){
  const test=tryNow();
  $('trTitle').textContent='Qué hacer';$('trText').textContent=test.text;
  $('trStats').replaceChildren(...test.stats().map(([value,name,more])=>{
    const box=document.createElement('div');
    box.append(Object.assign(document.createElement('b'),{textContent:value}),Object.assign(document.createElement('span'),{textContent:name}));
    if(more)box.append(Object.assign(document.createElement('small'),{textContent:more}));
    return box;
  }));
  const all=tryId==='todas';
  show('trLegend',all);show('trChanged',items.some(changedKey));show('trBar',all);$('trBar').max=awaited().length;$('trBar').value=awaited().length-missing().length;
  show('trLine',tryId==='escribir');if(tryId==='escribir')showLine();
  // A la derecha: las últimas teclas, o cómo va cada perfil.
  show('trRecent',all);show('trMarks',!all);$('trSide').textContent=all?'Últimas teclas':'Compara tus perfiles';
  if(all)$('trRecent').replaceChildren(...tr.recent.map(k=>keycap(keyName(k),tr.down.has(k.code)?'now':'')));
  else $('trMarks').replaceChildren(...[1,2,3,4].flatMap(n=>[Object.assign(document.createElement('dt'),{textContent:profileName(n),className:n===kb.perfil?'here':''}),Object.assign(document.createElement('dd'),{textContent:marks[tryId].get(n)??'—'})]));
  $('trSideNote').textContent=all?(tr.bounces?'Una tecla escribió dos veces en un solo toque. Límpiala o ponla más firme en Pulsación.':tr.recent.length?'':'Aquí salen en orden, la más nueva primero.'):kb.perfil?'Ahora usas '+profileName(kb.perfil)+'. Cambia en Perfiles y repite.':'Conecta el teclado para saber qué perfil usas.';
}
function showLine(){
  const text=phrases[tr.phrase],done=document.createElement('span'),next=document.createElement('mark');
  done.textContent=text.slice(0,tr.at);next.textContent=text[tr.at];next.className=tr.bad?'bad':'';
  $('trLine').replaceChildren(done,next,document.createTextNode(text.slice(tr.at+1)));
}
function drawTry(){
  const test=tryNow();
  for(const k of items){
    const down=tr.down.has(k.code);
    k.display=down?'#ffcb47':test.paint(k)||'#000000';k.b.classList.toggle('down',down);k.b.title=keyName(k);
  }
  painter.paint();
}
// Muchas teclas seguidas se dibujan una sola vez por fotograma.
let drawingTry=0;
function refreshTry(){
  drawingTry||=requestAnimationFrame(()=>{drawingTry=0;if(tab!=='probar')return;showTry();drawTry();tellNote()});
}

// Los tiempos son los que anota Windows en el aviso de cada tecla, no los del dibujo.
const listening=()=>tab==='probar'&&!document.querySelector('dialog[open],:popover-open')&&document.activeElement!==$('find')&&!document.body.classList.contains('loading');
const oneTouch=18; // Milisegundos. Ningún dedo suelta y vuelve a pulsar tan rápido.
addEventListener('keydown',e=>{
  if(!listening()||e.altKey&&e.code==='F4')return;
  e.preventDefault();e.stopImmediatePropagation();
  document.activeElement?.blur(); // Espacio y Enter no pulsan botones mientras pruebas.
  const {code,timeStamp:now}=e,k=itemByCode.get(code);
  if(e.repeat||tr.down.has(code))return;
  if(now-(tr.up.get(code)??-Infinity)<oneTouch)tr.bounces++;
  tr.down.set(code,now);tr.most=Math.max(tr.most,tr.down.size);
  if(k){tr.seen.add(code);tr.recent=[k,...tr.recent].slice(0,10)}
  tryNow().down?.(code,now,e.key);
  refreshTry();
},true);
addEventListener('keyup',e=>{
  if(!listening())return;
  e.preventDefault();e.stopImmediatePropagation();
  const {code,timeStamp:now}=e,from=tr.down.get(code);
  tr.down.delete(code);tr.up.set(code,now);
  if(from!==undefined){tr.held=now-from;tryNow().up?.(code,now,from)}
  refreshTry();
},true);
addEventListener('blur',()=>{tr.down.clear();refreshTry()});
addEventListener('focus',refreshTry);
$('trReset').onclick=()=>{startTry();changed()};
