'use strict';
// La pestaña Perfiles: cuál de los cuatro usa el teclado, y cuántas veces por segundo contesta al PC.
let profileChoice=null,rateChoice=null; // Lo elegido aquí, o null si es lo que ya tiene el teclado.
const profileName=n=>prefs.perfiles[n-1]||'Perfil '+n;
const profileTitle=n=>prefs.perfiles[n-1]?'el perfil '+n+', '+prefs.perfiles[n-1]:'el perfil '+n;
const profileNow=()=>profileChoice??kb.perfil??1;
const showsProfile=()=>Boolean(keys)&&profileNow()===keys.perfil;
views.perfiles={
  list:'Perfiles',items:()=>[['',[1,2,3,4].map(n=>({id:n,icon:[n,['rojo','turquesa','oro','violeta'][n-1]],name:profileName(n),note:n===kb.perfil?'Se usa ahora':prefs.perfiles[n-1]?'Perfil '+n:''}))]],
  current:profileNow,choose:id=>{profileChoice=id},
  title:()=>profileName(profileNow()),text:()=>'Uno para jugar y otro para programar. Cambias con un clic.'
};
const rates=[[8000,'La más rápida que admite tu teclado.'],[4000,'Muy rápida.'],[2000,'Rápida.'],[1000,'La habitual para jugar. Va bien en todo.'],[500,'Para juegos o programas antiguos que fallan con más.'],
  [250,'Solo si algo falla con 500.'],[125,'La de un teclado de oficina.']];
$('peRate').append(...rates.map(([n])=>new Option(n+' veces por segundo',n)));
// Lo que tiene el perfil que se usa, tal como está en el teclado.
function profileFacts(){
  const all=items.map(k=>keys.ajustes[k.slot]),presses=all.map(v=>v[PRESS]),[low,high]=[Math.min(...presses),Math.max(...presses)];
  const rapid=all.filter(v=>v[RAPID]).length,changed=items.filter(changedKey);
  const pairs=items.filter(k=>keys.ajustes[k.slot][PARTNER]>k.slot).map(k=>keyName(k)+' + '+nameAt(keys.ajustes[k.slot][PARTNER]));
  return [['Pulsación',presetOf(slot=>keys.ajustes[slot])?.name??(low===high?mm(low)+' mm':'De '+mm(low)+' a '+mm(high)+' mm')],
    ['Rapid Trigger',rapid?'En '+(rapid===1?'1 tecla':rapid+' teclas'):'Apagado'],['SnapKey',pairs.join(', ')||'Apagado'],
    ['Teclas cambiadas',changed.length?changed.slice(0,4).map(keyName).join(', ')+(changed.length>4?' y '+(changed.length-4)+' más':''):'Ninguna']];
}
function showProfile(){
  const n=profileNow(),rate=rateChoice??keys?.frecuencia,first=keys?.frecuenciaAntes;
  if(document.activeElement!==$('peName'))$('peName').value=prefs.perfiles[n-1];
  $('peName').placeholder='Perfil '+n;
  for(const b of $('peReady').children)b.disabled=!keys||Boolean(working)||checking;
  const facts=showsProfile()?profileFacts():[];
  $('peFacts').replaceChildren(...facts.flatMap(row=>row.map((text,i)=>Object.assign(document.createElement(i?'dd':'dt'),{textContent:text,title:text}))));
  $('peFactsNote').textContent=!keys?'Conecta el teclado y pulsa Comprobar.':facts.length?'':'Pulsa Usar este perfil para verlo y cambiarlo.';
  $('peRate').disabled=!keys;$('peRate').value=rate??'';
  $('peRateText').textContent=!keys?'Conecta el teclado para verla.':rates.find(r=>r[0]===rate)[1]+''+(first&&first!==rate?' Antes tenías '+first+'.':'');
  $('peRateSave').disabled=!keys||rate===keys.frecuencia||Boolean(working)||checking;
}
$('peName').oninput=()=>{prefs.perfiles[profileNow()-1]=$('peName').value.trim().slice(0,24);renderList();changed()};
// Pasa a este perfil si hace falta, le pone nombre y deja listo el ajuste en Pulsación. Falta pulsar Guardar.
async function prepare(id,name){
  if(working||checking)return;
  if(!keys||kb.conexion!=='ready'){say('Conecta el teclado y pulsa Comprobar.');return}
  const n=profileNow();
  if(n!==kb.perfil){await useProfile();if(kb.perfil!==n||!keys)return}
  prefs.perfiles[n-1]||=name;keepPrefs();
  openTab('pulsacion');views.pulsacion.choose(id);changed();
  say(drafts.pulsacion.size?'«'+profileName(n)+'» está preparado. Mira los números y pulsa Guardar.':'Este perfil ya estaba así.');
}
for(const [id,name] of [['competitivo','Jugar'],['programar','Programar']]){
  const b=document.createElement('button'),label=document.createElement('span'),{icon,note}=readySets.find(p=>p.id===id);
  label.append(name,Object.assign(document.createElement('small'),{textContent:note}));b.append(tile(...icon),label);b.className='card';b.dataset.id=id;
  b.onclick=e=>{if(e.isTrusted)prepare(id,name)};$('peReady').append(b);
}
$('peRate').onchange=()=>{const n=Number($('peRate').value);rateChoice=n===keys.frecuencia?null:n;changed()};
$('peRateSave').onclick=async e=>{
  if(!e.isTrusted||working||checking)return;
  const veces=rateChoice;
  if(await sendKeys('Cambiando la rapidez','teclado.frecuencia',{veces},'Listo: '+veces+' veces por segundo.')){rateChoice=null;changed()}
};
// Pasa a otro perfil. Lo que no se guardó era para el de ahora.
async function useProfile(){
  const n=profileNow(),lost=lostWithProfile(),wasLive=kb.vivo!=='off';
  if(lost&&!await ask({title:'¿Pasar a «'+profileName(n)+'» sin guardar?',text:(lost===1?'Tienes 1 tecla':'Tienes '+lost+' teclas')+' sin guardar en el perfil de ahora. Se descartan.',buttons:[['Cancelar',null],['Pasar sin guardar',true,true]]}))return;
  await order('Pasando a '+profileTitle(n),'teclado.perfil',{perfil:n});
  if(kb.perfil!==n)return;
  forgetDrafts();keys=null;lastProfile=n;profileChoice=null;renderList();changed();
  await loadKeys();
  say('Ya usas '+profileTitle(n)+'. Cambia sus teclas en Pulsación y Teclas.'+(wasLive?' La luz en movimiento se detuvo.':''));
}
