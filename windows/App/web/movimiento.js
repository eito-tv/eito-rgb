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
  {id:'viento',name:'Colores al teclear',text:'Tus colores van pasando. Cuanto más tecleas, más rápido y con más luz.',typing:true},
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
// Listos para poner: un movimiento con sus colores ya elegidos.
const skies=[
  ['Aurora','aurora','Aurora','Verde, celeste y violeta, como luces en el cielo.',5],['Anochecer','aurora','Anochecer','Azul que se vuelve violeta y rosa.',5],['Atardecer','mezcla','Atardecer','Amarillo, naranja y rosa que se mezclan.',4],
  ['Mar','aurora','Mar','Azules y turquesas que van y vienen.',4],['Lava','brasas','Fuego','Rojo y naranja que tiemblan como brasas.',4],['Bosque','aurora','Verdes','Todos los tonos de verde.',4],
  ['Aurora al teclear','viento','Aurora','La aurora corre y brilla más cuanto más tecleas.',5],['Galaxia','aurora','Galaxia','Azul, violeta y rosa, como una nebulosa.',3],
  ['Tropical','mezcla','Tropical','Rosa, amarillo y turquesa que se mezclan.',4],['Algodón','respirar','Algodón','Rosa, lila y celeste que suben y bajan.',4]
].map(([name,estilo,mix,text,velocidad],n)=>({id:'s'+n,name,text,set:{estilo,arcoiris:false,colores:mixOf(mix),velocidad}}));
const skyNow=()=>skies.find(s=>Object.entries(s.set).every(([k,v])=>String(prefs.movimiento[k])===String(v)));
const motionOf=id=>motionStyles.find(s=>s.id===id),motionNow=()=>motionOf(prefs.movimiento.estilo);
let motionLooks=new Map(),looksRun=0;
const motionContent=()=>{
  const {estilo,arcoiris,colores,velocidad,brillo,wasd}=prefs.movimiento;
  return {tipo:'movimiento',estilo,colores:arcoiris?null:colores,velocidad,brillo,wasd};
};
views.movimiento={
  list:'Movimiento',pick:'Elige uno',
  items:()=>[['Listos para poner',skies.map(s=>({...s,strip:band(s.set.colores)}))],
    ...[['Siguen lo que tecleas',s=>s.typing],['Todo el teclado, con tus colores',s=>!s.figure&&!s.typing],['Figuras, en arcoíris o un color',s=>s.figure&&!s.typing]].map(([group,test])=>[group,motionStyles.filter(test).map(s=>({...s,...look(s.id)}))])],
  current:()=>skyNow()?.id??prefs.movimiento.estilo,
  choose:id=>{const sky=skies.find(s=>s.id===id);if(sky){Object.assign(prefs.movimiento,sky.set);loadLooks()}else prefs.movimiento.estilo=id},
  text:()=>skyNow()?.text??motionNow().text,content:motionContent
};
// Una tira con los colores en orden, para lo que ya tiene los suyos.
const band=colors=>Uint8Array.from(Array.from({length:64},(_,i)=>rgb(blend([...colors,colors[0]],i/63))).flat());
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
  showMoveColors(m.colores.slice(0,used),1,!figure);show('moDots',figure);
  for(const dot of $('moDots').children){
    dot.setAttribute('aria-pressed',own&&dot.title===m.colores[0]);
  }
  markMixes('moMixes',own&&!figure?m.colores:null);
  show('moDesign',!figure);
  show('moWasdRow',figure&&!motionNow().middle);$('moWasd').checked=m.wasd;
  $('moSpeed').value=m.velocidad;$('moSpeedText').textContent=m.velocidad+' de 10';
  $('moLevel').value=m.brillo;$('moLevelText').textContent=m.brillo*25+' %';
}
const recolor=(colors,looks=true)=>{prefs.movimiento.arcoiris=!colors;if(colors)prefs.movimiento.colores=colors;changed();if(looks)loadLooks()};
$('moRainbow').onclick=()=>recolor(null);
$('moOwn').onclick=()=>recolor(prefs.movimiento.colores);
// Una figura solo enseña el primero: los demás siguen ahí para cuando vuelvas a uno que los use.
const showMoveColors=colorRow('mo',(colors,done)=>recolor(motionNow().figure?[...colors,...prefs.movimiento.colores.slice(1)]:colors,done));
for(const name of oneColor){
  const b=document.createElement('button');b.className='dot';b.title=name;b.setAttribute('aria-label','Color '+name);b.style.setProperty('--color',name);
  b.onclick=()=>recolor([name,...prefs.movimiento.colores.slice(1)]);
  $('moDots').append(b);
}
// Las figuras solo admiten un color: al elegir una mezcla se pasa a un movimiento que sí la enseña.
fillMixes('moMixes',colors=>{
  const {figure,typing}=motionNow();
  if(figure){prefs.movimiento.estilo=typing?'viento':'aurora';say('Las figuras solo admiten arcoíris o un color. Te puse «'+motionNow().name+'», que sí usa varios.')}
  recolor(colors);
});
// Lleva unos colores a Movimiento, con un estilo que los enseña todos.
function moveColors(colors,message,estilo='aurora'){
  openTab('movimiento');prefs.movimiento.estilo=estilo;recolor([...colors]);say(message);
}
// Los colores que más se ven en el diseño abierto: primero los de las teclas pintadas y la firma, después el fondo.
$('moDesign').onclick=()=>{
  const {fixed,signature,effect,first,second,mix}=design,count=new Map();
  for(const c of [...(design.paint?Object.values(fixed):[]),...(signature.enabled?signature.colors:[]),...(!design.backdrop||['rainbow','rings','spiral'].includes(effect)?[]:effect==='mix'?mix.colors:effect==='two'?[first,second]:[first])])
    if(color(c)&&Math.max(...rgb(c))>24)count.set(c.toLowerCase(),(count.get(c.toLowerCase())??0)+1);
  const found=[...count].sort((a,b)=>b[1]-a[1]).slice(0,4).map(([c])=>c);
  if(!found.length){say('Ese diseño no tiene colores propios. Pinta alguna tecla en Diseños.');return}
  recolor(found);say('Colores de «'+nameOf(selected)+'».');
};
bind('moSpeed',i=>{prefs.movimiento.velocidad=Number(i.value)});
bind('moLevel',i=>{prefs.movimiento.brillo=Number(i.value)});
$('moLevel').onchange=loadLooks;
$('moWasd').onchange=()=>{prefs.movimiento.wasd=$('moWasd').checked;changed();loadLooks()};
