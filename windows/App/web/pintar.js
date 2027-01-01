'use strict';
// Herramientas de Diseños: pincel, borrador, degradado, zonas y arrastre. Solo cambian el diseño de la pantalla.
const tool={erase:false,blend:false};
const zones=[['Todo',()=>true],['WASD',code(['KeyW','KeyA','KeyS','KeyD'])],['Letras',k=>/^Key/.test(k.code)],['Números',k=>/^Digit/.test(k.code)],
  ['F1 a F12',k=>/^F\d/.test(k.code)],['Flechas',k=>/^Arrow/.test(k.code)],['Las demás',k=>!/^(Key|Digit|F\d|Arrow)/.test(k.code)]];
const middle=k=>k.x+k.w/2;
// Color del pincel en la tecla k. El degradado va de izquierda a derecha entre las teclas de la lista.
function brushColor(k,list){
  if(!tool.blend)return $('paint').value;
  const from=Math.min(...list.map(middle)),to=Math.max(...list.map(middle));
  return blend([$('paint').value,$('paint2').value],to>from?(middle(k)-from)/(to-from):0);
}
// Pintar vuelve a encender lo pintado, si estaba apagado.
const put1=(k,list)=>{if(tool.erase)delete design.fixed[k.code];else{design.paint=true;design.fixed[k.code]=brushColor(k,list)}};
function paintZone([name,test]){
  const list=items.filter(test);
  change(()=>list.forEach(k=>put1(k,list)),tool.erase?name+': vuelve el fondo.':name+': color puesto.');
}
$('zones').replaceChildren(...zones.map(zone=>{
  const b=document.createElement('button');b.className='zone';b.textContent=zone[0];b.onclick=()=>paintZone(zone);return b;
}));

// Un clic pinta una tecla; repetir el mismo color la suelta. Arrastrar pinta todas las que tocas, en un solo paso de Deshacer.
let stroke=null,strokeDone=false;
const keyAt=e=>items.find(k=>k.b===e.target);
const painting=()=>tab==='disenos'&&!editingOrder;
board.addEventListener('pointerdown',e=>{
  strokeDone=false;stroke=painting()&&e.button===0?{start:keyAt(e),moved:false}:null;
  if(stroke?.start&&e.target.hasPointerCapture?.(e.pointerId))e.target.releasePointerCapture(e.pointerId);
});
board.addEventListener('pointerover',e=>{
  const k=keyAt(e);
  if(!stroke?.start||!k||!(e.buttons&1)||k===stroke.start&&!stroke.moved)return;
  if(!stroke.moved){stroke.moved=true;remember();put1(stroke.start,items)}
  put1(k,items);refresh(tool.erase?'Borrando.':'Pintando.');
});
addEventListener('pointerup',()=>{if(stroke?.moved){strokeDone=true;setTimeout(()=>{strokeDone=false})}stroke=null});
board.addEventListener('click',e=>{
  const k=keyAt(e);if(!k||!painting())return;
  e.stopPropagation();
  if(strokeDone)return;
  const name=keyName(k),before=paintOf(design,k.code),next=brushColor(k,items),free=tool.erase||before===next;
  if(free&&!before){say(name+' ya tiene el fondo.');return}
  change(()=>{if(free)delete design.fixed[k.code];else{design.paint=true;design.fixed[k.code]=next}},free?name+': vuelve el fondo.':name+': color puesto.');
},true);
board.addEventListener('contextmenu',e=>{
  e.preventDefault();const k=keyAt(e);if(!k||!painting())return;
  $('paint').value=k.raw;tool.erase=false;updatePaint();showTools();say('Color de '+keyName(k)+' copiado al pincel.');
});

function showTools(){
  for(const [id,on] of [['toolBrush',!tool.erase],['toolEraser',tool.erase],['paintSolid',!tool.blend],['paintBlend',tool.blend]])$(id).setAttribute('aria-checked',on);
  for(const id of ['paintSolid','paintBlend','paint','paint2'])$(id).disabled=tool.erase;
  $('paint2').hidden=!tool.blend;
  $('paintSolid').style.setProperty('--chip',$('paint').value);
  $('paintBlend').style.setProperty('--chip','linear-gradient(90deg,'+$('paint').value+','+$('paint2').value+')');
  $('zonesLabel').textContent=tool.erase?'Borrar de golpe':'Pintar de golpe';
}
for(const [id,set] of [['toolBrush',()=>{tool.erase=false}],['toolEraser',()=>{tool.erase=true}],['paintSolid',()=>{tool.blend=false}],['paintBlend',()=>{tool.blend=true}]])
  $(id).onclick=()=>{set();showTools()};
$('paint').addEventListener('input',showTools);$('paint2').oninput=showTools;
$('palette').addEventListener('click',()=>{tool.erase=false;showTools()});

// Mezcla al azar: fondo, nombre y WASD. Se puede deshacer.
$('surprise').onclick=()=>{
  const pick=list=>list[Math.floor(Math.random()*list.length)],vivid=()=>rainbow[Math.floor(Math.random()*360)];
  change(()=>{
    design.effect=pick(['rainbow','rings','spiral','aurora','two','mix','mix','mix','mix','mix']);design.direction=pick(['left','right']);
    design.mix={colors:[...pick(mixes)[1]],shape:pick(Object.keys(shapes)),times:pick([1,1,1,2])};design.paint=design.backdrop=true;
    design.first=vivid();design.second=vivid();design.background=pick([45,55,65,80]);design.brightness=100;
    const s=design.signature,colors=palettes[pick(Object.keys(palettes))];s.colors=s.keys.map((_,i)=>colors[i%4]);s.enabled=true;
    for(const k of items)if(design.fixed[k.code]&&!['KeyW','KeyA','KeyS','KeyD'].includes(k.code))delete design.fixed[k.code];
    const own=vivid();for(const l of 'WASD')design.fixed['Key'+l]=own;
  },'Mezcla nueva. Pulsa otra vez para probar otra, o Deshacer para volver.');
};

// Menú Más.
$('more').onclick=()=>{
  const menu=$('menu'),at=$('more').getBoundingClientRect();
  if(menu.matches(':popover-open')){menu.hidePopover();return}
  menu.showPopover();menu.style.left=Math.min(at.right,innerWidth-12)-menu.offsetWidth+'px';menu.style.top=at.bottom+4+'px';
};
$('menu').addEventListener('click',()=>$('menu').hidePopover());

// En pausa se ve el diseño tal como quedará guardado en el teclado.
function showMotion(){
  const moves=animated();
  $('pause').hidden=!moves;$('pause').textContent=running?'Ver cómo queda en tu teclado':'Ver con movimiento';
  $('still').textContent=moves&&running?'En tu teclado queda quieto':'Así queda en tu teclado';
  $('editOrder').textContent=editingOrder?'Listo':'Cambiar letras';
}
document.addEventListener('designchange',showMotion);

// Las tres capas de un diseño: lo pintado, el nombre y el fondo. Apagar una no borra nada.
const layers={
  paint:['paintOn','Lo pintado se ve otra vez.','Lo pintado ya no se ve. Actívalo cuando quieras: no se borró nada.'],
  backdrop:['bgOn','El fondo se ve otra vez.','Sin fondo: las teclas que no pintaste quedan apagadas.']
};
for(const [layer,[id,on,off]] of Object.entries(layers))$(id).onchange=()=>change(()=>{design[layer]=$(id).checked},$(id).checked?on:off);
// Tocar el fondo lo enciende. Con las 80 teclas pintadas no se vería, así que lo pintado se aparta, sin borrarse.
function uncover(){
  const covered=isStill(design);design.backdrop=true;if(covered)design.paint=false;
  return covered?'Aparté lo pintado para que se vea el fondo. Para traerlo de vuelta, marca Activo en Pintar teclas.':'';
}
$('bgOn').closest('section').addEventListener('input',e=>{ // El brillo de todo no es del fondo.
  if((!design.backdrop||isStill(design))&&!['bgOn','level'].includes(e.target.id))refresh(uncover());
});
let recoloring=false; // Arrastrar un color es un solo paso de Deshacer.
function setMix(part,done=true,message='',direction=design.direction){
  if(!recoloring)remember();
  recoloring=!done;Object.assign(design,{effect:'mix',direction});Object.assign(design.mix,part);refresh(uncover()||message);
}
const showBackColors=colorRow('bg',(colors,done)=>setMix({colors},done));
fillMixes('bgMixes',colors=>setMix({colors:[...colors]},true,'Degradado puesto en el fondo.'));fillShapes('bgShape');
$('bgShape').onchange=()=>setMix({shape:$('bgShape').value});
$('bgFlip').onclick=()=>setMix({},true,'Degradado al revés.',design.direction==='left'?'right':'left');
$('bgTimes').oninput=()=>setMix({times:Number($('bgTimes').value)},false);
$('bgTimes').onchange=()=>{recoloring=false};
$('bgReady').onclick=()=>openNear($('bgPick'),$('bgReady'));
function showLayers(){
  const {effect,mix}=design,mixed=effect==='mix';
  for(const [layer,[id]] of Object.entries(layers))$(id).checked=design[layer];
  show('bgShape',mixed);show('bgFlip',mixed);show('bgTimesRow',mixed);show('bgPeriodRow',!mixed);
  $('bgShape').value=mix.shape;$('bgTimes').value=mix.times;$('bgTimesText').textContent=times(mix.times);
  show('bgColors',mixed);if(mixed)showBackColors(mix.colors,2);
  markMixes('bgMixes',mixed?mix.colors:null);
}
document.addEventListener('designchange',showLayers);
// Al parar, el instante se redondea a la centésima que usa el aviso de guardar: lo que ves es lo que se guarda.
$('pause').addEventListener('click',()=>{if(!running){phase=(Math.round(phase*100)%100||1)/100;draw()}});
showTools();
