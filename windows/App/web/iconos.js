'use strict';
// Dibujos de las listas: un trazo propio en un cuadro de 24 × 24, sobre una ficha de color.
const tints={rojo:'#ff5263',naranja:'#ff9440',oro:'#ffcb47',verde:'#54dd8f',turquesa:'#38d6c7',rosa:'#ff78c8',violeta:'#b990ff',gris:'#b5aca1'};
const icons={
  rayo:'M13 3 5 14h6l-1 7 8-11h-6Z',mando:'M7.500 8h9a5 5 0 0 1 4.800 6.300c-.8 3-3.300 3.200-4.800.9L15.500 14h-7l-1 1.200c-1.500 2.300-4 2.100-4.800-.9A5 5 0 0 1 7.500 8ZM8 10v3M6.500 11.500h3M16 11.500h.01',
  codigo:'M8.500 7 4 12l4.500 5M15.500 7 20 12l-4.500 5M13 5l-2 14',lapiz:'M4 20l1-4.500L16 4.500 19.500 8 8.500 19ZM14 6.500 17.500 10',
  tecla:'M4 6.500A1.500 1.500 0 0 1 5.500 5h13A1.500 1.500 0 0 1 20 6.500v11a1.500 1.500 0 0 1-1.500 1.500h-13A1.500 1.500 0 0 1 4 17.500ZM9 15l3-7 3 7M10 13h4',
  volver:'M9 5 4.500 9.500 9 14M5 9.500h9a5 5 0 0 1 0 10h-3',nada:'M12 4a8 8 0 1 0 0 16 8 8 0 0 0 0-16ZM6.500 6.500l11 11',
  abrir:'M12 4H5v15h15v-7M15 4h5v5M20 4l-9 9',macro:'M4 6h9M4 12h5M4 18h9M17 9l3 3-3 3M13 12h7',
  apagar:'M12 4v8M7.500 7a7 7 0 1 0 9 0',sonido:'M4 9.500v5h3.500L12 18.500v-13L7.500 9.500ZM15.500 9a4 4 0 0 1 0 6M18 6.500a8 8 0 0 1 0 11',
  copiar:'M9 9h11v11H9ZM15 9V4H4v11h5',mas:'M12 5v14M5 12h14',doble:'M4 5h7v7H4ZM13 12h7v7h-7ZM15 6.500h3.500V10M9 17.500H5.500V14',
  chat:'M4 5h16v11h-9l-5 4v-4H4Z',raton:'M12 4a5 5 0 0 1 5 5v6a5 5 0 0 1-10 0V9a5 5 0 0 1 5-5ZM12 7.500v3',enter:'M19 6v7H6M9.500 9 5.500 13l4 4',
  cambio:'M4 9h15M15.500 5.500 19 9M20 15H5M8.500 18.500 5 15'
};
const svgNode=(name,attributes)=>{
  const node=document.createElementNS('http://www.w3.org/2000/svg',name);
  for(const [key,value] of Object.entries(attributes))node.setAttribute(key,value);
  return node;
};
// Una ficha con un dibujo de arriba, o con un número.
function tile(icon,tint){
  const box=document.createElement('i');box.className='tile';box.ariaHidden='true';box.style.setProperty('--tint',tints[tint]);
  if(typeof icon==='number'){box.textContent=icon;return box}
  const drawing=svgNode('svg',{viewBox:'0 0 24 24'});drawing.append(svgNode('path',{d:icons[icon]}));box.append(drawing);
  return box;
}
// Una tecla blanca con su nombre, como las del R82 HE.
const keycap=(text,kind='')=>Object.assign(document.createElement('kbd'),{textContent:text,className:kind});
// «Esta tecla» → «hace esto», para Teclas.
const turnsInto=(from,to)=>[keycap(from),svgNode('svg',{viewBox:'0 0 24 24',class:'arrow'}),keycap(to,'new')].map(node=>{
  if(node.classList.contains('arrow'))node.append(svgNode('path',{d:'M4 12h15M13 6l6 6-6 6'}));
  return node;
});
