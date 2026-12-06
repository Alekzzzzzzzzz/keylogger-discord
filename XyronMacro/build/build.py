"""Genera la versión portable y el paquete instalador de Xyron Macro.

Uso:  python build/build.py
Requiere: PySide6 y pyinstaller (ver requirements.txt).
No descarga nada: solo empaqueta el código local.
"""

from __future__ import annotations

import os
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")

ROOT = Path(__file__).resolve().parents[1]
DIST = ROOT / "dist"
BUILD = ROOT / "build"
ICON = BUILD / "icon.ico"


def make_icon() -> None:
    from PySide6.QtCore import Qt
    from PySide6.QtGui import QColor, QGuiApplication, QImage, QPainter

    app = QGuiApplication.instance() or QGuiApplication([])
    size = 256
    image = QImage(size, size, QImage.Format_ARGB32)
    image.fill(Qt.transparent)
    painter = QPainter(image)
    painter.setRenderHint(QPainter.Antialiasing)
    painter.setPen(Qt.NoPen)
    painter.setBrush(QColor("#0E1118"))
    painter.drawRoundedRect(8, 8, size - 16, size - 16, 54, 54)
    pen = painter.pen()
    pen.setColor(QColor("#F5353C"))
    pen.setWidth(22)
    pen.setCapStyle(Qt.RoundCap)
    painter.setPen(pen)
    painter.drawLine(68, 64, 188, 192)
    painter.drawLine(188, 64, 68, 192)
    painter.end()
    if not image.save(str(ICON)):
        raise RuntimeError("No se pudo generar el icono .ico")
    app.quit()


MODULES = [
    "xyron", "xyron.main", "xyron.config", "xyron.keys", "xyron.input_win",
    "xyron.macro_engine", "xyron.i18n", "xyron.utils",
    "xyron.ui.main_window", "xyron.ui.theme", "xyron.ui.widgets",
    "xyron.ui.overlay",
    "xyron.ui.pages.base", "xyron.ui.pages.dashboard",
    "xyron.ui.pages.instabuild", "xyron.ui.pages.drag",
    "xyron.ui.pages.editaction", "xyron.ui.pages.profiles",
    "xyron.ui.pages.settings",
]


def run_pyinstaller() -> Path:
    exe_dir = DIST / "XyronMacro"
    hidden = []
    for module in MODULES:
        hidden += ["--hidden-import", module]
    command = [
        sys.executable, "-m", "PyInstaller", "--noconfirm", "--clean",
        "--onedir", "--windowed", "--name", "XyronMacro",
        "--icon", str(ICON),
        "--distpath", str(DIST),
        "--workpath", str(BUILD / "pyinstaller"),
        "--specpath", str(BUILD),
        "--paths", str(ROOT / "src"),
        *hidden,
        "--exclude-module", "PySide6.QtWebEngine",
        "--exclude-module", "PySide6.QtWebEngineCore",
        "--exclude-module", "PySide6.QtWebEngineWidgets",
        "--exclude-module", "PySide6.QtPdf",
        "--exclude-module", "PySide6.QtPdfWidgets",
        "--exclude-module", "tkinter",
        "--exclude-module", "matplotlib",
        "--exclude-module", "numpy",
        str(ROOT / "run.py"),
    ]
    subprocess.run(command, check=True, cwd=str(ROOT))
    exe = exe_dir / "XyronMacro.exe"
    if not exe.exists():
        raise RuntimeError(f"No se encontró el ejecutable generado: {exe}")
    return exe_dir


def zip_tree(source: Path, destination: Path) -> None:
    with zipfile.ZipFile(destination, "w", zipfile.ZIP_DEFLATED,
                         compresslevel=7) as archive:
        for file in source.rglob("*"):
            if file.is_file():
                archive.write(file, file.relative_to(source))


def build_portable(exe_dir: Path) -> None:
    target = DIST / "XyronMacro-Portable"
    if target.exists():
        shutil.rmtree(target)
    shutil.copytree(exe_dir, target / "XyronMacro")
    (target / "portable.flag").write_text(
        "Xyron Macro se ejecuta en modo portable: la configuración se guarda "
        "en la carpeta XyronMacro junto a este archivo.\n", encoding="utf-8")
    (target / "INICIAR.txt").write_text(
        "Xyron Macro Portable\n"
        "====================\n"
        "1. Ejecuta XyronMacro\\XyronMacro.exe\n"
        "2. Tu configuración se guarda en XyronMacro\\config.json\n"
        "3. No instala nada ni escribe en el registro de Windows.\n",
        encoding="utf-8")
    zip_tree(target, DIST / "XyronMacro-Portable.zip")


def build_installer(exe_dir: Path) -> None:
    target = DIST / "XyronMacro-Installer"
    if target.exists():
        shutil.rmtree(target)
    shutil.copytree(exe_dir, target / "XyronMacro")
    shutil.copy2(BUILD / "install.ps1", target / "install.ps1")
    shutil.copy2(BUILD / "uninstall.ps1", target / "uninstall.ps1")
    shutil.copy2(BUILD / "INSTALAR.bat", target / "INSTALAR.bat")
    (target / "INSTALAR.txt").write_text(
        "Xyron Macro — instalador de usuario\n"
        "==================================\n"
        "Doble clic en INSTALAR.bat. No pide permisos de administrador.\n"
        "Se instala en %LOCALAPPDATA%\\XyronMacro y crea un acceso directo.\n"
        "Para desinstalar, ejecuta uninstall.ps1 desde esa carpeta.\n",
        encoding="utf-8")
    zip_tree(target, DIST / "XyronMacro-Installer.zip")


def main() -> int:
    DIST.mkdir(parents=True, exist_ok=True)
    print("[1/5] Generando icono…")
    make_icon()
    print("[2/5] Compilando con PyInstaller…")
    exe_dir = run_pyinstaller()
    print("[3/5] Creando versión portable…")
    build_portable(exe_dir)
    print("[4/5] Creando paquete instalador…")
    build_installer(exe_dir)
    print("[5/5] Listo.")
    for artifact in ("XyronMacro-Portable.zip", "XyronMacro-Installer.zip"):
        path = DIST / artifact
        print(f"  {path}  ({path.stat().st_size / 1024 / 1024:.1f} MB)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
