import ctypes as c
from ctypes import wintypes as w
from pathlib import Path

u = c.windll.user32
k = c.windll.kernel32
p = c.c_void_p
dialog_proc = c.WINFUNCTYPE(c.c_ssize_t, w.HWND, w.UINT, w.WPARAM, w.LPARAM)

def bind(dll, name, args, ret):
    f = getattr(dll, name)
    f.argtypes = args
    f.restype = ret
    return f

load = bind(k, 'LoadLibraryExW', [w.LPCWSTR, w.HANDLE, w.DWORD], w.HMODULE)
find = bind(k, 'FindResourceW', [w.HMODULE, p, p], w.HANDLE)
get = bind(k, 'LoadResource', [w.HMODULE, w.HANDLE], w.HANDLE)
lock = bind(k, 'LockResource', [w.HANDLE], p)
make = bind(u, 'CreateDialogIndirectParamW', [w.HINSTANCE, p, w.HWND, dialog_proc, w.LPARAM], w.HWND)
item = bind(u, 'GetDlgItem', [w.HWND,c.c_int], w.HWND)
send = bind(u, 'SendMessageW', [w.HWND,w.UINT,w.WPARAM,w.LPARAM], w.LPARAM)
focus = bind(u, 'GetFocus', [], w.HWND)
set_focus = bind(u, 'SetFocus', [w.HWND], w.HWND)
ctrl_id = bind(u, 'GetDlgCtrlID', [w.HWND], c.c_int)
show = bind(u, 'ShowWindow', [w.HWND,c.c_int], w.BOOL)
is_dialog_message = bind(u, 'IsDialogMessageW', [w.HWND,c.POINTER(w.MSG)], w.BOOL)

commands = []
@dialog_proc
def proc(hwnd, msg, a, b):
    if msg == 0x111:
        commands.append(a & 0xffff)
    return msg == 0x110

module = load(str(Path('game/wagan.wa').resolve()), None, 2)
name = c.create_unicode_buffer('KANKYOU')
template = lock(get(module, find(module, c.addressof(name), 5)))
assert template
hwnd = make(None, template, None, proc, 0)
assert hwnd
show(hwnd, 5)
bgm = item(hwnd, 1036)
combo = item(hwnd, 1488)
print('initial focus', ctrl_id(focus()))
send(bgm, 0x201, 1, 0x00030003)
send(bgm, 0x202, 0, 0x00030003)
print('mouse toggles BGM', send(bgm, 0xF0, 0, 0), 'focus', ctrl_id(focus()))
for label in ['花色１','无']:
    s = c.create_unicode_buffer(label)
    send(combo, 0x143, 0, c.addressof(s))
set_focus(combo)
send(combo, 0x14F, 1, 0)
print('combo expanded', send(combo, 0x157, 0, 0))
msg = w.MSG()
msg.hWnd, msg.message, msg.wParam = combo, 0x100, 27
handled_first = is_dialog_message(hwnd, c.byref(msg))
print('first Escape handled', handled_first, 'combo expanded', send(combo, 0x157, 0, 0), 'WM_COMMAND ids', commands)
handled_second = is_dialog_message(hwnd, c.byref(msg))
print('second Escape handled', handled_second, 'combo expanded', send(combo, 0x157, 0, 0), 'WM_COMMAND ids', commands)
u.DestroyWindow(hwnd)
