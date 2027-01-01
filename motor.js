'use strict';
// Modelo de los diseños y efectos. Lo comparten el editor web y la aplicación de Windows.
// Aquí no hay interfaz, almacenamiento ni acceso al teclado.
const palettes={
  gold:['#ffe768','#ffd352','#ffbd31','#ffa52d'],
  ice:['#e1ffff','#71faff','#27c3ff','#749dff'],
  neon:['#00ffc3','#44caff','#ba77ff','#ff61cb'],
  fire:['#ff304d','#ff641e','#ffae26','#fff370']
};
const eitoKeys=()=>Array.from('EITO',l=>'Key'+l);
const defaults=()=>({format:'eito-rgb/3',model:'R82HE',effect:'rainbow',periodSeconds:8,
  background:85,signature:{enabled:true,keys:eitoKeys(),colors:[...palettes.gold],mode:'write',seconds:4},
  direction:'right',brightness:100,first:'#00e2cf',second:'#7358ff',
  mix:{colors:['#00ff9d','#00b7ff','#2a3bff','#7a4dff'],shape:'waves',times:1},
  paint:true,backdrop:true, // Apagar lo pintado o el fondo no borra sus colores.
  fixed:{KeyW:'#ff182e',KeyA:'#ff182e',KeyS:'#ff182e',KeyD:'#ff182e'}});
const color=v=>typeof v==='string' && /^#[a-f0-9]{6}$/i.test(v);
const validName=n=>typeof n==='string' && n.length>0 && n.length<=40 && n.trim()===n && !/[\x00-\x1f]/.test(n);
function parseProfile(p){
  const validRange=(x,min,max)=>Number.isInteger(x)&&x>=min&&x<=max;
  if(!p||p.model!=='R82HE'||!['eito-rgb/1','eito-rgb/2','eito-rgb/3'].includes(p.format)||
     !validRange(p.periodSeconds,2,20)||!p.fixed||typeof p.fixed!=='object'||Array.isArray(p.fixed)||
     !Object.entries(p.fixed).every(([k,v])=>allowed.has(k)&&color(v)))throw Error();
  const d=defaults();
  if(p.format==='eito-rgb/1'){
    if(p.effect!=='rainbow')throw Error();
    d.direction='left'; // Sentido de la vista previa original.
  }else{
    if(!['rainbow','two','pulse','solid','rings','spiral','aurora','mix'].includes(p.effect)||!['left','right'].includes(p.direction)||
       !validRange(p.brightness,0,100)||!color(p.first)||!color(p.second))throw Error();
    for(const key of ['effect','direction','brightness','first','second'])d[key]=p[key];
  }
  if(p.format==='eito-rgb/3'){
    const s=p.signature;
    if(!s||typeof s.enabled!=='boolean'||!validRange(p.background,0,100)||
       !Array.isArray(s.keys)||s.keys.length>12||new Set(s.keys).size!==s.keys.length||
       !s.keys.every(k=>allowed.has(k))||!Array.isArray(s.colors)||s.colors.length!==s.keys.length||
       !s.colors.every(color)||!['write','trail','ping','beat','steady'].includes(s.mode)||
       typeof s.seconds!=='number'||!validRange(s.seconds*2,2,20))throw Error();
    d.background=p.background;
    d.signature={enabled:s.enabled,keys:[...s.keys],colors:s.colors.map(c=>c.toLowerCase()),mode:s.mode,seconds:s.seconds};
    // Los diseños hechos antes no traen estos tres.
    for(const key of ['paint','backdrop'])if(p[key]!==undefined){if(typeof p[key]!=='boolean')throw Error();d[key]=p[key]}
    if(p.mix!==undefined){
      const {colors,shape,times}=p.mix??{};
      if(!Array.isArray(colors)||!validRange(colors.length,2,4)||!colors.every(color)||!Object.hasOwn(shapes,shape)||!validRange(times,1,4))throw Error();
      d.mix={colors:colors.map(c=>c.toLowerCase()),shape,times};
    }else if(p.effect==='mix')throw Error();
  }else{
    d.background=100;d.signature.enabled=false;
  }
  d.periodSeconds=p.periodSeconds;
  d.fixed=Object.fromEntries(Object.entries(p.fixed).map(([k,v])=>[k,v.toLowerCase()]));
  return d;
}

const rgb=hex=>[1,3,5].map(i=>parseInt(hex.slice(i,i+2),16));
const hex=channels=>'#'+channels.map(c=>Math.round(c).toString(16).padStart(2,'0')).join('');
const rainbow=Array.from({length:360},(_,h)=>hex([0,4,2].map(n=>{
  const a=(n+h/60)%6;
  return 35+215*(1-Math.min(1,Math.max(0,Math.min(a,4-a))));
})));
const wrap=x=>x-Math.floor(x);
const dim=(v,scale)=>scale===1?v:hex(rgb(v).map(c=>c*scale));
const smooth=t=>t<=0?0:t>=1?1:t*t*(3-2*t);
for(const k of items){
  const dx=(k.x+k.w/2-32)/4,dy=k.row-2.5;
  k.radius=Math.hypot(dx,dy)/6;k.angle=Math.atan2(dy,dx)/(2*Math.PI);
}

// Un punto entre varios colores, de 0 a 1.
const blend=(colors,at)=>{
  const place=Math.min(Math.max(at,0),1)*(colors.length-1),i=Math.min(Math.floor(place),colors.length-2),a=rgb(colors[i]),b=rgb(colors[i+1]);
  return hex(a.map((v,n)=>v+(b[n]-v)*(place-i)));
};
const speck=(k,n)=>wrap(Math.sin(k.slot*127.1+n)*43758.5453); // Un azar que siempre da lo mismo para cada tecla.
// Un degradado reparte de dos a cuatro colores por el teclado. Su forma dice en qué punto va cada tecla, de 0 a 1.
const across=k=>(k.x+k.w/2-2)/60,turnOf=x=>.5-.5*Math.cos(2*Math.PI*x);
const shapes={
  waves:k=>turnOf(.62*across(k)+.1*Math.sin(2*Math.PI*(k.row/5+.9*across(k)))+.05*k.row),
  side:across,
  down:k=>k.row/5,
  diagonal:k=>(2*across(k)+k.row/5)/3,
  center:k=>Math.min(1,k.radius/1.3),
  patches:k=>.5+.27*Math.sin(9*across(k)+1.5*k.row)+.23*Math.sin(5*across(k)-2.1*k.row+2),
  bands:across,
  random:k=>speck(k,5)
};
function mixAt({colors,shape,times},back,k){
  const turns=shapes[shape](k)*times,lap=Math.floor(turns);
  let at=lap%2?1-turns+lap:turns-lap; // Al repetirse va y vuelve, así no hay saltos.
  if(shape==='bands')at=Math.min(colors.length-1,Math.floor(at*colors.length))/(colors.length-1);
  return blend(colors,back?1-at:at);
}

// Color de la letra i de la firma s en la fase t, de 0 a 1.
function signatureAt(s,i,t){
  const n=s.keys.length,base=s.colors[i];
  if(s.mode==='steady')return base;
  let power,glint=0;
  if(s.mode==='write'){
    // Cada letra se queda encendida hasta completar el nombre.
    const age=t-i*.68/n,fade=1-smooth((t-.80)/.20);
    power=smooth((age+.014)/Math.min(.07,.55/n))*fade;
    glint=power*(1-smooth((age-.04)/.135));
  }else if(s.mode==='beat'){
    power=Math.exp(-200*(t-.22)**2)+.76*Math.exp(-170*(t-.46)**2);
  }else if(s.mode==='ping'){
    const head=(n-1)*(1-Math.cos(2*Math.PI*t))/2;
    power=n===1?.5+.5*Math.cos(2*Math.PI*t):Math.exp(-2*(i-head)**2);
  }else{
    const behind=wrap(t-i/n)*n;
    power=Math.exp(-1.25*behind)+.98*smooth((behind-n+.28)/.28);
  }
  power=Math.min(1,power);
  return hex(rgb(base).map(c=>c*(.12+.88*power)+(255-c)*glint*.88));
}
// Color del fondo del diseño d en la tecla k, sin aplicar brillos.
function backgroundAt(d,k,phase){
  if(d.effect==='mix')return mixAt(d.mix,d.direction==='left',k);
  const motion=d.direction==='right'?-phase:phase;
  let u=k.pos;
  if(d.effect==='rings')u=k.radius;
  if(d.effect==='spiral')u=k.angle+.66*k.radius;
  const t=wrap(u+motion);
  if(['rainbow','rings','spiral'].includes(d.effect))return rainbow[Math.floor(t*360)];
  if(d.effect==='solid')return d.first;
  const pulse=d.effect==='pulse',aurora=d.effect==='aurora';
  const wave=aurora?t+.23*Math.sin(2*Math.PI*(k.row/8+2*t)):t;
  const f=.5-.5*Math.cos(2*Math.PI*(pulse?phase:wave));
  const other=rgb(d.second);
  return hex(rgb(d.first).map((v,i)=>pulse?v*(.08+.92*f):v*(1-f)+other[i]*f));
}
// Prioridad: color fijo, firma y fondo. Cada capa se puede apagar.
const paintOf=(d,code)=>d.paint?d.fixed[code]:undefined;
const signatureStep=(d,code)=>d.signature.enabled&&!paintOf(d,code)?d.signature.keys.indexOf(code):-1;
const backdropAt=(d,k,phase)=>d.backdrop?dim(backgroundAt(d,k,phase),d.background/100):'#000000';

// Copia fija de un diseño: 80 colores, con todas las letras de la firma encendidas.
// La fase elige el instante del fondo. No modifica el diseño recibido.
const stillPhase=.325;
function stillOf(source,phase=stillPhase){
  const d=structuredClone(source);
  d.fixed=Object.fromEntries(items.map(k=>{
    const i=signatureStep(source,k.code);
    return [k.code,paintOf(source,k.code)??(i>=0?d.signature.colors[i]:backdropAt(source,k,phase))];
  }));
  d.paint=true;d.signature.enabled=false;
  return d;
}
const eitoStill=()=>stillOf(defaults());
const isStill=d=>d.paint&&Object.keys(d.fixed).length===items.length;
// Color de cada LED, como se ve en pantalla, después del brillo general.
const ledsOf=still=>items.map(k=>[k.slot,dim(still.fixed[k.code],still.brightness/100)]);
// El teclado toma cada número como cantidad de luz y la pantalla no. Sin convertirlos, los colores salen pastel en las teclas.
const lightCurve=2.2;
const toLight=c=>hex(rgb(c).map(v=>255*(v/255)**lightCurve));
const fromLight=c=>hex(rgb(c).map(v=>255*(v/255)**(1/lightCurve)));
