'use strict';
// Las pestañas. Todas menos Diseños dibujan aquí sobre el tablero del editor. Pulsación y Teclas están en pulsacion.js; Macros y Perfiles, en sus archivos.
// Aquí se elige y se mira. Lo que cambia el teclado está en teclado.js.
const encode=bytes=>{let s='';for(let i=0;i<bytes.length;i+=8192)s+=String.fromCharCode(...bytes.subarray(i,i+8192));return btoa(s)};
const decode=text=>Uint8Array.from(atob(text),c=>c.charCodeAt(0));
const colorAt=(frame,i)=>hex([frame[i*3],frame[i*3+1],frame[i*3+2]]);
const ledsFrom=frame=>items.map((k,i)=>[k.slot,colorAt(frame,i)]);
// Lo que se lee del teclado viene en cantidad de luz. Se muestra como se ve.
const asSeen=frame=>frame.map(v=>Math.round(255*(v/255)**(1/lightCurve)));
const isDark=frame=>frame.every(v=>v===0);
const show=(id,visible)=>{$(id).hidden=!visible};
const percent=v=>Math.round(v*100)+' %';

// Mezclas con nombre, las mismas en todas las pestañas de luces.
const mixes=[
  ['Aurora',['#00ff9d','#00b7ff','#2a3bff','#7a4dff']],['Anochecer',['#1b2bff','#7a2bff','#ff3b8a','#ff7a3a']],['Atardecer',['#ffcb47','#ff6a1f','#ff2e7e','#8a2bff']],
  ['Fuego',['#ff2200','#ff7a18','#ffcb47']],['Hielo',['#00d5ff','#3d5bff','#dff6ff']],['Mar',['#0047ff','#00c2ff','#00ffd0']],['Verdes',['#0c9a35','#2bff3a','#b6ff2e']],
  ['Neón',['#ff3df2','#00e5ff','#7a4dff']],['Sakura',['#ff2e7e','#ff8ac0','#ffd6e8']],['EITO',['#ff182e','#ffcb47']],
  ['Galaxia',['#2a12ff','#8a2bff','#ff5bc4']],['Tropical',['#ff2e7e','#ffcb47','#00d5a0']],['Algodón',['#ff6fb5','#a06bff','#4fc3ff']],['Menta',['#00a86b','#00ffa3','#c8ffe9']],['Tóxico',['#b6ff2e','#2bff3a','#7a2bff']],['Cobre',['#a33300','#ff7a18','#ffd9a0']]
];
const mixOf=name=>mixes.find(m=>m[0]===name)[1];
const oneColor=['#ff182e','#ff7a18','#ffcb47','#47f694','#00d5ff','#3d5bff','#915aff','#ff5bc4','#ffffff','#b6ff2e','#00ffa3','#0047ff','#ff2e7e','#ffe100','#7fd4ff','#ffb3d6','#c9a0ff'];
const gradient=colors=>'linear-gradient(90deg,'+colors.concat(colors.length>1?[]:colors).join()+')';
function fillMixes(id,pick){
  for(const [name,colors] of mixes){
    const b=document.createElement('button');b.className='mix';b.title=name;b.textContent=name;b.dataset.mix=colors.join();b.style.setProperty('--mix',gradient(colors));
    b.onclick=()=>pick(colors);$(id).append(b);
  }
}
const markMixes=(id,colors)=>{for(const b of $(id).children)b.setAttribute('aria-pressed',Boolean(colors)&&b.dataset.mix===colors.join())};
// Hasta cuatro colores en fila, con − y +. Devuelve cómo enseñarlos: cuáles, cuántos como mínimo y si se pueden añadir.
// use recibe los colores nuevos y si ya se soltó el color, para no repetir trabajo mientras se arrastra.
function colorRow(id,use){
  let now=[];
  const inputs=[0,1,2,3].map(i=>{
    const input=document.createElement('input');input.type='color';input.setAttribute('aria-label','Color '+(i+1));
    input.oninput=()=>use(now.with(i,input.value),false);input.onchange=()=>use(now.with(i,input.value),true);
    return input;
  });
  const less=makeButton('−',()=>use(now.slice(0,-1),true),'quiet'),more=makeButton('+',()=>use([...now,['#ff182e','#ffcb47','#00d5ff','#915aff','#47f694'].find(c=>!now.includes(c))],true),'quiet');
  less.id=id+'Less';more.id=id+'More';less.title='Quitar el último color';more.title='Añadir un color';
  for(const b of [less,more])b.setAttribute('aria-label',b.title);
  $(id+'Colors').append(...inputs,less,more);
  return (colors,least=1,add=true)=>{
    now=colors;inputs.forEach((input,i)=>{input.hidden=i>=colors.length;if(i<colors.length)input.value=colors[i]});
    less.hidden=more.hidden=!add;less.disabled=colors.length<=least;more.disabled=colors.length>3;
  };
}
// Las formas de un degradado (motor.js), en palabras.
const shapeNames=[['waves','Cortinas, como una aurora'],['side','De lado a lado'],['down','De arriba abajo'],['diagonal','En diagonal'],['center','Desde el centro'],['patches','Manchas'],['bands','Franjas'],['random','Tecla por tecla']];
const fillShapes=id=>$(id).append(...shapeNames.map(([value,name])=>new Option(name,value)));

// Lo último que se eligió. Se guarda en ajustes.json y se revisa al abrir.
const prefs={
  tab:'disenos',animar:null,
  // Con mezcla, Efectos enseña un degradado quieto en vez de un efecto: sus colores, su forma, cuántas veces se repite y si va al revés.
  efecto:{id:4,velocidad:2,brillo:4,opcion:0,arcoiris:true,color:'#ffcb47',mezcla:null,forma:'waves',veces:1,alreves:false},
  movimiento:{estilo:'mezcla',arcoiris:false,colores:['#ff182e','#ffcb47'],velocidad:5,brillo:4,wasd:false},
  musica:{estilo:'barras',arcoiris:true,color:'#ffcb47',sensibilidad:0,brillo:4,wasd:false,paleta:null},
  pantalla:{estilo:'destaca',pantalla:'',viveza:.5,suavidad:.35,brillo:1},
  // Los nombres que pusiste, de qué clase es cada macro y cuáles tenían algo la última vez que se leyeron.
  macros:Array(8).fill(''),tipos:Array(8).fill(''),llenas:Array(8).fill(false),perfiles:Array(4).fill(''),
  programa:0 // La tecla que toca al próximo programa, de 0 a 11.
};
const inRange=(v,min,max)=>typeof v==='number'&&v>=min&&v<=max;
function readPrefs(text){
  let saved;try{saved=JSON.parse(text)}catch{return}
  const take=(target,source,rules)=>{for(const [name,ok] of Object.entries(rules))if(source&&ok(source[name]))target[name]=source[name]};
  const flag=v=>typeof v==='boolean',unit=v=>inRange(v,0,1),level=v=>inRange(v,.05,1),step=v=>Number.isInteger(v)&&inRange(v,0,4);
  const names=count=>v=>Array.isArray(v)&&v.length===count&&v.every(n=>typeof n==='string'&&n.length<=24);
  take(prefs,saved,{tab:v=>v in views||v==='disenos',animar:flag,macros:names(8),perfiles:names(4),tipos:v=>Array.isArray(v)&&v.length===8&&v.every(t=>['','repetir','texto','pasos'].includes(t)),llenas:v=>Array.isArray(v)&&v.length===8&&v.every(flag),programa:v=>Number.isInteger(v)&&v>=0&&v<12});
  take(prefs.efecto,saved?.efecto,{id:v=>Boolean(effectOf(v)),velocidad:step,brillo:step,opcion:v=>Number.isInteger(v)&&inRange(v,0,3),arcoiris:flag,color,
    mezcla:v=>v===null||Array.isArray(v)&&inRange(v.length,2,4)&&v.every(color),forma:v=>Object.hasOwn(shapes,v),veces:v=>Number.isInteger(v)&&inRange(v,1,4),alreves:flag});
  take(prefs.movimiento,saved?.movimiento,{estilo:v=>Boolean(motionOf(v)),arcoiris:flag,colores:v=>Array.isArray(v)&&inRange(v.length,1,4)&&v.every(color),
    wasd:flag,velocidad:v=>Number.isInteger(v)&&inRange(v,1,10),brillo:v=>step(v)&&v>0});
  take(prefs.musica,saved?.musica,{estilo:v=>musicStyles.some(s=>s.id===v),arcoiris:flag,color,
    paleta:v=>v===null||Array.isArray(v)&&inRange(v.length,2,4)&&v.every(color),wasd:flag,sensibilidad:v=>Number.isInteger(v)&&inRange(v,-4,4),brillo:v=>step(v)&&v>0});
  take(prefs.pantalla,saved?.pantalla,{estilo:v=>screenStyles.some(s=>s.id===v),pantalla:v=>typeof v==='string'&&v.length<64,viveza:unit,suavidad:unit,brillo:level});
}
let savingPrefs=null;
function keepPrefs(){
  clearTimeout(savingPrefs);
  savingPrefs=setTimeout(()=>call('ajustes.pagina',{texto:JSON.stringify(prefs)}).catch(()=>{}),400);
}

const musicStyles=[
  {id:'barras',name:'Barras',text:'Suben desde abajo: graves a la izquierda, agudos a la derecha.'},
  {id:'espejo',name:'Espejo',text:'Cada fila se abre desde el centro. Los graves van abajo.'},
  {id:'filas',name:'Filas',text:'Cada fila es un tono y se llena de izquierda a derecha.'},
  {id:'golpe',name:'Golpe',text:'Todo el teclado se abre desde el centro con cada golpe.'},
  {id:'montana',name:'Montaña',text:'Los graves suben en el centro y los agudos, en las puntas.'},
  {id:'eco',name:'Eco',text:'Cada golpe sale del centro y viaja hacia los lados.'},
  {id:'medidor',name:'Medidor',text:'Se llena de izquierda a derecha, según lo fuerte que suena.'},
  {id:'valle',name:'Valle',text:'Los graves suben en las puntas y los agudos, en el centro.'},
  {id:'picos',name:'Picos',text:'Barras que suben de golpe y bajan despacio.'},
  {id:'apagon',name:'Apagón',text:'Todo encendido. El sonido lo va apagando desde arriba.'},
  {id:'chispas',name:'Chispas',text:'Cada golpe lanza unas columnas al azar.'},
  {id:'oleada',name:'Oleada',text:'Una ola cruza el teclado y crece con el volumen.'},
  {id:'fiesta',name:'Fiesta',text:'Cambia de dibujo cada ocho golpes.'},
  {id:'rombo',name:'Rombo',text:'Un rombo crece desde el centro con el volumen.'},
  {id:'colores',name:'Color por golpe',text:'Todo el teclado cambia de color con cada golpe.'},
  {id:'tono',name:'Color por tono',text:'Todo el teclado toma un color: rojo con los graves, violeta con los agudos.'},
  {id:'suave',name:'Colores suaves',text:'Los colores pasan sin prisa y brillan con la música.'}
];
// Con todas las teclas del mismo color, ese color puede ir cambiando entre varios. Las figuras solo admiten arcoíris o uno.
const musicOne=style=>['colores','tono','suave'].includes(style);
const musicSkies=[['Aurora','suave'],['Anochecer','suave'],['Atardecer','colores'],['Fuego','colores'],['Mar','tono']].map(([name,estilo],n)=>
  ({id:'s'+n,name,text:{suave:'Los colores pasan sin prisa y brillan con la música.',colores:'Cada golpe trae otro de sus colores.',tono:'El color cambia con el tono: graves y agudos.'}[estilo],set:{estilo,paleta:mixOf(name)}}));
const musicSky=()=>musicSkies.find(s=>s.set.estilo===prefs.musica.estilo&&s.set.paleta.join()===prefs.musica.paleta?.join());
const screenStyles=[
  {id:'destaca',name:'Color que destaca',text:'Todo el teclado toma el color más vivo de la pantalla.'},
  {id:'promedio',name:'Color promedio',text:'Todo el teclado toma la mezcla de lo que hay en pantalla.'}
];
// Con WASD siempre encendidas también se quedan las que hay debajo o a su izquierda: el teclado dibuja columnas y filas enteras.
const musicWasd=style=>!['espejo','golpe','rombo','colores','tono','suave'].includes(style);
const wasdKeys=Array.from('WASD',l=>items.find(k=>k.code==='Key'+l));
const wasdLit=(k,columns)=>wasdKeys.some(w=>columns?w.col===k.col&&k.row>=w.row:w.row===k.row&&k.col<=w.col);
// Ejemplo quieto para las miniaturas y la pausa, con el mismo dibujo que hace el teclado (LivePicture.cs).
function musicSample(style){
  const {arcoiris,color:own,brillo}=prefs.musica,base=arcoiris?null:rgb(toLight(own)).map(v=>v/255),out=new Uint8Array(240);
  const heights=[6,5,6,4,5,3,4,5,3,2,4,3,2,3,1,2],lengths={espejo:[2,3,3,5,6,8],filas:[4,6,5,8,10,12],golpe:[5,5,5,5,5,5],rombo:[2,4,6,6,4,2],medidor:[10,10,10,10,10,10]}[style];
  const columns={barras:heights,montana:[1,1,2,3,3,5,5,6,6,5,5,3,3,2,1,1],eco:[1,3,2,1,4,5,3,6,6,3,5,4,1,2,3,1],valle:[6,6,5,5,3,3,2,1,1,2,3,3,5,5,6,6],picos:[6,6,5,5,5,4,4,4,3,3,3,2,2,2,1,1],
    apagon:[1,2,1,3,2,4,3,2,4,5,3,4,5,4,6,5],chispas:[0,6,0,2,5,0,0,4,0,6,1,0,3,0,5,0],oleada:[1,2,4,5,6,5,4,2,1,2,4,5,6,5,4,2],fiesta:[6,3,5,2,4,6,1,5,3,6,2,4,5,1,6,3]}[style];
  const one=musicOne(style),tint=one&&prefs.musica.paleta?rgb(toLight(prefs.musica.paleta[1])).map(v=>v/255):null;
  items.forEach((k,i)=>{
    const side=columns||one||['filas','medidor'].includes(style)?k.col:Math.max(7-k.col,k.col-8);
    if(!one&&!(prefs.musica.wasd&&musicWasd(style)&&wasdLit(k,Boolean(columns)))&&(columns?columns[k.col]<6-k.row:side>=lengths[k.row]))return;
    (tint??base??(one?style==='tono'?[.4,0,1]:[1,.3,0]:wheel(-21*side))).forEach((v,n)=>{out[i*3+n]=Math.round(255*(v*brillo/4)**(1/lightCurve))});
  });
  return out;
}
const screenSample=style=>{const c=rgb(style==='destaca'?'#ff8a2a':'#7f9a86');return new Uint8Array(240).map((_,i)=>c[i%3]*prefs.pantalla.brillo)};

const thumb=(leds,width=64)=>{const c=document.createElement('canvas');drawLeds(c,leds,width);return c};
const effectSettings=effect=>({brillo:4,opcion:0,velocidad:2,color:effect.color!==false&&!prefs.efecto.arcoiris?prefs.efecto.color:null});
const slotName=n=>'Foto '+(n+1);
const pictures=()=>kb.imagenes?.map(decode);

// Los efectos del teclado son 18 y no se pueden añadir más: estas son mezclas de efecto, color y velocidad ya elegidas.
const combos=[
  ['Lluvia verde','Gotas verdes que caen rápido.',17,3,'#2bff3a'],['Lava','Naranja que entra y gira en el centro.',9,2,'#ff5a00'],
  ['Cielo estrellado','Estrellas azules que aparecen y se van.',6,1,'#6f8cff'],['Meteoros rojos','Una luz roja cruza las filas a toda velocidad.',18,4,'#ff182e'],
  ['Cascada','El arcoíris baja por el teclado.',4,3,null,2],['Arcade','La serpiente en espiral, con todos los colores.',7,4,null,1],
  ['Mosaico tranquilo','Cada tecla cambia de color, sin prisa.',16,0,null],['Túnel','Los colores entran hacia el centro.',11,3,null,1],
  ['Golpe de hielo','Cada tecla lanza un anillo celeste.',5,2,'#00d5ff'],['Rayo blanco','Cada tecla dispara un rayo por su fila.',14,4,'#ffffff'],['Rastro rosa','Las teclas que pulsas se quedan rosas un momento.',8,1,'#ff5bc4'],
  ['Nevada','Copos blancos que caen despacio.',17,1,'#ffffff'],['Radar verde','Arcos verdes que se abren desde arriba.',10,1,'#2bff3a'],['Vórtice violeta','Luz violeta que entra y gira en el centro.',9,3,'#8a2bff'],
  ['Luciérnagas','Puntos dorados que se encienden y se apagan.',6,0,'#ffe100'],['Cometa celeste','Una luz recorre el teclado en espiral.',7,2,'#00d5ff',1],['Arcoíris cruzado','Las filas van en zigzag, con todos los colores.',12,3,null],
  ['Respiración dorada','Todo el teclado sube y baja, en oro.',2,1,'#ffcb47'],['Espacio profundo','Estrellas de todos los colores, muy despacio.',6,0,null],['Fuego al pulsar','Cada tecla lanza un anillo naranja.',5,3,'#ff5a00']
].map(([name,text,id,velocidad,own,opcion=0],n)=>({id:'c'+n,name,text,set:{id,velocidad,brillo:4,opcion,arcoiris:!own,mezcla:null,...(own&&{color:own})}}));
// El teclado solo mueve sus efectos en arcoíris o en un color. Un degradado sí lo guarda, quieto, como foto: tecla por tecla.
const gradients=[['Aurora','waves'],['Anochecer','down'],['Atardecer','down'],['Galaxia','patches'],['Fuego','down',true],['Mar','waves'],['Hielo','diagonal'],['Tropical','diagonal'],
  ['Neón','side'],['Algodón','patches'],['Verdes','random'],['Sakura','random'],['Menta','center'],['Tóxico','waves'],['Cobre','side'],['EITO','center']]
  .map(([name,forma,alreves=false],n)=>({id:'g'+n,name,set:{mezcla:mixOf(name),forma,veces:1,alreves}}));
const gradientOf=({mezcla,forma,veces,alreves,brillo=4})=>({...defaults(),effect:'mix',mix:{colors:mezcla,shape:forma,times:veces},direction:alreves?'left':'right',
  background:100,brightness:brillo*25,paint:false,signature:{...defaults().signature,enabled:false}});
const gradientLeds=set=>ledsOf(stillOf(gradientOf(set)));
const inGradient=()=>tab==='efectos'&&Boolean(prefs.efecto.mezcla);
const gradientNow=()=>gradients.find(g=>Object.entries(g.set).every(([k,v])=>String(prefs.efecto[k])===String(v)));
const gradientName=()=>gradientNow()?.name??mixes.find(m=>m[1].join()===prefs.efecto.mezcla.join())?.[0]??'Tu degradado';
const comboNow=()=>combos.find(c=>Object.entries(c.set).every(([k,v])=>prefs.efecto[k]===v));
// Cada pestaña dice qué hay en la lista, qué se explica y qué se envía si se pone en vivo.
const views={
  efectos:{
    list:'Efectos',pick:'Elige uno',
    items:()=>[['Combinaciones listas',combos.map(c=>({id:c.id,name:c.name,leds:()=>ledsFrom(effectStill(effectOf(c.set.id),{...c.set,color:c.set.arcoiris?null:c.set.color}))}))],
      ['Degradados, quietos',gradients.map(g=>({id:g.id,name:g.name,leds:()=>gradientLeds(g.set)}))],...[['Con movimiento',e=>!e.reactive&&e.id!==1],['Al pulsar una tecla',e=>e.reactive],['Sin movimiento',e=>e.id===1]].map(([group,test])=>
      [group,effects.filter(test).map(e=>({id:e.id,name:e.name,leds:()=>ledsFrom(effectStill(e,effectSettings(e)))}))])],
    current:()=>prefs.efecto.mezcla?gradientNow()?.id:comboNow()?.id??prefs.efecto.id,
    title:()=>prefs.efecto.mezcla?gradientName():undefined,
    choose:id=>{
      const ready=[...combos,...gradients].find(c=>c.id===id);
      Object.assign(prefs.efecto,ready?ready.set:{id,opcion:0,mezcla:null});
    },
    text:()=>prefs.efecto.mezcla?'Se queda quieto y puesto, aunque cierres la app.':comboNow()?.text??effectOf(prefs.efecto.id).text
  },
  musica:{
    list:'Música',pick:'Elige un estilo',items:()=>[['Listos para poner',musicSkies.map(s=>({...s,strip:band(s.set.paleta)}))],
      ...[['Figuras, en arcoíris o un color',s=>!musicOne(s.id)],['Todo el teclado, con tus colores',s=>musicOne(s.id)]].map(([group,test])=>[group,musicStyles.filter(test).map(s=>({...s,leds:()=>ledsFrom(musicSample(s.id))}))])],
    current:()=>musicSky()?.id??prefs.musica.estilo,choose:id=>{const sky=musicSkies.find(s=>s.id===id);if(sky)Object.assign(prefs.musica,sky.set);else prefs.musica.estilo=id},
    text:()=>musicSky()?.text??musicStyles.find(s=>s.id===prefs.musica.estilo).text,
    content:()=>({tipo:'musica',estilo:prefs.musica.estilo,color:prefs.musica.arcoiris?null:toLight(prefs.musica.color),
      sensibilidad:2**(prefs.musica.sensibilidad/2),brillo:prefs.musica.brillo,wasd:prefs.musica.wasd,
      paleta:musicOne(prefs.musica.estilo)?prefs.musica.paleta?.map(toLight)??null:null})
  },
  pantalla:{
    list:'Pantalla',pick:'Elige un estilo',items:()=>[['',screenStyles.map(s=>({...s,leds:()=>ledsFrom(screenSample(s.id))}))]],
    current:()=>prefs.pantalla.estilo,choose:id=>{prefs.pantalla.estilo=id},
    text:()=>screenStyles.find(s=>s.id===prefs.pantalla.estilo).text,
    content:()=>({tipo:'pantalla',estilo:prefs.pantalla.estilo,pantalla:prefs.pantalla.pantalla||null,viveza:prefs.pantalla.viveza,
      suavidad:prefs.pantalla.suavidad,brillo:prefs.pantalla.brillo})
  },
  memoria:{
    list:'En el teclado',items:()=>[['',[0,1,2,3,4].map(n=>({id:n,name:slotName(n),note:slotNote(n),leds:()=>pictures()?ledsFrom(asSeen(pictures()[n])):[]}))]],
    current:()=>memorySlot,choose:id=>{memorySlot=id},
    text:()=>slotText(memorySlot)
  }
};
let memorySlot=4,tab='disenos';
const view=()=>views[tab];
const itemName=()=>view().title?.()??view().items().flatMap(([,list])=>list).find(i=>i.id===view().current()).name;
function slotNote(n){
  const all=pictures();
  return !all?'':n===0?'No se cambia':shownSlot()===n?'Se ve ahora':isDark(all[n])?'Vacía':'Guardada';
}
function slotText(n){
  const all=pictures();
  if(!all)return 'Conecta el teclado para ver lo que tiene guardado.';
  return isDark(all[n])?'Está vacía.':shownSlot()===n?'Es la que se ve ahora en tu teclado.':'Está guardada en tu teclado.';
}

// Dibujo del tablero en estas pestañas.
let frame=new Uint8Array(240),beating=null,playing=true,drawRun=0,autoPress=0;
function drawGuest(){
  items.forEach((k,i)=>{k.display=colorAt(frame,i)});
  painter.paint();
}
// Lo mismo que se veía, por ejemplo al cambiar el tamaño de la ventana.
function repaint(){if(inKeys())drawKeys();else if(tab==='probar')drawTry();else drawGuest()}
const seconds=()=>performance.now()/1000;
const sentence=Array.from('EITOWASD');
function press(k){presses.push([k,effectTime()]);if(!playing)drawEffect()}
const effectTime=seconds;
function drawEffect(){
  if(inGradient()){frame=Uint8Array.from(gradientLeds(prefs.efecto).flatMap(([,c])=>rgb(c)));drawGuest();return}
  const e=effectOf(prefs.efecto.id),s=prefs.efecto;
  paintEffect(frame,e,{brillo:s.brillo,opcion:s.opcion,velocidad:s.velocidad,color:e.color===false||s.arcoiris?null:s.color},effectTime());
  drawGuest();
}
async function beat(run){
  const start=performance.now();
  if(tab==='efectos'){
    if(effectOf(prefs.efecto.id).reactive&&seconds()>autoPress){
      autoPress=seconds()+.55;press(items.find(k=>k.code==='Key'+sentence[Math.floor(seconds()/.55)%sentence.length]));
    }
    drawEffect();
  }else{
    let seen;
    try{seen=await call('vista.fotograma',view().content())}catch(e){seen={problema:e.message}}
    if(run!==drawRun)return;
    if(seen.colores){frame=decode(seen.colores);drawGuest()}
    tellNote(seen);
  }
  beating=setTimeout(beat,Math.max(10,50-(performance.now()-start)),run);
}
// Vuelve a empezar el dibujo de la pestaña actual, o lo detiene si no se ve.
function restartBoard(){
  clearTimeout(beating);const run=++drawRun;
  if(tab==='disenos'||document.hidden)return;
  if(inKeys()||tab==='probar'){repaint();return}
  if(inGradient()){drawEffect();return}
  if(tab==='memoria'){const all=pictures();frame=all?asSeen(all[memorySlot]):new Uint8Array(240);drawGuest();return}
  if(playing)beat(run);
  else if(tab==='efectos')drawEffect();
  else{frame=stillNow();drawGuest()}
}
const stillNow=()=>tab==='musica'?musicSample(prefs.musica.estilo):tab==='movimiento'?motionStill():screenSample(prefs.pantalla.estilo);
document.addEventListener('visibilitychange',restartBoard);

function tellNote(seen={}){
  if(inKeys()){$('note').textContent=keysNote();return}
  if(tab==='probar'){$('note').textContent=tryNote();return}
  const still=tab==='memoria'||inGradient()||(tab==='efectos'&&prefs.efecto.id===1);
  $('play').disabled=still;
  $('note').textContent=!playing&&!still?'En pausa. Pulsa Reanudar para verlo moverse.':tab==='efectos'?!inGradient()&&effectOf(prefs.efecto.id).reactive?'Pulsa teclas del dibujo para probarlo.':'Así se verá en tu teclado.':
    tab==='movimiento'?(motionNow().typing?'Pulsa teclas del dibujo para probarlo. Puesto en tu teclado, sigue lo que escribes de verdad.':'Así se verá en tu teclado.'):
    tab==='memoria'?'Aquí caben cinco fotos de colores.':
    seen.problema??(tab==='musica'&&seen.silencio?(live?.tab==='musica'?'No suena nada: el teclado espera apagado.':'No suena nada: esto es un ejemplo.'):'');
}

function renderList(){
  const v=view();
  $('list').replaceChildren(...v.items().flatMap(([group,list,fold])=>{
    const buttons=list.map(item=>{
      const b=document.createElement('button'),label=document.createElement('span');
      label.textContent=item.name;if(item.note)label.append(Object.assign(document.createElement('small'),{textContent:item.note}));
      if(item.title)b.title=item.title;
      if(item.icon)b.append(tile(...item.icon));else if(item.strip)b.append(strip(item.strip));else if(item.leds)b.append(thumb(item.leds()));b.append(label);b.dataset.id=item.id;
      b.onclick=()=>chooseItem(item.id);
      return b;
    });
    if(!group)return buttons;
    if(!fold)return [Object.assign(document.createElement('h3'),{textContent:group}),...buttons];
    // Un tema plegado: se abre uno cada vez. Los de teclas las enseñan dibujadas, una junto a otra.
    const box=document.createElement('details'),head=document.createElement('summary'),label=document.createElement('span'),inside=document.createElement('div');
    label.textContent=group;label.append(Object.assign(document.createElement('small'),{textContent:fold.note}));
    inside.className=fold.caps?'caps':'';inside.append(...buttons);
    head.append(tile(...fold.icon),label);box.append(head,inside);box.dataset.group=group;box.open=openGroup===group;
    box.ontoggle=()=>{
      if(box.open){openGroup=group;for(const other of $('list').querySelectorAll('details'))if(other!==box)other.open=false}
      else if(openGroup===group)openGroup='';
    };
    return [box];
  }));
  markList();
}
function chooseItem(id){
  view().choose(id);
  if(!inKeys())playing=playing||prefs.animar!==false;
  changed();
}
let openGroup='';
function markList(){
  const {pick,list}=view();$('listTitle').textContent=(typeof pick==='function'?pick():pick)??list;
  for(const b of $('list').querySelectorAll('button')){
    const current=b.dataset.id===String(view().current());
    b.setAttribute('aria-current',current);
    if(current&&b.offsetParent)b.scrollIntoView({block:'nearest'});
  }
}

// Muestra los valores elegidos en los controles.
function showControls(){
  const e=effectOf(prefs.efecto.id),fx=prefs.efecto,mu=prefs.musica,sc=prefs.pantalla;
  if(inKeys()){showKeyControls();showGuide();return}
  if(tab==='probar'){showTry();return}
  if(tab==='efectos'){
    const mix=fx.mezcla,plain=e.color===false&&!mix;
    $('fxRainbow').setAttribute('aria-checked',!mix&&(plain||fx.arcoiris));$('fxSingle').setAttribute('aria-checked',!mix&&!plain&&!fx.arcoiris);$('fxMixed').setAttribute('aria-checked',Boolean(mix));
    $('fxSingle').disabled=$('fxColor').disabled=plain;$('fxColor').value=fx.color;$('fxSingle').style.setProperty('--chip',fx.color);$('fxMixed').style.setProperty('--chip',gradient(mix??mixOf('Aurora')));
    for(const dot of $('fxDots').children){dot.disabled=plain;dot.setAttribute('aria-pressed',!mix&&!plain&&!fx.arcoiris&&dot.title===fx.color)}
    show('fxColor',!mix);show('fxDots',!mix);show('fxColors',Boolean(mix));markMixes('fxMixes',mix);if(mix)showGradientColors(mix,2);
    $('fxMoveTitle').textContent=mix?'Forma y brillo':'Movimiento y brillo';
    for(const id of ['fxShapeRow','fxTimesRow','fxStillRow'])show(id,Boolean(mix));
    $('fxShape').value=fx.forma;$('fxTimes').value=fx.veces;$('fxTimesText').textContent=times(fx.veces);$('fxBack').checked=fx.alreves;
    show('fxOptionRow',!mix&&Boolean(e.options));show('fxSpeedRow',!mix);
    if(e.options){$('fxOption').replaceChildren(...e.options.map((name,i)=>new Option(name,i)));$('fxOption').value=fx.opcion}
    $('fxSpeed').disabled=e.speed===false;$('fxSpeed').value=fx.velocidad;$('fxSpeedText').textContent=e.speed===false?'':fx.velocidad+1+' de 5';
    $('fxLevel').value=fx.brillo;$('fxLevelText').textContent=fx.brillo*25+' %';
  }else if(tab==='movimiento')showMovement();
  else if(tab==='musica'){
    const mix=musicOne(mu.estilo)?mu.paleta:null;markMixes('muMixes',mix);
    $('muRainbow').setAttribute('aria-checked',!mix&&mu.arcoiris);$('muSingle').setAttribute('aria-checked',!mix&&!mu.arcoiris);
    $('muColor').value=mu.color;$('muSingle').style.setProperty('--chip',mu.color);
    for(const dot of $('muDots').children)dot.setAttribute('aria-pressed',!mix&&!mu.arcoiris&&dot.title===mu.color);
    $('muGain').value=mu.sensibilidad;$('muGainText').textContent=mu.sensibilidad?(mu.sensibilidad>0?'+':'−')+Math.abs(mu.sensibilidad):'Normal';
    show('muWasdRow',musicWasd(mu.estilo));$('muWasd').checked=mu.wasd;
    $('muLevel').value=mu.brillo;$('muLevelText').textContent=mu.brillo*25+' %';
  }else if(tab==='pantalla'){
    $('scVivid').value=sc.viveza*100;$('scVividText').textContent=percent(sc.viveza);
    $('scSmooth').value=sc.suavidad*100;$('scSmoothText').textContent=percent(sc.suavidad);
    $('scLevel').value=sc.brillo*100;$('scLevelText').textContent=percent(sc.brillo);
    $('scScreen').value=sc.pantalla;
  }else if(tab==='memoria')showMemory();
}
function showMemory(){
  const all=pictures(),n=memorySlot,ready=kb.conexion==='ready'&&all;
  $('memTitle').textContent=slotName(n);
  $('memText').textContent=!all?'Conecta el teclado y pulsa Comprobar.':
    n===0?'Es la foto que ya traía tu teclado. La puedes ver y copiar, pero la app nunca la cambia.':
    isDark(all[n])?'Está libre. Guarda aquí uno de tus diseños.':'Puedes mostrarla, retocarla o guardar otro diseño en su lugar.';
  $('memEdit').disabled=!ready||isDark(all[n]);
  $('memStore').disabled=!ready||n===0;
  const b=kb.respaldo;
  $('memBackup').textContent=!b?'La app todavía no ha cambiado las luces, así que no hay nada que recuperar.':
    'Luz de antes: '+modeName(b.modo)+'. '+b.patrones.map(p=>slotName(p.patron)+': '+(isDark(decode(p.antes))?'vacía':'con otra foto')).concat('').join('. ')+
    'Copia del '+new Date(b.fecha).toLocaleDateString('es',{day:'numeric',month:'long',year:'numeric'})+'.';
}

// Los pasos de Pulsación, Teclas y Macros, con el que toca ahora marcado.
function showGuide(){
  const {guide}=view();if(!guide)return;
  const [names,now]=guide();
  $('steps').replaceChildren(...names.map((name,i)=>{
    const li=document.createElement('li');li.textContent=name;li.className=i<now?'done':'';if(i===now)li.setAttribute('aria-current','step');return li;
  }));
}
// Algo cambió en la pestaña: lista, controles, tablero, y el teclado si lo está mostrando en vivo.
function changed(){
  markList();showControls();
  $('viewTitle').textContent=itemName();$('viewText').textContent=view().text();
  $('play').textContent=playing?'Pausar':'Reanudar';
  keysDirty=Object.values(drafts).some(d=>d.size);tellDirty();
  board.inert=tab==='perfiles'||!inKeys()&&!(tab==='efectos'&&!inGradient()&&effectOf(prefs.efecto.id).reactive)&&!(tab==='movimiento'&&motionNow().typing);
  tellNote();restartBoard();keepPrefs();pushLive();showKeyboard();
}
function openTab(name){
  if(tab!==name)stopRecording();
  if(name!=='teclas')placing=null;
  afterRead=null;
  if(name==='probar')startTry();
  const before=tab;tab=prefs.tab=name;
  if(before!==name){endTrial();chosen.clear();profileChoice=rateChoice=null;catching=apart=rapidApart=onFn=false;for(const k of items){delete k.b.dataset.note;delete k.b.dataset.rapid;k.b.classList.remove('chosen','draft')}}
  if(before!==name&&['musica','pantalla','movimiento'].includes(before))call('vista.cerrar').catch(()=>{});
  document.body.dataset.tab=name;
  for(const e of document.querySelectorAll('[data-tab]'))if(e!==document.body)e.hidden=!e.dataset.tab.split(' ').includes(name);
  for(const b of $('tabs').querySelectorAll('[role=tab]')){
    const current=b.id==='tab-'+name;b.setAttribute('aria-selected',current);b.tabIndex=current?0:-1;
  }
  say('');showWhat(name);
  guest=name==='disenos'?null:repaint;
  if(name==='disenos'){clearTimeout(beating);drawRun++;board.inert=false;refresh();keepPrefs();showKeyboard();return}
  if(name==='pantalla')listScreens();
  if(name==='teclas'||name==='macros')listWriting();
  if(name==='teclas')listPrograms();
  if(name==='movimiento'&&!motionLooks.size)loadLooks();
  renderList();changed();playExamples();
  loadKeys();
}
// El idioma de Windows pudo cambiar desde la última vez.
async function listWriting(){
  const before=JSON.stringify(writing);await readWriting();
  if(JSON.stringify(writing)!==before){showIdeas();if(inKeys()){renderList();changed()}}
}
async function listScreens(){
  let screens=[];try{screens=await call('pantalla.lista')}catch{}
  $('scScreen').replaceChildren(new Option('Pantalla principal',''),...(screens.length>1?screens.map((s,i)=>new Option('Pantalla '+(i+1)+' ('+s.ancho+' × '+s.alto+')',s.id)):[]));
  $('scScreen').value=prefs.pantalla.pantalla;
  if($('scScreen').selectedIndex<0)$('scScreen').value='';
}

$('tabs').onclick=e=>{const b=e.target.closest('[role=tab]');if(b)openTab(b.id.slice(4))};
$('tabs').onkeydown=e=>{
  const all=[...$('tabs').querySelectorAll('[role=tab]')],i=all.indexOf(document.activeElement),next={ArrowRight:i+1,ArrowLeft:i-1,Home:0,End:all.length-1}[e.key];
  if(next===undefined)return;
  e.preventDefault();const b=all[(next+all.length)%all.length];b.focus();openTab(b.id.slice(4));
};
$('play').onclick=()=>{playing=!playing;prefs.animar=playing;changed()};
// Fuera de Diseños, un clic en una tecla del dibujo la «pulsa» y no edita nada.
board.addEventListener('click',e=>{
  if(tab==='disenos')return;
  e.stopPropagation();
  const k=items.find(k=>k.b===e.target);if(!k)return;
  if(inKeys())toggleKey(k);else if(tab==='efectos')press(k);
  else if(tab==='movimiento')call('vista.tecla',{tecla:k.slot}).catch(()=>{});
},true);

// Controles: cada uno cambia un valor y vuelve a dibujar.
const bind=(id,apply,event='oninput')=>{$(id)[event]=()=>{apply($(id));changed()}};
$('fxRainbow').onclick=()=>{prefs.efecto.arcoiris=true;prefs.efecto.mezcla=null;renderList();changed()};
$('fxSingle').onclick=()=>{prefs.efecto.arcoiris=false;prefs.efecto.mezcla=null;renderList();changed()};
const singleColor=value=>{prefs.efecto.arcoiris=false;prefs.efecto.mezcla=null;prefs.efecto.color=value;changed()};
function useGradient(colors){
  if(!prefs.efecto.mezcla)say('Tu teclado no mueve los degradados: este se queda quieto, como una foto. ¿Lo quieres en movimiento? Pulsa Que se mueva.');
  prefs.efecto.mezcla=colors;changed();
}
$('fxMixed').onclick=()=>useGradient(prefs.efecto.mezcla??mixOf('Aurora'));
fillMixes('fxMixes',useGradient);fillShapes('fxShape');
const showGradientColors=colorRow('fx',useGradient);
$('fxColor').oninput=()=>singleColor($('fxColor').value);
$('muRainbow').onclick=()=>{prefs.musica.arcoiris=true;prefs.musica.paleta=null;renderList();changed()};
$('muSingle').onclick=()=>{prefs.musica.arcoiris=false;prefs.musica.paleta=null;renderList();changed()};
fillMixes('muMixes',colors=>{
  if(!musicOne(prefs.musica.estilo)){prefs.musica.estilo='suave';say('Las figuras solo admiten arcoíris o un color. Te puse «Colores suaves», que sí usa varios.')}
  prefs.musica.paleta=colors;renderList();changed();
});
const musicColor=value=>{prefs.musica.arcoiris=false;prefs.musica.paleta=null;prefs.musica.color=value;changed()};
$('muColor').oninput=()=>musicColor($('muColor').value);
$('fxColor').onchange=$('muColor').onchange=renderList;
for(const [dots,pick] of [['fxDots',singleColor],['muDots',musicColor]])for(const value of oneColor){
  const b=document.createElement('button');b.className='dot';b.title=value;b.setAttribute('aria-label','Color '+value);
  b.style.setProperty('--color',value);b.onclick=()=>{pick(value);renderList()};$(dots).append(b);
}
// El mismo degradado, en las dos pestañas que llegan más lejos.
$('fxMove').onclick=()=>moveColors(prefs.efecto.mezcla,'Tus colores ya se mueven en el dibujo. Pulsa Poner en el teclado.');
$('fxEdit').onclick=()=>{
  const {mix,direction,brightness}=gradientOf(prefs.efecto);openTab('disenos');
  change(()=>{Object.assign(design,{effect:'mix',mix:structuredClone(mix),direction,backdrop:true,background:Math.max(5,brightness),paint:false});design.signature.enabled=false},
    'Es tu fondo. Apagué lo pintado y tu nombre: actívalos abajo si los quieres encima.');
};
$('fxShape').onchange=()=>{prefs.efecto.forma=$('fxShape').value;changed()};
$('fxTimes').oninput=()=>{prefs.efecto.veces=Number($('fxTimes').value);changed()};
$('fxBack').onchange=()=>{prefs.efecto.alreves=$('fxBack').checked;changed()};
bind('fxOption',i=>{prefs.efecto.opcion=Number(i.value)});
bind('fxSpeed',i=>{prefs.efecto.velocidad=Number(i.value)});
bind('fxLevel',i=>{prefs.efecto.brillo=Number(i.value)});
bind('muGain',i=>{prefs.musica.sensibilidad=Number(i.value)});
$('muWasd').onchange=()=>{prefs.musica.wasd=$('muWasd').checked;renderList();changed()};
bind('muLevel',i=>{prefs.musica.brillo=Number(i.value)});
bind('scScreen',i=>{prefs.pantalla.pantalla=i.value});
bind('scVivid',i=>{prefs.pantalla.viveza=i.value/100});bind('scSmooth',i=>{prefs.pantalla.suavidad=i.value/100});bind('scLevel',i=>{prefs.pantalla.brillo=i.value/100});
