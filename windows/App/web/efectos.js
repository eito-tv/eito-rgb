'use strict';
// Los efectos que dibuja el propio teclado y su vista previa. Los tiempos, el orden y los colores se midieron ejecutando en
// un simulador el firmware de un teclado de la misma familia. Sin interfaz ni acceso al teclado. Los límites los comprueba Effects.cs.
for(const k of items){k.cx=(k.x+k.w/2)/4;k.col=Math.floor(k.cx)}

// Número fijo entre 0 y 1 para cada número.
const chance=n=>wrap(Math.sin(n*127.1+11.7)*43758.5453);
const mod=(n,m)=>n-m*Math.floor(n/m);
// Rueda de tono del teclado, de 0 a 255: rojo, verde, azul y rojo. Devuelve cantidad de luz de 0 a 1.
function wheel(h){
  h=mod(h,255);
  const a=(h%85)/85;
  return h<85?[1-a,a,0]:h<170?[0,1-a,a]:[a,0,1-a];
}
// Los seis colores que el teclado reparte al azar.
const lottery=[[1,0,0],[1,.5,0],[1,1,0],[0,1,0],[0,0,1],[1,0,1]];
const draw6=seed=>lottery[Math.floor(chance(seed)*6)];
// Sube y baja en 50 pasos.
const tri=n=>{n=mod(n,50);return n<25?n/25:2-n/25};
// Valor medido para cada lentitud, de 0 (rápido) a 4.
const at5=(list,slow)=>list[slow];
const pulse=(age,up,down)=>age<0||age>up+down?0:age<up?age/up:1-(age-up)/down;
const soft=slow=>[at5([82,123,125,226,318],slow),at5([100,123,135,194,318],slow)];
const long=slow=>[at5([205,245,350,510,1000],slow),at5([205,245,350,510,1000],slow)];

// Recorridos de la serpiente: fila a fila en zigzag, y de fuera hacia dentro.
const zigzag=[...items].sort((a,b)=>a.row-b.row||(a.row%2?b.cx-a.cx:a.cx-b.cx));
const inward=(()=>{
  const left=new Set(items),path=[];
  for(let ring=0;left.size;ring++){
    const pick=(test,order)=>{const side=[...left].filter(test).sort(order);side.forEach(k=>left.delete(k));path.push(...side)};
    pick(k=>k.row===ring,(a,b)=>a.cx-b.cx);
    pick(k=>k.cx>15-ring,(a,b)=>a.row-b.row);
    pick(k=>k.row===5-ring,(a,b)=>b.cx-a.cx);
    pick(k=>k.cx<1.2+ring,(a,b)=>b.row-a.row);
  }
  return path;
})();
[zigzag,inward].forEach((path,n)=>path.forEach((k,i)=>(k.turn??=[])[n]=i));

// Convergencia: cuándo se enciende cada tecla en un ciclo de 3800 ms. Entra por los lados, gira en el centro y vuelve a salir.
const center={2:{7:[800,1400],8:[860,1360]},3:{8:[900],7:[960]}};
for(const k of items){
  const {row:r,col:c}=k,up=r<3,from=up?c:15-c,out=c<8?7-c:c-8,times=[];
  if(from<=[6,9,6,6,9,5][r])times.push(from*(from<7?43:44));
  if(r===2&&(c===9||c===6)||r===3&&(c===9||c===6))times[0]=(r===2?{9:460,6:520}:{6:460,9:500})[c];
  times.push(...center[r]?.[c]??[]);
  const second={1:{7:1860,8:1760,9:1820},2:{6:1660,9:1720},3:{6:1700,9:1660},4:{6:1800,7:1760,8:1860}}[r]?.[c];
  if(second)times.push(second);
  else if(!center[r]?.[c]&&!(r===1&&c===8))times.push(2160+[0,40,100,140,200,240,260,300][Math.min(out,7)]);
  k.converge=times;
}

// Teclas pulsadas en el dibujo: [tecla, segundos]. Nunca las del teclado real.
let presses=[];

// at(k,ms,opción,lentitud,unColor) devuelve [fuerza, color], con el color como cantidad de luz. Con un color solo cuenta la fuerza.
const wave=(rate,hue,single)=>(k,ms,o,slow,mono)=>{
  const step=ms/(12*(slow+1)*rate);
  return mono?[tri(step+single(k,o))]:[1,wheel(2*step+hue(k,o))];
};
// El arcoíris quieto, por columnas.
const still=c=>wheel(c<7?Math.max(0,16.7*(c-1)):17*(c-2));
const kaleido=c=>8*Math.max(0,Math.min(6,c-1,15-c));
const effects=[
  {id:4,name:'Onda',text:'Los colores cruzan el teclado.',options:['Hacia la derecha','Hacia la izquierda','Hacia abajo','Hacia arriba'],
    at:wave(1,(k,o)=>[-8*k.col,8*k.col,-8*k.row,19*k.row][o],(k,o)=>[-2*k.col,2*k.col,-2*k.row,5*k.row][o])},
  {id:12,name:'Onda en zigzag',text:'Los colores cruzan el teclado, con las filas en zigzag.',options:['Hacia la derecha','Hacia la izquierda'],
    at:wave(1.5,(k,o)=>(o?8:-8)*(k.col-3*(k.row%2)),(k,o)=>(o?2:-2)*(k.col-3*(k.row%2)))},
  {id:15,name:'Onda circular',text:'Una mitad del teclado baja y la otra sube.',options:['Al revés del reloj','Como el reloj'],
    at:wave(1,(k,o)=>k.col<8?(o?8:-8)*k.row:o?83-8*k.row:8*k.row-87,(k,o)=>k.col<8?(o?2:-2)*k.row:o?21-2*k.row:2*k.row-23)},
  {id:11,name:'Caleidoscopio',text:'Los colores nacen en el centro o vuelven a él.',options:['Hacia fuera','Hacia dentro'],
    at:wave(1,(k,o)=>(o?-1:1)*kaleido(k.col),(k,o)=>(o?-1:1)*kaleido(k.col)/4)},
  {id:16,name:'Mosaico',text:'Cada tecla cambia de color por su cuenta.',
    at:(k,ms,o,slow,mono)=>{const step=ms/(10.25*(slow+1)),own=chance(k.slot);return mono?[tri(step+own*50)]:[1,wheel(2*step+own*255)]}},
  {id:9,name:'Remolino',text:'Las luces entran por los lados, giran en el centro y vuelven a salir.',
    at:(k,ms,o,slow)=>{
      const cycle=2520+640*slow,turn=Math.floor(ms/cycle),now=ms-turn*cycle,[up,down]=soft(slow);
      return brightest(k.converge.flatMap((t,n)=>[0,1].map(back=>[pulse(now+back*cycle-t*cycle/3800,up,down),(turn-back)*7+n*3+k.slot*11])));
    }},
  {id:10,name:'Arcos',text:'Arcos de luz que se abren desde la fila de arriba.',
    at:(k,ms,o,slow)=>{
      const step=at5([94,123,152,185,217],slow),far=Math.abs(k.col-6)+k.row,[up,down]=soft(slow),front=Math.floor((ms/step-far)/10);
      return brightest([0,1].map(n=>[pulse(ms-(far+(front-n)*10)*step,up,down),(front-n)*17+far*5+k.row*3]));
    }},
  {id:7,name:'Serpiente',text:'Una luz recorre el teclado tecla por tecla.',options:['En zigzag','En espiral'],
    at:(k,ms,o,slow)=>{
      const step=at5([51,75,100,125,151],slow),[up,down]=long(slow),lap=Math.floor((ms/step-k.turn[o])/80);
      return brightest([[pulse(ms-(k.turn[o]+lap*80)*step,up,down),lap*31+k.turn[o]]]);
    }},
  {id:18,name:'Meteoros',text:'Una luz cruza cada vez una fila distinta.',
    at:(k,ms,o,slow)=>{
      const step=at5([39,57,75,94,113],slow),[up,down]=soft(slow),turn=Math.floor(ms/(16*step));
      return brightest([0,1].map(n=>[Math.floor(chance((turn-n)*3)*6)===k.row?pulse(ms-((turn-n)*16+k.col)*step,up,down):0,(turn-n)*16+k.col]));
    }},
  {id:17,name:'Nieve',text:'Copos de luz que caen por las columnas.',
    at:(k,ms,o,slow)=>{
      const step=at5([62,94,125,156,187],slow),[up,down]=soft(slow),last=Math.floor(ms/step)-k.row;
      return brightest([0,1,2,3].map(n=>[Math.floor(chance((last-n)*7)*16)===k.col?pulse(ms-(last-n+k.row)*step,up,down):0,(last-n)*5+k.row]));
    }},
  {id:6,name:'Estrellas',text:'Teclas al azar se encienden y se apagan.',
    at:(k,ms,o,slow)=>{
      const step=at5([62,94,125,156,188],slow),[up,down]=long(slow),last=Math.floor(ms/step),all=[];
      for(let n=0;n*step<up+down+step;n++)if(items[Math.floor(chance((last-n)*3)*80)]===k)all.push([pulse(ms-(last-n)*step,up,down),(last-n)*13]);
      return brightest(all);
    }},
  {id:2,name:'Respiración',text:'Todo el teclado sube y baja despacio.',
    at:(k,ms,o,slow)=>{const u=ms/(2040*(slow+1));return [1-Math.abs(2*wrap(u)-1),wheel(85*Math.floor(u))]}},
  {id:3,name:'Ciclo de colores',text:'Todo el teclado pasa de un color a otro.',color:false,at:(k,ms,o,slow)=>[1,wheel(ms/(12*(slow+1)))]},
  {id:1,name:'Luz fija',text:'Todas las teclas encendidas, sin moverse.',speed:false,at:k=>[1,still(k.col)]},
  {id:5,name:'Ondas al pulsar',text:'Cada tecla que pulsas lanza un anillo de luz.',reactive:true,
    at:(k,ms,o,slow)=>{
      const step=at5([51,75,100,125,151],slow),up=at5([125,140,155,240,320],slow),down=at5([120,135,150,220,320],slow);
      return brightest(presses.map(([p,at])=>{
        const far=Math.round(Math.hypot(k.cx-p.cx,k.row-p.row));return [pulse(ms-at*1000-far*step,up,down),far*7+Math.round(at*10)];
      }));
    }},
  {id:8,name:'Rastro al pulsar',text:'La tecla que pulsas se enciende y se apaga.',reactive:true,
    at:(k,ms,o,slow)=>brightest(presses.filter(([p])=>p===k).map(([,at])=>[pressed(ms-at*1000,slow),Math.round(at*10)]))},
  {id:14,name:'Rayo al pulsar',text:'Al pulsar, la luz corre por toda la fila.',reactive:true,
    at:(k,ms,o,slow)=>{
      const step=at5([51,75,100,125,151],slow),[up,down]=soft(slow);
      return brightest(presses.filter(([p])=>p.row===k.row).map(([p,at])=>{const far=Math.abs(p.col-k.col);return [pulse(ms-at*1000-far*step,up,down),far*7+Math.round(at*10)]}));
    }},
  {id:19,name:'Apagar al pulsar',text:'La tecla que pulsas se apaga y vuelve poco a poco. ¿Lo quieres cambiando de color? Está en Movimiento.',reactive:true,
    at:(k,ms,o,slow)=>[1-Math.max(0,...presses.filter(([p])=>p===k).map(([,at])=>pressed(ms-at*1000,slow))),still(k.col)]}
];
// De varias luces en la misma tecla se ve la más fuerte: [fuerza, semilla del color].
function brightest(list){
  let best=[0,0];for(const l of list)if(l[0]>best[0])best=l;
  return [best[0],draw6(best[1])];
}
// Encendida mientras se mantiene, aquí un instante, y baja al soltarla.
const pressed=(age,slow)=>age<0?0:age<120?1:Math.max(0,1-(age-120)/at5([200,270,345,420,500],slow));
const effectOf=id=>effects.find(e=>e.id===id);

// Los colores de las 80 teclas, tres bytes por tecla, como se ven en pantalla. color: #rrggbb o null para arcoíris. t, en segundos.
function paintEffect(out,effect,{opcion,brillo,velocidad=2,color},t){
  const base=color?rgb(toLight(color)).map(v=>v/255):null;
  presses=presses.filter(([,at])=>t-at<4);
  items.forEach((k,i)=>{
    const [power,own]=effect.at(k,t*1000,opcion,4-velocidad,Boolean(base)),c=base??own;
    for(let n=0;n<3;n++)out[i*3+n]=Math.round(255*(c[n]*power*brillo/4)**(1/lightCurve));
  });
  return out;
}
// Un instante que explica cada efecto, para las miniaturas.
function effectStill(effect,settings){
  const saved=presses,key=code=>items.find(k=>k.code===code);
  presses=[[key('KeyT'),3.5],[key('KeyL'),3.65],[key('KeyD'),3.85]];
  const frame=paintEffect(new Uint8Array(240),effect,settings,effect.id===2?1.02:4);
  presses=saved;
  return frame;
}

// Un modo del teclado son siete números: tipo, 4 menos la velocidad, brillo, opción y clase de color, y el color.
function readMode(mode){
  const [id,slow,brillo,kind,...light]=mode;
  return {id,velocidad:4-slow,brillo,opcion:kind>>4,color:(kind&15)===8?null:fromLight(hex(light))};
}
function modeName(mode){
  const {id,color,opcion}=readMode(mode),effect=effectOf(id);
  if(id===13)return 'Tu foto '+(opcion+1);
  return !effect?'Un efecto de GearHub':effect.name+(effect.color===false||color?'':', arcoíris');
}
