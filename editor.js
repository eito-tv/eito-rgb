'use strict';
// Editor del teclado. Lo comparten la página web y la aplicación de Windows.
// Necesita mapa.js, motor.js y un gestor de perfiles que defina $, say, design, historyEdits, dirty, options y profileButtons.
function remember(){
  historyEdits.push(structuredClone(design));if(historyEdits.length>60)historyEdits.shift();
}
function change(fn,message){
  remember();fn();refresh(message);
}
$('undo').onclick=()=>{if(historyEdits.length){design=historyEdits.pop();refresh('Cambio deshecho.')}};
$('reset').onclick=()=>change(()=>{design=defaults();phase=signaturePhase=0;editingOrder=false},'WASD en rojo, firma EITO en oro y onda arcoíris.');
$('wasd').onclick=()=>change(()=>{design.paint=true;for(const k of 'WASD')design.fixed['Key'+k]=$('paint').value},'WASD con el color elegido.');
$('clear').onclick=()=>change(()=>{design.fixed={}},'Colores fijos liberados.');
function updatePaint(){
  $('hex').textContent=$('paint').value.toUpperCase();
  for(const dot of $('palette').children)dot.setAttribute('aria-pressed',dot.title===$('paint').value);
}
for(const hex of ['#ff182e','#ff9030','#ffe44a','#47f694','#00d5ff','#915aff','#ff5bc4','#ffffff','#000000']){
  const b=document.createElement('button');b.className='dot';b.title=hex;b.setAttribute('aria-label','Pincel '+hex);
  b.style.setProperty('--color',hex);b.onclick=()=>{$('paint').value=hex;updatePaint()};
  $('palette').append(b);
}
$('paint').oninput=updatePaint;
const board=$('board'), canvas=board.querySelector('canvas'), ctx=canvas.getContext('2d');
for(const k of items){
  const {label,code,x,row,w}=k;
  const b=document.createElement('button');b.className='key';b.textContent=label;b.dataset.code=code;
  b.style.gridColumn=(x+1)+' / span '+w;b.style.gridRow=row+1;
  b.setAttribute('aria-label',label+(['Shift','Ctrl'].includes(label)?(x?' derecho':' izquierdo'):''));
  b.onclick=()=>editingOrder?toggleStep(code):change(()=>{
    design.paint=true;
    if(design.fixed[code]===$('paint').value)delete design.fixed[code];
    else design.fixed[code]=$('paint').value;
  },label+(design.fixed[code]===$('paint').value?' vuelve a su efecto.':' con color fijo.'));
  k.b=b;board.append(b);
}
// Dibujo del tablero. La aplicación de Windows define antes el suyo, boardPainter, en teclas.js.
const painter=typeof boardPainter==='object'?boardPainter:{
  layout(){
    const scale=Math.min(1.5,devicePixelRatio);
    canvas.width=Math.round(board.clientWidth*scale);canvas.height=Math.round(board.clientHeight*scale);
    ctx.setTransform(scale,0,0,scale,0,0);
    const base=canvas.getBoundingClientRect();
    for(const k of items){
      const r=k.b.getBoundingClientRect();k.path=new Path2D();
      k.path.roundRect(r.left-base.left,r.top-base.top,r.width,r.height,8);
    }
  },
  paint(){
    ctx.clearRect(0,0,board.clientWidth,board.clientHeight);
    for(const k of items)if(k.path){
      ctx.fillStyle=k.display;
      if(k.step>=0){ctx.shadowColor=k.display;ctx.shadowBlur=11}
      ctx.fill(k.path);ctx.shadowBlur=0;
      ctx.strokeStyle=k.display+'26';ctx.lineWidth=3;ctx.stroke(k.path);
    }
  }
};
function resize(){painter.layout();draw()}
// Una sola línea de tiempo para el dibujo, con dos fases independientes.
let phase=0,signaturePhase=0,editingOrder=false;
let running=!matchMedia('(prefers-reduced-motion: reduce)').matches,timer=null,last=0;
// La aplicación de Windows pone aquí otro dibujo cuando enseña algo distinto en el mismo tablero.
let guest=null;
// La aplicación de Windows define pausedIsStill: en pausa se ve la imagen que se guardaría, con toda la firma encendida.
const asStill=()=>!running&&typeof pausedIsStill!=='undefined';
const signatureColor=i=>asStill()?design.signature.colors[i]:signatureAt(design.signature,i,signaturePhase);
function sample(k){
  return paintOf(design,k.code)??(k.step>=0?signatureColor(k.step):backdropAt(design,k,phase));
}
function draw(){
  if(guest)return guest();
  for(const k of items){
    k.raw=sample(k);k.display=dim(k.raw,design.brightness/100);
    if(k.step>=0)$('order').children[k.step].style.setProperty('--live',k.display);
  }
  painter.paint();
}
const movingBackground=()=>design.backdrop&&design.background>0&&!['solid','mix'].includes(design.effect)&&items.some(k=>k.step<0&&!paintOf(design,k.code));
const animated=()=>design.brightness>0&&(movingBackground()||
  (design.signature.mode!=='steady'&&items.some(k=>k.step>=0)));
function tick(){
  timer=null;if(guest||document.hidden||!running||!animated())return;
  const now=performance.now(),elapsed=Math.min(now-last,250)/1000;
  phase=wrap(phase+elapsed/design.periodSeconds);
  signaturePhase=wrap(signaturePhase+elapsed/design.signature.seconds);
  last=now;draw();timer=setTimeout(tick,84);
}
function schedule(){
  clearTimeout(timer);timer=null;last=performance.now();
  if(!guest&&!document.hidden&&running&&animated())timer=setTimeout(tick,84);
}
document.addEventListener('visibilitychange',schedule);
$('pause').onclick=()=>{running=!running;refresh()};
$('freeze').onclick=()=>change(()=>{
  design.fixed=Object.fromEntries(items.map(k=>[k.code,k.raw]));
  design.paint=true;design.signature.enabled=false;editingOrder=false;
},'Imagen fija de 80 teclas. Usa Deshacer para recuperar la animación.');

function toggleStep(code){
  const s=design.signature,i=s.keys.indexOf(code);
  if(i<0&&s.keys.length>=12){say('Hasta 12 teclas. Quita una para añadir otra.');return}
  change(()=>{
    if(i>=0){s.keys.splice(i,1);s.colors.splice(i,1)}
    else{
      const palette=palettes[$('sigPalette').value];
      s.colors.push(palette?palette[s.keys.length%4]:$('paint').value);
      s.keys.push(code);delete design.fixed[code];
    }
    s.enabled=true;signaturePhase=0;
  },i>=0?'Tecla retirada de la firma.':'Tecla añadida al final de la firma.');
}
$('editOrder').onclick=()=>{
  editingOrder=!editingOrder;
  refresh(editingOrder?'Pulsa las teclas en el orden que quieras. Repite para quitar.':'Pincel de color fijo activo.');
};
$('eito').onclick=()=>change(()=>{
  const s=design.signature;
  s.keys=eitoKeys();s.enabled=true;
  const palette=palettes[$('sigPalette').value]||palettes.gold;
  s.colors=s.keys.map((key,i)=>{delete design.fixed[key];return palette[i]});
  signaturePhase=0;editingOrder=false;
},'Firma E → I → T → O activa.');
$('sigEnabled').onchange=()=>change(()=>{
  design.signature.enabled=$('sigEnabled').checked;signaturePhase=0;editingOrder=false;
},'Firma actualizada. Las teclas fijas tienen prioridad.');
$('sigPalette').onchange=()=>change(()=>{
  const s=design.signature;
  s.colors=s.keys.map((_,i)=>palettes[$('sigPalette').value][i%4]);
},'Colores de la firma actualizados.');
function paletteName(s){
  return Object.keys(palettes).find(n=>s.colors.every((c,i)=>palettes[n][i%4]===c))||'custom';
}
function showOrder(){
  const s=design.signature,panel=$('order');
  $('sigPalette').value=paletteName(s);
  $('sigEnabled').checked=s.enabled;
  $('editOrder').setAttribute('aria-pressed',editingOrder);
  $('editOrder').textContent=editingOrder?'Terminar edición':'Editar secuencia';
  $('sigSpeed').disabled=s.mode==='steady';
  $('sigSeconds').textContent=s.seconds+' s';
  if(panel.dataset.keys!==s.keys.join(',')){
    panel.replaceChildren();panel.dataset.keys=s.keys.join(',');
    if(!s.keys.length)panel.textContent='Añade teclas con Editar secuencia.';
    s.keys.forEach((code,i)=>{
      const label=document.createElement('label'),input=document.createElement('input');
      const k=items.find(k=>k.code===code);
      label.textContent=k.label;
      input.type='color';input.setAttribute('aria-label','Color '+(i+1)+' · '+k.b.getAttribute('aria-label'));
      let editing=false;
      input.oninput=()=>{
        if(!editing)remember();editing=true;
        design.signature.colors[i]=input.value;refresh('Color de la firma actualizado.');
      };
      input.onchange=()=>{editing=false};
      label.append(input);panel.append(label);
    });
  }
  [...panel.children].forEach((label,i)=>{
    label.firstElementChild.value=s.colors[i];
    const covered=Boolean(paintOf(design,s.keys[i]));
    if(!s.enabled||covered)label.style.removeProperty('--live');
    label.classList.toggle('covered',covered);
    label.title=covered?'El color fijo tiene prioridad. Suelta esta tecla para animarla.':'Cambiar color de esta tecla';
  });
}
const fields={effect:'effect',dir:'direction',first:'first',second:'second',period:'periodSeconds',
  level:'brightness',bgLevel:'background',sigMode:'mode',sigSpeed:'seconds'};
function owner(id){return id.startsWith('sig')?design.signature:design}
for(const [id,prop] of Object.entries(fields)){
  const input=$(id);let editing=false;
  input.oninput=()=>{
    if(!editing)remember();editing=true;
    owner(id)[prop]=input.type==='range'?Number(input.value):input.value;
    if(id==='sigMode')signaturePhase=0;
    refresh('Vista previa actualizada.');
  };
  input.onchange=()=>{editing=false};
}
function refresh(message){
  const painted=Object.keys(design.fixed).length,count=design.paint?painted:0,s=design.signature;
  let active=0;
  for(const k of items){
    const value=paintOf(design,k.code);k.b.setAttribute('aria-pressed',Boolean(value));
    k.step=signatureStep(design,k.code);
    if(k.step>=0){k.b.dataset.step=k.step+1;active++}
    else delete k.b.dataset.step;
    k.b.title=k.label+' · '+(value||(k.step>=0?'Firma '+(k.step+1):'Fondo'));
  }
  for(const [id,key] of Object.entries(fields))$(id).value=owner(id)[key];
  showOrder();
  $('first').hidden=['rainbow','rings','spiral','mix'].includes(design.effect);
  $('second').hidden=!['two','aurora'].includes(design.effect);
  $('dir').hidden=['solid','pulse','mix'].includes(design.effect);
  const directions=design.effect==='rings'?['Hacia fuera','Hacia dentro']:
    design.effect==='spiral'?['Horario','Antihorario']:['Derecha','Izquierda'];
  directions.forEach((txt,i)=>$('dir').options[i].textContent=txt);
  $('period').disabled=!movingBackground();
  $('seconds').textContent=design.periodSeconds+' s';$('pct').textContent=design.brightness+' %';
  $('bgPct').textContent=design.background+' %';
  $('pause').disabled=!animated();$('pause').textContent=running?'Pausar':'Reanudar';
  $('rate').textContent=animated()?(running?'12 FPS máx.':'En pausa'):'Estático';
  $('summary').textContent=count+' fijas · '+active+' de firma · '+(80-count-active)+' de fondo';
  $('hint').textContent=editingOrder?'Pulsa para añadir o quitar pasos.':
    s.enabled&&active<s.keys.length?'Las teclas fijas tienen prioridad sobre la firma.':'Pulsa para fijar. Repite el color para soltar.';
  $('undo').disabled=!historyEdits.length;$('clear').disabled=!painted;$('freeze').disabled=count===80;
  profileButtons();
  if(message)say(message);
  draw();schedule();document.dispatchEvent(new Event('designchange'));
}
options();updatePaint();refresh();new ResizeObserver(resize).observe(board);
