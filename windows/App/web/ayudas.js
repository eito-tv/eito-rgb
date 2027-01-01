'use strict';
// Qué significa cada apartado, en una o dos frases y con un consejo. Lo abre el botón ? de cada título.
const what={
  disenos:['Diseños','Pinta cada tecla del color que quieras. En el teclado queda quieto.'],
  efectos:['Efectos','Luces que ya vienen en tu teclado. Siguen aunque cierres la app.'],
  movimiento:['Movimiento','Más efectos, con tus colores. Algunos siguen lo que tecleas. Deja la app abierta.'],
  musica:['Música','Las luces bailan con lo que suena en tu PC. Deja la app abierta.'],
  pantalla:['Pantalla','El teclado copia los colores de lo que ves. Deja la app abierta.'],
  memoria:['Memoria','Las cinco fotos de colores que guarda tu teclado.'],
  pulsacion:['Pulsación','Haz tus teclas más rápidas para jugar, o más firmes para escribir.'],
  teclas:['Teclas','Cambia lo que hace una tecla: que escriba @, abra Discord, suba el volumen…'],
  macros:['Macros','Una tecla que se repite sola, escribe un texto o pulsa varias por ti.'],
  perfiles:['Perfiles','Uno para jugar, otro para programar. Cambias con un clic.'],
  probar:['Probar','Comprueba tus teclas y mide qué tan rápido eres. No cambia nada.']
};
const whys={
  pintar:['Pintar teclas','Elige un color y haz clic en las teclas. Arrastra para pintar varias.','Con clic derecho copias el color de una tecla. Si quitas Activo, lo pintado deja de verse, pero no se borra.'],
  nombre:['Tu nombre en luces','Las letras E, I, T y O se ven más que las demás. Puedes poner otra palabra.','En el teclado quedan encendidas, sin moverse.'],
  fondo:['Fondo','El color de las teclas que no pintaste. Con Degradado eliges hasta cuatro colores y cómo se reparten.','En el teclado queda quieto. Si lo quieres moviéndose, pulsa Darle movimiento: el teclado no puede dejar unas teclas quietas y mover las demás.'],
  fxColor:['Color','Arcoíris, un solo color o un degradado como Aurora.','Tu teclado solo mueve sus efectos en arcoíris o en un color. Un degradado se queda quieto, como una foto, y sigue puesto aunque cierres la app.'],
  fxMove:['Cómo se ve','En un efecto: hacia dónde va, qué tan rápido y con cuánta luz. En un degradado: cómo se reparten los colores.','¿Quieres el degradado moviéndose? Pulsa Que se mueva: necesita la app abierta.'],
  moColor:['Color','Arcoíris, un color o una mezcla como Aurora.','Las figuras solo admiten arcoíris o un color: el teclado no puede más. Si eliges una mezcla, te pongo un movimiento que sí la enseña.'],
  moMove:['Velocidad y brillo','Qué tan rápido se mueve y con cuánta luz. Con WASD siempre encendidas, esas teclas no se apagan nunca.','También se quedan unas pocas vecinas: el teclado dibuja columnas o filas enteras.'],
  muColor:['Color','Arcoíris, un color o una mezcla como Aurora.','Las barras y figuras solo admiten arcoíris o un color. Las mezclas cambian todo el teclado a la vez.'],
  muGain:['Fuerza','Cuánto suben las luces con el sonido. Con WASD siempre encendidas, esas teclas no se apagan mientras suena algo.','¿Se mueven poco? Súbela. ¿Siempre está todo encendido? Bájala.'],
  scColor:['Color','Viveza: colores más fuertes. Suavidad: cambian más despacio.','Para películas, mucha suavidad. Para juegos, poca.'],
  scFrom:['Qué pantalla copia','Si tienes laptop y monitor, elige cuál.',''],
  activacion:['Cuánto hay que hundirla','La tecla responde en cuanto baja hasta la línea dorada. No tienes que llegar al fondo.','Para jugar: de 0,3 a 0,8. Para escribir: de 1,2 a 2, y así no se te van letras.'],
  rapid:['Rapid Trigger','Levantas un poquito el dedo y la tecla ya se soltó. La bajas un poquito y ya respondió otra vez. En el dibujo, el mismo dedo mueve las dos teclas: cuenta cuántas veces responde cada una.','Para jugar, ponlo en WASD entre 0,10 y 0,20.'],
  snap:['SnapKey','Une dos teclas contrarias, como A y D. Pulsas una y la otra se suelta sola. Cambias de lado al instante.','Counter-Strike 2 te saca de la partida si lo usas. En otros juegos, mira las reglas.'],
  papel:['Cómo funciona','Normal: como siempre. Tocar y mantener: hace una cosa si la tocas y otra si la sostienes. Se queda pulsada: un toque la fija y otro la suelta. Se repite sola: un toque empieza y otro para.','Con una macro, aquí eliges si se hace una vez, mientras la mantienes o hasta otro toque.'],
  taName:['Tu tecla','A la izquierda, la tecla que tocaste. A la derecha, lo que hace.',''],
  contenido:['Lo que tiene','Cómo están las teclas de este perfil en tu teclado. Se cambian en Pulsación y Teclas.',''],
  prueba:['Probar','Se escuchan las teclas solo mientras ves esta pestaña. No se guarda lo que escribes.','También cuenta el teclado de tu laptop. Fn no se puede probar porque no le avisa a la PC, y Win abre el menú Inicio: es normal.'],
  combo:['Súmale otra tecla','Lo que hace la tecla, junto con Ctrl, Shift, Alt o Win. Por ejemplo, Ctrl y C para copiar.','Elegir pulsándola: toca en tu teclado la tecla o la combinación que quieres y queda puesta.'],
  clase:['Qué es una macro','Una tecla que hace varias cosas por ti. Las guarda el teclado, así que funcionan aunque cierres la app.','Hay ocho lugares. Mira si tu juego en línea permite macros: algunos servidores las castigan.'],
  repite:['Repetir una tecla','Un toque corto la pulsa una vez, al instante. Si la mantienes, espera un momento y empieza a repetirla. Al soltar, para.','¿Se repite sin querer? Sube Antes de repetir. ¿El juego se salta alguna? Baja la rapidez.'],
  texto:['Escribir un texto','El teclado pulsa las letras por ti, con sus acentos y símbolos.','No guardes contraseñas: cualquiera que use tu teclado podría escribirlas.'],
  pasos:['Los pasos','Graba las teclas como las harías tú, o tócalas en el dibujo. Después toca un paso para moverlo, quitarlo o cambiar su espera.','¿El juego se salta pasos? Sube la espera a 30 ms o más.'],
  usar:['Ponla en una tecla','Las marcas doradas son las teclas, en el momento en que se pulsan. Con Probarla ves lo que hace antes de guardarla, sin pulsar nada de verdad.','Una macro no hace nada hasta que la pones en una tecla. En la prueba sale a toda velocidad: tu juego puede ir más lento.'],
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
