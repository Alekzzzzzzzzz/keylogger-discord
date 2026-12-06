"""Punto de entrada de la aplicación."""

from __future__ import annotations

import argparse
import os
import sys

from PySide6.QtNetwork import QLocalServer, QLocalSocket
from PySide6.QtWidgets import QApplication

from . import APP_NAME
from .config import Config
from .i18n import I18N
from .input_win import HookThread
from .macro_engine import MacroEngine
from .ui.main_window import MainWindow
from .ui.theme import build_stylesheet
from .utils import is_admin, relaunch_as_admin

SINGLE_INSTANCE = "XyronMacro-SingleInstance"


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=APP_NAME)
    parser.add_argument("--no-hooks", action="store_true",
                        help="No instalar hooks globales (pruebas de interfaz).")
    parser.add_argument("--minimized", action="store_true",
                        help="Iniciar oculto en la bandeja.")
    parser.add_argument("--portable", action="store_true",
                        help="Forzar modo portable (datos junto al ejecutable).")
    parser.add_argument("--admin", action="store_true",
                        help="Pedir elevación para inyectar entrada en juegos elevados.")
    return parser.parse_args(argv)


def main(argv: list[str] | None = None) -> int:
    args = parse_args(argv)
    if args.admin and sys.platform == "win32" and not is_admin():
        forwarded = [value for value in
                     (list(argv) if argv is not None else sys.argv[1:])
                     if value != "--admin"]
        if relaunch_as_admin(forwarded):
            return 0
    app = QApplication.instance() or QApplication(sys.argv)
    app.setApplicationName(APP_NAME)
    app.setQuitOnLastWindowClosed(False)

    # Instancia única: si ya hay otra aplicación, simplemente terminamos.
    probe = QLocalSocket()
    probe.connectToServer(SINGLE_INSTANCE)
    if probe.waitForConnected(200):
        probe.disconnectFromServer()
        return 0
    QLocalServer.removeServer(SINGLE_INSTANCE)
    server = QLocalServer()
    server.listen(SINGLE_INSTANCE)

    config = Config(portable=True if args.portable else None)
    app.setStyleSheet(build_stylesheet(
        config.setting("accent", "#F5353C"),
        bool(config.setting("animations", True))))
    i18n = I18N(str(config.setting("language", "es")))
    engine = MacroEngine(config)

    hook = HookThread()
    hook.on_event = engine.handle_event
    hook.hook_error.connect(
        lambda message: engine.activity.emit("error", message))
    if not args.no_hooks and sys.platform == "win32":
        hook.start()

    window = MainWindow(config, engine, i18n)
    app.setStyleSheet(build_stylesheet(
        config.setting("accent", "#F5353C"),
        bool(config.setting("animations", True))))
    # El modo overlay debe dejar la ventana principal oculta desde el arranque.
    if args.minimized or config.setting("overlay_mode", False):
        window.hide()
    else:
        window.show()

    def cleanup() -> None:
        config.save_now()
        if hook.isRunning():
            hook.stop()
        server.close()

    app.aboutToQuit.connect(cleanup)
    result = app.exec()
    return result


if __name__ == "__main__":
    raise SystemExit(main())
