'use strict';
// Abrir programas con una tecla. Windows los abre con un acceso directo del menú Inicio: ver Programs.cs.
let programs=[],installed=null; // Los que ya están preparados, y todo lo que hay en el menú Inicio.
const programAction=p=>[0,224,226,104+p.tecla];
async function listPrograms(){
  try{programs=await call('programas.lista')}catch(e){say(e.message)}
  if(tab==='teclas'){renderList();changed()}
}
let picking=0; // Cambia cada vez que se abre la ventana: una respuesta tardía no toca otra tecla.
const preparing=on=>{$('prList').inert=on;$('prFile').disabled=on};
async function useProgram(op,data){
  const mine=picking;
  $('prNote').textContent='Preparando el programa…';preparing(true);
  let program;
  try{program=await call(op,{...data,primera:prefs.programa})}
  catch(e){if(mine===picking)$('prNote').textContent=e.message;return}
  finally{if(mine===picking)preparing(false)}
  if(program&&!programs.some(p=>p.nombre===program.nombre)){programs.push(program);prefs.programa=(program.tecla+1)%12;keepPrefs()}
  if(mine!==picking||!$('programs').open){if(tab==='teclas')renderList();return}
  $('prNote').textContent='';
  if(!program)return; // Se cerró la ventana de archivos sin elegir.
  $('programs').close();
  assign(()=>programAction(program));renderList();changed();
}
function showInstalled(){
  const words=plain($('prSearch').value).split(' ').filter(Boolean),found=(installed??[]).filter(p=>words.every(w=>plain(p.nombre).includes(w)));
  $('prList').replaceChildren(...found.map(p=>{
    const b=document.createElement('button');b.type='button';b.textContent=p.nombre;b.onclick=()=>useProgram('programas.agregar',{id:p.id});return b;
  }));
  if(!$('prList').inert)$('prNote').textContent=!installed?'Buscando tus programas…':found.length?'':'No está en el menú Inicio. Prueba con Buscar un archivo.';
}
const plain=text=>text.toLocaleLowerCase('es').normalize('NFD').replace(/[\u0300-\u036f]/g,'');
async function pickProgram(){
  const [slot]=chosen;
  if(slot===undefined){say('Primero pulsa en el dibujo la tecla que quieres cambiar.');return}
  if(!keys||locked(slot)){say(keys?locked(slot):'Primero hay que leer tus teclas. Pulsa Comprobar.');return}
  picking++;preparing(false);
  $('prSearch').value='';showInstalled();$('programs').showModal();$('prSearch').focus();
  try{installed=await call('programas.instalados')}catch(e){installed??=[];$('prNote').textContent=e.message;return}
  showInstalled();
}
$('prSearch').oninput=showInstalled;
$('prSearch').onkeydown=e=>{if(e.key==='Enter'){e.preventDefault();$('prList').querySelector('button')?.click()}};
$('prFile').onclick=()=>useProgram('programas.buscar',{});
$('prCancel').onclick=()=>$('programs').close();
// Quita el acceso directo del menú Inicio. Las teclas que lo usaban dejan de abrir algo.
async function dropProgram(){
  const [slot]=chosen,p=programs.find(p=>p.tecla===action(slot)[3]-104);
  if(!p||!await ask({title:'¿Quitar «'+p.nombre+'» de la lista?',text:'Las teclas que lo abren dejarán de hacerlo. El programa no se desinstala.',buttons:[['Cancelar',null],['Quitar',true,true]]}))return;
  try{await call('programas.quitar',{nombre:p.nombre})}catch(e){say(e.message);return}
  assign(factoryOf);await listPrograms();
  if(pending())say('Pulsa Guardar para que la tecla vuelva a lo de siempre.');
}
$('taDrop').onclick=dropProgram;
