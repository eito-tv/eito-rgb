"""Diagnóstico local del R82 HE en Windows. Sin dependencias, sin ajustes HID."""
import argparse
import ctypes as c
from ctypes import wintypes as w
import time

def api(dll, name, result, *args):
    fn = getattr(dll, name)
    fn.argtypes, fn.restype = args, result
    return fn

def require(ok):
    if not ok:
        raise RuntimeError("Windows no confirmó la operación HID. Cierra otros controladores.")

def inspect(query=False):
    cm, hid, win = (c.WinDLL(lib, use_last_error=True) for lib in ("cfgmgr32", "hid", "kernel32"))
    ptr = c.c_void_p
    guid, size = c.create_string_buffer(16), w.ULONG()
    api(hid, "HidD_GetHidGuid", None, ptr)(guid)
    count = api(cm, "CM_Get_Device_Interface_List_SizeW", w.DWORD, ptr, ptr, ptr, w.ULONG)
    listing = api(cm, "CM_Get_Device_Interface_ListW", w.DWORD, ptr, ptr, ptr, w.ULONG, w.ULONG)
    require(count(c.byref(size), guid, None, 0) == 0)
    paths = c.create_unicode_buffer(size.value)
    require(listing(guid, None, paths, size, 0) == 0)
    targets = [p for p in paths[:].split("\0")
               if p.lower().startswith(r"\\?\hid#vid_3151&pid_502d&mi_02#")]
    if len(targets) != 1:
        raise RuntimeError("Se necesita un único R82 HE por USB en MI_02.")
    create = api(win, "CreateFileW", w.HANDLE, w.LPCWSTR, w.DWORD, w.DWORD, ptr, w.DWORD, w.DWORD, ptr)
    handle = create(targets[0], 0xc0000000 if query else 0, 3, None, 3, 0, None)
    require(handle != w.HANDLE(-1).value)
    try:
        attrs = (w.USHORT * 6)()
        attrs[0] = c.sizeof(attrs)
        require(api(hid, "HidD_GetAttributes", c.c_ubyte, w.HANDLE, ptr)(handle, attrs))
        product = c.create_unicode_buffer(128)
        require(api(hid, "HidD_GetProductString", c.c_ubyte, w.HANDLE, ptr, w.ULONG)(
            handle, product, c.sizeof(product)))
        require(product.value.strip().upper() == "R82HE" and attrs[2:5] == [0x3151, 0x502d, 0x0507])
        info, caps = ptr(), (w.USHORT * 32)()
        require(api(hid, "HidD_GetPreparsedData", c.c_ubyte, w.HANDLE, ptr)(handle, c.byref(info)))
        try:
            require(api(hid, "HidP_GetCaps", w.LONG, ptr, ptr)(info, caps) == 0x110000)
        finally:
            api(hid, "HidD_FreePreparsedData", c.c_ubyte, ptr)(info)
        require(caps[:2] == [2, 0xffff] and caps[4] == 65)
        print("R82HE · 3151:502D · REV 0507 · MI_02 · FFFF:0002 · Feature 64 + ID")
        if query:
            lighting(hid, handle)
    finally:
        api(win, "CloseHandle", w.BOOL, w.HANDLE)(handle)

def lighting(hid, handle):
    # Las solicitudes GET del fabricante se transportan en un SET_REPORT.
    # Lista cerrada. Nunca se envían ajustes, colores ni datos del usuario.
    send, receive = (api(hid, "HidD_"+name+"Feature", c.c_ubyte, w.HANDLE, c.c_void_p, w.ULONG)
                     for name in ("Set", "Get"))
    def read(cmd, pattern=None, page=None):
        require(cmd in (0x8f, 0x84, 0x87, 0x8c))
        packet = (c.c_ubyte * 65)()
        packet[1], packet[8] = cmd, 255-cmd
        if cmd == 0x8c:
            require(pattern in (0, 4) and page in range(6))
            packet[2:5] = [pattern, 255, page]
            packet[8] = (255 - sum(packet[1:8])) & 255
        time.sleep(.08)
        require(send(handle, packet, 65))
        time.sleep(.08)
        data = (c.c_ubyte * 65)()
        require(receive(handle, data, 65))
        require(data[0] == 0 and (cmd == 0x8c or data[1] == cmd) and (cmd == 0x84 or bytes(data) != bytes(packet)))
        return bytes(data[1:])
    data = read(0x8f)
    require(int.from_bytes(data[1:5], "little") == 2844 and data[7:9] == b"\x07\x05")
    print(f"ID 2844 · V0507 · LightSync [11] = {data[11]} (GearHub comprueba si es 1)")
    profile_data = read(0x84)  # El perfil 1 puede ser idéntico a la solicitud.
    require(sum(profile_data[:8]) % 256 == 255)
    profile = profile_data[1]
    require(profile < 4)
    print(f"Perfil {profile+1} (índice {profile})")
    led = read(0x87)
    print(f"Modo {led[1]} · parámetros RGB brutos {led[:9].hex(' ')}")

    def picture(pattern):
        return b"".join(read(0x8c, pattern, i) for i in range(6))[:378]
    pics = [picture(0), picture(4)]
    for index, pic in zip((0, 4), pics):
        colors = [pic[i:i+3] for i in range(0,378,3)]
        print(f"Patrón {index+1} · {len(set(colors))} colores · W A S D", *(colors[n].hex() for n in (14,9,15,21)))
    print("Patrones 1 y 5 distintos", pics[0] != pics[1])
    print("Relectura de patrón 5 idéntica", picture(4) == pics[1])

if __name__ == "__main__":
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("--consultar", action="store_true", help="Solicitar ID, perfil, iluminación y patrones 1 y 5 por HID")
    try:
        inspect(args.parse_args().consultar)
    except (RuntimeError, OSError) as exc:
        raise SystemExit(str(exc)) from None


