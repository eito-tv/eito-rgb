'use strict';
// «¿Qué quieres hacer?»: se escribe lo que uno busca y la app va al sitio o lo deja preparado. Nunca guarda nada en el teclado.
const inTheme=(group,fn=false)=>()=>{seeLayer(fn);openGroup=group;renderList();changed();say('Ahora toca en el dibujo la tecla que quieres cambiar.')};
const inMacros=kind=>()=>{const free=allSlots.find(n=>!macroNow(n));if(free===undefined){say('Tus ocho macros están llenas. Vacía una.');return}macroSlot=free;pickKind(kind)};
const preset=id=>()=>{chooseItem(id);if(drafts.pulsacion.size)say('Está preparado. Mira los números y pulsa Guardar.')};
// Lo que alguien podría querer: [qué, otras palabras, pestaña, qué hacer allí, ficha].
const goals=[
  ['Escribir @ con Fn + 2','arroba símbolo signo correo',['teclas',()=>useIdea('Digit2','@',true)],['@','oro']],
  ['Escribir los símbolos dibujados, con Fn','arroba gato numeral corchetes llaves signos pesos',['teclas',usePrinted],['#','oro']],
  ['Poner un símbolo en una tecla','arroba signo letra llaves corchetes eñe',['teclas',inTheme('Símbolos')],['tecla','oro']],
  ['Cambiar de arma sin parar','l4d2 left 4 dead q repetir mantener turbo macro',['macros',()=>chooseItem('arma')],['cambio','rojo']],
  ['Linterna que parpadea','l4d2 left 4 dead f flash luz macro',['macros',()=>chooseItem('linterna')],['linterna','oro']],
  ['Repetir una tecla mientras la mantengo','turbo autoclick seguido macro clic',['macros',inMacros('repetir')],['bucle','oro']],
  ['Escribir un texto con una sola tecla','frase chat gg mensaje macro correo',['macros',inMacros('texto')],['chat','verde']],
  ['Grabar varias teclas','macro combo seguidas',['macros',inMacros('pasos')],['macro','rosa']],
  ['Probar una macro antes de guardarla','ensayar ver cómo queda test',['macros',()=>{if(shownSteps().length)startTrial();else say('Elige una macro de la lista y pulsa Probarla, abajo a la derecha.')}],['prueba','oro']],
  ['Quitar mi nombre, lo pintado o el fondo','apagar capas letras eito luces borrar desactivar',['disenos',()=>say('Abajo, cada parte tiene su casilla Activo. Al quitarla no se borra nada.')],['lapiz','rosa']],
  ['Poner un degradado en el teclado','aurora atardecer mezcla colores fondo',['efectos',()=>chooseItem('g0')],['luz','violeta']],
  ['Jugar más rápido','competitivo sensible ventaja wasd pulsación activación',['pulsacion',preset('competitivo')],['rayo','rojo']],
  ['Escribir sin errores','programar equivocar letras de más roces firme trabajo',['pulsacion',preset('programar')],['codigo','turquesa']],
  ['Frenar en seco','rapid trigger wasd soltar counter strafe',['pulsacion',()=>{chooseItem(1);say('WASD está elegido. Activa Rapid Trigger, abajo en el centro, y elige Máximo.')}],['mando','naranja']],
  ['Cambiar de lado al instante','snapkey snap tap socd a d',['pulsacion',()=>say('Es SnapKey, abajo a la derecha: pulsa A + D. Counter-Strike 2 no lo permite.')],['cambio','rosa']],
  ['Abrir un programa con una tecla','discord steam obs chrome navegador juego',['teclas',inTheme('Abrir un programa')],['abrir','naranja']],
  ['Cambiar el volumen con una tecla','sonido silenciar mudo música canción pausa',['teclas',inTheme('Sonido')],['sonido','turquesa']],
  ['Apagar la laptop con una tecla','suspender bloquear sesión',['teclas',inTheme('La laptop',true)],['apagar','rojo']],
  ['Que una tecla no haga nada','bloquear desactivar quitar caps win mayúsculas',['teclas',()=>say('Toca la tecla en el dibujo y elige Nada, a la izquierda.')],['nada','gris']],
  ['Un perfil para jugar y otro para programar','cambiar perfiles',['perfiles'],['mando','turquesa']],
  ['Ver si todas las teclas funcionan','probar prueba test falla doble',['probar',()=>chooseItem('todas')],['prueba','verde']],
  ['Medir qué tan rápido soy','velocidad toques por segundo cps probar',['probar',()=>chooseItem('veloz')],['rayo','verde']],
  ['Pintar mis teclas','colores diseño dibujo',['disenos'],['lapiz','rosa']],
  ['Luces con mi música','sonido canción ritmo',['musica'],['sonido','verde']],
  ['Que copie los colores de la pantalla','ambilight película video',['pantalla'],['luz','turquesa']]
];
const tabNames={disenos:'Diseños',efectos:'Efectos',movimiento:'Movimiento',musica:'Música'};
const allOf=name=>views[name].items().flatMap(([group,list])=>list.map(item=>({...item,group})));
function searchable(){
  const [slot]=chosen,here=tab==='teclas'&&slot!==undefined&&keys;
  const forKey=here?allOf('teclas').map(i=>({name:i.says??i.name,note:'Para '+(onFn?'Fn + ':'la tecla ')+keyName(bySlot.get(slot)),words:(i.words??'')+' '+i.group,icon:['tecla','oro'],use:()=>{chooseItem(i.id);openCurrent()}})):[];
  const lights=['efectos','movimiento','musica'].flatMap(name=>allOf(name).map(i=>({name:i.name,note:tabNames[name],words:tabNames[name]+' luz luces color',icon:['luz','violeta'],use:()=>{openTab(name);renderList();chooseItem(i.id);renderList()}})));
  const designs=[...profiles.keys(),...presets.keys()].map(id=>({name:nameOf(id),note:tabNames.disenos,words:'diseño luz luces color',icon:['lapiz','rosa'],use:()=>{openTab('disenos');choose(id)}}));
  return [...forKey,...goals.map(([name,words,[to,use],icon])=>({name,words,icon,use:()=>{openTab(to);if(use)whenRead(use)}})),...designs,...lights];
}
const plain=text=>text.toLocaleLowerCase('es').normalize('NFD').replace(/[\u0300-\u036f]/g,'');
function findAll(text){
  const wanted=plain(text).split(' ').filter(Boolean);
  if(!wanted.length)return goals.slice(0,7).map(g=>searchable().find(s=>s.name===g[0]));
  const rank=s=>{const name=plain(s.name),all=' '+name+' '+plain(s.words);return !wanted.every(w=>all.includes(w))?0:wanted.every(w=>name.includes(w))?3:wanted.every(w=>all.includes(' '+w))?2:1};
  return searchable().map(s=>[rank(s),s]).filter(([n])=>n).sort((a,b)=>b[0]-a[0]).slice(0,30).map(([,s])=>s);
}
let foundNow=[],foundAt=0;
function showFound(){
  foundNow=findAll($('find').value);foundAt=0;
  $('found').replaceChildren(...foundNow.map((s,i)=>{
    const b=makeButton('',()=>useFound(i)),label=document.createElement('span');
    label.textContent=s.name;if(s.note)label.append(Object.assign(document.createElement('small'),{textContent:s.note}));
    b.append(tile(...s.icon),label);b.id='found-'+i;b.tabIndex=-1;b.setAttribute('role','option');
    b.onpointerdown=e=>e.preventDefault(); // El cuadro conserva el foco hasta que se elige.
    return b;
  }),...(foundNow.length?[]:[Object.assign(document.createElement('p'),{textContent:'No lo encuentro. Prueba con otra palabra: arroba, volumen, linterna…'})]));
  show('found',true);$('find').setAttribute('aria-expanded',true);markFound();
}
function markFound(){
  [...$('found').children].forEach((b,i)=>{if(foundNow.length){b.setAttribute('aria-selected',i===foundAt);if(i===foundAt)b.scrollIntoView({block:'nearest'})}});
  if(foundNow.length)$('find').setAttribute('aria-activedescendant','found-'+foundAt);else $('find').removeAttribute('aria-activedescendant');
}
function closeFound(){show('found',false);$('find').setAttribute('aria-expanded',false);$('find').removeAttribute('aria-activedescendant')}
function useFound(i){const s=foundNow[i];if(!s)return;$('find').value='';$('find').blur();closeFound();s.use()}
$('find').onfocus=$('find').oninput=showFound;
$('find').onblur=closeFound;
$('find').onkeydown=e=>{
  const move={ArrowDown:1,ArrowUp:-1}[e.key];
  if(move&&foundNow.length){e.preventDefault();foundAt=(foundAt+move+foundNow.length)%foundNow.length;markFound()}
  else if(e.key==='Enter'){e.preventDefault();useFound(foundAt)}
  else if(e.key==='Escape'){e.preventDefault();$('find').value='';$('find').blur()}
};
addEventListener('keydown',e=>{if(e.ctrlKey&&e.code==='KeyK'&&!document.querySelector('dialog[open]')&&!recording&&!catching){e.preventDefault();$('find').focus()}});
