// Unidades de un cuarto de tecla. Los espacios no representan LED.
const rows=[
'Esc:4 .:2 F1 F2 F3 F4 .:2 F5 F6 F7 F8 .:2 F9 F10 F11 F12 .:2 Del',
'~ 1 2 3 4 5 6 7 8 9 0 - = Borrar:8 Home',
'Tab:6 Q W E R T Y U I O P [ ] \\:6 PgUp',
"Caps:7 A S D F G H J K L ; ' Enter:9 PgDn",
'Shift:9 Z X C V B N M , . / Shift:7 ↑ _:4',
'Ctrl:5 Win:5 Alt:5 Espacio:25 Fn:5 Ctrl:5 _:2 ← ↓ →'
];
const codes={'~':'Backquote','-':'Minus','=':'Equal',Borrar:'Backspace',Esc:'Escape',Del:'Delete',
'[':'BracketLeft',']':'BracketRight','\\':'Backslash',';':'Semicolon',"'":'Quote',Caps:'CapsLock',
PgUp:'PageUp',PgDn:'PageDown',',':'Comma','.':'Period','/':'Slash',Alt:'AltLeft',Win:'MetaLeft',
Espacio:'Space','↑':'ArrowUp','↓':'ArrowDown','←':'ArrowLeft','→':'ArrowRight'};

// Índices de defaultMatrix de GearHub para ID 2844. Cada fila omite los huecos.
// Son posiciones del patrón personalizado, independientes de la asignación del usuario.
const slots=[
 [0,6,12,18,24,30,36,42,48,54,60,66,72,84],
 [1,7,13,19,25,31,37,43,49,55,61,67,73,79,85],
 [2,8,14,20,26,32,38,44,50,56,62,68,74,80,86],
 [3,9,15,21,27,33,39,45,51,57,63,69,81,87],
 [4,16,22,28,34,40,46,52,58,64,70,76,82],
 [5,11,17,41,59,65,77,83,89]
];
const items=[];
for (const [row,line] of rows.entries()){
  let x=0, index=0;
  for (const part of line.split(' ')){
    const [label,width]=part.split(':'), w=Number(width||4);
    if(label!=='_' && !(row===0 && label==='.')){
      const code=label==='Shift'||label==='Ctrl'?(label==='Ctrl'?'Control':'Shift')+(x===0?'Left':'Right'):
        /^[A-Z]$/.test(label)?'Key'+label:/^\d$/.test(label)?'Digit'+label:codes[label]||label;
      items.push({code,label,row,x,w,slot:slots[row][index++],pos:(x+w/2)/64+row/45});
    }
    x+=w;
  }
  if (x!==64 || index!==slots[row].length) throw Error('Distribución incorrecta');
}
const allowed=new Set(items.map(k=>k.code));
if (allowed.size!==80 || new Set(items.map(k=>k.slot)).size!==80) throw Error('Mapa incompleto');
