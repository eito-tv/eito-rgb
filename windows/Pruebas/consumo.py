"""Mide arranque, memoria y procesador del ejecutable con el teclado simulado. Tarda alrededor de un minuto.

    python windows/Pruebas/consumo.py ["ruta\\EITO RGB.exe"] [ventana | vivo]

La memoria es el conjunto de trabajo privado de la app y sus procesos WebView2. 100 % = un núcleo lógico.
Con el teclado real hay que sumar lo que cueste el USB, que aquí no se mide.
"""
import json, subprocess, sys, time
import e2e

SHELL = r"""$p=@(%d);$all=Get-CimInstance Win32_Process -Property ProcessId,ParentProcessId
do{$n=$p.Count;$p+=@($all|?{$_.ParentProcessId -in $p -and $_.ProcessId -notin $p}|%%{$_.ProcessId})}while($p.Count -ne $n)
$c=(Get-Process -Id $p -ErrorAction SilentlyContinue|%%{$_.TotalProcessorTime.TotalSeconds}|Measure-Object -Sum).Sum
$m=(Get-CimInstance Win32_PerfRawData_PerfProc_Process -Property IDProcess,WorkingSetPrivate|?{$_.IDProcess -in $p}|Measure-Object WorkingSetPrivate -Sum).Sum
@{n=$p.Count;cpu=$c;mb=$m/1MB;t=[DateTime]::UtcNow.Ticks/1e7}|ConvertTo-Json -Compress"""


def sample(pid):
    out = subprocess.run(["powershell", "-NoProfile", "-Command", SHELL % pid], capture_output=True, text=True).stdout
    return json.loads(out)


def measure(app, name, seconds=8, settle=8):
    app.browser.close()                                # Sin el depurador conectado, que altera la medida.
    time.sleep(settle)                                 # Deja pasar la cola del arranque.
    a = sample(app.process.pid); time.sleep(seconds); b = sample(app.process.pid)
    print(f"{name:<28} {100 * (b['cpu'] - a['cpu']) / (b['t'] - a['t']):5.1f} % de un núcleo   {b['mb']:5.0f} MB   {b['n']} procesos")


def window_only(app):
    for run in ("Primer arranque", "Segundo arranque"):
        start = time.time(); t = app.open(wait=False); print(f"{run}: {time.time() - start:.1f} s hasta poder editar")
        app.settled()
        if run[0] == "P": app.close()
    measure(app, "Imagen fija, en reposo")
    t = app.connect(); t.click("#designs [data-id=':animado']")
    if not t.evaluate("running"): t.click("#pause")
    measure(app, "Animando la vista previa", settle=3)
    window = e2e.windows_of(app.process.pid)[0]
    e2e.user32.ShowWindow(window, 6)
    measure(app, "Minimizada con animación", settle=4)
    e2e.user32.ShowWindow(window, 9); time.sleep(1); app.connect()


def live(app):
    t = app.open(); window = e2e.windows_of(app.process.pid)[0]
    for tab, name in (("musica", "música"), ("pantalla", "pantalla"), ("movimiento", "movimiento")):
        app.tab(tab)
        app.apply()
        if tab == "musica": measure(app, "En vivo: música, a la vista", settle=6)
        e2e.user32.ShowWindow(window, 6)
        measure(app, f"En vivo: {name}, minimizada", settle=4)
        e2e.user32.ShowWindow(window, 9); time.sleep(1); t = app.connect()
    t.click("#stop"); app.settled()


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    for n, part in enumerate((window_only, live)):
        if sys.argv[2:] not in ([], [("ventana", "vivo")[n]]): continue
        app = e2e.App(9395 + n)
        try:
            part(app)
            app.close(); time.sleep(2)
            left = subprocess.run(["powershell", "-NoProfile", "-Command", "@(Get-CimInstance Win32_Process -Filter \"Name='msedgewebview2.exe'\"|?{$_.CommandLine -like '*%s*'}).Count" % app.data.name], capture_output=True, text=True).stdout.strip()
            print("Procesos que quedan al cerrar:", left)
        finally:
            app.finish()
