'use strict';
// Qué significa cada apartado, en una o dos frases y con un consejo. Lo abre el botón ? de cada título.
const what={
  disenos:['Diseños','Pinta cada tecla como quieras. En tu teclado queda como una foto fija.'],
  efectos:['Efectos','Luces que se mueven solas. Las hace el teclado y siguen aunque cierres la app.'],
  movimiento:['Movimiento','Tus colores en movimiento por todo el teclado, mientras la app esté abierta.'],
  musica:['Música','Tu teclado se mueve con lo que suena en la PC: música, videos o juegos.'],
  pantalla:['Pantalla','Tu teclado toma el color de lo que ves en la pantalla.'],
  memoria:['Memoria','Las cinco fotos de colores que caben dentro de tu teclado.'],
  pulsacion:['Pulsación','Cuánto hay que hundir una tecla para que responda. Empieza con un ajuste listo.'],
  teclas:['Teclas','Cambia lo que hace cada tecla: otra letra, un atajo, abrir un programa o apagar la laptop.'],
  macros:['Macros','Graba varias teclas seguidas y hazlas todas con una sola.'],
  perfiles:['Perfiles','Cuatro configuraciones de teclas dentro del teclado, para cambiar según lo que hagas.']
};
const whys={
  pintar:['Pintar teclas','Elige un color y pulsa teclas en el dibujo. También puedes arrastrar para pintar varias seguidas.','El borrador devuelve la tecla a su fondo. Con clic derecho copias el color de una tecla.'],
  nombre:['Tu nombre en luces','Las letras E, I, T y O destacan sobre el resto. Con Cambiar letras puedes usar otra palabra.','El movimiento se ve en la pantalla. En el teclado quedan todas encendidas.'],
  fondo:['Fondo','Es el color de todas las teclas que no pintaste.','En tu teclado el fondo queda quieto: este modelo no puede mover unas teclas y dejar otras fijas. Para verlo moverse, usa Darle movimiento.'],
  fxColor:['Color del efecto','Arcoíris usa todos los colores. Un color usa solo el que elijas.','Algunos efectos solo existen en arcoíris.'],
  fxMove:['Movimiento y brillo','Hacia dónde va el efecto, qué tan rápido y con cuánta luz.','No cambia la velocidad de tus teclas, solo la de las luces.'],
  moColor:['Color del movimiento','Usa hasta cuatro colores tuyos, el arcoíris o los de tu diseño. Los círculos son mezclas ya hechas.','Las figuras, como Ola o Llamas, usan un solo color a la vez.'],
  moMove:['Velocidad y brillo','Qué tan rápido se mueve y con cuánta luz.','No cambia la velocidad de tus teclas. Los que parpadean tienen un límite para no cansar la vista.'],
  muColor:['Color de la música','Arcoíris usa todos los colores. Un color usa solo el que elijas.',''],
  muGain:['Respuesta','La sensibilidad es cuánto suben las luces con el sonido.','Súbela si escuchas a bajo volumen. Bájala si siempre está todo encendido.'],
  scColor:['Color de la pantalla','Viveza hace los colores más fuertes. Suavidad hace que cambien más despacio.','Para películas, mucha suavidad. Para juegos, poca.'],
  scFrom:['De dónde sale el color','Si tienes laptop y monitor, elige cuál de las dos pantallas quieres seguir.',''],
  activacion:['Activación','Una tecla responde en cuanto baja estos milímetros. No hace falta llegar al fondo.','Para jugar, entre 0,3 y 0,8 mm. Para escribir, entre 1,2 y 2 mm: así no se te escapan letras.'],
  rapid:['Rapid Trigger','La tecla se suelta en cuanto levantas un poco el dedo y vuelve a responder en cuanto bajas. Sirve para frenar en seco o repetir muy rápido.','Lo más común es activarlo en WASD, entre 0,10 y 0,20 mm.'],
  snap:['SnapKey','Une dos teclas contrarias, como A y D. Al pulsar una, la otra se suelta sola: cambias de lado sin quedarte parado.','Counter-Strike 2 no lo permite en sus servidores oficiales. En otros juegos, mira sus reglas antes de competir.'],
  papel:['Al pulsarla','Dos funciones: hace una cosa si la tocas y otra si la mantienes. Se queda pulsada: un toque la fija y otro la suelta. Se repite sola: igual, pero repitiendo.','Con dos funciones, la tecla espera un momento para saber cuál quieres. No lo uses en WASD.'],
  taName:['La tecla elegida','Aquí ves qué hace ahora la tecla que pulsaste en el dibujo.','Volver a lo de siempre la deja como venía de fábrica.'],
  combo:['Otra tecla o combinación','La tecla puede hacer de otra, sola o junto con Ctrl, Shift, Alt o Win.','Pulsa Elegir pulsándola y toca la tecla que quieras copiar.'],
  grabar:['Grabar una macro','Pulsa Grabar, haz las teclas a tu ritmo y pulsa Parar. El teclado las repetirá igual, con las mismas pausas.','No grabes contraseñas: quedan en el teclado sin protección. En juegos en línea, mira antes si permiten macros.'],
  pasos:['Pasos','Lo que hace la macro, en orden. Pulsa un paso para quitarlo. ↓ es que la tecla queda pulsada y ↑ que se suelta.','Las pausas largas salen aparte, en segundos.'],
  repetir:['Cómo se hace','Cuántas veces se repite al pulsar la tecla y cuánto espera entre un paso y otro.','Si un juego se salta pasos, sube la espera a 30 ms o más. En Teclas también puedes hacer que se repita mientras la mantienes.'],
  perfil:['Perfiles','Son cuatro configuraciones distintas. Por ejemplo, el 1 para jugar con teclas muy sensibles y el 2 para escribir sin errores.','En Teclas puedes hacer que una tecla pase al siguiente perfil sin abrir la app.'],
  frecuencia:['Frecuencia de respuesta','Cuántas veces por segundo le avisa el teclado al PC de lo que pulsas. Más veces, menos espera.','La diferencia entre 1000 y 8000 es menos de una milésima de segundo. Si un juego da tirones, prueba con 1000.'],
  patron:['Patrones','Tu teclado tiene cinco lugares para guardar fotos de colores. Cada lugar se llama patrón.','El patrón 1 es el de tu configuración, y la app nunca lo cambia.'],
  respaldo:['Copia de seguridad','Antes del primer cambio, la app guarda en tu PC cómo estaba tu teclado.','Por eso siempre puedes volver a la luz de antes, también otro día.']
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
