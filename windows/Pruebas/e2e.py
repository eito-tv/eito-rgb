"""Pruebas de escritorio sobre el ejecutable, siempre con --simulador y datos temporales.

    python windows/Pruebas/e2e.py ["ruta\\EITO RGB.exe"]

Requiere Python con Playwright. Cada grupo abre su propia ventana, en paralelo. Nunca accede al teclado real.
"""
import base64, concurrent.futures, ctypes, json, os, shutil, subprocess, sys, tempfile, time, traceback, unicodedata
from ctypes import wintypes
from pathlib import Path
from playwright.sync_api import sync_playwright

ROOT = Path(__file__).resolve().parents[2]
EXE = Path(sys.argv[1] if len(sys.argv) > 1 else ROOT / "dist/EITO RGB.exe")
user32 = ctypes.windll.user32
ORIGINAL = [15, 2, 4, 8, 250, 255, 250]
ORIGINAL_NAME = "Onda circular, arcoíris"
LIVE = [21, 4, 4, 0, 250, 255, 250]
TABS = ["disenos", "efectos", "movimiento", "musica", "pantalla", "memoria", "pulsacion", "teclas", "macros", "perfiles", "probar"]


def light(color):
    """Cantidad de luz que debe recibir un LED para verse como ese color en pantalla."""
    return [round(255 * (int(color[i:i + 2], 16) / 255) ** 2.2) for i in (1, 3, 5)]


def windows_of(pid):
    found = []
    @ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
    def each(handle, _):
        owner = wintypes.DWORD()
        user32.GetWindowThreadProcessId(handle, ctypes.byref(owner))
        if owner.value == pid and user32.IsWindowVisible(handle):
            found.append(handle)
        return True
    user32.EnumWindows(each, 0)
    return found


class App:
    """Una ventana de EITO RGB conectada por el protocolo de depuración de WebView2."""

    def __init__(self, port):
        self.port, self.data = port, Path(tempfile.mkdtemp(prefix="eito-e2e-"))
        self.sim = self.data / "Simulador"
        self.play = sync_playwright().start()
        self.process = None

    def open(self, wait=True):
        # Un juego a pantalla completa tapa la ventana y Windows deja de dibujarla: así las pruebas siguen, sin quitarle fuerza.
        env = dict(os.environ, WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=f"--remote-debugging-port={self.port} --disable-features=CalculateNativeWinOcclusion --disable-backgrounding-occluded-windows")
        quiet = subprocess.STARTUPINFO(dwFlags=subprocess.STARTF_USESHOWWINDOW, wShowWindow=4)  # Sin quitar el foco.
        self.process = subprocess.Popen([str(EXE), "--simulador", "--datos", str(self.data)], env=env, startupinfo=quiet, creationflags=subprocess.BELOW_NORMAL_PRIORITY_CLASS)
        self.errors = []
        self.connect()
        if wait:
            self.settled()
        return self.page

    def connect(self):
        limit = time.time() + 25
        while True:
            try:
                self.browser = self.play.chromium.connect_over_cdp(f"http://127.0.0.1:{self.port}")
                self.page = self.browser.contexts[0].pages[0]
                break
            except Exception:
                assert time.time() < limit, "La ventana no abrió"
                time.sleep(.2)
        self.page.set_default_timeout(30000)
        # En Teclas las acciones van en temas plegados: se abre el suyo antes de pulsar, como haría una persona.
        page, click = self.page, self.page.click
        def click_open(selector, **options):
            if selector.startswith("#list "):
                page.locator(selector).first.evaluate("b=>{const box=b.closest('details');if(box&&!box.open){box.open=true}}")
            click(selector, **options)
        page.click = click_open
        self.page.on("pageerror", lambda e: self.errors.append(str(e)))
        self.until("location.pathname==='/app.html'&&document.readyState==='complete'&&!document.body.classList.contains('loading')")
        assert self.page.is_visible("#simulated"), "La prueba exige el simulador"
        return self.page

    def until(self, expression, seconds=30):
        """Espera sin wait_for_function: la política de la app prohíbe eval y así se conserva."""
        limit = time.time() + seconds
        while True:
            try:
                if self.page.evaluate(expression):
                    return
            except Exception as e:                     # La página aún está navegando.
                if "context" not in str(e) and "not defined" not in str(e):
                    raise
            assert time.time() < limit, "No se cumplió: " + expression
            time.sleep(.05)

    def settled(self):
        self.page.wait_for_selector("#check:enabled")

    def close(self, expect_exit=True, external=False):
        """La X de la ventana, o un cierre pedido por otro programa."""
        for handle in windows_of(self.process.pid):
            user32.PostMessageW(handle, *((0x10, 0, 0) if external else (0x112, 0xF060, 0)))
        if expect_exit:
            assert self.process.wait(15) == 0
            assert not self.errors, self.errors

    def device(self, **changes):
        path = self.sim / "teclado-simulado.json"
        state = json.loads(path.read_text("utf-8")) if path.exists() else {}
        if changes:
            state.update(changes)
            path.write_text(json.dumps(state), "utf-8")
        return state

    def picture(self, pattern=5):
        """Los 378 bytes de un patrón, contando desde 1."""
        return list(base64.b64decode(self.device()["Pictures"][pattern - 1]))

    def put_picture(self, pattern, data):
        pictures = self.device()["Pictures"]
        pictures[pattern - 1] = base64.b64encode(bytes(data)).decode()
        self.device(Pictures=pictures)

    def mode(self):
        return list(base64.b64decode(self.device()["Mode"]))

    def put_mode(self, mode):
        self.device(Mode=base64.b64encode(bytes(mode)).decode())

    def files(self, folder):
        path = self.sim / folder
        return sorted(f.name for f in path.glob("*.json")) if path.exists() else []

    def state(self):
        return self.page.inner_text("#stateTitle")

    def check(self):
        self.page.click("#check")
        self.settled()
        return self.state()

    def tab(self, name):
        self.page.click("#tab-" + name)

    def more(self, name):
        """Un botón del menú Más de Diseños."""
        self.page.click("#more")
        self.page.click("#" + name)

    def apply(self):
        """El botón dorado: poner en vivo, poner un efecto o mostrar una imagen."""
        self.page.click("#apply")
        self.settled()
        return self.state()

    def save(self):
        self.tab("disenos")
        return self.operate("#apply")

    def operate(self, button, confirm=True):
        self.page.click(button)
        self.until("!document.getElementById('opConfirm').disabled||document.getElementById('opConfirm').hidden")
        if confirm:
            self.page.click("#opConfirm")
            self.page.wait_for_selector("#opCancel:enabled")
            title = self.page.inner_text("#opTitle")
            self.page.click("#opCancel")
            return title
        return self.page.inner_text("#opNote")

    def file_dialog(self, button, path=None):
        """Pulsa un botón y contesta al cuadro de archivos de Windows. Sin ruta, lo cancela."""
        def children(handle, wanted):
            found = []
            @ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
            def each(child, _):
                name = ctypes.create_unicode_buffer(64)
                user32.GetClassNameW(child, name, 64)
                if name.value == wanted and user32.IsWindowVisible(child):
                    found.append(child)
                return True
            user32.EnumChildWindows(handle, each, 0)
            return found
        known = set(windows_of(self.process.pid))
        self.page.evaluate("id=>{document.getElementById(id).click()}", button)
        limit, edits = time.time() + 20, []
        while not edits:
            assert time.time() < limit, "No apareció el cuadro de archivos"
            time.sleep(.1)
            dialogs = [w for w in windows_of(self.process.pid) if w not in known and children(w, "ComboBox")]
            edits = [e for box in (children(dialogs[0], "ComboBox") if dialogs else []) for e in children(box, "Edit")]
        time.sleep(.5)
        if path:
            user32.SendMessageW(edits[0], 0x0C, 0, ctypes.c_wchar_p(str(path)))   # WM_SETTEXT
        user32.PostMessageW(dialogs[0], 0x111, 1 if path else 2, 0)               # WM_COMMAND, IDOK o IDCANCEL
        while user32.IsWindow(dialogs[0]):
            assert time.time() < limit, "El cuadro de archivos no se cerró"
            time.sleep(.1)

    def finish(self):
        if self.process and self.process.poll() is None:
            self.process.kill()
        self.play.stop()
        time.sleep(.6)
        shutil.rmtree(self.data, ignore_errors=True)


def guardar_y_volver(app):
    """Abrir, guardar EITO fijo en el teclado, cerrar, volver a abrir y volver a la luz de antes."""
    t = app.open()
    assert t.inner_text("#title") == "EITO fijo" and t.is_hidden("#restore") and app.state() == ORIGINAL_NAME
    assert app.device()["Writes"] == 0
    expected = t.evaluate("ledsOf(presets.get(':fijo')[1]())")
    colors = {slot: [int(c[i:i + 2], 16) for i in (1, 3, 5)] for slot, c in expected}
    assert len(colors) == 80
    names = t.evaluate("Object.fromEntries(items.map(k=>[k.code,k.slot]))")
    assert [names["Key" + k] for k in "WASD"] == [14, 9, 15, 21]
    assert all(colors[names["Key" + k]] == [255, 24, 46] for k in "WASD")
    assert [colors[names["Key" + k]] for k in "EITO"] == [[255, 231, 104], [255, 211, 82], [255, 189, 49], [255, 165, 45]]
    assert app.save() == "Listo, ya está en tu teclado"
    picture = app.picture()
    lights = {slot: light(c) for slot, c in expected}
    assert all(picture[n * 3:n * 3 + 3] == lights.get(n, [0, 0, 0]) for n in range(126))
    # Colores puros y con fuerza en las 72 teclas del fondo. Sin convertir salían pastel en el teclado real.
    marked = {names["Key" + k] for k in "WASDEITO"}
    assert all(min(c) <= 3 and max(c) >= 90 for n, c in lights.items() if n not in marked)
    # Lo leído se enseña como se ve: casi igual que el diseño, salvo el redondeo de los tonos oscuros.
    seen = {slot: [int(c[i:i + 2], 16) for i in (1, 3, 5)] for slot, c in t.evaluate("ledsFrom(asSeen(pictures()[4]))")}
    assert seen.keys() == colors.keys() and all(abs(a - b) <= 10 for n in seen for a, b in zip(seen[n], colors[n]))
    assert app.mode() == [13, 4, 4, 64, 0, 200, 200] and app.device()["Writes"] == 8
    backup = json.loads((app.sim / "Respaldos/activo.json").read_text("utf-8"))
    assert backup["mode"] == ORIGINAL and backup["profile"] == 1 and [i["patron"] for i in backup["imagenes"]] == [5]
    assert backup["imagenes"][0]["puesta"] == picture and not any(backup["imagenes"][0]["antes"])
    app.close()

    t = app.open()
    assert app.state() == "Tu foto 5" and app.device()["Writes"] == 8 and t.is_enabled("#restore")
    assert app.operate("#restore") == "Volvió la luz de antes"
    assert app.mode() == ORIGINAL and not any(app.picture()) and app.state() == ORIGINAL_NAME and t.is_hidden("#restore")
    assert app.files("Respaldos") == [] and len(app.files("Respaldos/Historial")) == 1
    app.close()


def efectos(app):
    """Los 18 efectos con sus ajustes, byte a byte, y las preferencias que se recuerdan."""
    t = app.open()
    app.tab("efectos")
    assert t.inner_text("#viewTitle") == "Onda circular" and t.is_disabled("#apply") and t.inner_text("#apply") == "Ya está puesto"
    speed = lambda n: t.evaluate("n=>{$('fxSpeed').value=n;$('fxSpeed').oninput()}", n)
    level = lambda n: t.evaluate("n=>{$('fxLevel').value=n;$('fxLevel').oninput()}", n)
    effect_rows = "#list button:not([data-id^=c])"      # Las combinaciones listas llevan una c.
    count = t.locator(effect_rows).count()
    assert count == 18 and app.device()["Writes"] == 0
    for n in range(count):
        t.locator(effect_rows).nth(n).click()
        effect = t.evaluate("(e=>({id:e.id,options:e.options?.length??1,color:e.color!==false,speed:e.speed!==false}))(effectOf(prefs.efecto.id))")
        option, slow, bright = effect["options"] - 1, n % 5, 1 + n % 4
        if effect["options"] > 1:
            t.select_option("#fxOption", str(option))
        assert t.is_visible("#fxOption") == (effect["options"] > 1)
        assert t.is_enabled("#fxSpeed") == effect["speed"] and t.is_enabled("#fxSingle") == effect["color"]
        if effect["speed"]:
            speed(4 - slow)
        level(bright)
        single = effect["color"] and n % 2
        t.click("#fxDots button:nth-child(5)" if single else "#fxRainbow")
        assert app.apply().endswith(", arcoíris") == (effect["color"] and not single)
        mode = app.mode()
        assert mode[0] == effect["id"] and mode[2:4] == [bright, option << 4 | (7 if single else 8)], (effect, mode)
        assert mode[4:] == (light("#00d5ff") if single else [250, 255, 250]) and (mode[1] == slow or not effect["speed"])
        assert t.is_disabled("#apply") and t.inner_text("#apply") == "Ya está puesto"
    assert app.device()["Writes"] == 18 and not any(app.picture())
    # Una combinación lista pone efecto, color, velocidad y dirección de una vez.
    t.click("#list [data-id=c0]"); assert t.inner_text("#viewTitle") == "Lluvia verde" and app.apply() == "Nieve"
    assert app.mode() == [17, 1, 4, 7] + light("#2bff3a") and t.locator("#list [aria-current=true]").count() == 1
    for n in range(11):
        t.click(f"#list [data-id=c{n}]"); assert t.get_attribute(f"#list [data-id=c{n}]", "aria-current") == "true", n
    t.click("#fxDots button:nth-child(1)"); assert t.get_attribute("#list [data-id='8']", "aria-current") == "true"
    # El blanco se envía como lo hace GearHub.
    t.click("#fxDots button:nth-child(9)"); app.apply()
    assert app.mode()[3:] == [7, 250, 255, 250], app.mode()
    time.sleep(.6)
    chosen = t.evaluate("JSON.stringify(prefs)")
    app.close()
    t = app.open()
    assert t.evaluate("JSON.stringify(prefs)") == chosen and t.evaluate("tab") == "efectos"
    assert app.operate("#restore") == "Volvió la luz de antes" and app.mode() == ORIGINAL
    # Preferencias estropeadas: se ignora lo que no vale.
    app.close()
    path = app.sim / "ajustes.json"
    saved = json.loads(path.read_text("utf-8"))
    saved["page"] = json.dumps({"tab": "nada", "efecto": {"id": 99, "velocidad": 9, "color": "rojo", "brillo": 2}, "musica": 3, "pantalla": {"viveza": .2, "estilo": "nada"}})
    path.write_text(json.dumps(saved), "utf-8")
    t = app.open()
    assert t.evaluate("[tab,prefs.efecto.id,prefs.efecto.velocidad,prefs.efecto.brillo,prefs.efecto.color,prefs.pantalla.viveza,prefs.pantalla.estilo]") == ["disenos", 4, 2, 2, "#ffcb47", .2, "destaca"]
    app.close()


def en_vivo(app):
    """Música y pantalla en el teclado: el modo correcto, cambios al momento y vuelta a la luz de antes."""
    t = app.open()
    app.tab("musica")
    assert app.apply() == "En vivo: música, barras"
    assert t.is_visible("#stop") and t.is_hidden("#apply") and t.is_hidden("#restore")
    time.sleep(1)
    t.click("#list [data-id=filas]")                   # Otro estilo y otro color: el modo se cambia una sola vez.
    t.click("#muDots button:nth-child(5)"); time.sleep(1.5)
    assert app.state() == "En vivo: música, filas"
    t.click("#stop"); app.settled()
    device = app.device()
    assert device["Live"] > 10 and device["IgnoredLive"] == 0 and device["Writes"] == 3, (device["Live"], device["IgnoredLive"], device["Writes"])
    assert app.mode() == ORIGINAL and app.state() == ORIGINAL_NAME and app.files("Respaldos") == [] and t.is_visible("#apply")

    # Con la música puesta, el teclado queda en su modo de música con el estilo y el color elegidos.
    app.apply(); time.sleep(.5); app.process.kill(); app.process.wait(10); time.sleep(1.5)
    app.device(); app.put_mode([22, 4, 4, 2 << 4 | 4, *light("#00d5ff")])
    t = app.open()
    assert "se quedó esperando" in app.state()
    t.click("#stop"); app.settled(); assert app.mode() == ORIGINAL

    # De música a pantalla se cambia de modo una vez. Un efecto la termina.
    writes = app.device()["Writes"]
    app.apply(); app.tab("pantalla")
    assert app.state() == "En vivo: música, filas" and t.is_visible("#apply") and t.is_visible("#stop")
    assert app.apply() == "En vivo: pantalla, color que destaca" and t.is_hidden("#apply"); time.sleep(.6)
    app.tab("efectos"); t.click("#list button[data-id='17']")
    assert app.state() == "En vivo: pantalla, color que destaca" and app.apply() == "Nieve, arcoíris"
    assert app.device()["Writes"] == writes + 4 and app.mode()[0] == 17 and app.files("Respaldos") == ["activo.json"]
    assert app.operate("#restore") == "Volvió la luz de antes" and app.mode() == ORIGINAL

    # Guardar una imagen también la termina, pero cancelar el aviso no.
    app.tab("pantalla"); app.apply(); app.tab("disenos")
    app.operate("#apply", confirm=False); t.click("#opCancel"); app.settled()
    assert app.state() == "En vivo: pantalla, color que destaca"
    assert app.save() == "Listo, ya está en tu teclado" and app.state() == "Tu foto 5" and t.is_hidden("#stop")

    # Al cerrar la ventana vuelve lo que había.
    app.tab("musica"); app.apply(); time.sleep(.5)
    app.close()
    assert app.mode() == [13, 4, 4, 64, 0, 200, 200] and app.files("Respaldos") == ["activo.json"]


def en_vivo_interrumpido(app):
    """Desconexión, efecto elegido con el teclado, apagado de Windows y cierre de golpe con la luz en vivo."""
    t = app.open()
    app.tab("pantalla")
    app.device(UnplugAtLive=30); app.apply()
    app.until("$('stateTitle').textContent==='En vivo, esperando al teclado'")
    app.device(Discovery=1)
    app.until("$('stateTitle').textContent==='En vivo: pantalla, color que destaca'", 8)
    t.click("#stop"); app.settled()
    assert app.mode() == ORIGINAL and app.device()["Writes"] == 2

    app.device(UnplugAtLive=app.device()["Live"] + 20)
    app.apply(); app.until("$('stateTitle').textContent==='En vivo, esperando al teclado'")
    app.device(Discovery=1); app.put_mode([18, 1, 4, 8, 250, 255, 250])
    app.until("$('msg').textContent.startsWith('Elegiste otro efecto')", 8); app.settled()
    assert app.state() == "Meteoros, arcoíris" and t.is_hidden("#stop") and app.mode()[0] == 18
    assert app.files("Respaldos") == [] and len(app.files("Respaldos/Historial")) == 1

    # Otro programa cancela el apagado de Windows: no pasa nada. Si sigue adelante, se devuelve la luz antes de cerrar.
    app.apply(); time.sleep(.5)
    shown = [h for h in windows_of(app.process.pid) if user32.IsWindowVisible(h)]
    assert shown
    for handle in shown:
        user32.SendMessageW(handle, 0x11, 0, 0); user32.SendMessageW(handle, 0x16, 0, 0)
    time.sleep(.5)
    assert all(user32.IsWindowVisible(h) for h in shown) and app.state() == "En vivo: pantalla, color que destaca"
    for handle in windows_of(app.process.pid):
        user32.SendMessageW(handle, 0x11, 0, 0); user32.SendMessageW(handle, 0x16, 1, 0)
    limit = time.time() + 5
    while app.mode()[0] != 18 or app.files("Respaldos"):
        assert time.time() < limit
        time.sleep(.1)
    if app.process.poll() is None:
        app.process.kill()
    app.process.wait(10); time.sleep(1.5)

    # Cierre de golpe: el registro en disco permite recuperar la luz al volver.
    t = app.open(); assert t.evaluate("tab") == "pantalla"; app.apply(); time.sleep(.5)
    app.process.kill(); app.process.wait(10); time.sleep(1.5)
    assert app.files("Respaldos") == ["en-vivo.json"]
    app.put_mode(LIVE)
    t = app.open()
    assert "se quedó esperando" in app.state() and t.inner_text("#stop") == "Recuperar la luz" and "Meteoros" in t.inner_text("#stateText")
    t.click("#stop"); app.settled()
    assert app.state() == "Meteoros, arcoíris" and app.mode()[0] == 18 and app.files("Respaldos") == []
    app.close()


def musica_y_pantalla(app):
    """Vista previa y luz en vivo con el sonido y la pantalla de este PC. No se guarda nada."""
    t = app.open()
    app.tab("musica")
    if not t.evaluate("playing"):
        t.click("#play")
    looks = set()
    for style in t.evaluate("[...musicSkies,...musicStyles].map(s=>s.id)"):
        t.click(f"#list [data-id={style}]")
        for _ in range(12):
            looks.add(t.evaluate("frame.join()")); time.sleep(.1)
    assert len(looks) > 20, len(looks)                 # Se mueve: con lo que suena o con el ritmo de ejemplo.
    t.click("#list [data-id=golpe]"); t.click("#muDots button:nth-child(4)"); time.sleep(.4)
    assert t.evaluate("prefs.musica.color") == "#47f694" and not t.evaluate("prefs.musica.arcoiris")
    app.until("(all=>all.length===2&&all.includes('#000000'))([...new Set(items.map((k,i)=>colorAt(frame,i)))])", 8)
    shown = t.evaluate("items.map((k,i)=>colorAt(frame,i)).find(c=>c!=='#000000')")
    assert all(abs(a - b) <= 6 for a, b in zip(light(shown), light("#47f694"))), shown
    assert app.apply() == "En vivo: música, golpe"
    t.click("#list [data-id=barras]"); time.sleep(.6)
    assert app.state() == "En vivo: música, barras"
    t.click("#list [data-id=colores]"); time.sleep(1.2)   # Usa el modo de un solo color.
    assert app.state() == "En vivo: música, color por golpe"
    # Una mezcla: solo sus colores. Desde una figura, que admite uno, pasa a un estilo que sí la enseña.
    t.click("#list [data-id=barras]"); t.click("#muMixes [title=Verdes]"); assert t.evaluate("prefs.musica.estilo") == "suave" and "un color" in t.inner_text("#msg")
    t.click("#list [data-id=s0]"); assert t.inner_text("#viewTitle") == "Aurora" and t.get_attribute("#muMixes [title=Aurora]", "aria-pressed") == "true"; time.sleep(.8)
    assert app.state() == "En vivo: música, aurora" and t.evaluate("frame[0]") < 140, t.evaluate("[...frame.slice(0,3)]")
    t.click("#muRainbow"); assert t.evaluate("prefs.musica.paleta") is None

    app.tab("pantalla")
    lit = "colorAt(frame,0)!=='#000000'"
    t.evaluate("frame.fill(0)"); app.until(lit, 8)
    assert t.inner_text("#note") == "", t.inner_text("#note")
    assert app.apply() == "En vivo: pantalla, color que destaca"
    t.evaluate("frame.fill(0)"); app.until(lit, 8)
    t.click("#list button:nth-child(2)")
    app.until("new Set(items.map((k,i)=>colorAt(frame,i))).size===1", 8)
    assert app.state() == "En vivo: pantalla, color promedio" and t.inner_text("#note") == ""
    t.click("#stop"); app.settled()
    device = app.device()
    assert device["Live"] > 10 and device["IgnoredLive"] == 0 and app.mode() == ORIGINAL, (device["Live"], device["IgnoredLive"], app.mode())
    t.evaluate("frame.fill(0)"); app.until(lit, 8)     # La vista previa vuelve a abrir la pantalla.
    app.tab("disenos"); time.sleep(.3)
    assert app.files("Respaldos") == [] and app.files("Perfiles") == []
    app.close()


def movimiento(app):
    """Cuarenta y tres movimientos con los colores elegidos: lo que se ve, lo que recibe el teclado y la vuelta a la luz de antes."""
    t = app.open()
    app.tab("movimiento"); app.until("motionLooks.size===43&&document.querySelectorAll('#list canvas').length===50")
    if not t.evaluate("playing"):
        t.click("#play")
    names = t.evaluate("motionStyles.map(s=>s.id)")
    assert t.evaluate("document.querySelectorAll('#list canvas.strip').length") == 19
    for name in names:                                 # Todos se mueven en la ventana y nada llega al teclado.
        t.click(f"#list [data-id={name}]"); looks = set()
        for _ in range(60):
            looks.add(t.evaluate("frame.join()")); time.sleep(.06)
            if len(looks) > 3: break
        assert len(looks) > 1, (name, len(looks))
        whole = t.evaluate("new Set(items.map((k,i)=>colorAt(frame,i))).size===1&&!motionNow().figure||motionNow().figure")
        assert whole, name
    assert app.device()["Writes"] == 0 and app.device()["Live"] == 0

    # Colores: mezclas hechas, añadir, quitar, cambiar uno, y un solo color en las figuras.
    seen = "[...document.querySelectorAll('#moColors input:not([hidden])')].map(i=>i.value)"
    t.click("#list [data-id=mezcla]"); t.click("#moMixes [title=Neón]")
    assert t.evaluate(seen) == ["#ff3df2", "#00e5ff", "#7a4dff"] and t.get_attribute("#moMixes [title=Neón]", "aria-pressed") == "true"
    t.click("#moMore"); assert len(t.evaluate(seen)) == 4 and t.is_disabled("#moMore")
    for _ in range(3): t.click("#moLess")
    assert t.evaluate(seen) == ["#ff3df2"] and t.is_disabled("#moLess")
    t.evaluate("i=>{const e=$('moColors').children[0];e.value='#00ff00';e.oninput();e.onchange()}")
    app.until("motionLooks.get('mezcla').colores[1]>200&&motionLooks.get('mezcla').colores[0]===0")
    t.click("#moRainbow"); assert t.evaluate("motionContent().colores") is None
    t.click("#list [data-id=ola]")
    assert t.is_hidden("#moMore") and t.is_hidden("#moDesign") 
    t.click("#moMixes [title=Mar]"); assert t.evaluate("prefs.movimiento.estilo") == "aurora" and "un color" in t.inner_text("#msg")
    t.click("#list [data-id=s0]"); assert t.inner_text("#viewTitle") == "Aurora" and t.evaluate("motionContent().colores.length") == 4
    for sky in t.evaluate("skies.map(s=>s.id)"):
        t.click(f"#list [data-id={sky}]"); assert t.get_attribute(f"#list [data-id={sky}]", "aria-current") == "true", sky
    t.click("#list [data-id=ola]")
    t.click("#moDots [title='#ffcb47']")
    app.until("(all=>all.length===2&&all.includes('#000000'))([...new Set(items.map((k,i)=>colorAt(frame,i)))])", 8)
    shown = t.evaluate("items.map((k,i)=>colorAt(frame,i)).find(c=>c!=='#000000')")
    assert all(abs(a - b) <= 6 for a, b in zip(light(shown), light("#ffcb47"))), shown

    # En vivo: una figura usa el modo de música; un color para todo, el de pantalla. Un cambio de modo cada vez.
    assert app.apply() == "En vivo: movimiento, ola"
    t.focus("#moSpeed"); t.keyboard.press("End"); time.sleep(.7)  # La velocidad no cambia el modo; el color y la figura, sí.
    t.click("#moDots [title='#ff182e']"); time.sleep(1.7)
    t.click("#list [data-id=cortina]"); time.sleep(1.7)
    t.click("#list [data-id=respirar]"); time.sleep(.5); assert app.state() == "En vivo: movimiento, respirar"
    app.until("frame.some(v=>v)&&new Set(items.map((k,i)=>colorAt(frame,i))).size===1", 8)
    app.tab("musica"); assert app.state() == "En vivo: movimiento, respirar" and t.is_visible("#apply")
    t.click("#stop"); app.settled(); device = app.device()
    assert app.mode() == ORIGINAL and device["IgnoredLive"] == 0 and device["Live"] > 50 and app.files("Respaldos") == [], device
    assert device["Writes"] == 5, device["Writes"]     # Empezar, el color, la cortina, respirar y la vuelta.

    # Las que siguen lo que se teclea: la tecla y las de encima se apagan y vuelven, y las de debajo no. En la ventana y puesta en el teclado.
    dark = "(g=>items.filter(k=>k.col===g.col).every(k=>(colorAt(frame,items.indexOf(k))==='#000000')===(k.row<=g.row)))(items.find(k=>k.code==='KeyG'))"
    app.tab("movimiento"); t.click("#list [data-id=hueco]"); t.click("#moRainbow")
    for _ in range(2):
        time.sleep(1); app.until(f"!({dark})", 5)
        t.evaluate("items.find(k=>k.code==='KeyG').b.click()"); app.until(dark, 3); app.until(f"!({dark})", 5)
        if t.is_visible("#apply"): assert app.apply() == "En vivo: movimiento, apagar al pulsar"
    # WASD siempre encendidas: aunque todo lo demás se apague. Se recuerda y no se ofrece donde el teclado no puede.
    wasd = "[...'WASD'].every(l=>colorAt(frame,items.findIndex(k=>k.code==='Key'+l))!=='#000000')"
    t.click("#list [data-id=huella]"); t.click("#moWasd"); time.sleep(.6)
    for _ in range(20): assert t.evaluate(wasd); time.sleep(.05)
    t.click("#moWasd"); app.until(f"!({wasd})", 5)
    t.click("#list [data-id=cortina]"); assert t.is_hidden("#moWasd"); t.click("#list [data-id=colores]"); assert t.is_hidden("#moWasd"); time.sleep(1)
    before = t.evaluate("colorAt(frame,0)"); t.evaluate("items.find(k=>k.code==='KeyG').b.click()"); app.until(f"colorAt(frame,0)!=='{before}'", 3)
    t.click("#stop"); app.settled(); assert app.mode() == ORIGINAL

    # Desde un diseño: con fondo de colores, los lleva a Movimiento; con arcoíris, al efecto del teclado.
    app.tab("disenos"); t.click("#designs [data-id=':neon']"); app.until("selected===':neon'")
    if t.is_visible("#similar"):
        t.click("#similar"); assert t.evaluate("tab") == ("efectos" if t.evaluate("['rainbow','rings','spiral'].includes(design.effect)") else "movimiento")
        app.tab("disenos")
    for name in t.evaluate("Object.keys(moves)"):       # Cada diseño listo lleva a un movimiento que existe, con sus colores.
        t.click(f"#designs [data-id='{name}']"); t.click("#similar")
        assert t.evaluate("n=>tab==='movimiento'&&prefs.movimiento.estilo===moves[n][0]&&motionNow()&&prefs.movimiento.colores.join()===moves[n][1].join()&&(!moves[n][2]||!$('moWasdRow').hidden)", name), name
        app.tab("disenos")
    t.click("#designs [data-id=':fijo']"); app.until("selected===':fijo'"); app.tab("movimiento"); t.click("#list [data-id=mezcla]")
    t.click("#moDesign"); own = t.evaluate(seen)
    assert "#ff182e" in own and 1 < len(own) <= 4 and not t.evaluate("prefs.movimiento.arcoiris"), own
    time.sleep(.8)
    app.close()
    t = app.open(); app.tab("movimiento"); assert t.evaluate("prefs.movimiento.estilo") == "mezcla" and t.evaluate(seen) == own
    app.close()
    assert app.files("Perfiles") == []


def probar(app):
    """La prueba de teclas: lo que responde, el cambio de lado, la velocidad y escribir. Nada llega al teclado ni se guarda."""
    t = app.open()
    app.tab("probar"); stats = lambda: t.evaluate("[...$('trStats').children].map(d=>d.children[0].textContent)")
    assert t.is_hidden("#apply") and t.is_hidden("#restore") and stats()[0] == "0 de 79"
    for code in t.evaluate("items.map(k=>k.code).filter(c=>c!=='Fn')"):
        t.evaluate("c=>{dispatchEvent(new KeyboardEvent('keydown',{code:c,cancelable:true}));dispatchEvent(new KeyboardEvent('keyup',{code:c,cancelable:true}))}", code)
    app.until("$('trStats').children[0].firstChild.textContent==='79 de 79'", 3); assert t.inner_text("#note") == "Todas responden."
    t.click("#trReset"); assert stats()[0] == "0 de 79"
    # Las que están pulsadas, las que ya respondieron y cuántas van a la vez.
    look = lambda code: t.evaluate("c=>{const k=items.find(k=>k.code===c);return [k.display,k.b.classList.contains('down')]}", code)
    t.keyboard.down("KeyW"); t.keyboard.down("Space"); app.until("tr.most===2&&$('trStats').children[1].firstChild.textContent==='2'", 3)
    assert look("KeyW") == look("Space") == ["#ffcb47", True] and t.locator("#trRecent kbd.now").all_inner_texts() == ["Espacio", "W"]
    t.keyboard.up("KeyW"); t.keyboard.up("Space"); app.until("!items.some(k=>k.b.classList.contains('down'))", 3)
    assert look("KeyW") == ["#1fae5c", False] and look("KeyQ") == ["#000000", False] and stats()[0] == "2 de 79" and t.evaluate("$('trBar').value") == 2
    assert t.evaluate("tab") == "probar"
    # A y D: 60 ms las dos a la vez, y después un hueco sin ninguna.
    t.click("#list [data-id=lado]")
    t.keyboard.down("KeyA"); t.keyboard.down("KeyD"); time.sleep(.06); t.keyboard.up("KeyA")
    app.until("tr.sides.length===1&&tr.sides[0]>30", 3); assert "a la vez" in t.inner_text("#trStats")
    t.keyboard.up("KeyD"); time.sleep(.03); t.keyboard.down("KeyA"); app.until("tr.sides.length===2&&tr.sides[1]<0", 3); t.keyboard.up("KeyA")
    t.click("#list [data-id=veloz]")
    for _ in range(6): t.keyboard.press("KeyJ")
    app.until("$('trStats').children[1].firstChild.textContent==='6'", 3); assert t.inner_text("#trMarks dd") == "6 por segundo" and t.inner_text("#trMarks .here") == "Perfil 1"
    t.click("#list [data-id=escribir]"); line = t.evaluate("phrases[0]")
    t.keyboard.type("x" + line); app.until("tr.phrase===1&&tr.wrong===1", 3); assert stats()[1] == "1" and t.inner_text("#trLine") == t.evaluate("phrases[1]") and "sin error" in t.inner_text("#trMarks dd")
    # Al salir deja de escuchar.
    app.tab("teclas"); app.settled(); t.keyboard.press("KeyQ"); assert t.evaluate("tr.down.size===0&&!tr.seen.has('KeyQ')")
    # Una tecla con otra función no se espera.
    t.click(".key[data-code=CapsLock]"); t.click("#list [data-id=nada]"); t.click("#apply"); t.click("#question .primary"); app.settled()
    app.tab("probar"); t.click("#list [data-id=todas]"); assert stats()[0] == "0 de 78" and t.is_visible("#trChanged") and look("CapsLock")[0] == "#5d3f8f"
    assert "print" not in (app.sim / "ajustes.json").read_text("utf-8")
    app.close()


def perfiles_listos(app):
    """Preparar un perfil para jugar o programar, y llevar un ejemplo de macro hasta una tecla, paso a paso."""
    t = app.open(); app.tab("perfiles"); app.until("keys!==null"); app.settled()
    step = lambda: t.inner_text("#steps [aria-current]")
    t.click("#list [data-id='2']"); t.click("#peReady [data-id=programar]"); app.until("tab==='pulsacion'&&drafts.pulsacion.size>0"); app.settled()
    assert t.evaluate("[kb.perfil,prefs.perfiles[1]]") == [2, "Programar"] and step() == "Guarda" and app.device()["KeySaves"] == 0
    assert t.get_attribute(".key[data-code=KeyW]", "data-note") == "1,80" and t.get_attribute(".key[data-code=CapsLock]", "data-note") == "2,50"
    t.click("#apply"); assert t.inner_text("#qTitle") == "¿Guardar estas 80 teclas en el perfil 2, Programar?"; t.click("#question .primary"); app.settled()
    assert t.evaluate("pending()") == 0 and app.device()["KeySaves"] == 1

    app.tab("macros"); app.until("macros!==null"); app.settled(); t.click("#list [data-id=e0]")
    assert t.evaluate("macroNow().pasos.map(p=>p[0]).join()") == "10,10,10,10,40,40" and step() == "Guarda" and t.is_disabled("#maUse")
    t.click("#apply"); t.click("#question .primary"); app.settled(); assert step() == "Ponla en una tecla"
    t.click("#maUse"); assert t.evaluate("tab") == "teclas" and "En qué tecla" in t.inner_text("#listTitle")
    t.click(".key[data-code=F9]"); assert t.evaluate("pending()") == 1 and step() == "Guarda" and "gg" in t.inner_text("#msg") and t.locator("#taShow kbd").all_inner_texts() == ["F9", "Escribir gg y enviar"]
    t.click("#apply"); t.click("#question .primary"); app.settled()
    app.tab("macros"); app.settled(); assert t.inner_text("#maWhere") == "La usas con: F9."
    # Escribir otra tecla: escucha la siguiente.
    app.tab("teclas"); t.click(".key[data-code=CapsLock]"); t.click("#list [data-id=otra]"); t.keyboard.press("KeyZ")
    assert t.inner_text("#taShow kbd:last-child") == "Z" and t.evaluate("pending()") == 1; t.click("#keysDiscard")
    # Una idea: queda preparada en su tecla, sin guardar. Sin tecla elegida se ven las ideas y no los controles.
    app.tab("macros"); app.tab("teclas"); assert t.is_visible("#taEmpty") and t.is_hidden("#taKey") and step() == "Toca una tecla"
    writes = app.device()["Writes"]; t.click("#taIdeas button:has-text('Silenciar')")
    assert t.is_hidden("#taEmpty") and "Hace: Silenciar" in t.inner_text("#taNow") and t.evaluate("pending()") == 1 and app.device()["Writes"] == writes
    t.click("#keysDiscard")
    # Lo que tiene el perfil, leído del teclado.
    app.tab("perfiles"); app.settled(); assert t.locator("#peFacts dd").all_inner_texts() == ["Programar", "Apagado", "A + D", "F9"], t.locator("#peFacts dd").all_inner_texts()
    t.click("#list [data-id='1']"); assert t.locator("#peFacts dd").count() == 0 and "Usar este perfil" in t.inner_text("#peFactsNote")
    app.close()


def pulsacion(app):
    """Activación y Rapid Trigger: elegir, preparar sin escribir, guardar solo lo elegido y volver a como estaba."""
    t = app.open()
    app.tab("pulsacion"); app.settled()
    original = app.device()["SavedKeys"]
    values = lambda column, width=2: (lambda d: [int.from_bytes(d[i:i + width], "little") for i in range(0, len(d), width)])(base64.b64decode(app.device()["SavedKeys"][str(column)]))
    slide = lambda name, n: t.evaluate("([id,n])=>{$(id).value=n;$(id).oninput()}", [name, n])
    assert app.state() == "Teclas guardadas en el perfil 1" and t.is_disabled("#apply") and t.is_disabled("#kpPress")
    assert t.get_attribute(".key[data-code=KeyW]", "data-note") == "0,45" and t.get_attribute(".key[data-code=KeyF]", "data-note") == "0,59"
    t.click("#list [data-id='1']")
    assert t.inner_text("#kpPressText") == "0,45 mm" and t.is_checked("#kpRapid") and t.inner_text("#kpDownText") == "0,15 mm"
    t.click(".key[data-code=KeyF]")                    # Una más, con otros valores.
    assert t.inner_text("#kpPressText") == "Varios" and t.inner_text("#note").startswith("5 teclas elegidas")
    slide("kpPress", 60)
    assert t.inner_text("#apply") == "Guardar 5 teclas" and app.device()["Writes"] == 0
    t.click("#keysDiscard"); assert t.is_disabled("#apply") and t.evaluate("pending()") == 0

    t.click("#keysNone"); t.click(".key[data-code=KeyF]"); t.click(".key[data-code=KeyG]")
    t.check("#kpRapid"); slide("kpDown", 20); slide("kpPress", 70)
    t.click("#kpFine"); t.check("#kpApart"); t.keyboard.press("Escape"); assert t.is_hidden("#fine")
    slide("kpRelease", 90); slide("kpBottom", 40)
    slide("kpTop", 100); assert "No contar al inicio" in t.inner_text("#note") and t.is_disabled("#apply")
    slide("kpTop", 4); assert t.is_enabled("#apply")
    t.click("#apply")
    assert "F, G: 0,35 mm, se suelta a 0,45, Rapid Trigger 0,10." in t.inner_text("#qText"), t.inner_text("#qText")
    t.click("#qButtons button:nth-child(1)"); assert app.device()["Writes"] == 0
    t.click("#apply"); t.click("#question .primary"); app.settled()
    assert app.state() == "Teclas guardadas en el perfil 1" and "comprobado" in t.inner_text("#msg"), app.state()
    slots = t.evaluate("['KeyF','KeyG'].map(c=>items.find(k=>k.code===c).slot)")
    for column, width, want in ((0, 2, 70), (1, 2, 90), (2, 2, 20), (3, 2, 20), (6, 2, 40), (251, 1, 4), (7, 1, 128)):
        now, before = values(column, width), base64.b64decode(original[str(column)])
        assert all(now[s] == want for s in slots), (column, [now[s] for s in slots])
        assert all(v == int.from_bytes(before[i * width:(i + 1) * width], "little") for i, v in enumerate(now) if i not in slots)
    assert app.device()["KeySaves"] == 1 and app.mode() == ORIGINAL and app.files("Respaldos") == ["teclas-perfil-1.json"]

    # Cerrar con cambios pregunta. Otro día se puede volver.
    t.click("#list [data-id='0']"); t.click("#kpQuick button:nth-child(2)")
    assert t.inner_text("#apply") == "Guardar 80 teclas"
    app.close(expect_exit=False); t.wait_for_selector("#question[open]")
    assert "sin guardar" in t.inner_text("#qTitle") and "Pulsación" in t.inner_text("#qText"); t.click("#question .primary")
    assert app.process.wait(15) == 0 and app.device()["KeySaves"] == 1
    t = app.open(); app.until("keys!==null"); app.settled()
    assert t.is_visible("#restoreKeys"); t.click("#restoreKeys"); t.click("#question .primary"); app.settled()
    assert app.device()["SavedKeys"] == original and t.is_hidden("#restoreKeys") and app.files("Respaldos") == []

    # GearHub cambió algo entretanto: no se escribe. Desconectado a mitad: se avisa y se conserva la copia.
    keys = app.device()["Keys"]; changed = bytearray(base64.b64decode(keys["0"])); changed[40] = 77
    app.device(Keys={**keys, "0": base64.b64encode(changed).decode()})
    writes = app.device()["Writes"]
    t.click("#list [data-id='1']"); t.click("#kpQuick button:nth-child(1)"); t.click("#apply"); t.click("#question .primary"); app.settled()
    assert "cambiaron" in t.inner_text("#stateText") and app.device()["Writes"] == writes and t.evaluate("pending()") == 4
    app.device(UnplugAtWrite=writes + 3)
    t.click("#apply"); t.click("#question .primary"); app.until("$('stateTitle').textContent==='No se pudo completar'"); app.settled()
    assert "copia de antes" in t.inner_text("#stateText") and t.is_disabled("#apply") and app.files("Respaldos") == ["teclas-perfil-1.json"]
    app.device(Discovery=1); app.check(); app.until("keys!==null"); app.settled()
    assert t.is_visible("#restoreKeys")
    app.process.kill(); app.process.wait(10)


def ajustes_y_snapkey(app):
    """Un ajuste listo cambia todo el teclado sin tocar SnapKey. Las parejas se ponen, se quitan y vuelven a como estaban."""
    t = app.open()
    app.tab("pulsacion"); app.settled()
    original = app.device()["SavedKeys"]
    slot = lambda code: t.evaluate("c=>items.find(k=>k.code===c).slot", code)
    column = lambda n: base64.b64decode(app.device()["SavedKeys"][str(n)])
    press = lambda code: int.from_bytes(column(0)[slot(code) * 2:][:2], "little")
    pressed = lambda: t.evaluate("[...$('snapPairs').children].filter(b=>b.getAttribute('aria-pressed')==='true').map(b=>b.textContent)")
    save = lambda: (t.click("#apply"), t.click("#question .primary"), app.settled())
    assert pressed() == ["A + D"] and "Counter-Strike 2" in t.inner_text("#snapNote") and t.is_disabled("#snapJoin")

    # Los tres ajustes: solo borrador, señalado en la lista, y con valores que el teclado admite.
    for name, first, rest in (("competitivo", "0,3", "0,6"), ("equilibrado", "0,5", "1"), ("programar", "1,8", "1,8"), ("escribir", "1,5", "1,5")):
        t.click(f"#list [data-id={name}]")
        assert t.get_attribute(f"#list [data-id={name}]", "aria-current") == "true" and t.is_enabled("#apply"), name
        assert t.get_attribute(".key[data-code=KeyW]", "data-note").startswith(first) and t.get_attribute(".key[data-code=KeyP]", "data-note").startswith(rest)
        assert t.evaluate("[...drafts.pulsacion.values()].every(v=>!trouble(v))") and pressed() == ["A + D"]
    assert app.device()["Writes"] == 0
    t.click("#list [data-id=competitivo]"); save()
    assert (press("KeyW"), press("Space"), press("KeyP")) == (60, 90, 120), app.state()
    assert [column(7)[slot(c)] for c in ("KeyA", "KeyD", "KeyW", "Space", "KeyP")] == [135, 135, 128, 128, 0]
    assert app.device()["KeySaves"] == 1 and t.is_disabled("#apply")
    t.click("#list [data-id=competitivo]"); assert "ya está así" in t.inner_text("#msg") and t.evaluate("pending()") == 0

    # Otra pareja con dos teclas elegidas. Una tecla solo puede tener una pareja.
    t.click(".key[data-code=KeyQ]"); assert t.is_disabled("#snapJoin")
    t.click(".key[data-code=KeyE]"); t.click("#snapJoin"); assert pressed() == ["A + D", "Q + E"] and t.evaluate("pending()") == 2
    t.click("#snapPairs button:has-text('W + S')"); t.click("#keysNone")
    t.click(".key[data-code=KeyA]"); t.click(".key[data-code=KeyF]"); t.click("#snapJoin")
    assert pressed() == ["W + S", "A + F", "Q + E"] or pressed() == ["W + S", "Q + E", "A + F"], pressed()
    t.click("#apply"); text = t.inner_text("#qText"); assert "SnapKey con F" in text and "sin SnapKey" in text, text
    t.click("#question .primary"); app.settled()
    want = {"KeyA": "KeyF", "KeyF": "KeyA", "KeyW": "KeyS", "KeyS": "KeyW", "KeyQ": "KeyE", "KeyE": "KeyQ"}
    assert all(column(9)[slot(a)] == slot(b) and column(7)[slot(a)] & 7 == 7 for a, b in want.items())
    assert column(9)[slot("KeyD")] == 255 and column(7)[slot("KeyD")] == 128
    # Quitarlas todas, y Fn nunca.
    for _ in range(3): t.click("#snapPairs button[aria-pressed=true]")
    assert pressed() == [] and "Elige dos teclas" in t.inner_text("#snapNote")
    t.click("#keysNone"); t.click(".key[data-code=Fn]"); t.click(".key[data-code=KeyM]"); t.click("#snapJoin")
    assert "Fn no puede" in t.inner_text("#msg") and pressed() == []
    save(); assert not any(column(7)[slot(c)] & 7 for c in want), app.state()
    # Una tecla con SnapKey, o a punto de tenerlo, no puede tener otra función.
    t.click("#snapPairs button:has-text('A + D')")
    app.tab("teclas"); t.click(".key[data-code=KeyA]"); assert t.is_disabled("#taRole") and "SnapKey" in t.inner_text("#taRoleNote")
    t.click("#list [data-id=mantener]"); assert "SnapKey" in t.inner_text("#msg") and t.evaluate("pending()") == 0
    app.tab("pulsacion"); t.click("#keysDiscard")
    t.click("#restoreKeys"); t.click("#question .primary"); app.settled()
    assert app.device()["SavedKeys"] == original and pressed() == ["A + D"] and app.files("Respaldos") == [] and app.mode() == ORIGINAL
    app.close()


def doble_funcion(app):
    """Tocar y mantener, dejar pulsada y repetir: se eligen, se guardan juntas y se recuperan."""
    t = app.open()
    app.tab("teclas"); app.settled()
    before = app.device(); original = (before["SavedActions"], before["SavedKeys"])
    slot = lambda code: t.evaluate("c=>items.find(k=>k.code===c).slot", code)
    action = lambda code, layer=0: list(base64.b64decode(app.device()["SavedActions"][0])[layer * 512 + slot(code) * 4:][:4])
    cell = lambda n, code: base64.b64decode(app.device()["SavedKeys"][str(n)])[slot(code)]
    pick = lambda code: t.click(f".key[data-code={code}]")
    now = lambda: t.inner_text("#taNow")
    assert t.is_disabled("#taRole") and t.is_hidden("#taHalves")

    pick("CapsLock"); t.select_option("#taRole", "3")
    assert now() == "Al tocarla: Bloq Mayús. Al mantenerla: Ctrl." and t.get_attribute("#taHeld", "aria-checked") == "true" and "al mantenerla" in t.inner_text("#msg")
    t.click("#list button:has-text('Copiar')"); assert now() == "Al tocarla: Bloq Mayús. Al mantenerla: Copiar."
    t.click("#taTap"); t.select_option("#taKey", "41"); assert now() == "Al tocarla: Esc. Al mantenerla: Copiar."
    t.evaluate("$('taHold').value=250;$('taHold').oninput()"); assert t.inner_text("#taHoldText") == "250 ms"
    # Las dos no pueden ser nada. Al volver a normal queda lo de tocarla.
    t.click("#list [data-id=nada]"); t.click("#taHeld"); t.click("#list [data-id=nada]")
    assert "Una de las dos" in t.inner_text("#msg") and now() == "Al tocarla: Nada. Al mantenerla: Copiar."
    t.click("#taTap"); t.select_option("#taKey", "41"); t.select_option("#taRole", "0"); assert now() == "Hace: Esc."
    t.click("#list [data-id=escctrl]"); assert now() == "Al tocarla: Esc. Al mantenerla: Ctrl." and t.get_attribute("#list [data-id=escctrl]", "aria-current") == "true"
    pick("MetaLeft"); t.click("#list [data-id=mantener]"); assert now() == "Al tocarla: Nada. Al mantenerla: Win."
    pick("KeyV"); t.select_option("#taRole", "4"); assert "se queda pulsada" in now()
    t.click("#list button:has-text('Subir volumen')"); assert "no puede quedarse" in t.inner_text("#msg") and t.input_value("#taRole") == "0"
    t.click("#taReset"); t.select_option("#taRole", "4")
    pick("KeyB"); t.select_option("#taRole", "5")
    assert t.get_attribute(".key[data-code=MetaLeft]", "data-note") == "Nada / Win" and app.device()["Writes"] == 0
    t.click("#apply"); text = t.inner_text("#qText")
    assert "Caps: al tocarla, Esc; al mantenerla, Ctrl." in text and "V: V, y se queda pulsada." in text, text
    t.click("#question .primary"); app.settled()
    assert (action("CapsLock"), action("CapsLock", 1), cell(7, "CapsLock"), cell(5, "CapsLock")) == ([0, 0, 224, 0], [0, 0, 41, 0], 3, 20), app.state()
    assert (action("MetaLeft"), action("MetaLeft", 1), cell(7, "MetaLeft"), cell(7, "KeyV"), cell(7, "KeyB")) == ([0, 0, 227, 0], [0] * 4, 3, 4, 5)
    device = app.device(); assert (device["ActionSaves"], device["KeySaves"]) == (1, 1) and app.mode() == ORIGINAL

    # Con otra función no se puede unir con SnapKey, y su pulsación se cambia sin perderla.
    app.tab("pulsacion"); pick("KeyV"); pick("KeyB"); t.click("#snapJoin"); assert "otra función" in t.inner_text("#msg") and t.evaluate("pending()") == 0
    t.click("#kpQuick button:nth-child(1)"); t.click("#apply"); t.click("#question .primary"); app.settled()
    assert (cell(7, "KeyV"), cell(7, "KeyB"), base64.b64decode(app.device()["SavedKeys"]["0"])[slot("KeyV") * 2]) == (4, 5, 60), app.state()
    t.click("#restoreKeys"); t.click("#question .primary"); app.settled(); assert cell(7, "KeyV") == 4
    app.close(); t = app.open(); app.tab("teclas"); app.until("keys!==null"); app.settled()
    pick("CapsLock"); assert now() == "Al tocarla: Esc. Al mantenerla: Ctrl."
    # Se desconecta entre las dos partes: se avisa, la copia sigue y todo vuelve.
    pick("KeyN"); t.click("#list [data-id=escctrl]"); app.device(UnplugAtWrite=app.device()["Writes"] + 3)
    t.click("#apply"); t.click("#question .primary"); app.until("$('stateTitle').textContent==='No se pudo completar'"); app.settled()
    assert "copia de antes" in t.inner_text("#stateText")
    app.device(Discovery=1); app.check(); app.until("keys!==null"); app.settled()
    t.click("#restoreKeys"); t.click("#question .primary"); app.settled()
    after = app.device(); assert (after["SavedActions"], after["SavedKeys"]) == original and app.files("Respaldos") == [], app.state()
    app.close()


def teclas(app):
    """Qué hace cada tecla: otra tecla, combinación, sonido, nada, y vuelta a lo de siempre."""
    t = app.open()
    app.tab("teclas"); app.settled()
    original = app.device()["SavedActions"]
    pick = lambda code: t.click(f".key[data-code={code}]")
    saved = lambda code: list(base64.b64decode(app.device()["SavedActions"][0])[t.evaluate("c=>items.find(k=>k.code===c).slot", code) * 4:][:4])
    assert t.evaluate("items.every(k=>k.b.dataset.note==='')") and t.is_disabled("#taKey")
    # El nombre de fábrica de cada tecla es el del dibujo.
    named = t.evaluate("items.filter(k=>k.label.length===1).filter(k=>actionName(keys.fabrica[k.slot])!==k.label).map(k=>k.label)")
    assert named == [], named
    t.click("#list button[data-id='nada']"); assert "Primero" in t.inner_text("#msg")
    pick("CapsLock"); assert t.inner_text("#taNow") == "Hace: Bloq Mayús, lo de siempre."
    t.select_option("#taKey", "41"); assert t.inner_text("#taNow") == "Hace: Esc."
    pick("KeyK"); t.click("#list button:has-text('Recortar la pantalla')")
    pick("F9"); t.click("#list button:has-text('Subir volumen')")
    pick("MetaLeft"); t.click("#list button[data-id='nada']")
    pick("KeyJ"); t.click("#taCatch"); t.keyboard.press("Control+Shift+KeyM")
    assert t.inner_text("#taNow") == "Hace: Ctrl + Shift + M." and t.is_checked("#taCtrl") and t.is_disabled("#taAlt")
    t.uncheck("#taShift"); assert t.inner_text("#taNow") == "Hace: Ctrl + M."
    pick("KeyL"); t.click("#taCatch"); t.keyboard.press("Shift"); assert t.inner_text("#taNow") == "Hace: Shift."
    t.click("#taReset"); assert t.inner_text("#taNow") == "Hace: L, lo de siempre."
    pick("KeyZ"); t.keyboard.press("KeyB"); assert t.inner_text("#taNow") == "Hace: Z, lo de siempre."   # Sin el botón no se escucha nada.
    pick("Fn"); assert t.is_disabled("#taKey") and "Fn no se cambia" in t.inner_text("#taNow")
    t.click("#list button[data-id='nada']"); assert t.evaluate("pending()") == 5 and app.device()["Writes"] == 0
    t.click("#apply"); assert "Caps: Esc." in t.inner_text("#qText"); t.click("#question .primary"); app.settled()
    assert [saved(c) for c in ("CapsLock", "KeyK", "F9", "MetaLeft", "KeyJ", "Fn")] == [
        [0, 0, 41, 0], [0, 227, 225, 22], [3, 0, 0xE9, 0], [0, 0, 0, 0], [0, 224, 16, 0], [10, 1, 0, 0]]
    device = app.device()
    assert device["Writes"] == 5 and device["ActionSaves"] == 1 and device["SavedActions"][1:] == original[1:] and app.mode() == ORIGINAL
    assert app.files("Respaldos") == ["acciones-perfil-1.json"]
    app.close(); t = app.open(); app.until("keys!==null"); app.settled()
    assert t.get_attribute(".key[data-code=CapsLock]", "data-note") == "Esc" and t.evaluate("tab") == "teclas"
    t.click("#restoreKeys"); t.click("#question .primary"); app.settled()
    assert app.device()["SavedActions"] == original and app.files("Respaldos") == [] and t.is_hidden("#restoreKeys")
    app.close()


def fn_y_laptop(app):
    """Con Fn y sola a la vez, suspender y apagar sin que pase por un roce, bloquear, y volver atrás cada vista por su lado."""
    t = app.open()
    app.tab("teclas"); app.settled()
    before = app.device(); alone, together = (before["SavedActions"], before["SavedKeys"]), before["Fn"]
    slot = lambda code: t.evaluate("c=>items.find(k=>k.code===c).slot", code)
    action = lambda code, layer=0: list(base64.b64decode(app.device()["SavedActions"][0])[layer * 512 + slot(code) * 4:][:4])
    cell = lambda n, code: base64.b64decode(app.device()["SavedKeys"][str(n)])[slot(code)]
    fn = lambda code: list(base64.b64decode(app.device()["Fn"][0])[slot(code) * 4:][:4])
    pick = lambda code: t.click(f".key[data-code={code}]")
    choose = lambda name: t.click(f"#list button:has-text('{name}')")
    note = lambda code: t.get_attribute(f".key[data-code={code}]", "data-note")
    now = lambda: t.inner_text("#taNow")
    seen = lambda: [t.get_attribute("#" + b, "aria-checked") for b in ("taAlone", "taWithFn")]
    hold = lambda ms: t.evaluate("n=>{$('taHold').value=n;$('taHold').oninput()}", ms)
    save = lambda: (t.click("#apply"), t.click("#question .primary"), app.settled())
    off, sleep, lock = [2, 129, 0, 0], [2, 130, 0, 0], [0, 227, 15, 0]

    # Lo que trae Fn de fábrica se ve con su nombre, y nada cuenta como cambiado.
    assert seen() == ["true", "false"] and note("F12") == ""
    t.click("#taWithFn"); assert seen() == ["false", "true"] and t.inner_text("#viewTitle") == "Teclas con Fn"
    named = {c: note(c) for c in ("Escape", "F1", "F3", "F8", "F10", "F12", "MetaLeft", "Backspace", "Backslash", "ArrowUp", "KeyO", "KeyP", "KeyA", "Space")}
    assert named == {"Escape": "Reset", "F1": "Brillo −", "F3": "Calc.", "F8": "Play", "F10": "Mudo", "F12": "Vol +", "MetaLeft": "Bloq Win", "Backspace": "Ahorro", "Backslash": "Efecto",
                     "ArrowUp": "Luz +", "KeyO": "Fin", "KeyP": "Insert", "KeyA": "", "Space": ""}, named
    assert t.evaluate("items.every(k=>isFactory(k.slot)&&!k.b.classList.contains('draft'))") and t.is_disabled("#apply") and t.is_hidden("#restoreKeys")
    pick("F12"); assert now() == "Hace: Subir volumen, lo de siempre." and t.inner_text("#taName") == "Fn + F12" and t.is_hidden("#taRole") and t.is_hidden("#taHalves")
    pick("Escape"); assert "Borra los ajustes" in t.inner_text("#taRoleNote")
    pick("Fn"); assert "Fn no se cambia" in now() and t.is_disabled("#taKey")
    t.click("#list [data-id=nada]"); assert "Fn no se cambia" in t.inner_text("#msg") and t.evaluate("pending()") == 0

    # Con Fn no hace falta mantener. Con la tecla sola, sí: 1 segundo, nunca menos de medio, y no en Tocar.
    pick("Escape"); t.click("#list [data-id=nada]")
    pick("F5"); choose("Apagar la laptop"); assert now() == "Hace: Apagar la laptop." and note("F5") == "Apagar"
    pick("KeyL"); choose("Bloquear la sesión"); pick("KeyM"); t.select_option("#taKey", "7"); t.check("#taWin")
    assert now() == "Hace: Win + D." or now() == "Hace: Ver el escritorio.", now()
    t.click("#taAlone"); assert note("F5") == "" and note("KeyL") == "" and t.evaluate("pending()") == 4 and t.evaluate("drafts.teclas.size") == 0
    pick("F4"); choose("Suspender la laptop")
    assert now() == "Al tocarla: F4. Al mantenerla: Suspender la laptop." and "1 segundo" in t.inner_text("#msg") and t.inner_text("#taHoldText") == "1000 ms"
    hold(100); assert t.inner_text("#taHoldText") == "500 ms" and t.input_value("#taHold") == "500"
    hold(700); assert t.inner_text("#taHoldText") == "700 ms"
    t.click("#taTap"); choose("Apagar la laptop"); assert "solo puede ir en Mantener" in t.inner_text("#msg") and now().startswith("Al tocarla: F4.")
    t.select_option("#taKey", "41"); assert now() == "Al tocarla: Esc. Al mantenerla: Suspender la laptop."
    pick("F6"); t.select_option("#taRole", "3"); assert t.inner_text("#taHoldText") == "200 ms"      # En dos funciones que ya había, sube a medio segundo.
    choose("Apagar la laptop"); assert now() == "Al tocarla: F6. Al mantenerla: Apagar la laptop." and t.inner_text("#taHoldText") == "500 ms"
    t.select_option("#taRole", "0"); assert now() == "Hace: F6, lo de siempre."
    pick("KeyA"); choose("Suspender la laptop"); assert "SnapKey" in t.inner_text("#msg") and now() == "Hace: A, lo de siempre."
    pick("CapsLock"); choose("Bloquear la sesión"); assert now() == "Hace: Bloquear la sesión."

    # Las dos vistas se guardan juntas y cada una en su sitio.
    assert t.evaluate("pending()") == 6 and t.inner_text("#apply") == "Guardar 6 teclas"
    t.click("#apply"); text = t.inner_text("#qText"); assert t.inner_text("#qTitle") == "¿Guardar estas 6 teclas en el perfil 1?"
    assert all(part in text for part in ("F4: al tocarla, Esc; al mantenerla, Suspender la laptop.", "Caps, Fn + L: Bloquear la sesión.", "Fn + Esc: Nada.", "Fn + F5: Apagar la laptop.")), text
    t.click("#qButtons button:nth-child(1)"); assert app.device()["Writes"] == 0 and app.files("Respaldos") == []
    save(); assert "comprobado" in t.inner_text("#msg") and t.evaluate("pending()") == 0, app.state()
    assert (fn("F5"), fn("KeyL"), fn("KeyM"), fn("Escape")) == (off, lock, [0, 227, 7, 0], [0] * 4)
    assert (action("F4"), action("F4", 1), cell(7, "F4"), cell(5, "F4"), action("CapsLock")) == (sleep, [0, 0, 41, 0], 3, 70, lock)
    device = app.device(); moved = {slot(c) for c in ("F5", "KeyL", "KeyM", "Escape")}
    was, is_ = base64.b64decode(together[0]), base64.b64decode(device["Fn"][0])
    assert {n for n in range(128) if was[n * 4:][:4] != is_[n * 4:][:4]} == moved and device["Fn"][1] == together[1] and device["SavedActions"][1:] == alone[0][1:] and app.mode() == ORIGINAL
    assert app.files("Respaldos") == ["acciones-perfil-1.json", "fn-1.json"]
    app.close(); t = app.open(); app.until("keys!==null"); app.settled()
    assert seen() == ["true", "false"] and note("F4") == "Esc / Suspender" and note("F5") == ""
    t.click("#taWithFn"); assert note("F5") == "Apagar" and note("KeyL") == "Sesión" and note("Escape") == "Nada" and app.state() == "Funciones de Fn guardadas"

    # Volver atrás recupera solo la vista que se mira, y lo que falta por guardar en la otra se queda.
    pick("KeyK"); choose("Copiar"); t.click("#taAlone")
    t.click("#restoreKeys"); assert "con Fn" not in t.inner_text("#qText"); t.click("#question .primary"); app.settled()
    device = app.device(); assert (device["SavedActions"], device["SavedKeys"]) == alone and fn("F5") == off and t.is_hidden("#restoreKeys") and app.files("Respaldos") == ["fn-1.json"], app.state()
    t.click("#taWithFn"); assert t.evaluate("pending()") == 1 and note("KeyK") == "Copiar" and t.is_visible("#restoreKeys")
    t.click("#restoreKeys"); assert "con Fn" in t.inner_text("#qText"); t.click("#question .primary"); app.settled()
    assert app.device()["Fn"] == together and app.files("Respaldos") == [] and t.is_hidden("#restoreKeys") and note("F5") == "Música", app.state()

    # Lo que se cambia mientras se guarda, también en una tecla que ya iba, sigue sin guardar al terminar.
    pick("KeyU"); choose("Pegar"); t.click("#apply"); assert t.inner_text("#qTitle") == "¿Guardar esta tecla?"; t.click("#question .primary")
    choose("Cortar"); pick("KeyI"); choose("Copiar"); assert t.evaluate("working") == "Guardando las teclas"; app.settled()
    assert fn("KeyU") == [0, 224, 25, 0] and fn("KeyI") == [0] * 4 and t.evaluate("pending()") == 2 and note("KeyU") == "Cortar" and note("KeyI") == "Copiar", app.state()
    t.click("#keysDiscard"); assert note("KeyU") == "Pegar" and note("KeyI") == ""
    t.click("#restoreKeys"); t.click("#question .primary"); app.settled(); assert app.device()["Fn"] == together and app.files("Respaldos") == [], app.state()

    # Se desconecta tras la primera de tres: se avisa, la copia sigue, y se puede terminar o volver.
    for code in ("KeyU", "KeyI", "KeyJ"): pick(code); choose("Pegar")
    app.device(UnplugAtWrite=app.device()["Writes"] + 2)
    t.click("#apply"); t.click("#question .primary"); app.until("$('stateTitle').textContent==='No se pudo completar'"); app.settled()
    assert "copia de antes" in t.inner_text("#stateText") and t.is_disabled("#apply") and app.files("Respaldos") == ["fn-1.json"]
    app.device(Discovery=1); app.check(); app.until("keys!==null"); app.settled()
    assert sorted((fn(c) for c in ("KeyU", "KeyI", "KeyJ"))) == [[0] * 4, [0] * 4, [0, 224, 25, 0]] and t.is_visible("#restoreKeys")
    save(); assert all(fn(c) == [0, 224, 25, 0] for c in ("KeyU", "KeyI", "KeyJ")), app.state()

    # GearHub cambió Fn entretanto: no se escribe, y se sigue pudiendo volver a lo de antes.
    other = bytearray(base64.b64decode(app.device()["Fn"][0])); other[slot("KeyY") * 4 + 2] = 41
    app.device(Fn=[base64.b64encode(other).decode(), together[1]]); writes = app.device()["Writes"]
    pick("KeyH"); choose("Copiar"); save()
    assert "cambiaron" in t.inner_text("#stateText") and app.device()["Writes"] == writes and t.evaluate("pending()") == 1, app.state()
    save(); assert fn("KeyH") == [0, 224, 6, 0] and fn("KeyY") == [0, 0, 41, 0], app.state()
    t.click("#restoreKeys"); t.click("#question .primary"); app.settled(); assert app.device()["Fn"] == together and app.files("Respaldos") == [], app.state()
    pick("KeyU"); choose("Pegar"); save()
    app.device(Fn=[base64.b64encode(other).decode(), together[1]]); pick("KeyH"); choose("Copiar"); save()
    assert "cambiaron" in t.inner_text("#stateText") and t.is_visible("#restoreKeys"), "Al fallar un cambio de Fn desaparece Volver a como estaban, aunque su copia sigue en el disco"
    t.click("#restoreKeys"); t.click("#question .primary"); app.settled(); assert app.device()["Fn"] == together, app.state()

    # En modo Mac no hay Fn que cambiar: se vuelve a la tecla sola y se explica.
    app.device(System=1); t.click("#check"); app.until("!$('check').disabled", 15)
    assert not app.errors and seen() == ["true", "false"] and t.is_disabled("#taWithFn") and "Mac" in t.get_attribute("#taWithFn", "title"), (app.errors, app.state())
    app.device(System=0); app.check(); app.until("keys!==null"); app.settled(); assert t.is_enabled("#taWithFn")

    # Dejarla como estaba mientras se guarda es también un cambio: no se puede perder.
    pick("KeyU"); choose("Pegar"); t.click("#apply"); t.click("#question .primary"); t.click("#taReset"); assert t.evaluate("working") == "Guardando las teclas"; app.settled()
    assert t.evaluate("pending()") == 1 and now() == "Hace: U, lo de siempre.", f"Volver atrás mientras se guardaba se perdió: {t.evaluate('pending()')} sin guardar, {now()}"
    save(); t.click("#restoreKeys"); t.click("#question .primary"); app.settled()
    app.close()


def programas(app):
    """Abrir un programa con una tecla: buscarlo, elegirlo, quitarlo y el límite. Nada llega al menú Inicio de verdad."""
    real = Path(os.environ["APPDATA"]) / "Microsoft/Windows/Start Menu/Programs/EITO RGB"
    menu = lambda: sorted((str(f), f.stat().st_mtime) for f in real.rglob("*")) if real.exists() else None
    untouched, folder = menu(), app.sim / "Programas"
    links = lambda: {f.stem: tuple(f.read_bytes()[0x40:0x42]) for f in folder.glob("*.lnk")}       # La tecla rápida: F13 es 0x7C, y 6, Ctrl + Alt.
    plain = lambda text: "".join(c for c in unicodedata.normalize("NFD", text.lower()) if not "\u0300" <= c <= "\u036f")
    t = app.open()
    app.tab("teclas"); app.settled()
    saved = lambda code: list(base64.b64decode(app.device()["SavedActions"][0])[t.evaluate("c=>items.find(k=>k.code===c).slot", code) * 4:][:4])
    pick = lambda code: t.click(f".key[data-code={code}]")
    now = lambda: t.inner_text("#taNow")
    find = lambda: (t.evaluate("()=>{if(installed)installed.old=true}"), t.click("#list [data-id=programa]"), app.until("installed&&!installed.old&&$('prList').children.length>12"))
    shown = lambda: t.locator("#prList button").all_inner_texts()
    save = lambda: (t.click("#apply"), t.click("#question .primary"), app.settled())
    closed = lambda: app.until("!$('programs').open")

    t.click("#list [data-id=programa]"); assert "Primero pulsa" in t.inner_text("#msg") and t.is_hidden("#programs")
    pick("Fn"); t.click("#list [data-id=programa]"); assert "Fn no se cambia" in t.inner_text("#msg") and t.is_hidden("#programs")
    pick("F9"); find()
    names = [n for n in t.evaluate("installed.map(p=>p.nombre)") if len(n) < 40 and not set(n) & set('<>:"/\\|?*.')]
    names = [n for n in names if [plain(m) for m in names].count(plain(n)) == 1]
    first = next((n for n in names if plain(n) != n.lower()), names[0]); second, third = [n for n in names if n != first and plain(first) not in plain(n)][:2]
    # El buscador no mira mayúsculas ni acentos, y las palabras van en cualquier orden.
    t.fill("#prSearch", " ".join(reversed(plain(first).upper().split()))); assert first in shown() and len(shown()) < len(names), (first, len(shown()))
    t.fill("#prSearch", "zzqxw"); assert shown() == [] and "Buscar un archivo" in t.inner_text("#prNote")
    t.click("#prCancel"); assert t.is_hidden("#programs") and now() == "Hace: F9, lo de siempre."
    find(); assert t.input_value("#prSearch") == "" and t.inner_text("#prNote") == ""; t.keyboard.press("Escape"); closed()
    assert links() == {} and t.evaluate("pending()") == 0 and t.evaluate("programs.length") == 0

    find(); t.fill("#prSearch", first); t.locator("#prList").get_by_text(first, exact=True).first.click(); closed()
    assert now() == f"Hace: Abrir {first}." and links() == {first: (0x7C, 6)} and t.is_visible("#taDrop") and app.device()["Writes"] == 0, (now(), links())
    pick("F10"); assert t.is_hidden("#taDrop"); find(); t.fill("#prSearch", second); t.keyboard.press("Enter"); closed()   # Intro elige el primero.
    top = t.evaluate("programs[1].nombre"); assert now() == f"Hace: Abrir {top}." and links() == {first: (0x7C, 6), top: (0x7D, 6)}
    pick("F11"); find(); t.fill("#prSearch", first); t.locator("#prList").get_by_text(first, exact=True).first.click(); closed()   # Ya estaba: usa el mismo.
    assert now() == f"Hace: Abrir {first}." and len(links()) == 2 and t.evaluate("programs.length") == 2
    t.click("#taWithFn"); pick("KeyB"); t.evaluate("$('list').querySelectorAll('details')[0].open=true"); t.locator("#list").get_by_text(first, exact=True).first.click(); assert now() == f"Hace: Abrir {first}."
    t.click("#taAlone")

    # Un archivo; otro con el mismo nombre; el primero otra vez; un acceso directo con su propia tecla; y cancelar el cuadro de Windows.
    one, two, own = app.data / "uno/Mi juego ñ.exe", app.data / "dos/Mi juego ñ.exe", app.data / "Acceso.lnk"
    for game in (one, two): game.parent.mkdir(); game.write_bytes(b"")
    subprocess.run(["powershell.exe", "-NoProfile", "-Command", "$l=(New-Object -ComObject WScript.Shell).CreateShortcut($env:LNK);$l.TargetPath=$env:TARGET;$l.Arguments='-modo ventana';$l.Hotkey='CTRL+SHIFT+J';$l.Save()"],
                   env=dict(os.environ, LNK=str(own), TARGET=str(two)), check=True, creationflags=subprocess.CREATE_NO_WINDOW)
    pick("KeyK"); find(); app.file_dialog("prFile"); app.until("!$('prFile').disabled"); assert t.is_visible("#programs") and len(links()) == 2 and t.inner_text("#prNote") == ""
    app.file_dialog("prFile", one); closed(); assert now() == "Hace: Abrir Mi juego ñ." and links()["Mi juego ñ"] == (0x7E, 6)
    assert "Mi juego ñ.exe".encode("utf-16-le") in (folder / "Mi juego ñ.lnk").read_bytes()
    pick("KeyJ"); find(); app.file_dialog("prFile", two); closed(); assert now() == "Hace: Abrir Mi juego ñ 2." and links()["Mi juego ñ 2"] == (0x7F, 6), now()
    pick("KeyL"); find(); app.file_dialog("prFile", one); closed(); assert now() == "Hace: Abrir Mi juego ñ." and len(links()) == 4, now()
    pick("KeyH"); find(); app.file_dialog("prFile", own); closed(); assert now() == "Hace: Abrir Acceso." and links()["Acceso"] == (0x80, 6), now()
    assert "-modo ventana".encode("utf-16-le") in (folder / "Acceso.lnk").read_bytes()

    t.click("#apply"); text = t.inner_text("#qText"); assert f"Abrir {first}." in text and "K, L: Abrir Mi juego ñ." in text, text
    t.click("#question .primary"); app.settled()
    assert [saved(c) for c in ("F9", "F10", "F11", "KeyK", "KeyJ", "KeyL", "KeyH")] == [[0, 224, 226, 104 + n] for n in (0, 1, 0, 2, 3, 2, 4)], app.state()
    assert list(base64.b64decode(app.device()["Fn"][0])[40 * 4:][:4]) == [0, 224, 226, 104]
    app.close(); t = app.open(); app.until("keys!==null&&programs.length===5"); app.settled()
    assert t.get_attribute(".key[data-code=F9]", "data-note") == first and all(t.locator("#list").get_by_text(n, exact=True).count() for n in (first, top, "Mi juego ñ", "Mi juego ñ 2", "Acceso"))

    # Quitarlo pide confirmar. Su tecla vuelve a lo de siempre y las otras que lo usaban lo dicen.
    pick("F9"); t.click("#taDrop"); assert first in t.inner_text("#qTitle"); t.click("#qButtons button:nth-child(1)"); assert len(links()) == 5 and t.evaluate("pending()") == 0
    t.click("#taDrop"); t.click("#question .primary"); app.until("programs.length===4")
    assert first not in links() and now() == "Hace: F9, lo de siempre." and "Pulsa Guardar" in t.inner_text("#msg") and t.evaluate("pending()") == 1
    pick("F11"); assert now() == "Hace: Abrir un programa que ya no está." and t.is_hidden("#taDrop"); t.click("#taReset"); save()
    assert (saved("F9"), saved("F11")) == ([0, 0, 0x42, 0], [0, 0, 0x44, 0]), app.state()

    # El siguiente no recibe la tecla del que se quitó: la tecla que quedara con él abriría otra cosa. Caben doce.
    pick("F9"); find(); t.fill("#prSearch", third); t.locator("#prList").get_by_text(third, exact=True).first.click(); closed(); assert links()[third] == (0x81, 6), links()
    t.evaluate("""async()=>{for(const p of installed){if((await call('programas.lista')).length>=12)break;try{await call('programas.agregar',{id:p.id,primera:6})}catch{}}}""")
    assert len(links()) == 12 and sorted(links().values()) == [(0x7C + n, 6) for n in range(12)], links()
    full = links(); extra = next(n for n in names if n not in full); pick("F11"); find()
    t.fill("#prSearch", extra); t.locator("#prList").get_by_text(extra, exact=True).first.click(); app.until("$('prNote').textContent.includes('12 programas')")
    assert t.is_visible("#programs") and links() == full; t.click("#prCancel"); assert now() == "Hace: F11, lo de siempre."
    t.click("#keysDiscard")
    assert menu() == untouched, "Se tocó el menú Inicio de verdad"
    # La segunda vez la lista ya está: elegir enseguida, mientras se vuelve a leer, también funciona.
    for turn in range(4):
        t.click("#list [data-id=programa]"); t.fill("#prSearch", third); t.keyboard.press("Enter"); limit = time.time() + 15
        while t.evaluate("$('programs').open"):
            assert time.time() < limit, f"La ventana se quedó sin contestar al elegir enseguida (intento {turn + 1}). Aviso: «{t.inner_text('#prNote')}»"
            time.sleep(.1)
        assert now() == f"Hace: Abrir {third}."; t.click("#taReset")
    app.close()


def macros(app):
    """Grabar, dibujar, corregir, guardar una sola, ponerla en una tecla, y no tocar las de otro programa."""
    t = app.open()
    app.tab("macros"); app.until("macros!==null"); app.settled()
    original = base64.b64decode(app.device()["Macros"])
    stored = lambda n: list(base64.b64decode(app.device()["Macros"])[n * 256:][:256])
    note = lambda n: t.inner_text(f"#list [data-id='{n}'] small")
    open_ = lambda n: t.click(f"#list [data-id='{n}']")
    chips = lambda: [c for c in t.locator("#maSteps button:not(.pause)").all_inner_texts()]
    steps = lambda: t.evaluate("stepsOf(macroNow())")
    order = lambda: [s[:2] for s in steps()]
    tap = lambda code: t.click(f".key[data-code={code}]")
    slide = lambda name, n: t.evaluate("([id,n])=>{$(id).value=n;$(id).oninput()}", [name, n])
    save = lambda: (t.click("#apply"), t.click("#question .primary"), app.settled())
    pairs = lambda *codes: [[c, d] for c in codes for d in (1, 0)]
    def packed(times, pasos):
        data = [times & 255, times >> 8]
        for code, down, ms in pasos:
            data += [code, down << 7 | ms] if 0 < ms < 128 else [code, down << 7, ms & 255, ms >> 8]
        return data + [0] * (256 - len(data))

    # Las ocho del teclado: dos de ejemplo y seis vacías, con el orden de las teclas en el dibujo.
    assert [note(n) for n in range(8)] == ["4 pulsaciones, 5 veces"] * 2 + ["Vacía"] * 6 and app.state() == "Macros guardadas en el teclado"
    assert chips() == ["A", "B", "C", "Espacio"] and t.inner_text("#maTimesText") == "5 veces" and t.inner_text("#maPauseText") == "30 ms"
    assert [t.get_attribute(f".key[data-code={c}]", "data-note") for c in ("KeyA", "KeyB", "KeyC", "Space", "KeyD")] == ["1", "2", "3", "4", ""]
    # Pasar deprisa a otra pestaña mientras lee: las dos acaban leyendo solas.
    for one, two, ready in (("macros", "teclas", "keys!==null"), ("teclas", "macros", "macros!==null")):
        app.tab("disenos"); app.check(); app.tab(one); app.tab(two); assert t.evaluate("working").startswith("Leyendo"); app.until(ready, 12); app.settled()
    open_(2); assert t.is_disabled("#maClear") and t.is_disabled("#maTimes") and t.is_disabled("#maUse") and t.is_disabled("#apply") and "Grabar" in t.inner_text("#maEmpty")

    # Grabar: una combinación, una tecla que se repite sola, y otra que sigue pulsada al parar.
    t.keyboard.press("KeyZ"); assert steps() == []     # Sin el botón no se escucha nada.
    t.click("#maRecord"); assert app.state() == "Grabando" and t.is_disabled("#apply") and t.inner_text("#maRecord") == "Parar" and t.is_disabled("#maAdd")
    t.keyboard.press("Control+KeyC", delay=30)
    for _ in range(4): t.keyboard.down("KeyG")
    t.keyboard.up("KeyG"); tap("KeyX"); t.keyboard.down("KeyH"); t.click("#maRecord"); t.keyboard.up("KeyH")
    assert order() == [[224, 1], [6, 1], [6, 0], [224, 0], *pairs(10, 11)] and all(1 <= s[2] <= 60000 for s in steps()), steps()
    assert chips() == ["Ctrl ↓", "C", "Ctrl ↑", "G", "H"] and t.inner_text("#maRecord") == "Grabar de nuevo" and note(2) == "4 pulsaciones" and app.state() == "1 macro sin guardar"
    # Un clic, una pausa y una tecla del dibujo.
    t.select_option("#maAdd", "240"); t.select_option("#maAdd", "pausa"); assert t.locator("#maSteps button").last.inner_text() == "0,5 s"; tap("Enter"); tap("KeyG"); tap("Fn")
    assert "Fn no se puede" in t.inner_text("#msg") and chips() == ["Ctrl ↓", "C", "Ctrl ↑", "G", "H", "Clic izquierdo", "Enter", "G"] and t.input_value("#maAdd") == ""
    assert t.locator("#maSteps .pause").last.inner_text() == "0,5 s" and t.get_attribute(".key[data-code=KeyG]", "data-note") == "3 7", steps()
    t.locator("#maSteps .pause").last.click(); assert steps()[-5][2] == 30
    # Quitar un paso quita también su pareja: nada se queda pulsado.
    t.click("#maSteps button:has-text('Ctrl ↑')"); assert order() == pairs(6, 10, 11, 240, 40, 10) and chips()[0] == "C"
    t.locator("#maSteps button:has-text('G')").last.click(); assert order() == pairs(6, 10, 11, 240, 40)
    slide("maTimes", 3); slide("maPause", 50); assert t.inner_text("#maTimesText") == "3 veces" and t.inner_text("#maPauseText") == "50 ms" and {s[2] for s in steps()} == {50}
    t.fill("#maName", "Buen juego"); assert t.inner_text("#viewTitle") == "Buen juego" and note(2) == "5 pulsaciones, 3 veces" and t.is_disabled("#maUse")
    open_(3); assert t.input_value("#maName") == ""; t.select_option("#maAdd", "pausa"); assert "después de una tecla" in t.inner_text("#msg") and steps() == []
    # Al salir de la ventana deja de grabar y suelta lo pulsado. Vaciar deja la macro como estaba guardada: vacía.
    t.click("#maRecord"); t.keyboard.down("KeyA"); t.evaluate("window.dispatchEvent(new Event('blur'))"); t.keyboard.up("KeyA")
    assert t.evaluate("recording") is None and order() == pairs(4) and "saliste de esta ventana" in t.inner_text("#msg") and t.evaluate("pending()") == 2
    t.click("#maClear"); assert steps() == [] and t.evaluate("pending()") == 1 and note(3) == "Vacía"
    # También se detiene al abrir Ayuda, al preguntar, al Comprobar y al desconectarse, y lo grabado queda sin guardar.
    unplug = lambda: (app.device(Discovery=0), t.evaluate("listeners.get('conexion')()"), app.until("kb.conexion==='absent'"))
    for name, stop, after in (("Ayuda", lambda: t.click("#help"), lambda: t.click("#about .primary")),
                              ("pregunta", lambda: (app.close(expect_exit=False), t.wait_for_selector("#question[open]")), lambda: t.click("#qButtons button:nth-child(1)")),
                              ("Comprobar", lambda: t.click("#check"), app.settled), ("desconexión", unplug, lambda: (app.device(Discovery=1), app.check()))):
        t.click("#maRecord"); t.keyboard.press("KeyA"); t.keyboard.down("KeyB"); stop(); t.keyboard.up("KeyB")
        assert t.evaluate("recording") is None and order() == pairs(4, 5) and t.evaluate("pending()") == 2, (name, steps())
        after(); app.until("macros!==null"); app.settled(); assert note(3) == "2 pulsaciones" and app.state() == "2 macros sin guardar", (name, app.state()); t.click("#maClear")
    assert app.device()["Writes"] == 0 and app.files("Respaldos") == []

    # Guardar una: sus bytes, su copia y las otras siete iguales.
    open_(2); mine = steps(); t.click("#apply"); text = t.inner_text("#qText"); assert "Buen juego: 5 pulsaciones, 3 veces." in text and "castigan" in text, text
    t.click("#qButtons button:nth-child(1)"); assert app.device()["Writes"] == 0
    t.click("#apply"); t.click("#question .primary"); open_(3); tap("KeyQ"); assert t.evaluate("working") == "Guardando las macros"; app.settled()   # Otra, mientras se guarda.
    assert stored(2) == packed(3, mine) and "Macro guardada" in t.inner_text("#msg"), (app.state(), stored(2)[:40])
    assert t.evaluate("pending()") == 1 and order() == pairs(20) and stored(3) == [0] * 256, app.state(); t.click("#maClear"); open_(2); assert t.evaluate("pending()") == 0 and steps() == mine
    device = app.device(); others = lambda: base64.b64decode(app.device()["Macros"])[:512] + base64.b64decode(app.device()["Macros"])[768:]
    assert others() == original[:512] + original[768:] and (device["Writes"], device["MacroSaves"]) == (5, 1) and app.mode() == ORIGINAL and app.files("Respaldos") == ["macros.json"]

    # Ponerla en tres teclas, una por modo. Usa la tecla entera.
    t.click("#maUse"); assert t.evaluate("tab") == "teclas" and "«Buen juego»" in t.inner_text("#msg"); app.until("keys!==null"); app.settled()
    for code, mode, says in (("F8", "0", ""), ("F9", "1", ", hasta volver a pulsarla"), ("F10", "2", ", mientras la mantienes")):
        # La primera ya la pide la pestaña Macros: basta con tocar la tecla.
        tap(code); assert t.is_visible("#taMacro") == (code == "F8"); t.click("#list [data-id=macro-2]"); t.select_option("#taMacro", mode)
        assert t.inner_text("#taNow") == f"Hace: Buen juego{says}." and t.is_hidden("#taRole") and t.get_attribute("#list [data-id=macro-2]", "aria-current") == "true"
    tap("F7"); t.select_option("#taRole", "3"); t.click("#list [data-id=macro-0]"); assert t.inner_text("#taNow") == "Hace: Macro 1."; t.click("#taReset")
    save(); saved = base64.b64decode(app.device()["SavedActions"][0]); slot = lambda code: t.evaluate("c=>items.find(k=>k.code===c).slot", code)
    assert [list(saved[slot(c) * 4:][:4]) for c in ("F7", "F8", "F9", "F10")] == [[0, 0, 0x40, 0], [9, 0, 2, 0], [9, 1, 2, 0], [9, 2, 2, 0]], app.state()
    time.sleep(.6); app.close(); t = app.open(); app.until("keys!==null"); app.settled()          # Sin abrir Macros, Teclas ya sabe cuáles hay y cómo se llaman.
    assert t.locator("#list [data-id^=macro-]").all_text_contents() == ["Macro 1", "Macro 2", "Buen juego"] and t.get_attribute(".key[data-code=F8]", "data-note") == "Buen juego"
    t.click("#list [data-id=macro]"); assert t.evaluate("tab") == "macros"; app.until("macros!==null"); app.settled()
    open_(2); assert t.input_value("#maName") == "Buen juego" and steps() == mine and t.is_enabled("#maUse")

    # Llena: deja de grabar sola, con todo suelto. A mano, tampoco cabe más. Aun así se guarda entera.
    open_(6); t.click("#maRecord"); t.keyboard.down("ShiftLeft")
    for _ in range(140):
        t.keyboard.press("KeyJ")
        if not t.evaluate("Boolean(recording)"): break
    t.keyboard.up("ShiftLeft"); size = lambda: t.evaluate("sizeOf(stepsOf(macroNow()))")
    assert "llena" in t.inner_text("#msg") and 200 < size() <= 250 and [s[:2] for s in steps()][-1] == [225, 0] and sum(s[1] for s in steps()) * 2 == len(steps()), size()
    slide("maPause", 30)
    for _ in range(70):
        tap("KeyL")
        if t.inner_text("#msg"): break
    assert "Ya no caben" in t.inner_text("#msg") and 246 < size() <= 250; big = steps()
    writes = app.device()["Writes"]; save(); assert stored(6) == packed(1, big) and stored(2) == packed(3, mine) and app.device()["Writes"] == writes + 5, app.state()

    # Una de otro programa, con una tecla que nunca se suelta: se ve, no se toca y sobrevive a los demás cambios.
    alien = [1, 0, 4, 0x9E] + [0] * 252; data = bytearray(base64.b64decode(app.device()["Macros"])); clean = bytes(data); data[5 * 256:6 * 256] = bytes(alien)
    app.device(Macros=base64.b64encode(data).decode()); app.check(); app.until("macros!==null"); app.settled(); open_(5)
    assert note(5) == "De otro programa" and all(t.is_disabled("#" + b) for b in ("maRecord", "maAdd", "maClear", "maTimes", "maPause", "apply"))
    tap("KeyA"); assert "otro programa" in t.inner_text("#msg") and t.evaluate("pending()") == 0
    r = t.evaluate("call('macros.guardar',{macros:{5:{veces:1,pasos:[[4,1,30],[4,0,30]]}}})"); assert "otro programa" in r["problema"] and stored(5) == alien
    app.check(); app.until("macros!==null"); app.settled(); open_(0); t.click("#maClear"); t.click("#apply"); assert "queda vacía" in t.inner_text("#qText"); t.click("#question .primary"); app.settled()
    assert stored(0) == [0] * 256 and stored(5) == alien and stored(1) == list(original[256:512]) and note(0) == "Vacía", app.state()

    # GearHub cambió otra entretanto: no se escribe. Desconectado a mitad: se avisa, la copia sigue y todo vuelve.
    app.device(Macros=base64.b64encode(clean).decode()); writes = app.device()["Writes"]
    open_(4); tap("KeyE"); save(); assert "cambiaron" in t.inner_text("#stateText") and app.device()["Writes"] == writes and t.evaluate("pending()") == 1, app.state()
    app.device(UnplugAtWrite=writes + 3); save(); assert app.state() == "No se pudo completar" and "copia de antes" in t.inner_text("#stateText") and app.files("Respaldos") == ["acciones-perfil-1.json", "macros.json"]
    app.device(Discovery=1); app.check(); app.until("macros!==null"); app.settled(); assert stored(4) == list(original[4 * 256:5 * 256]) and t.is_visible("#restoreKeys")
    t.click("#restoreKeys"); assert "ocho" in t.inner_text("#qText"); t.click("#question .primary"); app.settled()
    empty = lambda data: [bytes(256) if not any(b not in (0, 255) for b in data[n:n + 256]) else bytes(data[n:n + 256]) for n in range(0, 2048, 256)]
    assert empty(base64.b64decode(app.device()["Macros"])) == empty(original) and app.files("Respaldos") == ["acciones-perfil-1.json"] and t.is_hidden("#restoreKeys"), app.state()

    # Vaciarla mientras se guarda es también un cambio. Descartar se ve en la lista, y lo que no cabe se queda como estaba en los controles.
    wrong = []
    open_(3); tap("KeyA"); t.click("#apply"); t.click("#question .primary"); t.click("#maClear"); assert t.evaluate("working") == "Guardando las macros"; app.settled()
    if steps() or t.evaluate("pending()") != 1: wrong.append(f"vaciarla mientras se guardaba se perdió: {chips()}, {t.evaluate('pending()')} sin guardar")
    open_(6); tap("KeyL"); t.click("#keysDiscard")
    if note(6) != "Vacía": wrong.append(f"tras Descartar la lista sigue diciendo «{note(6)}»")
    while not t.inner_text("#msg").startswith("Ya no caben"): tap("KeyL")
    slide("maPause", 500); t.select_option("#maAdd", "240")
    left = [t.input_value("#maPause"), t.inner_text("#maPauseText"), t.input_value("#maAdd")]
    if left != ["30", "30 ms", ""]: wrong.append(f"lo rechazado se queda en los controles: {left}")
    t.click("#keysDiscard"); app.device(Macros=base64.b64encode(data).decode()); app.check(); app.until("macros!==null"); app.settled(); open_(5)
    if t.is_enabled("#maUse"): wrong.append("«Ponerla en una tecla» se puede pulsar con una macro de otro programa, que Teclas no ofrece")
    assert not wrong, wrong
    app.close()


def perfiles(app):
    """Cuatro juegos de teclas que no se mezclan, con sus nombres, y la frecuencia. Luces, Fn y macros son las mismas."""
    t = app.open()
    app.tab("perfiles"); app.until("keys!==null"); app.settled()
    before = app.device(); common = lambda: {k: app.device()[k] for k in ("Mode", "Pictures", "Fn", "Macros")}; shared = common()
    slot = lambda code: t.evaluate("c=>items.find(k=>k.code===c).slot", code)
    note = lambda code: t.get_attribute(f".key[data-code={code}]", "data-note")
    pick = lambda code: t.click(f".key[data-code={code}]")
    save = lambda: (t.click("#apply"), t.click("#question .primary"), app.settled())
    ready = lambda n: (app.until(f"keys?.perfil==={n}"), app.settled())
    def use(n, sure=False):
        app.tab("perfiles"); app.settled(); t.click(f"#list [data-id='{n}']"); assert t.inner_text("#apply") == "Usar este perfil"
        t.click("#apply")
        if sure: t.click("#question .primary")
        ready(n); assert app.device()["Profile"] == n - 1 and t.is_disabled("#apply") and t.inner_text("#apply") == "Ya está puesto", app.state()
    def keys_of(n):                                    # Los ajustes guardados de un perfil, esté puesto o no.
        device = app.device(); return device["SavedKeys"] if device["Profile"] == n - 1 else device["OtherKeys"].get(str(n - 1))
    duties = lambda n: app.device()["SavedActions"][n - 1]

    assert t.locator("#list small").all_inner_texts() == ["Se usa ahora"] and app.state() == "Usas el perfil 1" and "4000 veces" in t.inner_text("#stateText") and t.is_disabled("#apply")
    assert note("KeyW") == "0,45" and t.evaluate("board.inert") and t.is_hidden("#restoreKeys")
    t.fill("#peName", "Juego"); t.click("#list [data-id='2']"); assert t.input_value("#peName") == "" and note("KeyW") == "" and "úsalo" in t.inner_text("#note")
    t.fill("#peName", "Escribir"); assert t.locator("#list button > span").all_inner_texts()[:2] == ["Juego\nSe usa ahora", "Escribir\nPerfil 2"], t.locator("#list button > span").all_inner_texts()

    # Con cambios sin guardar se avisa. Cancelar no cambia nada.
    app.tab("pulsacion"); t.click("#list [data-id='1']"); t.click("#kpQuick button:nth-child(3)"); app.tab("teclas"); pick("KeyT"); t.click("#list [data-id=nada]")
    app.tab("perfiles"); t.click("#list [data-id='2']"); t.click("#apply")
    assert "Escribir" in t.inner_text("#qTitle") and "5 teclas" in t.inner_text("#qText"); t.click("#qButtons button:nth-child(1)")
    assert app.device()["Writes"] == 0 and t.evaluate("drafts.pulsacion.size+drafts.teclas.size") == 5
    use(2, sure=True); assert t.evaluate("drafts.pulsacion.size+drafts.teclas.size") == 0 and app.state() == "Usas el perfil 2, Escribir" and "Ya usas" in t.inner_text("#msg")
    assert t.locator("#list button > span").all_inner_texts()[:2] == ["Juego\nPerfil 1", "Escribir\nSe usa ahora"] and app.device()["Writes"] == 1

    # Lo que se cambia en el 2 no aparece en el 1, ni al revés.
    app.tab("pulsacion"); assert app.state() == "Teclas guardadas en el perfil 2, Escribir" and note("KeyW") == "0,45"
    t.click("#list [data-id=escribir]"); t.click("#apply"); assert t.inner_text("#qTitle") == "¿Guardar estas 80 teclas en el perfil 2, Escribir?"
    t.click("#question .primary"); app.settled(); app.tab("teclas"); pick("CapsLock"); t.select_option("#taKey", "41"); save()
    second = keys_of(2), duties(2); assert keys_of(1) == before["SavedKeys"] != second[0] and duties(1) == before["SavedActions"][0] != second[1], app.state()
    assert app.files("Respaldos") == ["acciones-perfil-2.json", "teclas-perfil-2.json"]
    use(1); app.tab("pulsacion"); assert note("KeyW") == "0,45" and t.is_hidden("#restoreKeys") and app.state() == "Teclas guardadas en el perfil 1, Juego"
    t.click("#list [data-id='1']"); t.click("#kpQuick button:nth-child(1)"); save(); assert note("KeyW") == "0,30" and keys_of(2) == second[0], app.state()
    app.tab("teclas"); assert note("CapsLock") == ""; pick("KeyJ"); t.select_option("#taKey", "14"); save(); assert duties(2) == second[1] and duties(1) != before["SavedActions"][0]
    first = keys_of(1), duties(1)
    use(2); assert note("KeyW") == "1,50"; app.tab("teclas"); assert note("CapsLock") == "Esc" and note("KeyJ") == ""
    assert app.device()["SavedActions"][2:] == before["SavedActions"][2:] and common() == shared
    # Cada perfil vuelve a lo suyo.
    t.click("#restoreKeys"); t.click("#question .primary"); app.settled(); app.tab("pulsacion"); t.click("#restoreKeys"); t.click("#question .primary"); app.settled()
    assert (keys_of(2), duties(2)) == (before["SavedKeys"], before["SavedActions"][1]) and (keys_of(1), duties(1)) == first and app.files("Respaldos") == ["acciones-perfil-1.json", "teclas-perfil-1.json"], app.state()
    time.sleep(.6); app.close(); t = app.open(); app.tab("perfiles"); ready(2)
    assert t.locator("#list button > span").all_inner_texts() == ["Juego\nPerfil 1", "Escribir\nSe usa ahora", "Perfil 3", "Perfil 4"] and app.state() == "Usas el perfil 2, Escribir"

    # Las siete frecuencias, tres de ellas guardadas, y la de antes a la vista hasta que se vuelve a ella.
    assert [int(v) for v in t.evaluate("[...$('peRate').options].map(o=>o.value)")] == [8000, 4000, 2000, 1000, 500, 250, 125] and t.input_value("#peRate") == "4000" and t.is_disabled("#peRateSave")
    writes = app.device()["Writes"]; t.select_option("#peRate", "125"); t.select_option("#peRate", "4000"); assert t.is_disabled("#peRateSave") and app.device()["Writes"] == writes
    for veces, wait in ((8000, "0,125"), (2000, "0,5"), (500, "2"), (250, "4"), (125, "8")):
        t.select_option("#peRate", str(veces)); assert len(t.inner_text("#peRateText")) > 5 and t.is_enabled("#peRateSave"), t.inner_text("#peRateText")
    for veces, place in ((1000, 3), (8000, 0), (4000, 1)):
        t.select_option("#peRate", str(veces)); t.click("#peRateSave"); app.settled()
        assert app.device()["Rate"] == place and t.is_disabled("#peRateSave") and f"{veces} veces" in t.inner_text("#stateText"), (veces, app.state())
        assert ("Antes tenías 4000." in t.inner_text("#peRateText")) == (veces != 4000) == ("frecuencia.json" in app.files("Respaldos")), t.inner_text("#peRateText")
    assert common() == shared and app.device()["Writes"] == writes + 3

    # Con luz en vivo: la frecuencia la deja seguir; cambiar de perfil la termina y devuelve la de antes.
    app.tab("movimiento"); assert app.apply() == "En vivo: movimiento, mezcla"
    app.tab("perfiles"); app.settled(); t.select_option("#peRate", "1000"); t.click("#peRateSave"); app.settled(); assert "1000 veces" in t.inner_text("#stateText") and t.is_visible("#stop"), app.state()
    app.tab("movimiento"); time.sleep(.6); assert app.state() == "En vivo: movimiento, mezcla"
    use(1); device = app.device(); assert "La luz en movimiento se detuvo" in t.inner_text("#msg") and t.is_hidden("#stop") and app.mode() == ORIGINAL and "en-vivo.json" not in app.files("Respaldos"), app.mode()
    assert (device["IgnoredLive"], device["Rate"]) == (0, 3) and device["Live"] > 20, (device["IgnoredLive"], device["Rate"], device["Live"])
    t.select_option("#peRate", "4000"); t.click("#peRateSave"); app.settled(); assert app.device()["Rate"] == 1
    # Un efecto puesto en un perfil se puede quitar desde otro.
    app.tab("efectos"); t.click("#list button[data-id='17']"); app.apply(); use(2); app.tab("efectos")
    assert app.state() == "Nieve, arcoíris" and app.operate("#restore") == "Volvió la luz de antes" and app.mode() == ORIGINAL and common() == shared
    # Desconectado al cambiar: se avisa y no se repite.
    app.tab("perfiles"); t.click("#list [data-id='3']"); app.device(UnplugAtWrite=app.device()["Writes"] + 1); t.click("#apply")
    app.until("$('stateTitle').textContent==='No se sabe si funcionó'"); app.settled(); assert app.device()["Profile"] == 1
    app.device(Discovery=1); app.check(); ready(2); assert app.state() == "Usas el perfil 2, Escribir"

    # El perfil se cambia con el teclado. Con una luz de EITO RGB puesta, su copia pasa a ese perfil y sirve para volver.
    app.tab("efectos"); t.click("#list button[data-id='17']"); app.apply(); app.device(Profile=3)
    assert app.check() == "Nieve, arcoíris" and t.is_enabled("#restore") and json.loads((app.sim / "Respaldos/activo.json").read_text("utf-8"))["profile"] == 4, app.state()
    t.click("#list button[data-id='18']"); assert app.apply() == "Meteoros, arcoíris" and app.operate("#restore") == "Volvió la luz de antes" and app.mode() == ORIGINAL
    # En vivo, otro estilo después de cambiar de perfil no la detiene.
    app.tab("movimiento"); app.device(UnplugAtLive=app.device()["Live"] + 20); app.apply(); app.until("$('stateTitle').textContent==='En vivo, esperando al teclado'")
    app.device(Discovery=1, Profile=2); app.until("$('stateTitle').textContent==='En vivo: movimiento, mezcla'", 8)
    t.click("#list [data-id=cortina]"); time.sleep(1.8); assert app.state() == "En vivo: movimiento, cortina" and t.is_visible("#stop"), (app.state(), t.inner_text("#msg"))
    t.click("#stop"); app.settled(); assert app.mode() == ORIGINAL and "en-vivo.json" not in app.files("Respaldos") and common() == shared, app.state()
    # Lo que no se guardó era para el perfil de antes: se descarta con un aviso y no llega al nuevo.
    app.check(); app.tab("pulsacion"); ready(3); t.click("#list [data-id='1']"); t.click("#kpQuick button:nth-child(3)"); app.tab("teclas"); pick("KeyT"); t.click("#list [data-id=nada]")
    writes = app.device()["Writes"]; app.device(Profile=1); app.check(); ready(2)
    assert t.evaluate("drafts.pulsacion.size+drafts.teclas.size") == 0 and t.is_disabled("#apply") and "se descartó" in t.inner_text("#msg") and app.device()["Writes"] == writes, t.inner_text("#msg")
    app.close()


def disenos(app):
    """Crear, editar, guardar, duplicar, renombrar, eliminar y recordar, sin tráfico de escritura."""
    t = app.open()
    t.click("#guideDone")
    t.click("#new"); t.fill("#qInput", "EITO fijo"); t.click("#question .primary")
    assert "Ya hay" in t.inner_text("#qError")
    t.fill("#qInput", "L4D2: ¿modo/noche?"); t.click("#question .primary")
    app.until("selected.startsWith('L4D2')")
    assert len(app.files("Perfiles")) == 1
    t.click("#pause")                                  # Elegirlo a mano: si no, depende de las animaciones de Windows.
    if not t.evaluate("running"):
        t.click("#pause")
    t.click(".key[data-code=KeyF]")
    t.select_option("#effect", "spiral")
    assert t.inner_text("#kind") == "Cambios sin guardar"
    t.keyboard.press("Control+z")
    assert t.evaluate("design.effect") == "rainbow"
    t.select_option("#effect", "aurora"); t.select_option("#sigMode", "ping")
    t.keyboard.press("Control+s")
    app.until("!dirty()")
    saved = t.evaluate("design")
    assert json.loads(next((app.sim / "Perfiles").glob("*.json")).read_text("utf-8")) == saved
    t.click("#copy"); t.click("#question .primary"); app.until("selected.endsWith('copia')")
    app.more("rename"); t.fill("#qInput", "Ñandú"); t.click("#question .primary"); app.until("selected==='Ñandú'")
    assert app.files("Perfiles")[-1] == "Ñandú.json" and len(app.files("Perfiles")) == 2
    app.more("delete"); t.click("#question .primary"); app.until("selected===':fijo'")
    assert len(app.files("Perfiles")) == 1

    t.click("#designs [data-id^='L4D2']"); app.until("selected.startsWith('L4D2')")
    assert t.evaluate("design") == saved
    t.click(".key[data-code=KeyG]")
    app.close(expect_exit=False)                       # Cambios pendientes: pregunta.
    t.wait_for_selector("#question[open]")
    t.keyboard.press("Escape"); time.sleep(.5)
    app.close(expect_exit=False, external=True)
    t.wait_for_selector("#question[open]")
    t.keyboard.press("Escape"); time.sleep(.5)
    assert app.process.poll() is None and t.evaluate("dirty()")
    app.close(expect_exit=False)
    t.wait_for_selector("#question[open]")
    t.click("#qButtons button:nth-child(2)")           # Descartar.
    assert app.process.wait(15) == 0

    t = app.open()
    assert t.evaluate("selected.startsWith('L4D2')") and t.evaluate("design") == saved
    assert t.is_hidden("#guide") and app.device()["Writes"] == 0 and t.evaluate("running")

    # Archivos del editor web, de las tres versiones, y uno ajeno.
    t.evaluate("""async saved=>importFiles([
      {nombre:'EITO-uno',texto:JSON.stringify({format:'eito-rgb/1',model:'R82HE',effect:'rainbow',periodSeconds:9,fixed:{KeyX:'#AAAABB'}})},
      {nombre:'dos',texto:JSON.stringify({...saved,format:'eito-rgb/2'})},{nombre:'tres',texto:JSON.stringify(saved)},
      {nombre:'gearhub',texto:'{"a":1}'},{nombre:'enorme',texto:null}])""", saved)
    assert "Se importaron 3" in t.inner_text("#msg") and "gearhub, enorme" in t.inner_text("#msg")
    assert t.evaluate("[profiles.get('uno').fixed.KeyX,profiles.get('uno').direction,profiles.get('dos').signature.enabled,profiles.get('dos').background]") == ["#aaaabb", "left", False, 100]
    assert t.evaluate("JSON.stringify(profiles.get('tres'))===JSON.stringify(parseProfile(design))") and app.device()["Writes"] == 0
    app.close()


def pintar(app):
    """Pincel, borrador, degradado, zonas, arrastre, cuentagotas, mezcla al azar y las explicaciones."""
    t = app.open()
    center = lambda code: t.evaluate("c=>{const r=items.find(k=>k.code===c).b.getBoundingClientRect();return [r.left+r.width/2,r.top+r.height/2]}", code)
    fixed = lambda: t.evaluate("design.fixed")
    heights = set()
    # Cada diseño incluido es válido y, guardado, enciende las 80 teclas con EITO por encima del fondo.
    for name in t.evaluate("[...presets.keys()]"):
        assert t.evaluate("id=>{parseProfile(presets.get(id)[1]());return ledsOf(stillOf(presets.get(id)[1]())).every(([,c])=>Math.max(...rgb(c))>=60)}", name), name
        t.click(f"#designs [data-id='{name}']"); app.until(f"selected==='{name}'")
        heights.add(t.evaluate("board.getBoundingClientRect().height"))
    assert len(heights) == 1, heights                  # El teclado no salta al cambiar de fondo.
    t.click("#designs [data-id=':animado']")
    if not t.evaluate("running"):
        t.click("#pause")
    start = fixed()
    assert set(start) == {"KeyW", "KeyA", "KeyS", "KeyD"}

    # Arrastrar pinta todas las teclas del camino en un solo paso de Deshacer.
    t.click("#palette button:nth-child(5)")
    t.mouse.move(*center("KeyF")); t.mouse.down()
    for code in ["KeyG", "KeyH", "KeyJ", "KeyK"]:
        t.mouse.move(*center(code), steps=4)
    t.mouse.up()
    assert fixed() == {**start, **{"Key" + k: "#00d5ff" for k in "FGHJK"}}, fixed()
    t.click("#undo"); assert fixed() == start
    # Un clic pinta, repetirlo suelta, y el borrador suelta cualquiera.
    t.click(".key[data-code=KeyP]"); assert fixed()["KeyP"] == "#00d5ff"
    t.click(".key[data-code=KeyP]"); assert fixed() == start
    t.click("#toolEraser"); t.click(".key[data-code=KeyW]"); assert "KeyW" not in fixed() and t.is_disabled("#paint")
    t.click("#undo"); t.click("#toolBrush")
    # Clic derecho copia el color de la tecla.
    t.click(".key[data-code=KeyW]", button="right"); assert t.input_value("#paint") == "#ff182e" and fixed() == start
    # Zonas y degradado.
    t.click("#paintBlend"); t.click("#zones button:has-text('Números')")
    row = [fixed()["Digit" + n] for n in "1234567890"]
    assert row[0] == "#ff182e" and row[-1] == t.input_value("#paint2") and len(set(row)) == 10
    t.click("#zones button:has-text('Todo')"); assert t.evaluate("isStill(design)") and t.is_hidden("#pause")
    t.click("#undo"); t.click("#undo"); assert fixed() == start
    t.click("#clear"); assert fixed() == {}
    t.click("#undo")
    before = t.evaluate("JSON.stringify(design)")
    t.click("#surprise"); assert t.evaluate("JSON.stringify(parseProfile(design))===JSON.stringify(design)") and t.evaluate("JSON.stringify(design)") != before
    t.click("#undo"); assert t.evaluate("JSON.stringify(design)") == before

    # Lo que se ve con Ver cómo queda es, color por color, lo que se guarda.
    t.click("#pause"); assert t.inner_text("#still") == "Así queda en tu teclado"
    seen = t.evaluate("items.map(k=>[k.slot,k.display])")
    assert app.device()["Writes"] == 0
    app.save()
    picture = app.picture()
    assert all(picture[n * 3:n * 3 + 3] == light(c) for n, c in seen)

    # Las explicaciones de todos los apartados se abren, caben en la ventana y se cierran.
    for name in TABS:
        app.tab(name); assert len(t.inner_text("#what")) > 40, name
        if name == "teclas":                            # Sin tecla elegida se ven las ideas.
            app.until("keys!==null"); app.settled(); t.click(".key[data-code=KeyG]")
        for i in range(t.locator(f".deck[data-tab={name}] .why").count()):
            t.locator(f".deck[data-tab={name}] .why").nth(i).click()
            assert t.evaluate("(r=>$('why').matches(':popover-open')&&r.left>=0&&r.top>=0&&r.right<=innerWidth&&r.bottom<=innerHeight)($('why').getBoundingClientRect())"), (name, i)
            t.keyboard.press("Escape"); assert not t.evaluate("$('why').matches(':popover-open')")
    app.close()


def archivos(app):
    """Exportar e importar con los cuadros de Windows, y cancelarlos."""
    t = app.open()
    t.click("#designs [data-id=':animado']")
    path = app.data / "Mi diseño ñ.json"
    app.file_dialog("export", path)
    app.until("document.getElementById('msg').textContent.includes('Mi diseño ñ.json')")
    assert json.loads(path.read_text("utf-8")) == t.evaluate("design") and "eito-rgb/3" in path.read_text("utf-8")
    app.file_dialog("import", path)
    app.until("document.getElementById('msg').textContent.includes('Se importó «Mi diseño ñ»')")
    assert app.files("Perfiles") == ["Mi diseño ñ.json"]
    before = t.evaluate("[selected,JSON.stringify(design),profiles.size]")
    app.file_dialog("import"); app.file_dialog("export"); time.sleep(.3)
    assert t.evaluate("[selected,JSON.stringify(design),profiles.size]") == before and app.device()["Writes"] == 0
    app.close()


def animacion_y_minimizar(app):
    """La animación no usa el teclado y se detiene al minimizar. La luz en vivo sigue."""
    t = app.open()
    t.click("#designs [data-id=':animado']")
    if not t.evaluate("running"):                      # Windows con las animaciones desactivadas.
        assert t.inner_text("#pause") == "Ver con movimiento"
        t.click("#pause")
    before = app.device()
    phase = t.evaluate("phase"); time.sleep(2)
    assert t.evaluate("phase") != phase and t.evaluate("timer!==null")
    for effect in ["solid", "pulse", "two", "aurora", "rings", "spiral", "rainbow"]:
        t.select_option("#effect", effect)
    app.more("freeze"); assert t.evaluate("isStill(design)&&timer===null")
    t.click("#undo"); t.click("#pause"); assert t.evaluate("timer===null")
    t.click("#pause"); assert t.evaluate("timer!==null")
    after = app.device()
    assert (before["Reads"], before["Writes"]) == (after["Reads"], after["Writes"])
    window = windows_of(app.process.pid)[0]
    t.evaluate("window.seen=[];document.addEventListener('visibilitychange',()=>seen.push([document.hidden,timer===null]))")
    app.browser.close()                                # Playwright, conectado, finge que la página siempre se ve.
    user32.ShowWindow(window, 6); time.sleep(2)
    user32.ShowWindow(window, 9); time.sleep(1)
    t = app.connect()
    assert t.evaluate("seen") == [[True, True], [False, False]], t.evaluate("seen")

    app.tab("pantalla"); app.apply()
    app.browser.close()
    user32.ShowWindow(window, 6); time.sleep(3)
    user32.ShowWindow(window, 9); time.sleep(1)
    t = app.connect()
    assert app.state() == "En vivo: pantalla, color que destaca"
    t.click("#stop"); app.settled()
    assert app.device()["Live"] > 25, app.device()["Live"]

    # Una segunda copia cede el paso a la primera.
    second = subprocess.run([str(EXE), "--simulador", "--datos", str(app.data)], timeout=15)
    assert second.returncode == 0 and app.process.poll() is None
    app.close()


def dibujo(app):
    """El teclado dibujado: cada tecla enseña su color, recibe su clic y deja pasar la luz por sus letras."""
    t = app.open()
    check = """()=>{
      const [light,caps]=document.querySelectorAll('#board canvas'),bad=[];
      const read=(c,x,y)=>{const b=c.getBoundingClientRect();
        return c.getContext('2d').getImageData(Math.floor((x-b.left)/b.width*c.width),Math.floor((y-b.top)/b.height*c.height),1,1).data};
      for(const k of items){
        const r=k.b.getBoundingClientRect(),x=(r.left+r.right)/2,y=(r.top+r.bottom)/2,c=[...read(light,x,y)].slice(0,3);
        if('#'+c.map(v=>v.toString(16).padStart(2,'0')).join('')!==painter.lit(k.display).match(/\\d+/g).reduce((s,v)=>s+Number(v).toString(16).padStart(2,'0'),'#'))bad.push(k.code+' color');
        if(document.elementFromPoint(x,y)!==k.b)bad.push(k.code+' clic');
        let open=0;for(let i=r.left+2;i<r.right-2;i+=1)for(let j=y+r.height*.18;j<r.bottom-3;j+=1)if(read(caps,i,j)[3]<150)open++;
        if(open<15)bad.push(k.code+' letra');
      }
      return bad}"""
    assert t.evaluate("relief.length") == 80
    for size in [(1284, 781), (994, 601), (1900, 1000)]:
        t.set_viewport_size({"width": size[0], "height": size[1]}); time.sleep(.4)
        assert t.evaluate(check) == [], (size, t.evaluate(check))
        assert t.evaluate("(m=>m.scrollWidth-m.clientWidth)(document.querySelector('main'))") == 0
    t.click(".key[data-code=Space]", position={"x": 20, "y": 10})
    assert t.evaluate("design.fixed.Space") == "#ff182e" and t.evaluate(check) == []
    t.click("#undo")
    # Fuera de Diseños se ve otra cosa en las mismas teclas y un clic no edita.
    before = t.evaluate("JSON.stringify(design)")
    app.tab("efectos"); t.click("#list button[data-id='8']")
    if t.evaluate("playing"):
        t.click("#play")
    t.evaluate("presses=[]"); t.click(".key[data-code=KeyP]")
    assert t.evaluate("presses.map(([k])=>k.code)") == ["KeyP"] and t.evaluate(check) == []
    assert t.evaluate("getComputedStyle(items.find(k=>k.code==='KeyW').b,'::after').display") == "none"
    # Al cambiar el tamaño de la ventana, cada pestaña conserva sus luces.
    app.tab("pulsacion"); app.until("keys!==null"); app.settled()
    for name in ("pulsacion", "perfiles", "teclas", "probar"):
        app.tab(name); app.settled(); colors = t.evaluate("items.map(k=>k.display).join()"); t.set_viewport_size({"width": 1100, "height": 720}); time.sleep(.3)
        assert t.evaluate("items.map(k=>k.display).join()") == colors and not [b for b in t.evaluate(check) if "color" in b], name   # En Perfiles y Probar el dibujo no recibe clics.
        t.set_viewport_size({"width": 1284, "height": 781}); time.sleep(.2)
    app.tab("efectos")
    t.click("#list button[data-id='4']")
    assert t.evaluate("board.inert") and t.evaluate(check.replace("if(document.elementFromPoint(x,y)!==k.b)bad.push(k.code+' clic');", "")) == []
    heights = set()
    t.set_viewport_size({"width": 1284, "height": 781}); time.sleep(.2)
    for name in TABS:
        app.tab(name); app.settled(); heights.add(t.evaluate("board.getBoundingClientRect().height+' '+board.getBoundingClientRect().top"))
        for size in [(1284, 781), (994, 601), (1900, 1000)]:
            t.set_viewport_size({"width": size[0], "height": size[1]}); time.sleep(.15)
            assert t.evaluate("[...document.querySelectorAll('main,.deck,.deck section,footer,header')].filter(e=>e.scrollWidth-e.clientWidth>1).length") == 0, (name, size)
        t.set_viewport_size({"width": 1284, "height": 781}); time.sleep(.15)
    assert len(heights) == 1, heights                  # El teclado no salta al cambiar de pestaña.
    app.tab("disenos")
    assert t.evaluate("JSON.stringify(design)") == before and t.evaluate(check) == [] and app.device()["Writes"] == 0
    app.close()


def ventana(app):
    """La ventana mide lo mismo con cualquier escala de Windows y recuerda su sitio."""
    size = "[innerWidth,innerHeight,Math.round(devicePixelRatio*96)]"
    t = app.open()
    first, dpi = t.evaluate(size)[:2], t.evaluate(size)[2]
    room = t.evaluate("[screen.availWidth*.96,screen.availHeight*.96]")
    assert abs(first[0] - min(1284, room[0] - 16)) <= 4 and abs(first[1] - min(781, room[1] - 39)) <= 6, (first, room)
    app.close()
    path = app.sim / "ajustes.json"
    saved = json.loads(path.read_text("utf-8"))
    assert saved["window"]["dpi"] == dpi and not saved["window"]["maximized"]
    # Guardada por la versión 1.0, que no anotaba la escala, o en un monitor con otra: mismo tamaño aparente.
    for window in [{"x": 310, "y": 106, "width": 1300, "height": 820, "maximized": False},
                   {"x": 50, "y": 40, "width": 1950, "height": 1230, "maximized": False, "dpi": 144},
                   {"x": 9000, "y": 9000, "width": 1300, "height": 820, "maximized": False, "dpi": 96},
                   {"x": 0, "y": 0, "width": 1300, "height": 820, "maximized": False, "dpi": 0}]:
        path.write_text(json.dumps({**saved, "window": window}), "utf-8")
        t = app.open()
        assert all(abs(a - b) <= 2 for a, b in zip(t.evaluate(size)[:2], first)), (window, t.evaluate(size), first)
        app.close()
    own = {"x": 40, "y": 30, "width": 1110 * dpi // 96, "height": 700 * dpi // 96, "maximized": False, "dpi": dpi}
    path.write_text(json.dumps({**saved, "window": own}), "utf-8")
    app.open(); app.close()
    assert json.loads(path.read_text("utf-8"))["window"] == own


def problemas(app):
    """Sin teclado, varios, otro modelo, ocupado, modo sin vuelta, perfil distinto y respaldo dañado."""
    t = app.open()
    for changes, title in [({"Discovery": 0}, "Sin teclado"), ({"Discovery": 2}, "Hay más de un teclado"),
                           ({"Discovery": 3}, "Teclado no compatible"), ({"Discovery": 1, "Busy": True}, "El teclado está ocupado"),
                           ({"Busy": False, "Model": 27}, "Teclado no compatible"), ({"Model": 28, "Interference": True}, "El teclado está ocupado")]:
        app.device(**changes)
        assert app.check() == title, (title, app.state())
        for name in TABS:
            app.tab(name)
            assert t.is_disabled("#apply") and t.is_hidden("#restore") and t.is_hidden("#restoreKeys")
        app.tab("disenos")
    app.device(Interference=False); app.put_mode([20, 0, 4, 8, 1, 2, 3])
    assert app.check() == "No se puede copiar la luz actual" and t.is_disabled("#apply") and t.is_disabled("#apply")
    app.put_mode(ORIGINAL)
    assert app.check() == ORIGINAL_NAME
    # Cambia el estado con el aviso abierto: no se escribe.
    app.operate("#apply", confirm=False)
    app.device(Profile=1)
    t.click("#opConfirm"); t.wait_for_selector("#opCancel:enabled")
    assert "No se guardó nada" in t.inner_text("#opNote") and app.device()["Writes"] == 0
    t.click("#opCancel")
    # Cancelar anula el permiso.
    app.check(); app.operate("#apply", confirm=False)
    old = t.evaluate("permit"); t.click("#opCancel"); time.sleep(.3)
    r = t.evaluate("id=>call('teclado.guardar',{permiso:id,patron:4,colores:encode(pixels)})", old)
    assert "caducó" in r["problema"] and app.device()["Writes"] == 0
    # Con el respaldo de otro perfil y otra luz, o ilegible, no se cambia nada. Con la misma luz, el respaldo sirve también ahí.
    app.check(); app.save(); writes = app.device()["Writes"]; ours = app.mode()
    app.device(Profile=2); app.put_mode([4, 1, 3, 8, 1, 2, 3])
    assert app.check() == "La copia es de otro perfil" and t.is_disabled("#apply") and t.is_disabled("#restore")
    app.put_mode(ours); assert app.check() == "Tu foto 5" and t.is_enabled("#restore")
    app.device(Profile=1)
    path = app.sim / "Respaldos/activo.json"
    good = path.read_text("utf-8"); path.write_text("{", "utf-8")
    assert app.check() == "No se puede leer tu copia" and t.is_disabled("#apply")
    path.write_text(good, "utf-8")
    assert app.check() == "Tu foto 5" and app.device()["Writes"] == writes
    app.close()


def interrupciones(app):
    """Desconexión a mitad, relectura errónea y cierre durante la escritura."""
    t = app.open()
    app.device(UnplugAtWrite=4)
    assert app.save() == "No se sabe si funcionó"
    assert app.files("Respaldos") == ["activo.json"] and t.is_disabled("#apply") and t.is_disabled("#apply")
    app.device(Discovery=1)
    assert app.check() == ORIGINAL_NAME and "Ya es la luz de antes" in t.inner_text("#stateText")
    assert app.operate("#restore") == "Volvió la luz de antes" and app.files("Respaldos") == []
    app.device(CorruptReads=True, Writes=0)
    assert app.save() == "No se sabe si funcionó" and app.mode() == ORIGINAL
    app.device(CorruptReads=False)
    app.check()
    assert app.operate("#restore") == "Volvió la luz de antes" and not any(app.picture())
    app.operate("#apply", confirm=False)
    t.click("#opConfirm"); app.until("$('opProgress').querySelector('span').textContent.startsWith('Enviando')")
    app.close(expect_exit=False); time.sleep(.3)       # Cerrar a mitad no interrumpe.
    assert app.process.poll() is None and "Espera" in t.inner_text("#opResult")
    t.wait_for_selector("#opCancel:enabled")
    assert t.inner_text("#opTitle") == "Listo, ya está en tu teclado"
    t.click("#opCancel")
    app.close()


def cambiar_imagen(app):
    """Sustituir la imagen por otra y volver tras elegir otro efecto fuera de la aplicación."""
    t = app.open()
    app.save()
    target = app.picture()
    t.click("#designs [data-id=':animado']")
    app.operate("#apply", confirm=False)
    assert "que guardaste antes" in t.inner_text("#opList")
    t.evaluate("$('opPhase').value=70;preview()")
    expected = t.evaluate("items.map((k,i)=>[k.slot,[...pixels.slice(i*3,i*3+3)]])")
    t.click("#opConfirm"); t.wait_for_selector("#opCancel:enabled"); t.click("#opCancel")
    picture = app.picture()
    assert picture != target and all(picture[n * 3:n * 3 + 3] == c for n, c in expected)
    assert json.loads((app.sim / "Respaldos/activo.json").read_text("utf-8"))["mode"] == ORIGINAL
    app.put_mode([4, 1, 3, 8, 1, 2, 3])
    assert app.check() == "Onda, arcoíris" and "La elegiste con el teclado" in t.inner_text("#stateText")
    app.operate("#restore", confirm=False)
    assert t.is_visible("#opChoice") and t.is_checked("#opKeep"); t.check("#opOriginal")
    t.click("#opConfirm"); t.wait_for_selector("#opCancel:enabled"); t.click("#opCancel")
    assert app.mode() == ORIGINAL and not any(app.picture())
    app.close()


def memoria(app):
    """Las cinco imágenes: ver, traer al editor, mostrar, guardar encima de otra y recuperarla. Y el respaldo del editor web."""
    t = app.open()
    mine = [0] * 378
    for slot in (14, 9, 15, 21, 27):
        mine[slot * 3:slot * 3 + 3] = [0, 80, 255]
    app.put_picture(3, mine); app.check()
    app.tab("memoria")
    assert t.locator("#list small").all_inner_texts() == ["No se cambia", "Vacía", "Guardada", "Vacía", "Vacía"]
    assert t.is_disabled("#apply") and t.is_disabled("#memEdit") and t.is_enabled("#memStore")
    t.click("#list button:nth-child(1)")
    assert t.is_disabled("#memStore") and t.is_enabled("#apply")
    t.click("#memEdit")
    assert t.evaluate("tab") == "disenos" and t.evaluate("design.fixed.KeyW+design.fixed.KeyA+design.fixed.KeyF") == "#ff5050#ff5050#000000"
    assert t.evaluate("toLight(design.fixed.KeyW)") == "#ff1414"
    levels = t.evaluate("Array.from({length:256},(_,v)=>parseInt(toLight(fromLight(hex([v,v,v]))).slice(1,3),16))")
    assert levels[0] == 0 and levels[255] == 255 and all(abs(a - b) <= 1 for a, b in enumerate(levels))
    t.click("#undo")
    app.tab("memoria")
    assert app.apply() == "Tu foto 1" and app.mode()[:4] == [13, 4, 4, 0] and app.device()["Writes"] == 1

    t.click("#list button:nth-child(3)")
    app.operate("#memStore", confirm=False)
    assert t.is_disabled("#opSlots button:nth-child(1)") and t.get_attribute("#opSlots button:nth-child(3)", "aria-checked") == "true"
    assert "ya tiene algo" in t.inner_text("#opList")
    t.click("#opConfirm"); t.wait_for_selector("#opCancel:enabled")
    assert "foto 3" in t.inner_text("#opNote"); t.click("#opCancel")
    assert app.picture(3) != mine and any(app.picture(3)) and app.state() == "Tu foto 3"
    assert t.inner_text("#list button:nth-child(3) small") == "Se ve ahora" and "con otra foto" in t.inner_text("#memBackup")
    assert app.operate("#restore") == "Volvió la luz de antes" and app.picture(3) == mine and app.mode() == ORIGINAL

    # Imagen puesta por el editor web o por EITO RGB 1.1: su respaldo permite volver.
    target = [0] * 378
    for slot, c in t.evaluate("ledsOf(presets.get(':fijo')[1]())"):
        target[slot * 3:slot * 3 + 3] = light(c)
    app.put_picture(5, target); app.put_mode([13, 4, 4, 64, 0, 200, 200])
    app.check()
    web = json.dumps({"format": "eito-r82-2844-0507/1", "profile": 1, "mode": ORIGINAL, "pic": [0] * 378, "target": target})
    t.evaluate("text=>{importFiles([{nombre:'EITO-respaldo-iluminacion',texto:text}])}", web)
    t.click("#question .primary")
    app.until("!$('restore').hidden&&!$('restore').disabled")
    assert app.operate("#restore") == "Volvió la luz de antes" and app.mode() == ORIGINAL and not any(app.picture())
    app.close()


def seguridad(app):
    """Sin navegación, red ni operaciones fuera de la lista."""
    t = app.open()
    t.evaluate("location.href='https://example.com/'"); time.sleep(.6)
    assert t.url == "https://eito-rgb.invalid/app.html"
    assert t.evaluate("window.open('https://example.com/')===null")
    assert t.evaluate("fetch('https://example.com/').then(()=>true,()=>false)") is False
    assert t.evaluate("new Promise(r=>{const i=new Image();i.onload=()=>r(true);i.onerror=()=>r(false);i.src='https://example.com/a.png'})") is False
    assert t.evaluate("(()=>{try{return typeof chrome.webview.hostObjects.sync.nada}catch{return 'denegado'}})()") != "object"
    reject = "([op,d])=>call(op,d).then(()=>'aceptada',e=>e.message)"
    zero = "00000000-0000-0000-0000-000000000000"
    good = base64.b64encode(bytes([9] * 240)).decode()
    short = base64.b64encode(bytes([9] * 237)).decode()
    effect = {"id": 4, "velocidad": 2, "brillo": 4, "opcion": 0, "color": None}
    music = {"tipo": "musica", "estilo": "barras", "color": None, "sensibilidad": 1, "brillo": 4}
    screen = {"tipo": "pantalla", "estilo": "destaca", "pantalla": None, "viveza": .5, "suavidad": .5, "brillo": 1}
    keys = lambda slot, *values: {"teclas": {slot: list(values)}}
    esc, nothing = [0, 0, 41, 0], [0] * 4
    tap, macro = [[4, 1, 30], [4, 0, 30]], lambda *pasos, veces=1: {"veces": veces, "pasos": list(pasos)}
    for op, data in [("hid.enviar", {"bytes": [15]}), ("teclado.guardar", {"permiso": zero, "patron": 4, "colores": short}),
                     ("teclado.guardar", {"permiso": zero, "patron": 0, "colores": good}),
                     ("teclado.guardar", {"permiso": zero, "patron": 5, "colores": good}),
                     *[("teclado.efecto", {**effect, **bad}) for bad in ({"id": 13}, {"id": 21}, {"id": 22}, {"id": 0}, {"velocidad": 5}, {"brillo": -1},
                                                                         {"opcion": 4}, {"color": "#ffff+1"}, {"id": 3, "color": "#ff0000"})],
                     ("teclado.mostrar", {"patron": 5}), ("teclado.mostrar", {"patron": -1}),
                     *[("vivo.empezar", bad) for bad in ({"tipo": "bytes"}, {"tipo": "diseno"}, {**music, "estilo": "eito"}, {**music, "brillo": 5}, {**music, "color": "rojo"},
                                                         {**screen, "viveza": 7}, {**screen, "estilo": "completa"})],
                     *[("teclas.ajustar", bad) for bad in ({"teclas": {}}, keys("10", 90, 90, 0, 0, 0, 0, 60, -1), keys("14", 90, 90, 0, 0, 0, 0, 60), keys("x", 90, 90, 0, 0, 0, 0, 60, -1))],
                     *[("teclas.asignar", bad) for bad in (keys("14", 9, 0, 8, 0, *nothing, 0, 0), keys("14", 0, 0, 300, 0, *nothing, 0, 0), keys("10", *esc, *nothing, 0, 0), keys("14", *esc),
                                                           keys("14", *esc, *nothing, 2, 0), keys("14", *esc, *nothing, 7, 0), keys("14", *esc, *esc, 0, 0), keys("14", *esc, *esc, 3, 5),
                                                           keys("14", *nothing, *nothing, 4, 0), keys("14", *esc, *nothing, 259, 200))],
                     ("teclas.restaurar", {"que": "todo"}),
                     *[("teclas.fn", bad) for bad in ({"teclas": {}}, keys("10", *esc), keys("14", *esc, 0), keys("14", 0, 0, 300, 0), keys("14", 0, 0, -1, 0), keys("x", *esc))],
                     *[("teclado.perfil", {"perfil": bad}) for bad in (0, 5, -1, "2", 1.5, None)], ("teclado.perfil", {}),
                     *[("teclado.frecuencia", {"veces": bad}) for bad in (0, -1, 3000, 16000, "1000", None)],
                     *[("macros.guardar", {"macros": bad}) for bad in ({}, {"8": macro(*tap)}, {"-1": macro(*tap)}, {"x": macro(*tap)}, {"0": macro(*tap, veces=0)}, {"0": macro(*tap, veces=1001)}, {"0": macro()},
                                                                   {"0": {"veces": 1}}, {"0": macro([4, 1, 30])}, {"0": macro([4, 0, 30])}, {"0": macro([4, 1, 30], *tap)}, {"0": macro([300, 1, 30], [300, 0, 30])},
                                                                   {"0": macro([0, 1, 30], [0, 0, 30])}, {"0": macro([245, 1, 30], [245, 0, 30])}, {"0": macro([4, 1, -1], [4, 0, 30])}, {"0": macro([4, 1, 60001], [4, 0, 30])},
                                                                   {"0": macro(*tap * 63)}, {"0": macro(4)}, {"0": 5})],
                     *[("programas.agregar", bad) for bad in ({"id": "C:\\Windows\\System32\\cmd.exe", "primera": 0}, {"id": "", "primera": 0}, {"id": None, "primera": 0},
                                                             {"primera": 0}, {"id": "x"}, {"id": "x", "primera": 12}, {"id": "x", "primera": -1})],
                     ("programas.buscar", {}), ("programas.buscar", {"primera": 12}),
                     *[("programas.quitar", {"nombre": bad}) for bad in ("", "..\\..\\ajustes", "a/b", "C:x", "x" * 81, None, 3)],
                     ("ajustes.pagina", {"texto": "x" * 4001}),
                     ("perfil.guardar", {"nombre": "x", "texto": "{}", "reemplazar": True}),
                     ("perfil.guardar", {"nombre": "a\nb", "texto": json.dumps(t.evaluate("design")), "reemplazar": True}),
                     ("respaldo.importar", {"texto": "{}"})]:
        assert t.evaluate(reject, [op, data]) != "aceptada", (op, data)
    assert "caducó" in t.evaluate("d=>call('teclado.guardar',d)", {"permiso": zero, "patron": 4, "colores": good})["problema"]
    t.evaluate("$('apply').click();$('stop').click();$('restoreKeys').click();$('opConfirm').click()")   # Un clic simulado por código no cuenta.
    t.evaluate("d=>call('vivo.cambiar',d)", music); time.sleep(.5)               # Cambiar nunca empieza la luz en vivo.
    for op, data in [("teclas.ajustar", keys("14", 5, 5, 0, 0, 0, 0, 60, -1)), ("teclas.ajustar", keys("14", 90, 90, 0, 0, 0, 0, 60, 15)),
                     ("teclas.ajustar", keys("14", 90, 90, 0, 0, 0, 0, 60, 300)), ("teclas.asignar", keys("59", *esc, *nothing, 0, 0))]:   # Fuera de límites, media pareja de SnapKey y la tecla Fn.
        assert t.evaluate("([op,d])=>call('teclas.consultar').then(()=>call(op,d))", [op, data])["problema"]
    # Con lo de Fn ya leído: la tecla Fn, y acciones que la aplicación no ofrece o que solo valen en la suya.
    for op, data in [("teclas.fn", keys("59", *esc)), ("teclas.fn", keys("14", 1, 0, 1, 0)), ("teclas.fn", keys("14", 10, 2, 0, 0)),
                     ("teclas.fn", keys("14", 9, 0, 8, 0)), ("teclas.fn", keys("14", 9, 3, 0, 0)), ("teclas.fn", keys("14", 2, 131, 0, 0)),
                     ("teclas.asignar", keys("14", 2, 130, 0, 0, *nothing, 0, 0)), ("teclas.asignar", keys("14", *esc, 2, 129, 0, 0, 3, 500))]:
        assert t.evaluate("([op,d])=>call('teclas.consultar').then(()=>call(op,d)).then(r=>r.problema??'aceptada',e=>e.message)", [op, data]) != "aceptada", (op, data)
    for name, clicks in (("macros", "tapMacro(items[20])"), ("perfiles", "$('peRate').value='1000';$('peRate').onchange();$('peRateSave').click();$('list').children[1].click()")):
        app.tab(name); app.settled(); t.evaluate(clicks + ";$('apply').click();$('restoreKeys').click()"); time.sleep(.3)   # Tampoco aquí cuenta.
        assert t.is_enabled("#apply") and t.is_hidden("#question") and app.device()["Writes"] == 0, name
        t.evaluate("$('keysDiscard').click()")
    app.tab("disenos")
    # Fuera de la carpeta de perfiles no se escribe, ni con nombres con rutas.
    t.evaluate("call('perfil.guardar',{nombre:'..\\\\..\\\\fuera',texto:JSON.stringify(design),reemplazar:false})")
    assert app.files("Perfiles") == ["..%5C..%5Cfuera.json"] and not list(app.data.parent.glob("fuera*"))
    assert app.device()["Writes"] == 0 and app.device()["Live"] == 0 and app.files("Respaldos") == [] and app.state() == ORIGINAL_NAME and not list((app.sim / "Programas").glob("*"))
    # Pasos con números de menos: se rechazan como lo demás, sin error de la aplicación ni una espera sin fin.
    for bad in ([4, 1], []):
        r = t.evaluate("d=>Promise.race([call('macros.guardar',d).then(()=>'aceptada',e=>e.message),new Promise(r=>setTimeout(()=>r('sin respuesta'),5000))])", {"macros": {"0": macro(bad)}})
        assert "no es válida" in r, (bad, r)
    app.close()


# Los más largos primero. Se puede elegir: e2e.py "ruta" disenos seguridad
GROUPS = [en_vivo_interrumpido, perfiles, perfiles_listos, probar, macros, fn_y_laptop, programas, efectos, en_vivo, musica_y_pantalla, movimiento, pintar,
          pulsacion, ajustes_y_snapkey, doble_funcion, teclas, animacion_y_minimizar, disenos, interrupciones, ventana, memoria, problemas,
          guardar_y_volver, cambiar_imagen, archivos, dibujo, seguridad]
GROUPS = [g for g in GROUPS if not sys.argv[2:] or g.__name__ in sys.argv[2:]]


def run(index):
    app, start = App(9340 + index), time.time()
    try:
        GROUPS[index](app)
        return True, f"OK    {GROUPS[index].__name__} ({time.time() - start:.0f} s). {GROUPS[index].__doc__}"
    except Exception:
        return False, f"FALLO {GROUPS[index].__name__}\n{traceback.format_exc()}"
    finally:
        app.finish()


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    with concurrent.futures.ProcessPoolExecutor(4) as pool:
        results = list(pool.map(run, range(len(GROUPS))))
    for _, text in results:
        print(text)
    sys.exit(not all(ok for ok, _ in results))
