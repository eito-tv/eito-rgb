'use strict';
// Qué significa cada apartado, en una o dos frases y con un consejo. Lo abre el botón ? de cada título.
const what={
  disenos:['Diseños','Pinta cada tecla del color que quieras. En el teclado queda quieto.'],
  efectos:['Efectos','Luces que ya vienen en tu teclado. Siguen aunque cierres la app.'],
  movimiento:['Movimiento','Más efectos, con tus colores. Algunos siguen lo que tecleas. Deja la app abierta.'],
  musica:['Música','Las luces bailan con lo que suena en tu PC. Deja la app abierta.'],
  pantalla:['Pantalla','El teclado copia los colores de lo que ves. Deja la app abierta.'],
  memoria:['Memoria','Las cinco fotos de colores que guarda tu teclado.'],
  pulsacion:['Pulsación','Qué tanto hundes una tecla para que responda. Lo más fácil: elige un ajuste listo.'],
  teclas:['Teclas','Haz que una tecla haga otra cosa: otra letra, abrir un programa, apagar la laptop.'],
  macros:['Macros','Graba varias teclas seguidas y hazlas todas con una sola.'],
  perfiles:['Perfiles','Guarda hasta cuatro configuraciones: una para jugar, otra para escribir.']
};
const whys={
  pintar:['Pintar teclas','Elige un color y haz clic en las teclas. Arrastra para pintar varias.','Con clic derecho copias el color de una tecla.'],
  nombre:['Tu nombre en luces','Las letras E, I, T y O se ven más que las demás. Puedes poner otra palabra.','En el teclado quedan encendidas, sin moverse.'],
  fondo:['Fondo','El color de las teclas que no pintaste.','En el teclado queda quieto. Si lo quieres moviéndose, pulsa Darle movimiento: el teclado no puede dejar unas teclas quietas y mover las demás.'],
  fxColor:['Color','Todos los colores o solo uno.','Algunos efectos solo funcionan con todos.'],
  fxMove:['Velocidad y brillo','Hacia dónde va, qué tan rápido y con cuánta luz.',''],
  moColor:['Color','Arcoíris o hasta cuatro colores tuyos. Los círculos son mezclas ya hechas.','Los que usan columnas o filas solo admiten un color a la vez.'],
  moMove:['Velocidad y brillo','Qué tan rápido se mueve y con cuánta luz. Con WASD siempre encendidas, esas teclas no se apagan nunca.','También se quedan unas pocas vecinas: el teclado dibuja columnas o filas enteras.'],
  muColor:['Color','Todos los colores o solo uno.',''],
  muGain:['Fuerza','Cuánto suben las luces con el sonido. Con WASD siempre encendidas, esas teclas no se apagan mientras suena algo.','¿Se mueven poco? Súbela. ¿Siempre está todo encendido? Bájala.'],
  scColor:['Color','Viveza: colores más fuertes. Suavidad: cambian más despacio.','Para películas, mucha suavidad. Para juegos, poca.'],
  scFrom:['Qué pantalla copia','Si tienes laptop y monitor, elige cuál.',''],
  activacion:['Qué tanto la hundes','La tecla responde en cuanto baja esto. No tienes que llegar al fondo.','Para jugar: de 0,3 a 0,8. Para escribir: de 1,2 a 2, y así no se te van letras.'],
  rapid:['Rapid Trigger','Levantas un poquito el dedo y la tecla ya se soltó. La bajas un poquito y ya respondió otra vez. Sirve para frenar en seco y para repetir rápido.','Para jugar, ponlo en WASD entre 0,10 y 0,20.'],
  snap:['SnapKey','Une dos teclas contrarias, como A y D. Pulsas una y la otra se suelta sola. Cambias de lado al instante.','Counter-Strike 2 te saca de la partida si lo usas. En otros juegos, mira las reglas.'],
  papel:['Cómo funciona','Normal: como siempre. Dos funciones: una cosa si la tocas y otra si la mantienes. Se queda pulsada: un toque la fija y otro la suelta. Se repite sola: un toque empieza y otro para.','No pongas dos funciones en WASD: tardan un poquito más.'],
  taName:['La tecla elegida','Lo que hace ahora la tecla que elegiste.',''],
  combo:['Otra tecla','Haz que funcione como otra tecla, sola o con Ctrl, Shift, Alt o Win.','Más rápido: pulsa Elegir pulsándola y toca la tecla que quieres.'],
  grabar:['Grabar','Pulsa Grabar, haz las teclas y pulsa Parar. El teclado las repite igual.','No grabes contraseñas. Y mira si tu juego en línea permite macros.'],
  pasos:['Pasos','Lo que hace, en orden. Haz clic en un paso para quitarlo. ↓ es pulsar y ↑ es soltar.',''],
  repetir:['Repeticiones','Cuántas veces se hace y cuánto espera entre un paso y otro.','¿El juego se salta pasos? Sube la espera a 30 o más.'],
  perfil:['Perfiles','Por ejemplo, el 1 para jugar con teclas muy sensibles y el 2 para escribir.','En Teclas puedes poner una tecla que cambie de perfil.'],
  frecuencia:['Rapidez del teclado','Cuántas veces por segundo le avisa a la PC de lo que pulsas.','Entre 1000 y 8000 casi no se nota. Si un juego da tirones, usa 1000.'],
  patron:['Tus fotos','Tu teclado tiene lugar para cinco fotos de colores.','La foto 1 ya venía en tu teclado y la app nunca la cambia.'],
  respaldo:['Tu copia','Antes del primer cambio, la app guarda en tu PC cómo estaba todo.','Por eso siempre puedes volver atrás.']
};
// Abre una ventanita encima del botón, sin salirse por los lados.
function openNear(box,button){
  const at=button.getBoundingClientRect();
  box.showPopover();
  box.style.left=Math.max(12,Math.min(at.left-20,innerWidth-box.offsetWidth-12))+'px';
  box.style.top=Math.max(12,at.top-box.offsetHeight-10)+'px';
}
for(const title of document.querySelectorAll('[data-why]')){
  const b=document.createElement('button'),id=title.dataset.why;
  b.className='why';b.textContent='?';b.title='Qué es esto';b.setAttribute('aria-label','Qué es: '+whys[id][0]);
  b.onclick=()=>{
    const box=$('why'),[name,text,tip]=whys[id],[head,body,note]=box.children;
    if(box.matches(':popover-open')&&box.dataset.id===id){box.hidePopover();return}
    box.dataset.id=id;head.textContent=name;body.textContent=text;note.textContent=tip;note.hidden=!tip;
    openNear(box,b);
  };
  const group=document.createElement('div');group.className='head';title.replaceWith(group);group.append(title,b);
}
function showWhat(name){
  const [title,text]=what[name],b=document.createElement('b');b.textContent=title;
  $('what').replaceChildren(b,document.createTextNode(text));
}
