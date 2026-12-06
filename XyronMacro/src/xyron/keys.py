"""Mapas de teclas y botones.

Los identificadores guardados en la configuración son always-ASCII y estables
(por ejemplo ``a``, ``f12``, ``left``).  Las etiquetas visibles se obtienen
aquí para que el mismo archivo de configuración sirva en español e inglés.
"""

from __future__ import annotations

# Teclas de teclado: id -> ( etiqueta ES, etiqueta EN, virtual-key )
KEYBOARD: dict[str, tuple[str, str, int]] = {}


def _add(vk: int, key_id: str, es: str, en: str) -> None:
    KEYBOARD[key_id] = (es, en, vk)


# Modificadores y control
_add(0x1B, "esc", "Esc", "Esc")
_add(0x09, "tab", "Tabulador", "Tab")
_add(0x08, "backspace", "Retroceso", "Backspace")
_add(0x0D, "enter", "Intro", "Enter")
_add(0x10, "shift", "Mayús", "Shift")
_add(0x11, "ctrl", "Ctrl", "Ctrl")
_add(0x12, "alt", "Alt", "Alt")
_add(0xA5, "altgr", "Alt Gr", "AltGr")
_add(0x14, "capslock", "Bloq. Mayús", "Caps Lock")
_add(0x13, "pause", "Pausa", "Pause")
_add(0x20, "space", "Espacio", "Space")
_add(0x2D, "insert", "Insertar", "Insert")
_add(0x2E, "delete", "Supr", "Delete")
_add(0x24, "home", "Inicio", "Home")
_add(0x23, "end", "Fin", "End")
_add(0x21, "pageup", "RePág", "Page Up")
_add(0x22, "pagedown", "AvPág", "Page Down")
_add(0x25, "left_arrow", "← Izquierda", "← Left")
_add(0x26, "up_arrow", "↑ Arriba", "↑ Up")
_add(0x27, "right_arrow", "→ Derecha", "→ Right")
_add(0x28, "down_arrow", "↓ Abajo", "↓ Down")

# Números (fila superior)
for _n in range(10):
    _add(0x30 + _n, str(_n), str(_n), str(_n))

# Letras
for _i in range(26):
    _ch = chr(ord("A") + _i)
    _add(0x41 + _i, _ch.lower(), _ch, _ch)

# Function keys
for _i in range(1, 13):
    _add(0x6F + _i, f"f{_i}", f"F{_i}", f"F{_i}")

# Teclado numérico
for _n in range(10):
    _add(0x60 + _n, f"num{_n}", f"Num {_n}", f"Num {_n}")
_add(0x6B, "numadd", "Num +", "Num +")
_add(0x6D, "numsub", "Num -", "Num -")
_add(0x6A, "nummul", "Num *", "Num *")
_add(0x6F, "numdiv", "Num /", "Num /")

# Botones del ratón: id -> ( etiqueta ES, etiqueta EN, código interno )
BUTTONS: dict[str, tuple[str, str, str]] = {
    "left": ("Clic izquierdo", "Left click", "left"),
    "right": ("Clic derecho", "Right click", "right"),
    "middle": ("Rueda / central", "Middle click", "middle"),
    "x1": ("Lateral 1 (atrás)", "Side button 1 (back)", "x1"),
    "x2": ("Lateral 2 (adelante)", "Side button 2 (forward)", "x2"),
}

# Teclas que Windows marca como extendidas al usar códigos de exploración.
EXTENDED_VKS = {
    0x25, 0x26, 0x27, 0x28,  # flechas
    0x24, 0x23, 0x21, 0x22,  # inicio/fin/página
    0x2D, 0x2E,              # insertar/supr
    0xA5,                    # AltGr
    0x5B, 0x5C,              # Windows
}

# Orden en el que se muestran las teclas en los selectores.
KEY_ORDER = (
    ["esc", "tab", "capslock", "shift", "ctrl", "alt", "altgr", "space",
     "enter", "backspace", "delete", "insert", "home", "end", "pageup",
     "pagedown", "left_arrow", "up_arrow", "right_arrow", "down_arrow"]
    + [str(n) for n in range(1, 10)] + ["0"]
    + [chr(ord("A") + i).lower() for i in range(26)]
    + [f"f{i}" for i in range(1, 13)]
    + [f"num{n}" for n in range(10)]
    + ["numadd", "numsub", "nummul", "numdiv"]
)
BUTTON_ORDER = ("left", "right", "middle", "x1", "x2")


def is_valid_key(key_id: object) -> bool:
    return isinstance(key_id, str) and key_id in KEYBOARD


def is_valid_button(button_id: object) -> bool:
    return isinstance(button_id, str) and button_id in BUTTONS


def vk_for(key_id: str) -> int:
    return KEYBOARD[key_id][2]


def vk_to_id(vk: int) -> str | None:
    for key_id, (_, _, code) in KEYBOARD.items():
        if code == vk:
            return key_id
    return None


def mouse_data_to_id(button_id: int) -> str | None:
    """Convierte el valor HIWORD de WM_XBUTTONDOWN en un id estable."""
    return "x1" if button_id == 1 else ("x2" if button_id == 2 else None)


def label(key_id: str, kind: str = "key", language: str = "es") -> str:
    """Etiqueta legible para un id guardado."""
    if kind == "button" or key_id in BUTTONS:
        data = BUTTONS.get(key_id)
        return data[0] if language == "es" else data[1] if data else key_id
    data = KEYBOARD.get(key_id)
    if not data:
        return str(key_id)
    return data[0] if language == "es" else data[1]


def describe(target: dict, language: str = "es") -> str:
    """Describe un objetivo ``{"kind": ..., "id": ...}``."""
    kind = target.get("kind", "key")
    return label(target.get("id", "?"), kind, language)


def normalize_target(raw: object, default: dict | None = None) -> dict:
    """Valida y sanea un objetivo leído de un archivo JSON externo."""
    default = default or {"kind": "key", "id": "f"}
    if not isinstance(raw, dict):
        return dict(default)
    kind = raw.get("kind", default.get("kind", "key"))
    key_id = raw.get("id", default.get("id", "f"))
    if kind == "key" and is_valid_key(key_id):
        return {"kind": "key", "id": key_id}
    if kind == "button" and is_valid_button(key_id):
        return {"kind": "button", "id": key_id}
    return dict(default)
