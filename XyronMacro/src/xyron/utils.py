"""Utilidades del sistema: inicio automático, icono y formato de registros."""

from __future__ import annotations

import ctypes
import sys
from datetime import datetime
from pathlib import Path

from PySide6.QtCore import Qt
from PySide6.QtGui import QColor, QIcon, QImage, QPainter, QPixmap

from . import APP_NAME

RUN_KEY = r"Software\Microsoft\Windows\CurrentVersion\Run"


def app_command() -> str:
    """Comando que Windows debe ejecutar al iniciar sesión."""
    if getattr(sys, "frozen", False):
        return f'"{sys.executable}"'
    run_py = Path(__file__).resolve().parents[2] / "run.py"
    return f'"{sys.executable}" "{run_py}"'


def autostart_enabled() -> bool:
    if sys.platform != "win32":
        return False
    try:
        import winreg  # type: ignore[import-not-found]
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, RUN_KEY) as key:
            value, _ = winreg.QueryValueEx(key, APP_NAME)
            return bool(value)
    except OSError:
        return False


def set_autostart(enabled: bool) -> bool:
    """Crea/elimina una entrada RUN del usuario actual (sin elevación)."""
    if sys.platform != "win32":
        return False
    try:
        import winreg  # type: ignore[import-not-found]
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, RUN_KEY, 0,
                            winreg.KEY_SET_VALUE) as key:
            if enabled:
                winreg.SetValueEx(key, APP_NAME, 0, winreg.REG_SZ, app_command())
            else:
                try:
                    winreg.DeleteValue(key, APP_NAME)
                except FileNotFoundError:
                    pass
        return True
    except OSError:
        return False


def make_icon(accent: str = "#F5353C") -> QIcon:
    """Icono vectorial generado en memoria (sin archivos externos)."""
    size = 128
    image = QImage(size, size, QImage.Format_ARGB32)
    image.fill(Qt.transparent)
    painter = QPainter(image)
    painter.setRenderHint(QPainter.Antialiasing)
    painter.setPen(Qt.NoPen)
    painter.setBrush(QColor("#0E1118"))
    painter.drawRoundedRect(4, 4, size - 8, size - 8, 26, 26)
    pen = painter.pen()
    pen.setColor(QColor(accent))
    pen.setWidth(11)
    pen.setCapStyle(Qt.RoundCap)
    painter.setPen(pen)
    painter.drawLine(34, 32, 94, 96)
    painter.drawLine(94, 32, 34, 96)
    painter.end()
    return QIcon(QPixmap.fromImage(image))


def is_admin() -> bool:
    """True si el proceso se ejecuta con token elevado (Windows)."""
    if sys.platform != "win32":
        return False
    try:
        return bool(ctypes.windll.shell32.IsUserAnAdmin())
    except Exception:
        return False


def relaunch_as_admin(arguments: list[str] | None = None) -> bool:
    """Reinicia la aplicación con elevación (UAC), conservando los argumentos.

    Solo se usa cuando el usuario lo pide desde Ajustes o con ``--admin``.
    Devuelve False si cancela el aviso de UAC o si la plataforma no es Windows.
    """
    if sys.platform != "win32":
        return False
    if is_admin():
        return True
    args = [str(value) for value in (arguments or [])]
    quoted = " ".join(f'"{value}"' if " " in value else value for value in args)
    if getattr(sys, "frozen", False):
        executable = sys.executable
        parameters = quoted
    else:
        executable = sys.executable
        script = Path(sys.argv[0]).resolve()
        parameters = f'"{script}"' + (f" {quoted}" if quoted else "")
    try:
        shell32 = ctypes.windll.shell32
        shell32.ShellExecuteW.restype = ctypes.c_int
        result = shell32.ShellExecuteW(0, "runas", executable, parameters, None, 1)
        return int(result) > 32
    except Exception:
        return False


def timestamp() -> str:
    return datetime.now().strftime("%H:%M:%S")


def elide_path(path, max_length: int = 62) -> str:
    text = str(path)
    return text if len(text) <= max_length else "…" + text[-max_length + 1:]
