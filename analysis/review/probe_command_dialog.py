"""Measure the unshown Win32 command template on this machine, without starting the game."""

import ctypes as c
from ctypes import wintypes as w
import json
from pathlib import Path


def bind(library, name, result, *arguments):
    fn = getattr(library, name)
    fn.restype = result
    fn.argtypes = arguments
    return fn


def measure_template(resource_id, control_ids):
    engine = Path(__file__).resolve().parents[2] / "game" / "wagan.wa"
    kernel = c.WinDLL("kernel32", use_last_error=True)
    user = c.WinDLL("user32", use_last_error=True)
    load = bind(kernel, "LoadLibraryExW", w.HMODULE, w.LPCWSTR, w.HANDLE, w.DWORD)
    free = bind(kernel, "FreeLibrary", w.BOOL, w.HMODULE)
    create = bind(user, "CreateDialogParamW", w.HWND, w.HMODULE, c.c_void_p, w.HWND, c.c_void_p, w.LPARAM)
    destroy = bind(user, "DestroyWindow", w.BOOL, w.HWND)
    child = bind(user, "GetDlgItem", w.HWND, w.HWND, c.c_int)
    client = bind(user, "GetClientRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
    window = bind(user, "GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
    to_client = bind(user, "ScreenToClient", w.BOOL, w.HWND, c.POINTER(w.POINT))
    dpi = bind(user, "GetDpiForWindow", w.UINT, w.HWND)
    module = load(str(engine), None, 2)  # LOAD_LIBRARY_AS_DATAFILE
    if not module:
        raise c.WinError(c.get_last_error())
    try:
        # The templates measured here lack WS_VISIBLE; no game procedure is loaded.
        dlg = create(module, resource_id, None, None, 0)
        if not dlg:
            raise c.WinError(c.get_last_error())
        try:
            area = w.RECT()
            outer = w.RECT()
            if not client(dlg, c.byref(area)) or not window(dlg, c.byref(outer)):
                raise c.WinError(c.get_last_error())
            result = dict(dpi=dpi(dlg), client_px=[area.right, area.bottom],
                          window_px=[outer.right - outer.left, outer.bottom - outer.top], controls=[])
            for cid in control_ids:
                hwnd = child(dlg, cid)
                rect = w.RECT()
                if not hwnd or not window(hwnd, c.byref(rect)):
                    raise c.WinError(c.get_last_error())
                point = w.POINT(rect.left, rect.top)
                if not to_client(dlg, c.byref(point)):
                    raise c.WinError(c.get_last_error())
                result["controls"].append(dict(id=cid, xy=[point.x, point.y],
                                              size=[rect.right - rect.left, rect.bottom - rect.top]))
            return result
        finally:
            destroy(dlg)
    finally:
        free(module)


if __name__ == "__main__":
    print(json.dumps(measure_template(279, [0x507, 0x50a, 0x50d, 0x508, 0x50c, 0x509, 0x50b, 2])))
