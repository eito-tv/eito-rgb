'use strict';
// Ejemplos dibujados: cómo se porta Rapid Trigger, SnapKey o la tecla que estás cambiando. Son dibujos: no leen ni tocan el teclado.
// Cada uno es una lista de momentos, [milisegundos, lo que está pasando, letrero]. app.css dice cómo se ve cada cosa que pasa.
// Dan tres vueltas y se quedan en el último momento, para no gastar mientras juegas. Un clic los repite.
// Con las animaciones de Windows apagadas pasan a saltos: nada se desliza (app.css).
const laps=3,examples=new Map(); // El dibujo → su pestaña, sus momentos y su reloj.
function showMoment(id,[,now,sign=''],told=$(id).parentNode.querySelector('.told')){$(id).dataset.now=now;if(told)told.textContent=sign}
function restExample(id){const e=examples.get(id);clearTimeout(e.clock);if(e.moments.length)showMoment(id,e.moments.at(-1))}
function playExample(id){
  const e=examples.get(id);let at=0;clearTimeout(e.clock);
  const next=()=>{
    if(e.tab!==tab||document.hidden)return restExample(id);
    const moment=e.moments[at%e.moments.length];showMoment(id,moment);
    if(++at<laps*e.moments.length)e.clock=setTimeout(next,moment[0]);
  };
  if(e.moments.length)next();else delete $(id).dataset.now;
}
// Pone otros momentos. Si son los mismos, sigue por donde iba.
function setExample(id,moments){
  const e=examples.get(id),same=JSON.stringify(moments)===JSON.stringify(e.moments);
  e.moments=moments;if(!same)playExample(id);
}
function addExample(id,where,moments=[]){
  examples.set(id,{tab:where,moments,clock:0});
  $(id).title='Ver otra vez';$(id).onclick=()=>playExample(id);
}
const playExamples=()=>{for(const [id,e] of examples)if(e.tab===tab)playExample(id)};
document.addEventListener('visibilitychange',()=>{if(document.hidden)for(const id of examples.keys())restExample(id)});

// Una tecla vista de lado. Baja dentro de su hueco y se enciende cuando la PC la cuenta como pulsada.
function sideKey(x,name,letter,sign){
  const key=svgNode('g',{class:name,transform:'translate('+x+' 0)'}),cap=svgNode('g',{class:'cap'}),text=(y,words,kind)=>{const t=svgNode('text',{x:24,y,class:kind});t.textContent=words;return t};
  cap.append(svgNode('path',{d:'M4 27h40v7H4Z',class:'glow'}),svgNode('path',{d:'M8 24 4 32h40l-4-8Z',class:'front'}),svgNode('path',{d:'M8 24 13 5h22l5 19Z',class:'face'}),text(19,letter,'letter'));
  key.append(svgNode('path',{d:'M1 36v30h46V36',class:'hole'}),cap,text(80,sign,'sign'));return key;
}
$('rtDraw').append(sideKey(4,'plainKey','D','Normal'),sideKey(60,'rapidKey','D','Rapid'));
$('snDraw').append(sideKey(4,'leftKey','A','Izquierda'),sideKey(60,'rightKey','D','Derecha'));
// El mismo dedo en las dos: levantarlo un poco solo suelta la que tiene Rapid Trigger.
addExample('rtDraw','pulsacion',[
  [800,'','Mismo dedo, dos teclas'],[600,'down plain rapid','Normal: 1, Rapid: 1'],[420,'mid plain','Levantas un poco'],[420,'down plain rapid','Normal: 1, Rapid: 2'],
  [420,'mid plain','Levantas un poco'],[600,'down plain rapid','Normal: 1, Rapid: 3'],[1500,'','Normal: 1, Rapid: 3']
]);
addExample('snDraw','pulsacion',[[700,'',''],[1000,'leftDown left','Mantienes A'],[1400,'leftDown rightDown right','Pulsas D sin soltar A'],[900,'','Cambias al instante']]);
