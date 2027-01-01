'use strict';
// Las tres clases de macro: repetir una tecla, escribir un texto y varias teclas seguidas.
// El teclado solo guarda pasos, [código, si se pulsa, milisegundos de espera después]. La clase se deduce de ellos.
const macroRoom=250,usualPause=30,longPause=200,chatPause=200,enterKey=40;
const sizeOf=pasos=>pasos.reduce((n,[,,ms])=>n+(ms>0&&ms<128?2:4),0);
const tapOf=(code,down=usualPause,after=usualPause)=>[[code,1,down],[code,0,after]];
const isHelper=code=>code>=224&&code<=231;

// Repetir: la primera vez sale al instante y después espera, para que un toque no cuente como dos. El teclado la para al soltar.
// Los pasos llenan la macro, y al acabar empieza otra vez.
const repeatStart={tecla:null,espera:250,veces:8};
function buildRepeat({tecla,espera,veces}){
  const period=1000/veces,down=Math.round(Math.min(127,Math.max(20,Math.min(60,period*.4),period-127))),up=Math.round(period-down),next=tapOf(tecla,down,up);
  const pasos=tapOf(tecla,down,Math.max(espera,up));
  while(sizeOf(pasos)+sizeOf(next)<=macroRoom)pasos.push(...next.map(p=>[...p]));
  return pasos;
}
function readRepeat(pasos){
  if(pasos.length<16||pasos.length%2)return null;
  const [[tecla,,down],[,,first]]=pasos,up=pasos.at(-1)[2];
  const same=pasos.every(([code,pressed,ms],i)=>code===tecla&&pressed===(i%2?0:1)&&ms===(i%2?i===1?first:up:down));
  return same&&first>=up?{tecla,espera:first===up?0:first,veces:Math.round(1000/(down+up))}:null;
}

// Escribir: cada letra, con Shift o Alt Gr si hacen falta. Antes puede abrir el chat del juego y después enviar.
const textStart={texto:'',chat:false,enviar:false};
const chatKey=()=>signOf.get('y')?.tecla??28;
const unwritable=texto=>[...new Set(texto)].filter(c=>!strokesOf(c));
function buildText({texto,chat,enviar}){
  const pasos=chat?tapOf(chatKey(),usualPause,chatPause):[];let held=[];
  const hold=next=>{
    for(const m of held.filter(m=>!next.includes(m)).reverse())pasos.push([m,0,5]);
    for(const m of next.filter(m=>!held.includes(m)))pasos.push([m,1,5]);
    held=next;
  };
  for(const c of texto)for(const {tecla,con} of strokesOf(c)??[]){hold(con);pasos.push(...tapOf(tecla,15,15))}
  hold([]);
  return enviar&&texto?[...pasos,...tapOf(enterKey)]:pasos;
}
function readText(pasos){
  const strokes=[],held=new Set();
  for(let i=0;i<pasos.length;i++){
    const [code,down]=pasos[i];
    if(isHelper(code)){held[down?'add':'delete'](code);continue}
    if(!down||pasos[i+1]?.[0]!==code)return null;
    strokes.push({tecla:code,con:[...held],wait:pasos[++i][2]});
  }
  const plainly=s=>s&&!s.con.length,enviar=plainly(strokes.at(-1))&&strokes.at(-1).tecla===enterKey;
  if(enviar)strokes.pop();
  const chat=strokes.length>1&&plainly(strokes[0])&&strokes[0].tecla===chatKey()&&strokes[0].wait>=chatPause;
  if(chat)strokes.shift();
  const texto=strokes.length?textFrom(strokes):null;
  return texto?{texto,chat,enviar}:null;
}

// Varias teclas: los pasos se agrupan en trozos que empiezan y acaban sin nada pulsado, como «Ctrl + C». Así se mueven o se quitan enteros.
function piecesOf(pasos){
  const pieces=[];let held=0,from=0;
  pasos.forEach(([,down],i)=>{
    held+=down?1:-1;
    if(!held){pieces.push({from,to:i+1,wait:pasos[i][2]});from=i+1}
  });
  if(held)pieces.push({from,to:pasos.length,wait:0}); // Mientras se graba puede quedar algo pulsado.
  return pieces.map(p=>({...p,name:pieceName(pasos.slice(p.from,p.to))}));
}
function pieceName(part){
  const downs=part.filter(p=>p[1]),up=part.findIndex(p=>!p[1]);
  if(up===downs.length||up<0)return downs.map(p=>stepName(p[0])).join(' + '); // Primero se pulsan todas y luego se sueltan.
  return part.map(([code,down],i)=>!down&&part[i-1]?.[0]===code&&part[i-1][1]?'':stepName(code)+(part[i+1]?.[0]===code&&down?'':down?' ↓':' ↑')).filter(Boolean).join(' ');
}

const mouseNames=new Map(mouseKeys.slice(0,5).map(([name,,a])=>[a[2],name]));
const stepName=code=>mouseNames.get(code)??usages.get(code)??'tecla '+code;
const kinds=[
  {id:'repetir',name:'Repetir una tecla',note:'Mientras la mantienes',icon:['bucle','oro'],read:readRepeat},
  {id:'texto',name:'Escribir un texto',note:'Una frase con un toque',icon:['chat','verde'],read:readText},
  {id:'pasos',name:'Varias teclas seguidas',note:'Las grabas y se repiten',icon:['macro','rosa'],read:pasos=>pasos}
];
// Las que ya vienen hechas. Solo falta guardarlas y ponerlas en una tecla.
const samples=[
  ['Para Left 4 Dead 2',[
    {id:'arma',name:'Cambio de arma',note:'Q: un toque, o sin parar',icon:['cambio','rojo'],tipo:'repetir',pasos:()=>buildRepeat({tecla:20,espera:250,veces:8})},
    {id:'linterna',name:'Linterna que parpadea',note:'F: se prende y se apaga',icon:['linterna','oro'],tipo:'repetir',pasos:()=>buildRepeat({tecla:9,espera:300,veces:6})},
    {id:'saludo',name:'gg en el chat',note:'Abre el chat, escribe y envía',icon:['chat','verde'],tipo:'texto',pasos:()=>buildText({texto:'gg',chat:true,enviar:true})}
  ]],
  ['Para trabajar',[
    {id:'copiar',name:'Copiar todo',note:'Ctrl A y después Ctrl C',icon:['copiar','violeta'],tipo:'pasos',pasos:()=>[[224,4],[224,6]].flatMap(chord)},
    {id:'linea',name:'Línea nueva abajo',note:'Fin y Enter. Para programar',icon:['enter','turquesa'],tipo:'pasos',pasos:()=>[[77],[40]].flatMap(chord)},
    {id:'doble',name:'Doble clic',note:'Dos clics seguidos',icon:['raton','naranja'],tipo:'pasos',pasos:()=>[[240],[240]].flatMap(chord)}
  ]]
];
const chord=codes=>[...codes.map(c=>[c,1,usualPause]),...codes.toReversed().map(c=>[c,0,usualPause])];
