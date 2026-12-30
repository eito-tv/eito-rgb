"""Pruebas sin hardware. Requiere Chrome y Playwright. El navegador usa un HID simulado."""
from pathlib import Path
import json
from playwright.sync_api import sync_playwright

MOCK = """
window.hidFake=new EventTarget();
Object.defineProperty(navigator,'hid',{value:hidFake});
const nativeTimer=window.setTimeout.bind(window);
window.setTimeout=(fn,ms,...args)=>nativeTimer(fn,[55,65,80,600].includes(ms)?1:ms,...args);
window.dev={
  productName:'R82HE',vendorId:12625,productId:20525,
  collections:[{usagePage:65535,usage:2,featureReports:[{reportId:0,items:[{reportCount:64,reportSize:8}]}]}],
  mode:[15,2,4,8,250,255,250],pic:Array(378).fill(0),profile:0,id:28,log:[],writes:[],
  async open(){this.opened=true},async close(){this.opened=false},
  async sendFeatureReport(id,p){
    const cmd=p[0], size=cmd===7?9:8;
    if(!this.opened||id!==0||p.length!==64||p.slice(0,size).reduce((a,b)=>a+b)%256!==255)throw Error('Checksum');
    this.log.push(cmd);this.last=p;
    if(cmd===12||cmd===7){
      this.writes.push(cmd);
      if(cmd===7)this.mode=[...p.slice(1,8)];
      else{
        const n=p[3];
        if(p[1]!==4||p[2]!==255||n>6||p[4]!== (n===6?42:56)||p[5]!==Number(n===6))throw Error('Bloque');
        if(n===0)this.pending=[];
        this.pending.push(...p.slice(8,8+p[4]));
        if(n===6)this.pic=this.pending;
      }
    }else if(![143,132,135,140].includes(cmd))throw Error('Comando');
  },
  async receiveFeatureReport(){
    const [c,pattern,x,n]=this.last;
    const b=new Uint8Array(64);
    if(c===143)b.set([143,this.id,11,0,0,0,0,7,5,0,0,0]);
    if(c===132)b.set([132,this.profile,0,0,0,0,0,123-this.profile]);
    if(c===135)b.set([135,...this.mode]);
    if(c===140){
      if(![0,4].includes(pattern)||x!==255||n>5)throw Error('Consulta');
      if(this.fallo)throw Error('Desconexión simulada');
      b.set(this.pic.slice(n*64,n*64+64));
      if(pattern===0&&n===0)b.set([255,20,20],42);
    }
    return new DataView(b.buffer);
  }
};
hidFake.requestDevice=async()=>[dev];
"""
def run(browser):
    tab=browser.new_page(viewport={"width":1366,"height":768})
    tab.set_default_timeout(5500)
    tab.add_init_script(MOCK)
    errors=[]
    tab.on('pageerror',lambda e:errors.append(str(e)))
    tab.on('dialog',lambda d:d.accept())
    tab.goto(Path(__file__).with_name("RGB.html").resolve().as_uri())
    click,ev=tab.click,tab.evaluate
    assert ev('navigator.hid===hidFake') and ev('allowed.size')==80
    assert ev('dev.log.length')==0
    assert ev("items.filter(i=>design.fixed[i.code]).map(i=>i.slot)")==[14,9,15,21]
    assert ev("items.every(i=>i.b.offsetWidth>0&&i.b.offsetHeight>0)")
    tab.wait_for_timeout(220)
    assert ev("phase")>0
    click('#pause')
    assert ev("timer===null")
    assert ev("design.signature.keys.join(',')")== "KeyE,KeyI,KeyT,KeyO"
    assert ev("items.filter(k=>k.step>=0).length===4")
    original=ev('design')
    for step in range(4):
        powers=ev("""i=>{
            signaturePhase=.10+.17*i; draw();
            return design.signature.keys.map(code=>rgb(items.find(k=>k.code===code).display)[0]);
        }""",step)
        assert all(c>210 for c in powers[:step+1]) and all(c<45 for c in powers[step+1:])
        assert ev("items.find(k=>k.code==='KeyW').display")== '#ff182e'
    click('.key[data-code=KeyE]')
    assert ev("items.find(k=>k.code==='KeyE').step===-1")
    click('#undo')
    click('#editOrder')
    click('.key[data-code=KeyE]');click('.key[data-code=KeyQ]')
    assert ev("design.signature.keys.join(',')")=="KeyI,KeyT,KeyO,KeyQ"
    click('#eito')
    assert ev('design')==original
    tab.select_option('#effect','solid')
    assert ev("animated()")
    for mode in ['trail','ping','beat','steady','write']:
        tab.select_option('#sigMode',mode)
        assert ev("animated()")== (mode!='steady')
        assert ev("Array.from({length:100},(_,i)=>{signaturePhase=i/100;return design.signature.keys.every((k,j)=>color(signatureColor(j)))}).every(Boolean)")
    tab.select_option('#sigPalette','neon')
    tab.locator('#sigSpeed').press('ArrowLeft')
    assert ev('design.signature.seconds') == 3.5
    tab.select_option('#effect','aurora')
    click('#save');tab.fill('#name','Firma');click('dialog .primary')
    live=ev('design')
    tab.reload()
    assert ev("design")==live and ev('timer!==null')
    tab.select_option('#profiles','')
    click('#pause')
    click('.key[data-code=KeyA]')
    assert ev("!design.fixed.KeyA")
    click('#undo')
    for effect in ['solid','pulse','two','aurora','rings','spiral','rainbow']:
        tab.select_option('#effect',effect)
        assert ev('design.effect')==effect and ev("items.every(k=>color(k.display))")
    frame=ev('items.map(k=>k.display)')
    click('#freeze')
    assert ev('items.map(k=>k.display)')==frame
    click('#undo')
    assert ev('items.map(k=>k.display)')==frame
    click('#pause')
    click('#freeze')
    assert ev("Object.keys(design.fixed).length===80 && timer===null")
    click('#save');tab.fill('#name','L4D2');click('dialog .primary')
    before=ev("design")
    tab.reload()
    assert ev("design") == before and ev("selected")== 'L4D2'
    with tab.expect_download() as dl:
        click('#export')
    assert json.loads(dl.value.path().read_text())==before
    def upload(obj):
        tab.set_input_files('#input',{'name':'x.json','mimeType':'application/json','buffer':json.dumps(obj).encode()})
        tab.wait_for_timeout(100)
    upload({**before,"fixed":{"Unknown":"#000000"}})
    assert ev('design')==before
    upload({**live,"signature":{**live["signature"],"keys":["KeyE"]*4}})
    assert ev('design')==before
    upload({**live,'format':'eito-rgb/2','effect':'rainbow'})
    assert ev('!design.signature.enabled && design.background===100')
    upload(live)
    assert ev('design')==live
    upload(dict(format='eito-rgb/1',model='R82HE',effect='rainbow',periodSeconds=9,fixed={'KeyX':'#aaaabb'}))
    assert ev("design.fixed.KeyX==='#aaaabb'&&design.periodSeconds===9")
    tab.select_option('#profiles','L4D2')
    assert ev("!dirty() && timer===null && dev.log.length===0")
    click('#prepare')
    assert ev("!dirty() && selected==='EITO fijo' && timer===null && dev.log.length===0")
    assert ev("Object.keys(design.fixed).length===80 && design.fixed.KeyW==='#ff182e' && design.fixed.KeyE==='#ffe768' && design.fixed.KeyO==='#ffa52d'")
    assert ev("profiles.has('L4D2') && profiles.has('Firma') && document.getElementById('hardware').open")
    click('#prepare')
    assert ev("profiles.size===3 && dev.log.length===0")
    def action(name):
        assert ev("navigator.hid===hidFake")
        click('#'+name)
        tab.wait_for_selector("#inspect:enabled")
        print(name, tab.inner_text('#usb'))
    for bad in ['dev.id=27','dev.id=28;dev.fallo=true','dev.fallo=false;dev.pic[0]=255']:
        ev(bad);action('inspect')
        assert tab.is_disabled('#apply')
    ev('dev.pic[0]=0');action('inspect')
    action('readOne')
    assert ev("design.fixed.KeyW==='#ff5050' && toLight(design.fixed.KeyW)==='#ff1414' && design.fixed.KeyA==='#000000'")
    click('#undo')
    assert ev('dev.writes.length===0')
    ev("dev.profile=1");action('apply')
    assert ev('dev.writes.length===0')
    ev('dev.profile=0');action('inspect')
    with tab.expect_download() as backup:
        action('apply')
    assert ev("dev.writes")==[12]*7+[7]
    assert ev("dev.pic.slice(42,45)")==[255,1,6] and ev("dev.mode[0]") == 13
    assert tab.is_disabled('#apply')
    ev('localStorage.removeItem("eito-r82-respaldo-2844-0507-v1")')
    tab.set_input_files('#backupFile',backup.value.path())
    tab.wait_for_selector("#usb:has-text('Copia cargada')")
    action('inspect');action('restore')
    assert ev("dev.writes")==[12]*7+[7,7]+[12]*7
    assert ev("dev.pic.every(x=>!x)&&!dev.opened") and ev("dev.mode")==[15,2,4,8,250,255,250]
    assert not errors,errors
    tab.set_viewport_size({"width":390,"height":820})
    assert ev('document.documentElement.scrollWidth<=390')
    print("OK · Firma, 7 fondos, perfiles v1/v2/v3, errores, operación y recuperación con HID simulado")
    tab.close()

if __name__=='__main__':
    with sync_playwright() as p:
        browser=p.chromium.launch(channel='chrome')
        try:run(browser)
        finally:browser.close()


