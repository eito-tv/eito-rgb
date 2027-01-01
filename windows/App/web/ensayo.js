'use strict';
// Probar una macro antes de guardarla: mantienes una tecla y ves lo que haría, con sus tiempos. No pulsa nada en Windows ni cambia el teclado.
// Si la macro ya está guardada en una tecla, lo que llega es lo que manda el teclado de verdad, y se cuenta tal cual.
let trying=false;
let run=null;   // Mientras sale: los pasos, por cuál va, cuándo toca y qué teclas están pulsadas.
let heard=null; // Lo que ya salió: cuántas veces, en cuánto tiempo y qué teclas.
const freshHeard=()=>({count:0,ms:0,from:0,strokes:[],held:new Set(),names:[],text:''});
// Ya está puesta en una tecla, tal como se ve aquí.
const isPlaced=()=>kb.conexion==='ready'&&!newKind&&!drafts.macros.has(macroSlot)&&usedKeys().length>0;
const trialKey=()=>isPlaced()?usedKeys()[0]:ownKey();

function startTrial(){
  trying=true;heard=null;document.activeElement?.blur();changed();
  if(!keys)readKeys().then(()=>{if(trying)changed()}); // Para saber si ya está en una tecla.
}
function stopTrial(){if(run){cancelAnimationFrame(run.id);run=null}heard=null;$('maLine').style.setProperty('--seen',0)}
function endTrial(){stopTrial();trying=false}

// La misma cuenta que hace el teclado: la que repite sigue mientras la mantienes y las demás salen enteras.
function pressTrial(){
  const m=macroNow();if(run||!m?.pasos.length)return;
  heard=freshHeard();run={steps:m.pasos,loop:kindNow()==='repetir',left:m.veces,held:true,i:0,at:0,lap:0,from:performance.now(),down:new Set(),id:0};
  $('maLine').style.setProperty('--seen',1);stepTrial();
}
function releaseTrial(){if(run){run.held=false;heard.ms=performance.now()-run.from}}
function stepTrial(){
  const now=performance.now()-run.from,{until}=timeline();
  while(now>=run.at){
    if(run.loop&&!run.held&&!run.down.size){finishTrial();return}
    if(run.i===run.steps.length){
      if(!run.loop&&--run.left<1){finishTrial();return}
      run.i=0;run.lap=run.at;
    }
    const [code,down,wait]=run.steps[run.i++];
    run.down[down?'add':'delete'](code);hear(code,down);run.at+=Math.max(1,wait);
  }
  $('maLine').style.setProperty('--at',Math.min(1,(now-run.lap)/Math.max(1,until)));
  drawMacro([...run.down]);showHeard();run.id=requestAnimationFrame(stepTrial);
}
function finishTrial(){if(!run.loop)heard.ms=run.at;run=null;$('maLine').style.setProperty('--seen',0);drawMacro();showHeard()}

// Una tecla que sale, de la prueba o del teclado de verdad.
function hear(code,down){
  const h=heard;
  if(isHelper(code))h.held[down?'add':'delete'](code);
  if(!down)return;
  if(code===repeatNow().tecla)h.count++;
  h.names=[...h.names,stepName(code)].slice(-8);
  if(!isHelper(code)){h.strokes.push({tecla:code,con:[...h.held]});h.text=textFrom(h.strokes)??h.text}
}

// Lo que se enseña según la macro: el arma que cambia, la linterna, el chat o las teclas.
const scenes=new Map([[20,()=>[['rifle','rojo',heard?.count%2===1?'':'on','Arma 1'],['pistola','naranja',heard?.count%2===1?'on':'','Arma 2']]],
  [9,()=>[['linterna','oro',heard?.count%2===1?'on':'',heard?.count%2===1?'Encendida':'Apagada']]],
  ...[...mouseNames.keys()].map(code=>[code,()=>[['raton','verde',run?.down.size?'on':'',mouseNames.get(code)]]])]);
function showHeard(){
  const stage=$('maStage'),kind=kindNow(),h=heard,node=(tag,text,kind='')=>Object.assign(document.createElement(tag),{textContent:text,className:kind});
  if(kind==='repetir'){
    const {tecla}=repeatNow(),pieces=scenes.get(tecla)?.();
    stage.replaceChildren(...pieces?pieces.map(([icon,tint,on,name])=>{const box=node('div','','thing '+on);box.append(tile(icon,tint),name);return box}):[keycap(stepName(tecla),run?.down.size?'now':'')],node('b',h?.count??0),node('small',h?.count===1?'vez':'veces'));
  }else if(kind==='texto'){
    const typed=h?.text??'',{chat,enviar,texto}=textNow(),all=typed.replace(/^y/,chat?'':'y'),sent=enviar&&!run&&h&&all.length>=texto.length;
    stage.replaceChildren(node('p',all.slice(0,60),'typed'+(run?' live':'')+(sent?' sent':'')));
  }else stage.replaceChildren(...h?.names.length?h.names.map(name=>keycap(name)):[node('small','Aquí salen las teclas, en orden.')]);
  $('maPress').classList.toggle('held',Boolean(run?.held));
  const key=trialKey(),name=key?keyName(key):'';
  $('maTold').textContent=run?'':!h?isPlaced()?'Ya está en tu teclado. Usa '+name+' de verdad y mira qué sale.':kind==='repetir'?'Mantén '+(name||'el botón')+', aquí o en tu teclado.':'Pulsa el botón, o cualquier tecla.':
    kind==='repetir'?h.count<2?'Un toque corto: salió una sola vez.':'En '+waitText(Math.round(h.ms/10)*10)+' salió '+h.count+' veces.':
    kind==='texto'?'Listo, en '+waitText(Math.round(h.ms/10)*10)+'.':'Salieron todas en '+waitText(Math.round(h.ms/10)*10)+'.';
}
function showTrial(){
  const some=shownSteps().length>0&&!recording,key=trialKey();
  if(!some&&trying)endTrial();
  show('maPut',!trying);show('maTrial',trying);$('maLast').textContent=trying?'Pruébala aquí':'Ponla en una tecla';
  $('maTry').disabled=!some;$('maTry').textContent=trying?'Listo':'Probarla';
  if(!trying)return;
  $('maPress').textContent=key?keyName(key):kindNow()==='repetir'?'Mantener':'Pulsar';showHeard();
}
$('maTry').onclick=()=>{if(trying){endTrial();changed()}else startTrial()};
$('maPress').onpointerdown=e=>{if(e.button)return;$('maPress').setPointerCapture(e.pointerId);pressTrial()};
$('maPress').onpointerup=$('maPress').onpointercancel=releaseTrial;

// El teclado de verdad también sirve, mientras se ve la prueba. Lo que se escribe en un cuadro sigue siendo del cuadro.
const trialListens=e=>trying&&tab==='macros'&&!document.querySelector('dialog[open],:popover-open')&&!document.activeElement?.matches('input[type=text],select')
  &&!(e.altKey&&e.code==='F4')&&!(document.activeElement?.type==='range'&&e.code.startsWith('Arrow'));
let quiet=0; // Cuando el teclado lleva un rato callado, lo siguiente es otra prueba.
addEventListener('keydown',e=>{
  if(!trialListens(e)||['Tab','Escape'].includes(e.key)&&!isPlaced())return;
  e.preventDefault();e.stopImmediatePropagation();
  const code=usageFrom(e.code);if(e.repeat||code===null)return;
  if(!isPlaced()){pressTrial();return}
  if(!heard||e.timeStamp-quiet>700){heard=freshHeard();heard.from=e.timeStamp}
  quiet=e.timeStamp;heard.ms=quiet-heard.from;hear(code,1);drawMacro([code]);showHeard();
},true);
addEventListener('keyup',e=>{
  if(!trialListens(e))return;
  const code=usageFrom(e.code);if(code===null)return;
  if(!isPlaced()){releaseTrial();return}
  e.preventDefault();e.stopImmediatePropagation();
  if(heard){hear(code,0);quiet=e.timeStamp;drawMacro()}
},true);
addEventListener('keydown',e=>{if(e.key==='Escape'&&trying&&tab==='macros'&&!e.defaultPrevented){endTrial();changed()}});
addEventListener('blur',releaseTrial);
