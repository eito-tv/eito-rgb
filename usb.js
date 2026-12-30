'use strict';
// Canal manual exclusivo para imágenes fijas. No hay vínculo con el temporizador de dibujo.
// El único destino editable es el patrón 5 vacío, con la opción de revertirlo.
(()=>{
  const key='eito-r82-respaldo-2844-0507-v1';
  const pause=ms=>new Promise(resolve=>setTimeout(resolve,ms));
  const check=(ok,msg='Respuesta HID inesperada. Operación interrumpida.')=>{if(!ok)throw Error(msg)};
  const eq=(a,b)=>a.length===b.length&&a.every((v,i)=>v===b[i]);
  const sum=a=>a.reduce((s,n)=>s+n,0)&255;
  const zero=a=>a.every(x=>x===0);
  const custom=[13,4,4,64,0,200,200]; // LightUserPicture, velocidad 0, brillo 4, índice 4.
  const message=text=>$('usb').textContent=text;
  const originalMode=a=>a.length===7 && a.every(x=>Number.isInteger(x)&&x>=0&&x<=255)
    && a[0]<=19 && a[1]<=4 && a[2]<=4 && (a[0]!==13 || (a[3]>>4)<4);
  function pack(header,body=[]){
    const report=new Uint8Array(64);
    report.set(header);report[header.length]=255-sum(header);
    report.set(body,header.length+1);
    return report;
  }
  async function query(device,cmd,page=0,slot=4){
    check([143,132,135,140].includes(cmd)&&Number.isInteger(page)&&page>=0&&page<6&&[0,4].includes(slot));
    const req=pack(cmd===140?[140,slot,255,page,0,0,0]:[cmd,0,0,0,0,0,0]);
    await pause(55);
    await device.sendFeatureReport(0,req);
    await pause(65);
    const view=await device.receiveFeatureReport(0);
    const data=Array.from(new Uint8Array(view.buffer,view.byteOffset,view.byteLength));
    check(data.length===64&&(cmd===140||data[0]===cmd)&&(cmd===132||!eq(data,req)));
    return data;
  }
  async function identify(device){
    const id=await query(device,143);
    check(eq(id.slice(1,5),[28,11,0,0])&&id[7]===7&&id[8]===5,'Se requiere el R82 HE con ID 2844 y V0507.');
    const p=await query(device,132);
    check(sum(p.slice(0,8))===255&&p[1]<4);
    const mode=(await query(device,135)).slice(1,8);
    return {profile:p[1]+1,mode,sync:id[11]};
  }
  async function readPic(device,slot=4){
    const a=[];
    for(let n=0;n<6;n++)a.push(...await query(device,140,n,slot));
    return a.slice(0,378);
  }
  async function snapshot(device){
    const before=await identify(device);
    const pic=await readPic(device);
    check(eq(pic,await readPic(device)),'Las lecturas del patrón 5 no coinciden. Cierra GearHub y vuelve a consultar.');
    const after=await identify(device);
    check(sameSettings(before,after),'El estado del teclado cambió durante la lectura.');
    return {...after,pic};
  }
  function sameSettings(a,b){return a.profile===b.profile&&eq(a.mode,b.mode)&&a.sync===b.sync}
  function canStart(s){return zero(s.pic)&&originalMode(s.mode)}
  function makePic(){
    check(Object.keys(design.fixed).length===80,'Primero fija la imagen.');
    const bytes=Array(378).fill(0);
    for(const k of items)bytes.splice(k.slot*3,3,...rgb(toLight(k.display)));
    check(!zero(bytes),'La imagen no tiene luz. Sube el brillo o elige otro color.');
    return bytes;
  }
  async function writePattern(device,bytes){
    // Una sola imagen, en los siete bloques de GearHub. Sin reintentos.
    for(let n=0;n<7;n++){
      const body=bytes.slice(56*n,56*(n+1));
      const req=pack([12,4,255,n,body.length,Number(n===6),0],body);
      await pause(80);await device.sendFeatureReport(0,req);
    }
    await pause(600);
    check(eq(await readPic(device),bytes),'No se verificó el patrón 5. No se repetirá la escritura.');
  }
  async function writeMode(device,mode){
    check(eq(mode,custom)||originalMode(mode));
    await pause(80);await device.sendFeatureReport(0,pack([7,...mode]));await pause(600);
  }
  function validateBackup(b){
    check(b&&b.format==='eito-r82-2844-0507/1'&&Number.isInteger(b.profile)&&b.profile>=1&&b.profile<=4&&
      Array.isArray(b.mode)&&originalMode(b.mode)&&Array.isArray(b.pic)&&b.pic.length===378&&zero(b.pic)&&
      Array.isArray(b.target)&&b.target.length===378&&b.target.every(v=>Number.isInteger(v)&&v>=0&&v<256)&&
      !zero(b.target),'Respaldo inválido. Se bloqueó la escritura.');
    return b;
  }
  function loadBackup(){
    const raw=localStorage.getItem(key);
    return raw===null?null:validateBackup(JSON.parse(raw));
  }
  let device=null,state=null,busy=false,inWrite=false;
  function buttons(){
    $('inspect').disabled=busy;
    $('prepare').disabled=busy;
    $('readOne').disabled=busy||!state;
    let b;
    try{b=loadBackup()}catch{b=undefined}
    $('restore').disabled=busy||!state||!b||state.profile!==b.profile;
    $('recover').disabled=busy||b!==null;
    $('apply').disabled=busy||!state||b!==null||!canStart(state)||Object.keys(design.fixed).length!==80||dirty();
  }
  function describe(s){
    const b=loadBackup();
    const head='ID 2844 · V0507 · Perfil '+s.profile+' · Modo '+s.mode[0]+' · LightSync '+s.sync+'. ';
    if(b)return head+'Existe un respaldo para el perfil '+b.profile+'. Restaura antes de usar otra imagen.';
    if(!canStart(s))return head+'El patrón 5 contiene datos, está activo o el modo no admite restauración segura.';
    return head+'Patrón 5 vacío. '+(Object.keys(design.fixed).length===80&&!dirty()?
      'Imagen lista. Pulsa «Aplicar imagen fija» si quieres guardarla en el teclado.':
      'Fija y guarda una imagen para habilitar la aplicación manual.');
  }
  async function run(action){
    if(busy)return;
    busy=true;buttons();
    let wrote=false;
    try{
      check(navigator.hid&&navigator.locks,'Usa Chrome o Edge de escritorio con WebHID disponible.');
      if(action==='inspect'){
        state=null;device=null;
        const list=await navigator.hid.requestDevice({filters:[{vendorId:0x3151,productId:0x502d,usagePage:65535,usage:2}]});
        const found=list.filter(d=>d.vendorId===0x3151&&d.productId===0x502d&&d.productName.trim().toUpperCase()==='R82HE'&&
          d.collections.some(c=>c.usagePage===65535&&c.usage===2&&c.featureReports.some(r=>r.reportId===0&&
            r.items.reduce((n,i)=>n+i.reportCount*i.reportSize,0)===512)));
        check(found.length===1,'Selecciona un solo R82 HE con la interfaz HID esperada.');
        device=found[0];
      }
      const dev=device, old=state;
      check(dev,'Vuelve a consultar el dispositivo.');
      await navigator.locks.request(key,{ifAvailable:true},async lock=>{
        check(lock,'Otra pestaña está usando el teclado.');
        try{
          message('Comprobando modelo e iluminación…');
          await dev.open();
          if(action==='readOne'){
            const initial=await identify(dev);
            const pic=await readPic(dev,0);
            check(eq(pic,await readPic(dev,0))&&sameSettings(initial,await identify(dev)),'El patrón 1 cambió durante la lectura.');
            change(()=>{
              design.brightness=100;
              design.fixed=Object.fromEntries(items.map(k=>[k.code,fromLight(hex(pic.slice(k.slot*3,k.slot*3+3)))]));
            },'Patrón 1 en la vista previa. Usa Guardar como para crear un perfil.');
            message('Se leyeron los 80 colores del patrón 1. El teclado sigue igual.');
            return;
          }
          const s=await snapshot(dev);
          if(action==='inspect'){state=s;message(describe(s));return}
          check(old&&sameSettings(old,s)&&eq(old.pic,s.pic),'El teclado cambió. Vuelve a consultar.');
          const backup=loadBackup();
          const restoring=action==='restore';
          let target;
          if(restoring){
            check(backup&&backup.profile===s.profile,'El respaldo corresponde a otro perfil.');
            check((eq(s.pic,backup.target)||eq(s.pic,backup.pic))&&(eq(s.mode,custom)||eq(s.mode,backup.mode)),
              'GearHub u otro control cambió la iluminación. No se sobrescribirán esos cambios.');
            if(!confirm('¿Recuperar el modo '+backup.mode[0]+' y dejar el patrón 5 como estaba?'))return;
          }else{
            check(action==='apply'&&!backup&&canStart(s)&&!dirty(),'Fija y guarda la imagen. Comprueba el patrón 5.');
            target=makePic();
            if(!confirm('Prueba física sin validar en esta unidad. ¿Guardar UNA imagen en el patrón 5 vacío y activarlo en el perfil '+s.profile+'? Quedará guardada al cerrar. No desconectes el cable.'))return;
          }
          check(device===dev&&sameSettings(s,await identify(dev))&&eq(s.pic,await readPic(dev)),'Estado modificado. Vuelve a consultar.');
          inWrite=true;
          if(!restoring){
            const b={format:'eito-r82-2844-0507/1',profile:s.profile,mode:s.mode,pic:s.pic,target};
            const data=JSON.stringify(b);
            localStorage.setItem(key,data);
            check(localStorage.getItem(key)===data,'No se pudo conservar el respaldo.');
            download('EITO-respaldo-iluminacion',b);
            message('Guardando y comprobando una imagen…');wrote=true;
            await writePattern(dev,target);
            check(sameSettings(s,await identify(dev)),'Cambió el perfil o el efecto. Se cancela la activación.');
            await writeMode(dev,custom);
          }else{
            message('Restaurando iluminación…');wrote=true;
            if(!eq(s.mode,backup.mode))await writeMode(dev,backup.mode);
            const current=await identify(dev);
            check(current.profile===s.profile&&eq(current.mode,backup.mode),'No se verificó el modo original.');
            if(!eq(s.pic,backup.pic))await writePattern(dev,backup.pic);
          }
          const end=await snapshot(dev);
          check(end.profile===s.profile&&eq(end.pic,restoring?backup.pic:target)&&eq(end.mode,restoring?backup.mode:custom),
            'La relectura no confirmó el resultado.');
          if(restoring)localStorage.removeItem(key);
          state=end;message(restoring?'Iluminación anterior verificada.':'Patrón 5 verificado. Pulsa Restaurar iluminación para volver al modo anterior.');
        }finally{
          inWrite=false;
          if(dev.opened)await dev.close();
        }
      });
    }catch(e){
      state=null;message((wrote?'Escritura sin confirmar. Conserva el respaldo y vuelve a consultar. ':'')+
        (e.name==='Error'?e.message:'Operación cancelada o sin acceso. Cierra GearHub y comprueba el cable y los permisos del navegador.'));
    }finally{busy=false;buttons()}
  }
  for(const id of ['inspect','readOne','apply','restore'])$(id).onclick=e=>{if(e.isTrusted)run(id)};
  $('recover').onclick=()=>$('backupFile').click();
  $('backupFile').onchange=async()=>{
    const file=$('backupFile').files[0];if(!file)return;
    try{
      check(file.size<10000);
      const b=validateBackup(JSON.parse(await file.text()));
      check(!busy&&!loadBackup());
      if(!confirm('¿Recuperar la copia local del perfil '+b.profile+' de este R82 HE? Usa únicamente tu propio respaldo. Aún no se enviará nada.'))return;
      localStorage.setItem(key,JSON.stringify(b));
      state=null;message('Copia cargada. Consulta el mismo teclado para habilitar la restauración.');
    }catch{message('No se pudo abrir ese respaldo. Se conservó el estado anterior.')}
    finally{$('backupFile').value='';buttons()}
  };
  navigator.hid?.addEventListener('disconnect',e=>{
    if(e.device===device){device=null;state=null;message('Teclado desconectado. Vuelve a consultar.');buttons()}
  });
  document.addEventListener('designchange',()=>{
    buttons();
    if(busy)return;
    if(state){
      try{message(describe(state))}catch{message('No se pudo comprobar el respaldo local.')}
    }else if(!dirty()&&Object.keys(design.fixed).length===80){
      message('Imagen fija preparada. Pulsa «Consultar R82 HE» y selecciona tu teclado.');
    }else message('Sin conexión. Para usar tu propio diseño, fija la imagen y guarda el perfil.');
  });
  window.addEventListener('beforeunload',e=>{if(inWrite){e.preventDefault();e.returnValue=true}});
  buttons();
})();

