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
  cambio:'M4 9h15M15.500 5.500 19 9M20 15H5M8.500 18.500 5 15',bucle:'M5 12a7 7 0 0 1 12-5l2 2M19 4v5h-5M19 12a7 7 0 0 1-12 5l-2-2M5 20v-5h5',
  fija:'M8 4h8M9 4v6l-3 4h12l-3-4V4M12 14v6',linterna:'M8 9h8v11H8ZM6.500 5h11L16 9H8ZM12 13v2M4 2.500 5 4M12 1.500V3M20 2.500 19 4',buscar:'M11 5a6 6 0 1 0 0 12 6 6 0 0 0 0-12ZM15.500 15.500 20 20',
  rifle:'M2 9h12V7h2v2h6v2.500h-6V13h-2.500l.800 4H11.500l-1.200-4H7l-2.500 3.500H2Z',pistola:'M4 7h16v4.500h-8.500c0 2-1 3-2.500 3L8 19H4.500L6 11.500H4ZM9.500 11.500v1.500',
  luz:'M12 4v2M5 7l1.500 1.500M19 7l-1.500 1.500M4 14h2M18 14h2M8.500 14a3.500 3.500 0 1 1 7 0c0 1.500-1.500 2-1.500 4h-4c0-2-1.500-2.500-1.500-4Z',prueba:'M4 12.500 9 17.500 20 6.500'
};
const svgNode=(name,attributes)=>{
  const node=document.createElementNS('http://www.w3.org/2000/svg',name);
  for(const [key,value] of Object.entries(attributes))node.setAttribute(key,value);
  return node;
};
const makeButton=(text,use,kind='')=>{const b=document.createElement('button');b.textContent=text;b.className=kind;b.onclick=use;return b};
// Una ficha con un dibujo de arriba, o con un número o un signo.
function tile(icon,tint){
  const box=document.createElement('i');box.className='tile';box.ariaHidden='true';box.style.setProperty('--tint',tints[tint]);
  if(!(icon in icons)){box.textContent=icon;return box}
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
