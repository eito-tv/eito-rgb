"""Hace todas las imágenes de la portada, del README y de la página, con el teclado simulado. Tarda menos de un minuto.

    python windows/Pruebas/capturas.py ["ruta\\EITO RGB.exe"]

Se repite solo cuando cambia el aspecto de una pestaña. Enseñan el panel de trabajo, sin versión, fecha ni barra de
pestañas, para que añadir algo nuevo no las deje viejas. Requiere Playwright, Pillow y Edge. Nunca accede al teclado real.
"""
import base64, io, sys, time
from pathlib import Path
from PIL import Image
import e2e

OUT = e2e.ROOT / "docs/img"
LOGO = e2e.ROOT / "windows/App/web/eito-logo.webp"
FPS, SCALE = 12, 2

# La portada y la tarjeta que sale al compartir el enlace. Sin frases, para que sirvan en cualquier idioma.
COVER = """<!doctype html><meta charset=utf-8><style>
*{box-sizing:border-box;margin:0}body{width:%(w)dpx;height:%(h)dpx;overflow:hidden;background:#000;color:#f7f3ea;position:relative;font-family:Bahnschrift,'Segoe UI',sans-serif}
.board,.spill{position:absolute;left:%(left)dpx;top:%(top)dpx;width:%(board)dpx;border-radius:18px}
.board{mix-blend-mode:lighten}
.spill{filter:blur(70px) saturate(1.7);opacity:.5;transform:translateY(46px)}
.name{position:absolute;left:%(pad)dpx;top:0;bottom:0;display:flex;flex-direction:column;justify-content:center}
.logo{width:%(logo)dpx;aspect-ratio:512/351;background:linear-gradient(95deg,#ff182e,#ff9d2e 26%%,#ffe04a 42%%,#47f694 60%%,#00c8ff 78%%,#a35bff);-webkit-mask:url(%(mark)s) center/contain no-repeat}
h1{font-size:%(title)dpx;font-weight:700;letter-spacing:-.01em;line-height:1;margin-top:%(gap)dpx}
p{font-size:%(sub)dpx;color:#f0d591;margin-top:14px;font-weight:400}
</style><img class=spill src="%(img)s"><img class=board src="%(img)s"><div class=name><div class=logo></div><h1>EITO RGB</h1><p>Attack Shark R82 HE</p></div>"""


def save(name, data, width=None, quality=88):
    image = data if isinstance(data, Image.Image) else Image.open(io.BytesIO(data)).convert("RGB")
    if width:
        image = image.resize((width, round(image.height * width / image.width)), Image.LANCZOS)
    image.save(OUT / name, quality=quality, method=6)
    print(f"{name:<22}{image.width} x {image.height}  {(OUT / name).stat().st_size / 1024:6.0f} KB")


class Camera:
    def __init__(self, app):
        self.app, self.page = app, app.page
        self.cdp = self.page.context.new_cdp_session(self.page)
        self.size(1284, 781)
        self.page.evaluate("$('simulated').hidden=true")

    def size(self, width, height):
        self.cdp.send("Emulation.setDeviceMetricsOverride", dict(width=width, height=height, deviceScaleFactor=SCALE, mobile=False))
        time.sleep(.4)

    def shot(self, clip=None):
        time.sleep(.35)
        options = dict(format="png", captureBeyondViewport=False)
        if clip:
            options["clip"] = dict(clip, scale=1)
        return base64.b64decode(self.cdp.send("Page.captureScreenshot", options)["data"])

    def box(self, first, last=None, margin=0):
        """El rectángulo que va del primer elemento al último."""
        x, y, r, b = self.page.evaluate("""([a,b])=>{const p=document.querySelector(a).getBoundingClientRect(),q=document.querySelector(b).getBoundingClientRect();
            return [Math.min(p.left,q.left),Math.min(p.top,q.top),Math.max(p.right,q.right),Math.max(p.bottom,q.bottom)]}""", [first, last or first])
        return dict(x=x - margin, y=y - margin, width=r - x + 2 * margin, height=b - y + 2 * margin)

    def panel(self, tab):
        """El título, el teclado y los controles de una pestaña, sin el hueco que deja debajo una con menos cosas."""
        self.page.evaluate("document.activeElement.blur()")
        box = self.box(".title:not([hidden])", f".deck[data-tab={tab}]")
        end = self.page.evaluate("""d=>Math.max(...[...document.querySelectorAll(`.deck[data-tab=${d}]>section>*`)].filter(e=>e.offsetHeight).map(e=>e.getBoundingClientRect().bottom))""", tab)
        style = self.page.add_style_tag(content="aside{border-color:#0000!important}#tabs button:after{display:none!important}")
        data = self.shot(dict(x=box["x"] - 12, y=box["y"] - 4, width=box["width"] + 24, height=end + 18 - box["y"]))
        style.evaluate("e=>e.remove()")
        return data


def pick(page, key, name):
    page.click(f".key[data-code={key}]"); page.click(f"#list button:has-text('{name}')")


def stills(app, camera):
    t = app.page
    if t.is_visible("#guideDone"): t.click("#guideDone")
    t.evaluate("document.activeElement.blur();$('designs').scrollTop=0")
    save("programa.webp", camera.shot(), 1600)
    board = camera.shot(camera.box("#board"))

    app.tab("pulsacion"); app.until("keys!==null"); app.settled()
    t.click("#list [data-id=competitivo]"); t.click(".key[data-code=KeyW]")
    t.evaluate("for(const [id,at] of [['rtDraw',2],['snDraw',2]]){restExample(id);showMoment(id,examples.get(id).moments[at])}")   # El momento que lo explica.
    save("pulsacion.webp", camera.panel("pulsacion"), 1200); t.click("#keysDiscard")

    app.tab("teclas"); app.settled(); t.click("#taWithFn")
    app.until("writing.signos.length>40"); t.click("#taPrinted")
    for key, name in (("KeyL", "Bloquear la sesión"), ("Delete", "Apagar la laptop"), ("Backspace", "Suspender la laptop")):
        pick(t, key, name)
    t.click(".key[data-code=Digit2]")
    save("teclas.webp", camera.panel("teclas"), 1200); t.click("#keysDiscard")

    app.tab("macros"); app.until("macros!==null"); app.settled(); t.click("#list [data-id=arma]"); t.click("#maTry"); app.settled()
    t.keyboard.down("KeyQ"); time.sleep(1.05); t.keyboard.up("KeyQ"); app.until("!run")     # El resultado de probarla.
    save("macros.webp", camera.panel("macros"), 1200); t.click("#maTry"); t.click("#keysDiscard")

    app.tab("perfiles"); app.settled(); t.evaluate("prefs.perfiles=['Jugar','Programar','','']"); t.evaluate("renderList();changed()")
    save("perfiles.webp", camera.panel("perfiles"), 1200)

    app.tab("probar"); app.settled()
    for key in "EITOFGHJKL": t.keyboard.down("Key" + key); time.sleep(.07); t.keyboard.up("Key" + key); time.sleep(.03)
    for key in ("KeyW", "KeyD", "ShiftLeft"): t.keyboard.down(key)
    save("probar.webp", camera.panel("probar"), 1200)
    for key in ("KeyW", "KeyD", "ShiftLeft"): t.keyboard.up(key)

    app.tab("movimiento"); t.click("#list [data-id=llamas]"); t.click("#moRainbow"); time.sleep(1.2)
    if t.evaluate("playing"): t.click("#play")
    save("movimiento.webp", camera.panel("movimiento"), 1200)

    app.tab("disenos"); t.click("#designs [data-id=':tropical']")
    save("disenos.webp", camera.panel("disenos"), 1200); t.click("#designs [data-id=':fijo']")
    return board


def covers(app, board):
    img, mark = ("data:image/%s;base64,%s" % (kind, base64.b64encode(data).decode()) for kind, data in (("png", board), ("webp", LOGO.read_bytes())))
    browser = app.play.chromium.launch(channel="msedge")
    for name, size in (("portada.webp", dict(w=1600, h=560, left=560, top=92, board=1180, pad=84, logo=360, title=72, sub=30, gap=22)),
                       ("compartir.png", dict(w=1280, h=640, left=470, top=150, board=1010, pad=64, logo=320, title=64, sub=28, gap=20))):
        page = browser.new_page(viewport=dict(width=size["w"], height=size["h"]))
        page.set_content(COVER % dict(size, img=img, mark=mark)); page.wait_for_timeout(300)
        data = page.screenshot(); page.close()
        if name.endswith("png"): (OUT / name).write_bytes(data)
        else: save(name, data)
    browser.close()


def moving(app, camera, seconds=3.06):
    """Una vuelta exacta de la onda, dibujada instante a instante para que el final enlace con el principio."""
    t = app.page
    app.tab("efectos"); t.click("#list [data-id='4']")
    if t.evaluate("playing"): t.click("#play")
    t.evaluate("$('play').blur()")
    clip = camera.box("#board", margin=6)
    frames, count = [], round(seconds * FPS)
    for n in range(count):
        t.evaluate("""s=>{const e=effectOf(4);paintEffect(frame,e,{brillo:4,opcion:0,velocidad:3,color:null},s);drawGuest()}""", 4 + n * seconds / count)
        data = camera.cdp.send("Page.captureScreenshot", dict(format="png", captureBeyondViewport=False, clip=dict(clip, scale=1)))["data"]
        frames.append(Image.open(io.BytesIO(base64.b64decode(data))).convert("RGB").resize((900, round(900 * clip["height"] / clip["width"])), Image.LANCZOS))
    return frames


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    OUT.mkdir(parents=True, exist_ok=True)
    app = e2e.App(9430)
    try:
        app.open(); camera = Camera(app)
        covers(app, stills(app, camera))
        frames = moving(app, camera)
        frames[0].save(OUT / "efecto.webp", save_all=True, append_images=frames[1:], duration=round(3060 / len(frames)), loop=0, quality=62, method=6)
        save("efecto-quieto.webp", frames[0], quality=85)  # Para quien pidió menos movimiento.
        print("efecto.webp", frames[0].size, (OUT / "efecto.webp").stat().st_size // 1024, "KB")
        assert not app.errors, app.errors
    finally:
        app.finish()
