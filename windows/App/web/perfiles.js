'use strict';
// La pestaña Perfiles: cuál de los cuatro usa el teclado, y cuántas veces por segundo contesta al PC.
let profileChoice=null,rateChoice=null; // Lo elegido aquí, o null si es lo que ya tiene el teclado.
const profileName=n=>prefs.perfiles[n-1]||'Perfil '+n;
const profileTitle=n=>prefs.perfiles[n-1]?'el perfil '+n+', '+prefs.perfiles[n-1]:'el perfil '+n;
const profileNow=()=>profileChoice??kb.perfil??1;
const showsProfile=()=>Boolean(keys)&&profileNow()===keys.perfil;
views.perfiles={
  list:'Perfiles',items:()=>[['',[1,2,3,4].map(n=>({id:n,name:profileName(n),note:n===kb.perfil?'Se usa ahora':prefs.perfiles[n-1]?'Perfil '+n:''}))]],
  current:profileNow,choose:id=>{profileChoice=id},
  title:()=>profileName(profileNow()),text:()=>'Cuatro juegos de teclas dentro del teclado: uno para jugar, otro para escribir, otro para editar.'
};
const rates=[[8000,'La más rápida que admite tu teclado.'],[4000,'Muy rápida.'],[2000,'Rápida.'],[1000,'La habitual para jugar. Va bien en todo.'],[500,'Para juegos o programas antiguos que fallan con más.'],
  [250,'Solo si algo falla con 500.'],[125,'La de un teclado de oficina.']];
$('peRate').append(...rates.map(([n])=>new Option(n+' veces por segundo',n)));
function showProfile(){
  const n=profileNow(),rate=rateChoice??keys?.frecuencia,first=keys?.frecuenciaAntes;
  if(document.activeElement!==$('peName'))$('peName').value=prefs.perfiles[n-1];
  $('peName').placeholder='Perfil '+n;
  $('peRate').disabled=!keys;$('peRate').value=rate??'';
  $('peRateText').textContent=!keys?'Conecta el teclado para verla.':rates.find(r=>r[0]===rate)[1]+' Cada pulsación llega en '+(1000/rate).toLocaleString('es',{maximumFractionDigits:3})+' ms como mucho.'+(first&&first!==rate?' Antes tenías '+first+'.':'');
  $('peRateSave').disabled=!keys||rate===keys.frecuencia||Boolean(working)||checking;
}
$('peName').oninput=()=>{prefs.perfiles[profileNow()-1]=$('peName').value.trim().slice(0,24);renderList();changed()};
$('peRate').onchange=()=>{const n=Number($('peRate').value);rateChoice=n===keys.frecuencia?null:n;changed()};
$('peRateSave').onclick=async e=>{
  if(!e.isTrusted||working||checking)return;
  const veces=rateChoice;
  if(await sendKeys('Cambiando la frecuencia','teclado.frecuencia',{veces},'Listo: '+veces+' veces por segundo.')){rateChoice=null;changed()}
};
// Pasa a otro perfil. Lo que no se guardó era para el de ahora.
async function useProfile(){
  const n=profileNow(),lost=lostWithProfile(),wasLive=kb.vivo!=='off';
  if(lost&&!await ask({title:'¿Pasar a «'+profileName(n)+'» sin guardar?',text:(lost===1?'Tienes 1 tecla':'Tienes '+lost+' teclas')+' sin guardar en el perfil de ahora. Se descartan.',buttons:[['Cancelar',null],['Pasar sin guardar',true,true]]}))return;
  await order('Pasando a '+profileTitle(n),'teclado.perfil',{perfil:n});
  if(kb.perfil!==n)return;
  forgetDrafts();keys=null;lastProfile=n;profileChoice=null;renderList();changed();
  await loadKeys();
  say('Ya usas '+profileTitle(n)+'. Cambia sus teclas en Pulsación y Teclas.'+(wasLive?' La luz en vivo se detuvo.':''));
}
