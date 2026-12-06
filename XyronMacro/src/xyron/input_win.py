"""Captura e inyección de entrada usando la API nativa de Windows.

No se usan dependencias de terceros para los hooks: se registran hooks
de bajo nivel (WH_KEYBOARD_LL / WH_MOUSE_LL) en un hilo dedicado y se
inyecta entrada con SendInput.  Todo funciona en la sesión del usuario,
sin servicio, sin elevación y sin procesos ocultos.
"""

from __future__ import annotations

import ctypes
import sys
import time
from ctypes import wintypes
from typing import Callable

from PySide6.QtCore import QThread, Signal

from .keys import EXTENDED_VKS, mouse_data_to_id, vk_for, vk_to_id

IS_64BIT = ctypes.sizeof(ctypes.c_void_p) == 8
ULONG_PTR = ctypes.c_ulonglong if IS_64BIT else ctypes.c_ulong
LRESULT = ctypes.c_ssize_t

user32 = ctypes.WinDLL("user32", use_last_error=True)
kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
# Sin estos restype, ctypes trunca punteros de 64 bits y SetWindowsHookEx
# falla con ERROR_MOD_NOT_FOUND (126).
kernel32.GetModuleHandleW.restype = ctypes.c_void_p
user32.SetWindowsHookExW.restype = ctypes.c_void_p
user32.CallNextHookEx.restype = LRESULT
user32.UnhookWindowsHookEx.restype = wintypes.BOOL
user32.GetAsyncKeyState.restype = ctypes.c_short

WH_KEYBOARD_LL = 13
WH_MOUSE_LL = 14
WM_KEYDOWN = 0x0100
WM_SYSKEYDOWN = 0x0104
WM_LBUTTONDOWN = 0x0201
WM_RBUTTONDOWN = 0x0204
WM_MBUTTONDOWN = 0x0207
WM_XBUTTONDOWN = 0x020B
WM_QUIT = 0x0012
LLKHF_EXTENDED = 0x01

HC_ACTION = 0

# Marca que ponemos a los eventos sintéticos para que el hook los ignore.
INJECTION_TAG = 0x58590001

INPUT_MOUSE = 0
INPUT_KEYBOARD = 1
KEYEVENTF_EXTENDEDKEY = 0x0001
KEYEVENTF_KEYUP = 0x0002
KEYEVENTF_SCANCODE = 0x0008
MOUSEEVENTF_LEFTDOWN = 0x0002
MOUSEEVENTF_LEFTUP = 0x0004
MOUSEEVENTF_RIGHTDOWN = 0x0008
MOUSEEVENTF_RIGHTUP = 0x0010
MOUSEEVENTF_MIDDLEDOWN = 0x0020
MOUSEEVENTF_MIDDLEUP = 0x0040
MOUSEEVENTF_XDOWN = 0x0080
MOUSEEVENTF_XUP = 0x0100
XBUTTON1 = 0x0001
XBUTTON2 = 0x0002
MAPVK_VK_TO_VSC = 0


class POINT(ctypes.Structure):
    _fields_ = [("x", wintypes.LONG), ("y", wintypes.LONG)]


class KBDLLHOOKSTRUCT(ctypes.Structure):
    _fields_ = [
        ("vkCode", wintypes.DWORD),
        ("scanCode", wintypes.DWORD),
        ("flags", wintypes.DWORD),
        ("time", wintypes.DWORD),
        ("dwExtraInfo", ULONG_PTR),
    ]


class MSLLHOOKSTRUCT(ctypes.Structure):
    _fields_ = [
        ("pt", POINT),
        ("mouseData", wintypes.DWORD),
        ("flags", wintypes.DWORD),
        ("time", wintypes.DWORD),
        ("dwExtraInfo", ULONG_PTR),
    ]


class MOUSEINPUT(ctypes.Structure):
    _fields_ = [
        ("dx", wintypes.LONG),
        ("dy", wintypes.LONG),
        ("mouseData", wintypes.DWORD),
        ("dwFlags", wintypes.DWORD),
        ("time", wintypes.DWORD),
        ("dwExtraInfo", ULONG_PTR),
    ]


class KEYBDINPUT(ctypes.Structure):
    _fields_ = [
        ("wVk", wintypes.WORD),
        ("wScan", wintypes.WORD),
        ("dwFlags", wintypes.DWORD),
        ("time", wintypes.DWORD),
        ("dwExtraInfo", ULONG_PTR),
    ]


class HARDWAREINPUT(ctypes.Structure):
    _fields_ = [
        ("uMsg", wintypes.DWORD),
        ("wParamL", wintypes.WORD),
        ("wParamH", wintypes.WORD),
    ]


class INPUTUNION(ctypes.Union):
    _fields_ = [("mi", MOUSEINPUT), ("ki", KEYBDINPUT), ("hi", HARDWAREINPUT)]


class INPUT(ctypes.Structure):
    _fields_ = [("type", wintypes.DWORD), ("union", INPUTUNION)]


HOOKPROC = ctypes.WINFUNCTYPE(LRESULT, ctypes.c_int, wintypes.WPARAM, wintypes.LPARAM)
user32.SetWindowsHookExW.argtypes = [
    ctypes.c_int, HOOKPROC, ctypes.c_void_p, wintypes.DWORD]
user32.UnhookWindowsHookEx.argtypes = [ctypes.c_void_p]
user32.CallNextHookEx.argtypes = [
    ctypes.c_void_p, ctypes.c_int, wintypes.WPARAM, wintypes.LPARAM]


def current_modifiers() -> set[str]:
    """Modificadores activos en el momento del evento (sin estado obsoleto)."""
    modifiers: set[str] = set()
    if user32.GetAsyncKeyState(0x11) & 0x8000:
        modifiers.add("ctrl")
    if user32.GetAsyncKeyState(0x10) & 0x8000:
        modifiers.add("shift")
    if user32.GetAsyncKeyState(0x12) & 0x8000:
        modifiers.add("alt")
    return modifiers


def _new_input() -> INPUT:
    item = INPUT()
    item.union.ki.dwExtraInfo = ULONG_PTR(INJECTION_TAG)
    item.union.mi.dwExtraInfo = ULONG_PTR(INJECTION_TAG)
    return item


def _send(*items: INPUT) -> None:
    if not items:
        return
    array = (INPUT * len(items))(*items)
    user32.SendInput(len(items), array, ctypes.sizeof(INPUT))


class Sender:
    """Inyección de pulsaciones de teclado y ratón."""

    @staticmethod
    def key(vk: int, up: bool = False) -> None:
        scan = user32.MapVirtualKeyW(vk & 0xFF, MAPVK_VK_TO_VSC)
        flags = KEYEVENTF_SCANCODE
        if vk in EXTENDED_VKS:
            flags |= KEYEVENTF_EXTENDEDKEY
        if up:
            flags |= KEYEVENTF_KEYUP
        item = _new_input()
        item.type = INPUT_KEYBOARD
        item.union.ki.wVk = 0
        item.union.ki.wScan = scan & 0xFFFF
        item.union.ki.dwFlags = flags
        _send(item)

    @staticmethod
    def tap_key(key_id: str, hold_ms: int = 0) -> None:
        vk = vk_for(key_id)
        Sender.key(vk, False)
        if hold_ms:
            time.sleep(hold_ms / 1000.0)
        Sender.key(vk, True)

    @staticmethod
    def button(button_id: str, up: bool = False) -> None:
        flags = 0
        data = 0
        mapping = {
            "left": (MOUSEEVENTF_LEFTUP if up else MOUSEEVENTF_LEFTDOWN, 0),
            "right": (MOUSEEVENTF_RIGHTUP if up else MOUSEEVENTF_RIGHTDOWN, 0),
            "middle": (MOUSEEVENTF_MIDDLEUP if up else MOUSEEVENTF_MIDDLEDOWN, 0),
            "x1": (MOUSEEVENTF_XUP if up else MOUSEEVENTF_XDOWN, XBUTTON1),
            "x2": (MOUSEEVENTF_XUP if up else MOUSEEVENTF_XDOWN, XBUTTON2),
        }
        flags, data = mapping.get(button_id, mapping["left"])
        item = _new_input()
        item.type = INPUT_MOUSE
        item.union.mi.dwFlags = flags
        item.union.mi.mouseData = data
        _send(item)

    @staticmethod
    def tap_button(button_id: str, hold_ms: int = 0) -> None:
        Sender.button(button_id, False)
        if hold_ms:
            time.sleep(hold_ms / 1000.0)
        Sender.button(button_id, True)

    @staticmethod
    def tap(step: dict) -> None:
        hold = max(0, int(step.get("hold", 0)))
        if step.get("kind") == "button":
            Sender.tap_button(step["id"], hold)
        else:
            Sender.tap_key(step["id"], hold)


class HookThread(QThread):
    """Hilo que mantiene los hooks de teclado/ratón y su bucle de mensajes."""

    hook_error = Signal(str)

    def __init__(self, parent=None):
        super().__init__(parent)
        self.on_event: Callable[[dict], bool] | None = None
        self._key_hook = 0
        self._mouse_hook = 0
        self._proc_key = None
        self._proc_mouse = None
        self._thread_id = 0
        self._running = False

    # ----------------------------------------------------------- ciclo de vida
    def run(self) -> None:  # pragma: no cover - requiere escritorio Windows
        if sys.platform != "win32":
            self.hook_error.emit("Los hooks solo están disponibles en Windows.")
            return
        self._running = True
        self._thread_id = kernel32.GetCurrentThreadId()
        self._proc_key = HOOKPROC(self._keyboard_proc)
        self._proc_mouse = HOOKPROC(self._mouse_proc)
        module = kernel32.GetModuleHandleW(None)
        self._key_hook = user32.SetWindowsHookExW(
            WH_KEYBOARD_LL, self._proc_key, module, 0)
        self._mouse_hook = user32.SetWindowsHookExW(
            WH_MOUSE_LL, self._proc_mouse, module, 0)
        if not self._key_hook or not self._mouse_hook:
            self.hook_error.emit(
                "No se pudieron instalar los hooks de entrada. "
                "Comprueba que la sesión de Windows esté activa.")
            self._cleanup_hooks()
            self._running = False
            return

        msg = wintypes.MSG()
        while True:
            result = user32.GetMessageW(ctypes.byref(msg), None, 0, 0)
            if result in (0, -1):
                break
            user32.TranslateMessage(ctypes.byref(msg))
            user32.DispatchMessageW(ctypes.byref(msg))
        self._cleanup_hooks()
        self._running = False

    def stop(self) -> None:
        if self._running and self._thread_id:
            user32.PostThreadMessageW(self._thread_id, WM_QUIT, 0, 0)
        self.wait(2000)

    def _cleanup_hooks(self) -> None:
        if self._key_hook:
            user32.UnhookWindowsHookEx(self._key_hook)
            self._key_hook = 0
        if self._mouse_hook:
            user32.UnhookWindowsHookEx(self._mouse_hook)
            self._mouse_hook = 0

    # ------------------------------------------------------------- callbacks
    def _dispatch(self, event: dict) -> bool:
        callback = self.on_event
        if callback is None:
            return False
        try:
            return bool(callback(event))
        except Exception as exc:  # nunca dejar escapar excepciones al hook
            self.hook_error.emit(f"Error procesando entrada: {exc}")
            return False

    def _keyboard_proc(self, n_code: int, w_param: int, l_param: int) -> int:
        if n_code >= HC_ACTION and w_param in (WM_KEYDOWN, WM_SYSKEYDOWN):
            info = ctypes.cast(l_param, ctypes.POINTER(KBDLLHOOKSTRUCT)).contents
            if info.dwExtraInfo != INJECTION_TAG:
                key_id = vk_to_id(info.vkCode)
                if info.vkCode == 0x12 and info.flags & LLKHF_EXTENDED:
                    key_id = "altgr"
                if key_id:
                    if self._dispatch({"kind": "key", "id": key_id,
                                       "modifiers": current_modifiers()}):
                        return 1
        return user32.CallNextHookEx(self._key_hook, n_code, w_param, l_param)

    def _mouse_proc(self, n_code: int, w_param: int, l_param: int) -> int:
        if n_code >= HC_ACTION:
            event = None
            if w_param in (WM_LBUTTONDOWN, WM_RBUTTONDOWN, WM_MBUTTONDOWN):
                info = ctypes.cast(l_param, ctypes.POINTER(MSLLHOOKSTRUCT)).contents
                if info.dwExtraInfo != INJECTION_TAG:
                    event = dict({
                        WM_LBUTTONDOWN: {"kind": "button", "id": "left"},
                        WM_RBUTTONDOWN: {"kind": "button", "id": "right"},
                        WM_MBUTTONDOWN: {"kind": "button", "id": "middle"},
                    }[w_param])
                    event["modifiers"] = current_modifiers()
            elif w_param == WM_XBUTTONDOWN:
                info = ctypes.cast(l_param, ctypes.POINTER(MSLLHOOKSTRUCT)).contents
                if info.dwExtraInfo != INJECTION_TAG:
                    button_id = mouse_data_to_id(info.mouseData >> 16)
                    if button_id:
                        event = {"kind": "button", "id": button_id,
                                 "modifiers": current_modifiers()}
            if event and self._dispatch(event):
                return 1
        return user32.CallNextHookEx(self._mouse_hook, n_code, w_param, l_param)
