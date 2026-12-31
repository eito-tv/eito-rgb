'use strict';
// Pestaña Movimiento: luces que se mueven con tus colores mientras la app está abierta. Las dibuja MotionSource.cs, también aquí.
const motionStyles=[
  {id:'mezcla',name:'Mezcla',text:'Pasa suave de un color a otro.'},
  {id:'respirar',name:'Respirar',text:'Sube y baja despacio, cada vez con otro de tus colores.'},
  {id:'latido',name:'Latido',text:'Dos golpes y una pausa, como un corazón.'},
  {id:'alarma',name:'Alarma',text:'Salta de un color a otro.'},
  {id:'brasas',name:'Brasas',text:'Tiembla como el fuego de una fogata.'},
  {id:'tormenta',name:'Tormenta',text:'Tu primer color, bajito, con relámpagos.'},
  {id:'amanecer',name:'Amanecer',text:'Empieza casi a oscuras y se va encendiendo, muy despacio.'},
  {id:'aurora',name:'Aurora',text:'Tus colores van y vienen sin prisa, como luces en el cielo.'},
  {id:'disco',name:'Disco',text:'Cada golpe trae otro color.'},
  {id:'energia',name:'Energía',text:'Se carga poco a poco y suelta todo de golpe.'},
  {id:'hueco',name:'Apagar al pulsar',text:'Todo encendido y cambiando de color. Se apaga la tecla que pulsas y las que tiene encima.',figure:true,typing:true},
  {id:'huella',name:'Huella',text:'La luz sube justo hasta la tecla que pulsas y se queda un momento.',figure:true,typing:true},
  {id:'saltos',name:'Saltos',text:'Todo apagado. Donde tecleas, la luz salta y cae.',figure:true,typing:true},
  {id:'onda',name:'Onda al teclear',text:'Cada tecla lanza una onda hacia los dos lados.',figure:true,typing:true},
  {id:'estela',name:'Onda oscura',text:'Todo encendido. Cada tecla lanza una sombra hacia los dos lados.',figure:true,typing:true},
  {id:'gemelos',name:'Gemelos',text:'Donde tecleas salta la luz, y también en el lado contrario.',figure:true,typing:true},
  {id:'explosion',name:'Explosión',text:'La fila que pulsas se abre desde el centro.',figure:true,middle:true,typing:true},
  {id:'combo',name:'Combo',text:'Cuanto más rápido tecleas, más se llena el teclado. Si paras, se vacía.',figure:true,typing:true},
  {id:'municion',name:'Munición',text:'Cada tecla gasta un poco de luz. Si paras, se recarga.',figure:true,typing:true},
  {id:'colores',name:'Color por tecla',text:'Cada tecla que pulsas cambia el color de todo el teclado.',typing:true},
  {id:'ola',name:'Ola',text:'Una ola cruza el teclado de lado a lado.',figure:true},
  {id:'llamas',name:'Llamas',text:'Lenguas de fuego que suben y bajan.',figure:true},
  {id:'escaner',name:'Escáner',text:'Una luz va y viene por todo el teclado.',figure:true},
  {id:'gotas',name:'Gotas',text:'Columnas al azar saltan y caen poco a poco.',figure:true},
  {id:'horda',name:'Horda',text:'La luz entra por los dos lados, se junta en el centro y cae.',figure:true},
  {id:'fuente',name:'Fuente',text:'Un chorro en el centro que cae hacia los lados.',figure:true},
  {id:'pulso',name:'Pulso',text:'La línea de un monitor del corazón.',figure:true},
  {id:'ciudad',name:'Ciudad',text:'Edificios de luz que suben y bajan.',figure:true},
  {id:'bloques',name:'Bloques',text:'Las columnas se llenan de una en una. Al completarse, vuelve a empezar.',figure:true},
  {id:'ojo',name:'Ojo',text:'Se queda abierto y parpadea de vez en cuando.',figure:true,middle:true},
  {id:'ascensor',name:'Ascensor',text:'Una franja de luz sube y baja por las filas.',figure:true,middle:true},
  {id:'carga',name:'Barra de carga',text:'Las filas se llenan una por una, de abajo hacia arriba.',figure:true},
  {id:'cremallera',name:'Cremallera',text:'Unas filas avanzan mientras las otras retroceden.',figure:true},
  {id:'cortina',name:'Cortina',text:'Se abre desde el centro y se vuelve a cerrar.',figure:true,middle:true},
  {id:'rombo',name:'Rombo',text:'Un rombo crece desde el centro.',figure:true,middle:true},
  {id:'carrera',name:'Carrera',text:'Cada fila corre a su propio ritmo.',figure:true},
  {id:'marea',name:'Marea',text:'El color sube como el mar y vuelve a bajar.',figure:true},
  {id:'domino',name:'Dominó',text:'Las columnas caen una tras otra y se levantan igual.',figure:true},
  {id:'colinas',name:'Colinas',text:'Dos montañas de luz se cruzan de lado a lado.',figure:true},
  {id:'reloj',name:'Reloj de arena',text:'Se llena por arriba y por abajo, y se cierra en el centro.',figure:true,middle:true},
  {id:'tambor',name:'Tambor',text:'Dos golpes de luz desde el centro.',figure:true,middle:true},
  {id:'escalera',name:'Escalera',text:'Las filas avanzan una detrás de otra.',figure:true}
];
const mixes=[
  ['EITO',['#ff182e','#ffcb47']],['Fuego',['#ff2200','#ff7a18','#ffcb47']],['Hielo',['#00d5ff','#3d5bff','#dff6ff']],['Neón',['#ff3df2','#00e5ff','#7a4dff']],
  ['Infectados',['#0c9a35','#b6ff2e','#ff182e']],['Verdes',['#0c9a35','#2bff3a','#b6ff2e']],['Aurora',['#00ffa3','#00b7ff','#7a4dff']],['Anochecer',['#1b2bff','#7a2bff','#ff3b8a']],['Atardecer',['#ff5a1f','#ff2e7e','#6a2bff']],['Mar',['#0047ff','#00c2c7','#47f694']]
];
const motionOf=id=>motionStyles.find(s=>s.id===id),motionNow=()=>motionOf(prefs.movimiento.estilo);
let motionLooks=new Map(),looksRun=0;
const motionContent=()=>{
  const {estilo,arcoiris,colores,velocidad,brillo,wasd}=prefs.movimiento;
  return {tipo:'movimiento',estilo,colores:arcoiris?null:colores,velocidad,brillo,wasd};
};
views.movimiento={
  list:'Movimiento',pick:'Elige uno',
  items:()=>[['Siguen lo que tecleas',s=>s.typing],['Todo el teclado',s=>!s.figure&&!s.typing],['Figuras',s=>s.figure&&!s.typing]].map(([group,test])=>[group,motionStyles.filter(test).map(s=>({...s,...look(s.id)}))]),
  current:()=>prefs.movimiento.estilo,choose:id=>{prefs.movimiento.estilo=id},
  text:()=>motionNow().text,content:motionContent
};
function look(id){
  const seen=motionLooks.get(id);
  return seen?.tira?{strip:seen.tira}:{leds:()=>ledsFrom(seen?.colores??new Uint8Array(240))};
}
const motionStill=()=>motionLooks.get(prefs.movimiento.estilo)?.colores??new Uint8Array(240);
// Las miniaturas salen del mismo cálculo que el teclado, con los colores elegidos.
async function loadLooks(){
  const run=++looksRun;let all;
  try{all=await call('vista.movimientos',motionContent())}catch(e){say(e.message);return}
  if(run!==looksRun)return;
  motionLooks=new Map(all.map(s=>[s.id,{colores:decode(s.colores),tira:s.tira&&decode(s.tira)}]));
  if(tab!=='movimiento')return;
  renderList();if(!playing)restartBoard();
  if(live?.tab===tab){live=liveNow();showKeyboard()}
}
// Un color que cambia con el tiempo se enseña como una tira: de izquierda a derecha, lo que hace todo el teclado.
function strip(colors,width=64){
  const c=document.createElement('canvas'),n=colors.length/3,ratio=devicePixelRatio,g=c.getContext('2d');
  const height=width*.375;
  c.width=width*ratio;c.height=height*ratio;c.style.width=width+'px';c.style.height=height+'px';c.className='strip';
  for(let i=0;i<n;i++){g.fillStyle=colorAt(colors,i);g.fillRect(Math.floor(i*c.width/n),0,Math.ceil(c.width/n)+1,c.height)}
  return c;
}

function showMovement(){
  const m=prefs.movimiento,figure=Boolean(motionNow().figure),own=!m.arcoiris,used=figure?1:m.colores.length;
  $('moRainbow').setAttribute('aria-checked',m.arcoiris);$('moOwn').setAttribute('aria-checked',own);
  $('moOwn').textContent=figure?'Un color':'Tus colores';
  $('moOwn').style.setProperty('--chip',used===1?m.colores[0]:gradient(m.colores));
  [...$('moColors').children].forEach((input,i)=>{input.hidden=i>=used;if(i<used)input.value=m.colores[i]});
  show('moMore',!figure);show('moLess',!figure);$('moMore').disabled=m.colores.length>3;$('moLess').disabled=m.colores.length<2;
  for(const dot of $('moDots').children){
    dot.hidden=Boolean(dot.dataset.mix)===figure;
    dot.setAttribute('aria-pressed',own&&(figure?dot.title===m.colores[0]:dot.dataset.mix===m.colores.join()));
  }
  show('moDesign',!figure);
  show('moWasdRow',figure&&!motionNow().middle);$('moWasd').checked=m.wasd;
  $('moSpeed').value=m.velocidad;$('moSpeedText').textContent=m.velocidad+' de 10';
  $('moLevel').value=m.brillo;$('moLevelText').textContent=m.brillo*25+' %';
}
const gradient=colors=>'linear-gradient(90deg,'+colors.concat(colors.length>1?[]:colors).join()+')';
const recolor=(colors,looks=true)=>{prefs.movimiento.arcoiris=!colors;if(colors)prefs.movimiento.colores=colors;changed();if(looks)loadLooks()};
$('moRainbow').onclick=()=>recolor(null);
$('moOwn').onclick=()=>recolor(prefs.movimiento.colores);
for(let i=0;i<4;i++){
  const input=document.createElement('input');input.type='color';input.setAttribute('aria-label','Color '+(i+1));
  input.oninput=()=>recolor(prefs.movimiento.colores.with(i,input.value),false);input.onchange=loadLooks;
  $('moColors').append(input);
}
$('moMore').onclick=()=>recolor([...prefs.movimiento.colores,['#ff182e','#ffcb47','#00d5ff','#915aff','#47f694'].find(c=>!prefs.movimiento.colores.includes(c))]);
$('moLess').onclick=()=>recolor(prefs.movimiento.colores.slice(0,-1));
for(const [name,colors] of [...mixes,...['#ff182e','#ff7a18','#ffcb47','#47f694','#00d5ff','#3d5bff','#915aff','#ff5bc4','#ffffff'].map(c=>[c,[c]])]){
  const b=document.createElement('button'),mix=colors.length>1;b.className='dot';b.title=name;
  b.setAttribute('aria-label',(mix?'Colores ':'Color ')+name);b.style.setProperty('--color',mix?gradient(colors):name);
  if(mix)b.dataset.mix=colors.join();
  b.onclick=()=>recolor(mix?colors:[name,...prefs.movimiento.colores.slice(1)]);
  $('moDots').append(b);
}
// Los colores que más se ven en el diseño abierto: primero los de las teclas pintadas y la firma, después el fondo.
$('moDesign').onclick=()=>{
  const {fixed,signature,effect,first,second}=design,count=new Map();
  for(const c of [...Object.values(fixed),...(signature.enabled?signature.colors:[]),...(['rainbow','rings','spiral'].includes(effect)?[]:effect==='two'?[first,second]:[first])])
    if(color(c)&&Math.max(...rgb(c))>24)count.set(c.toLowerCase(),(count.get(c.toLowerCase())??0)+1);
  const found=[...count].sort((a,b)=>b[1]-a[1]).slice(0,4).map(([c])=>c);
  if(!found.length){say('Ese diseño no tiene colores propios. Pinta alguna tecla en Diseños.');return}
  recolor(found);say('Colores de «'+nameOf(selected)+'».');
};
bind('moSpeed',i=>{prefs.movimiento.velocidad=Number(i.value)});
bind('moLevel',i=>{prefs.movimiento.brillo=Number(i.value)});
$('moLevel').onchange=loadLooks;
$('moWasd').onchange=()=>{prefs.movimiento.wasd=$('moWasd').checked;changed();loadLooks()};
