'use strict';
// Qué escribe cada tecla según el idioma de Windows, y todo lo que puede hacer una tecla, para elegirlo viéndolo.
// El teclado envía números de tecla. Que Alt Gr + Q dé una arroba lo decide Windows: por eso se le pregunta (TypingLayout.cs).
let writing={idioma:'',signos:[]};
const signOf=new Map(),signAt=new Map(); // Por carácter, y por tecla con sus ayudas.
const placeOf=(usage,mods)=>[...mods].sort().concat(usage).join();
async function readWriting(){
  try{writing=await call('windows.escritura')}catch{return} // Sin esto quedan los nombres de siempre.
  signOf.clear();signAt.clear();
  for(const s of writing.signos){signOf.set(s.c,s);signAt.set(placeOf(s.tecla,s.con),s)}
  // Cada tecla se llama como lo que escribe: la que pone «;» puede ser la ñ.
  for(const s of writing.signos)if(!s.con.length)usages.set(s.tecla,s.c.toLocaleUpperCase('es'));
}
const signAction=s=>s.con.length?[0,...s.con,s.tecla,...NOTHING].slice(0,4):[0,0,s.tecla,0];
// El signo que da una tecla con Shift o Alt Gr, o nada. Una letra con Shift se sigue llamando «Shift + A».
function signNamed(a){
  if(a[0]!==0)return;
  const parts=a.slice(1).filter(Boolean),s=signAt.get(placeOf(parts.at(-1),parts.slice(0,-1)));
  return s?.con.length&&(s.con.includes(230)||!isLetter(s.c))?s:undefined;
}
const isLetter=c=>/\p{L}/u.test(c);
const signNames={'@':'arroba','#':'gato numeral hashtag almohadilla','$':'pesos dólar','%':'por ciento porcentaje','&':'y ampersand','/':'diagonal barra entre','\\':'diagonal invertida barra inversa','|':'barra vertical',
  '(':'abrir paréntesis','[':'abrir corchete','{':'abrir llave',')':'cerrar paréntesis',']':'cerrar corchete','}':'cerrar llave','<':'menor que','>':'mayor que','=':'igual','+':'más','-':'guion menos','_':'guion bajo',
  '*':'asterisco por',"'":'comilla simple apóstrofo','"':'comillas','`':'acento grave comilla invertida','´':'acento','¨':'diéresis','^':'circunflejo potencia gorrito','~':'virgulilla tilde','¿':'abrir pregunta interrogación',
  '?':'cerrar pregunta interrogación','¡':'abrir exclamación admiración','!':'cerrar exclamación admiración','.':'punto',',':'coma',';':'punto y coma',':':'dos puntos','°':'grado','¬':'negación','€':'euro','£':'libra'};
const firstSigns=[...'@#<>{}[]()/\\|&$%=+-*_"\'`~^¿?¡!.,;:°¬'];
const signs=()=>{
  const rank=c=>{const i=firstSigns.indexOf(c);return i<0?99:i};
  return writing.signos.filter(s=>!isLetter(s.c)&&!/\d/.test(s.c)).sort((a,b)=>rank(a.c)-rank(b.c));
};
const signTitle=s=>{const name=signNames[s.c]??'';return s.c+(name?': '+name:'')+(s.muerta?'. Sale al pulsar la tecla siguiente':'')};
const signItem=s=>({id:signAction(s).join(),name:s.c,title:signTitle(s),words:(signNames[s.c]??'')+' símbolo signo',says:'Escribe '+s.c});

// Teclas sueltas, por número de USB.
const keyItem=(usage,words='')=>({id:[0,0,usage,0].join(),name:usages.get(usage),title:'Ser la tecla '+usages.get(usage),words:words+' tecla',says:'Tecla '+usages.get(usage)});
const span=(from,to)=>Array.from({length:to-from+1},(_,i)=>from+i);
const otherKeys=[41,43,57,40,42,44,76,73,74,77,75,78,80,82,81,79,70,71,72,101,224,225,226,227,228,229,230,231];
const keyWords={42:'retroceso backspace',76:'suprimir delete del',74:'home',77:'end',75:'page up',78:'page down',57:'caps lock mayúsculas',43:'tabulador',44:'barra space',70:'captura print screen',101:'menú contextual',
  80:'flecha izquierda',79:'flecha derecha',82:'flecha arriba',81:'flecha abajo',224:'control',227:'windows',230:'altgr'};
const mouseKeys=[['Clic izquierdo','Clic izq.',[1,0,240,0]],['Clic derecho','Clic der.',[1,0,241,0]],['Clic con la rueda','Rueda',[1,0,242,0]],['Atrás','Atrás',[1,0,243,0]],['Adelante','Adelante',[1,0,244,0]],
  ['Rueda hacia arriba','Rueda ↑',[1,0,245,1]],['Rueda hacia abajo','Rueda ↓',[1,0,245,255]]];
// [tema, cosas, {nota, ficha, si son teclas dibujadas}].
const keyThemes=()=>{
  const letters=writing.signos.filter(s=>!s.con.length&&isLetter(s.c)&&s.tecla>29).map(s=>keyItem(s.tecla,'eñe'));
  return [
    ...(writing.signos.length?[['Símbolos',signs().map(signItem),{note:'@ # < > { } y todos',icon:['@','oro'],caps:true}]]:[]),
    ['Letras y números',[...span(4,17).map(u=>keyItem(u,'letra')),...letters,...span(18,29).map(u=>keyItem(u,'letra')),...span(30,39).map(u=>keyItem(u,'número'))],{note:'A, B, C… 1, 2, 3…',icon:['A','verde'],caps:true}],
    ['Flechas, Enter y F1…',[...otherKeys.map(u=>keyItem(u,keyWords[u])),...span(58,69).map(u=>keyItem(u)),...span(104,115).map(u=>keyItem(u))],{note:'Esc, Ctrl, Supr, F1 a F24',icon:['enter','turquesa'],caps:true}],
    ['Números del costado',[83,...span(84,99)].map(u=>keyItem(u,'teclado numérico')),{note:'Los del teclado numérico',icon:[7,'gris'],caps:true}],
    ['Mouse',mouseKeys.map(([name,,a])=>({id:a.join(),name,words:'ratón mouse click scroll'})),{note:'Clics y rueda',icon:['raton','naranja']}]
  ];
};

// Lo que traen dibujado las teclas del R82 HE, en inglés. Con Windows en español muchas escriben otra cosa.
const printed={Digit1:'!',Digit2:'@',Digit3:'#',Digit4:'$',Digit5:'%',Digit6:'^',Digit7:'&',Digit8:'*',Digit9:'(',Digit0:')',Minus:'-',Equal:'=',BracketLeft:'[',BracketRight:']',
  Semicolon:';',Quote:"'",Comma:'<',Period:'>',Slash:'/'};
const printedSigns=()=>items.flatMap(k=>{const s=signOf.get(printed[k.code]);return s&&(s.con.length||s.tecla!==usageFrom(k.code))?[[k.slot,signAction(s)]]:[]});

// Escribir un texto: cada letra son las teclas que pulsaría una persona. Los acentos van en dos: el acento y la vocal.
const accents={'\u0301':'´','\u0308':'¨','\u0302':'^','\u0300':'`','\u0303':'~'};
function strokesOf(c){
  if(c===' ')return [{tecla:44,con:[]}];
  const s=signOf.get(c);if(s)return s.muerta?[s,{tecla:44,con:[]}]:[s];
  const [base,mark]=c.normalize('NFD'),dead=signOf.get(accents[mark]),letter=signOf.get(base);
  return dead?.muerta&&letter?[dead,letter]:null;
}
// Al revés: qué texto escriben unos toques, o null si no es solo texto.
function textFrom(strokes){
  let text='',dead='';
  for(const {tecla,con} of strokes){
    const s=tecla===44&&!con.length?{c:' '}:signAt.get(placeOf(tecla,con));
    if(!s)return null;
    if(dead){
      const mark=Object.keys(accents).find(m=>accents[m]===dead),joined=(s.c+mark).normalize('NFC');
      if(s.c!==' '&&joined.length>1)return null;
      text+=s.c===' '?dead:joined;dead='';
    }else if(s.muerta)dead=s.c;else text+=s.c;
  }
  return dead?null:text;
}
