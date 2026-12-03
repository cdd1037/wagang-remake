"""Load the original dialog templates without running game code."""
import ctypes as c
from ctypes import wintypes as w
from pathlib import Path

u, k, cc = c.windll.user32, c.windll.kernel32, c.windll.comctl32
ptr = c.c_void_p
callback = c.WINFUNCTYPE(c.c_ssize_t, w.HWND, w.UINT, w.WPARAM, w.LPARAM)

def bind(dll, name, args, result):
    function = getattr(dll, name)
    function.argtypes = args
    function.restype = result
    return function

load = bind(k, "LoadLibraryExW", [w.LPCWSTR, w.HANDLE, w.DWORD], w.HMODULE)
find = bind(k, "FindResourceW", [w.HMODULE, ptr, ptr], w.HANDLE)
get = bind(k, "LoadResource", [w.HMODULE, w.HANDLE], w.HANDLE)
lock = bind(k, "LockResource", [w.HANDLE], ptr)
create = bind(u, "CreateDialogIndirectParamW", [w.HINSTANCE, ptr, w.HWND, callback, w.LPARAM], w.HWND)
item = bind(u, "GetDlgItem", [w.HWND, c.c_int], w.HWND)
send = bind(u, "SendMessageW", [w.HWND, w.UINT, w.WPARAM, w.LPARAM], w.LPARAM)
style = bind(u, "GetWindowLongW", [w.HWND, c.c_int], w.LONG)
show = bind(u, "ShowWindow", [w.HWND, c.c_int], w.BOOL)
visible = bind(u, "IsWindowVisible", [w.HWND], w.BOOL)
focus = bind(u, "GetFocus", [], w.HWND)
set_focus = bind(u, "SetFocus", [w.HWND], w.HWND)
control_id = bind(u, "GetDlgCtrlID", [w.HWND], c.c_int)
is_dialog_message = bind(u, "IsDialogMessageW", [w.HWND, c.POINTER(w.MSG)], w.BOOL)
get_rect = bind(u, "GetWindowRect", [w.HWND, c.POINTER(w.RECT)], w.BOOL)
destroy = bind(u, "DestroyWindow", [w.HWND], w.BOOL)

class Header(c.Structure):
    _fields_ = [("hwnd", w.HWND), ("id", w.WPARAM), ("code", c.c_int)]

commands, notifications = [], []

@callback
def procedure(hwnd, message, wparam, lparam):
    if message == 0x111:
        commands.append(wparam & 0xffff)
    if message == 0x4e:
        notifications.append(c.cast(lparam, c.POINTER(Header)).contents.code)
    return message == 0x110

def probe(resource_id, module):
    template = lock(get(module, find(module, resource_id, 5)))
    assert template
    dialog = create(None, template, None, procedure, 0)
    assert dialog
    show(dialog, 5)
    view = item(dialog, 1487)
    header = send(view, 0x101f, 0, 0)
    area = w.RECT()
    get_rect(header, c.byref(area))
    print("header raw height", area.bottom - area.top)
    print(resource_id, "style", hex(style(view, -16)), "header visible", bool(visible(header)),
          "template row count", send(view, 0x1004, 0, 0), "initial focus", control_id(focus()))
    for key in [9, 13, 27]:
        set_focus(view)
        commands.clear()
        notifications.clear()
        message = w.MSG()
        message.hWnd, message.message, message.wParam = view, 0x100, key
        handled = is_dialog_message(dialog, c.byref(message))
        if not handled:
            send(view, 0x100, key, 0)
        print("key", key, "dialog consumed", bool(handled), "commands", commands, "notifications", notifications, "focus", control_id(focus()))
    destroy(dialog)

cc.InitCommonControls()
original = Path(__file__).resolve().parents[4] / "game/wagan.wa"
module = load(str(original), None, 2)
assert module
for resource in (337, 338):
    probe(resource, module)

