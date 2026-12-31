'use strict';
// Dibuja el R82 HE blanco de Eito: plástico claro con relieve translúcido, letras en el frente y luz entre las teclas.
// La luz es un lienzo diminuto que el navegador amplía. Encima va otro fijo, con huecos por donde pasa, que solo cambia de tamaño.
const boardPainter=(()=>{
  const board=document.getElementById('board'),[light,caps,table]=board.querySelectorAll('canvas');
  const lamp=light.getContext('2d',{alpha:false}),c=caps.getContext('2d');
  // Forma de una tecla. Lateral, en anchos de tecla; el resto, en alturas de fila.
  const side=.17,top=.045,bottom=.645,foot=.985,shoulder=.27,slit=.028;
  // Puntos de luz por tecla y margen para el reflejo en la carcasa.
  const across=8,down=10,rim=2;
  const legends={Backquote:'` ~',Digit1:'1 !',Digit2:'2 @',Digit3:'3 #',Digit4:'4 $',Digit5:'5 %',Digit6:'6 ^',Digit7:'7 &',Digit8:'8 *',Digit9:'9 (',Digit0:'0 )',
    Minus:'- _',Equal:'= +',BracketLeft:'[ {',BracketRight:'] }',Backslash:'\\ |',Semicolon:'; :',Quote:'\' "',Comma:', <',Period:'. >',Slash:'/ ?',
    ShiftLeft:'⇧ Shift',ShiftRight:'⇧ Shift',PageUp:'PG▲',PageDown:'PG▼'};
  // Flechas y barra, en tamaños de letra: recorrido del trazo y dirección de la punta.
  const arrows={ArrowLeft:[[.75,0,-.3,0],-1,0],ArrowRight:[[-.75,0,.3,0],1,0],ArrowUp:[[0,.5,0,-.05],0,-1],ArrowDown:[[0,-.5,0,.05],0,1],
    Backspace:[[1.5,0,-1.1,0],-1,0],Enter:[[.9,-.5,.9,.15,-.45,.15],-1,0],Space:[[-1.45,0,1.45,0]]};
  // Letras que en la tecla real se apartan de un trazo del relieve.
  const shift={Period:.07,ArrowLeft:.1,ArrowDown:.09,Backquote:.05};
  let x0,ux,uy,rows;
  // Luz que se ve en una tecla: la del LED más la claridad del plástico blanco cuando está apagado.
  const lit=color=>{
    const v=rgb(color),rest=(1-Math.max(...v)/255)**2;
    return `rgb(${v.map((c,i)=>Math.round(c+[158,155,151][i]*rest)).join()})`;
  };
  // El logo se enciende con los colores del teclado.
  const glow=table.getContext('2d',{alpha:false});
  const logo=document.getElementById('logo').getContext('2d',{alpha:false});
  const X=u=>x0+u*ux,Y=(row,t)=>rows[row]+t*uy;
  const gradient=(a,b,stops,flat)=>{
    const g=flat?c.createLinearGradient(a,0,b,0):c.createLinearGradient(0,a,0,b);
    stops.forEach(([at,color])=>g.addColorStop(at,color));return g;
  };
  const polygon=points=>{const p=new Path2D();points.forEach(([x,y],i)=>i?p.lineTo(x,y):p.moveTo(x,y));p.closePath();return p};
  // Curva suave que pasa por todos los puntos.
  function curve(path,data,k){
    const n=data.length/2,x=i=>X(k.x/4+data[2*i]/1000),y=i=>Y(k.row,data[2*i+1]/1000);
    path.moveTo(x(0),y(0));
    for(let i=0;i<n-1;i++){
      const a=Math.max(i-1,0),b=Math.min(i+2,n-1);
      path.bezierCurveTo(x(i)+(x(i+1)-x(a))/6,y(i)+(y(i+1)-y(a))/6,x(i+1)-(x(b)-x(i))/6,y(i+1)-(y(b)-y(i))/6,x(i+1),y(i+1));
    }
  }
  // Contorno con esquinas redondeadas a partir de puntos [columna, y].
  function rounded(points,radius){
    const p=new Path2D(),n=points.length,mid=i=>points[(i+n)%n].map((v,j)=>(v+points[(i+1)%n][j])/2);
    p.moveTo(...mid(-1));
    points.forEach((q,i)=>p.arcTo(...q,...mid(i),radius));
    p.closePath();return p;
  }
  // Huecos de la carcasa: un marco por grupo de teclas.
  function wells(){
    const e=2,p=new Path2D(),box=(a,b)=>p.addPath(rounded([[X(a)-e,Y(0,0)-e],[X(b)+e,Y(0,0)-e],[X(b)+e,Y(0,1)+e],[X(a)-e,Y(0,1)+e]],5));
    box(0,1);box(1.5,5.5);box(6,10);box(10.5,14.5);box(15,16);
    p.addPath(rounded([[X(0)-e,Y(1,0)-e],[X(16)+e,Y(1,0)-e],[X(16)+e,Y(3,1)+e],[X(15)+e,Y(3,1)+e],[X(15)+e,Y(5,0)-e],[X(16)+e,Y(5,0)-e],[X(16)+e,Y(5,1)+e],
      [X(13)-e,Y(5,1)+e],[X(13)-e,Y(5,0)+e],[X(12.5)+e,Y(5,0)+e],[X(12.5)+e,Y(5,1)+e],[X(0)-e,Y(5,1)+e]],5));
    return p;
  }
  function drawCase(width,height){
    const left=X(0)-15,right=width-2,floor=height-7,body=new Path2D();
    body.roundRect(left,2,right-left,floor-2,9);
    // Asa ranurada del lado izquierdo.
    const strap=new Path2D(),a=Y(0,.18),b=Y(1,.72);
    strap.roundRect(left-13,a,26,b-a,7);
    const slot=new Path2D();slot.roundRect(left-8,a+8,5,b-a-16,2.5);
    c.save();c.shadowColor='#000a';c.shadowBlur=7;c.shadowOffsetY=4;
    c.fillStyle=gradient(0,height,[[0,'#f8f7f5'],[.5,'#ebe9e6'],[1,'#d0cdc8']]);
    c.fill(strap);c.fill(body);c.restore();
    c.fillStyle='#171513';c.fill(slot);
    c.strokeStyle='#ffffff';c.lineWidth=1;c.beginPath();c.moveTo(left+9,2.5);c.lineTo(right-9,2.5);c.stroke();
    // La luz se escapa un poco sobre el plástico y sale entera por los huecos.
    const holes=wells();
    c.save();c.globalCompositeOperation='destination-out';
    c.shadowColor='#0007';c.shadowBlur=.16*ux;c.fill(holes);c.shadowBlur=0;c.fill(holes);c.restore();
    c.strokeStyle='#00000038';c.lineWidth=1;c.stroke(holes);
  }
  function drawKey(k,i){
    const w=k.w/4,l=X(k.x/4),r=X(k.x/4+w),s=side*ux,g=slit*ux,y=t=>Y(k.row,t),data=relief[i];
    const faceL=l+s,faceR=r-s,line=Math.max(1.7,.038*ux);
    // Fondo del hueco: oscuro arriba, con la luz asomando entre los hombros de las teclas.
    c.fillStyle=gradient(y(-.01),y(shoulder+.06),[[0,'#191715c8'],[.55,'#19171570'],[1,'#19171500']]);
    c.fillRect(l,y(0),r-l,(shoulder+.06)*uy);
    // Costados y frente: dejan pasar más luz cuanto más abajo.
    const milk=(a,b)=>[[0,'#f0eeeb'+a],[1,'#f0eeeb'+b]];
    for(const [edge,out] of [[faceL,l+g],[faceR,r-g]]){
      const p=polygon([[edge,y(top+.02)],[edge,y(bottom)],[out,y(foot)],[out,y(shoulder)]]);
      c.fillStyle=gradient(edge,out,milk('d8','4d'),true);c.fill(p);
      c.fillStyle=gradient(y(top),y(foot),[[0,'#332f2b30'],[1,'#332f2b10']]);c.fill(p);
    }
    const front=polygon([[faceL-1,y(bottom-.05)],[faceR+1,y(bottom-.05)],[r-g,y(foot)],[l+g,y(foot)]]);
    c.fillStyle=gradient(y(bottom),y(foot),[[0,'#d9d6d2fa'],[.45,'#e5e2dff0'],[1,'#eceae7b8']]);c.fill(front);
    // Cara superior.
    const face=new Path2D(),radius=Math.min(.1*ux,.16*uy);
    face.roundRect(faceL,y(top),faceR-faceL,(bottom-top)*uy,radius);
    c.fillStyle=gradient(y(top),y(bottom),[[0,'#ffffff'],[1,'#efedea']]);c.fill(face);
    c.strokeStyle=gradient(y(top),y(bottom),[[0,'#ffffff'],[.6,'#ffffff60'],[1,'#9a948c40']]);c.lineWidth=1;c.stroke(face);

    // Líneas translúcidas: se recortan para que pase la luz. Un velo oscuro las separa del plástico blanco.
    const onFace=new Path2D(),around=new Path2D();
    for(const stroke of data.s??[])curve(onFace,stroke,k);
    for(const [edge,out,list] of [[faceL,l+g,data.l],[faceR,r-g,data.r]])
      for(const [a,b] of list??[]){around.moveTo(edge,y(a/1000));around.lineTo(out,y(b/1000))}
    for(const [a,b] of data.f??[]){around.moveTo(X(k.x/4+a/1000),y(bottom+.035));around.lineTo(X(k.x/4+b/1000),y(foot-.02))}
    const cut=(path,width,alphaTop,alphaBottom,inkTop,inkBottom)=>{
      const fade=(a,b,rgb)=>gradient(y(top),y(foot),[[0,`rgb(${rgb} / ${a})`],[1,`rgb(${rgb} / ${b})`]]);
      c.lineWidth=width;
      c.globalCompositeOperation='destination-out';c.strokeStyle=fade(alphaTop,alphaBottom,'0 0 0');c.stroke(path);
      c.globalCompositeOperation='source-over';c.strokeStyle=fade(inkTop,inkBottom,'20 17 15');c.stroke(path);
    };
    c.save();c.clip(face);cut(onFace,line*3.4,.2,.26,.05,.05);cut(onFace,line,1,1,.2,.16);c.restore();
    cut(around,line*.9,.9,1,.12,.06);
    drawLegend(k,l,r,y);
  }
  function drawLegend(k,l,r,y){
    const size=Math.max(10,Math.min(.27*uy,.24*ux)),arrow=arrows[k.code];
    c.save();c.translate((l+r)/2+(shift[k.code]??0)*ux,y(.875));
    c.font=`700 ${size}px "Segoe UI","Segoe UI Symbol",sans-serif`;c.textAlign='center';c.textBaseline='alphabetic';
    const tip=new Path2D(),shaft=new Path2D();
    if(arrow){
      const [points,dx,dy]=arrow;c.translate(0,-size*.36);
      for(let i=0;i<points.length;i+=2)shaft[i?'lineTo':'moveTo'](points[i]*size,points[i+1]*size);
      if(dx!==undefined){
        const [a,b]=points.slice(-2).map(v=>v*size),h=size*.42;
        tip.moveTo(a+dx*h,b+dy*h);tip.lineTo(a+dy*h*.85,b-dx*h*.85);tip.lineTo(a-dy*h*.85,b+dx*h*.85);tip.closePath();
      }
      c.lineWidth=Math.max(1.8,size*.17);
    }else c.scale(1.1,1);
    for(const [mode,color] of [['destination-out','#000'],['source-over','#14110f99']]){
      c.globalCompositeOperation=mode;c.fillStyle=c.strokeStyle=color;
      if(arrow){c.stroke(shaft);c.fill(tip)}else c.fillText(legends[k.code]??k.label,0,0);
    }
    c.restore();
  }
  return {
    lit,
    layout(){
      if(!rows)for(const k of items)if(k.row)k.b.style.gridRow=k.row+2; // La fila 2 es la separación bajo la fila F.
      const base=board.getBoundingClientRect(),rect=k=>k.b.getBoundingClientRect(),first=rect(items[0]);
      const width=board.clientWidth,height=board.clientHeight,scale=Math.min(2,devicePixelRatio);
      x0=first.left-base.left;ux=first.width;uy=first.height;
      rows=[0,1,2,3,4,5].map(row=>rect(items.find(k=>k.row===row)).top-base.top);
      board.style.setProperty('--u',ux+'px');board.style.setProperty('--row',uy+'px');
      caps.width=Math.round(width*scale);caps.height=Math.round(height*scale);
      c.setTransform(scale,0,0,scale,0,0);
      drawCase(width,height);
      items.forEach(drawKey);
      // Un punto de luz mide lo mismo en todo el tablero, también en la separación bajo la fila F.
      const total=(rows[5]+uy-rows[0])/uy;
      light.width=16*across+2*rim;light.height=Math.round(total*down)+2*rim;
      Object.assign(light.style,{left:X(0)-rim*ux/across+'px',top:rows[0]-rim*uy/down+'px',width:light.width*ux/across+'px',height:light.height*uy/down+'px',
        clipPath:`inset(${Math.max(0,rim*uy/down-12)}px ${Math.max(0,rim*ux/across-12)}px)`}); // El reflejo no pasa de la carcasa.
    },
    paint(){
      if(!rows)return;
      lamp.fillStyle=lit('#000000');lamp.fillRect(0,0,light.width,light.height);
      const at=k=>[k.x/4*across+rim,Math.round((rows[k.row]-rows[0])/uy*down)+rim,k.w/4*across,down];
      for(const k of items){const [x,y,w,h]=at(k);lamp.fillStyle=lit(k.display);lamp.fillRect(x-rim,y-rim,w+2*rim,h+2*rim)}
      for(const k of items){lamp.fillStyle=lit(k.display);lamp.fillRect(...at(k))}
      logo.fillStyle='#fff';logo.fillRect(0,0,42,14);logo.globalAlpha=.8;logo.drawImage(light,0,0,42,14);logo.globalAlpha=1;
      glow.drawImage(light,0,0,24,9);
    }
  };
})();
