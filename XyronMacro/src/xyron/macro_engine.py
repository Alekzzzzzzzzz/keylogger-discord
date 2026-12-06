"""Motor de macros: decide qué pulsación dispara qué secuencia y la ejecuta."""

from __future__ import annotations

import copy
import threading
import time
from typing import Callable

from PySide6.QtCore import QObject, Signal

from .config import Config
from .input_win import Sender

MACRO_NAMES = ("instabuild", "drag", "editaction")
MACRO_LABELS = {
    "es": {"instabuild": "Insta Build", "drag": "Drag Macro", "editaction": "Edit Action"},
    "en": {"instabuild": "Insta Build", "drag": "Drag Macro", "editaction": "Edit Action"},
}


def _same_target(event: dict, target: dict) -> bool:
    return event.get("kind") == target.get("kind") and event.get("id") == target.get("id")


class MacroEngine(QObject):
    """Se conecta al hook; todo el trabajo pesado ocurre en hilos propios."""

    activity = Signal(str, str)                 # nivel, mensaje
    capture_done = Signal(object, dict)          # token, objetivo capturado
    macro_started = Signal(str)
    macro_finished = Signal(str)
    state_changed = Signal()
    quit_shortcut = Signal()

    def __init__(self, config: Config, parent: QObject | None = None):
        super().__init__(parent)
        self.config = config
        self.capture_token: object | None = None
        self._lock = threading.Lock()
        self._running: set[str] = set()
        self._abort = threading.Event()
        self._last_trigger: dict[str, float] = {}
        self._callback: Callable[[dict], bool] | None = None

    # -------------------------------------------------------------- hook event
    def set_input_callback(self, callback: Callable[[dict], bool]) -> None:
        """Permite sustituir el origen de eventos (útil en pruebas)."""
        self._callback = callback

    def handle_event(self, event: dict) -> bool:
        """Llamado desde el hilo del hook. Devuelve True si hay que bloquear."""
        if self.capture_token is not None:
            token = self.capture_token
            self.capture_token = None
            self.capture_done.emit(token, {
                "kind": event.get("kind", "key"),
                "id": event.get("id", "?"),
            })
            return True

        snapshot = self.config.snapshot()
        settings = snapshot["settings"]

        # Atajo global de salida: funciona aunque la ventana esté oculta o
        # la aplicación se ejecute elevada y el icono de bandeja no se vea.
        mods = set(event.get("modifiers") or ())
        if settings.get("exit_hotkey_enabled", True) and \
                event.get("kind") == "key" and \
                event.get("id") == settings.get("exit_hotkey", "q") and \
                {"ctrl", "shift"}.issubset(mods):
            self.quit_shortcut.emit()
            return True

        if not settings.get("master_enabled", True):
            return False
        profile = snapshot["profiles"].get(snapshot["active_profile"], {})
        now = time.monotonic()
        for name in MACRO_NAMES:
            macro = profile.get(name, {})
            if not macro.get("enabled"):
                continue
            activation = {
                "instabuild": macro.get("activation"),
                "drag": macro.get("start"),
                "editaction": macro.get("edit_key"),
            }[name]
            if not activation or not _same_target(event, activation):
                continue
            if now - self._last_trigger.get(name, 0.0) < 0.08:
                return bool(macro.get("block_original", True))
            with self._lock:
                if name in self._running:
                    return bool(macro.get("block_original", True))
            self._last_trigger[name] = now
            self._launch(name, copy.deepcopy(macro))
            return bool(macro.get("block_original", True))
        return False

    def feed(self, event: dict) -> bool:
        """Punto de entrada público (hook real o simulación en tests)."""
        if self._callback is not None:
            return self._callback(event)
        return self.handle_event(event)

    # ------------------------------------------------------------------ capture
    def begin_capture(self, token: object) -> None:
        self.capture_token = token
        self.activity.emit("info", "Capturando entrada… pulsa una tecla o botón.")

    def cancel_capture(self) -> None:
        self.capture_token = None

    # ---------------------------------------------------------------- execution
    def _launch(self, name: str, macro: dict) -> None:
        self._abort.clear()
        with self._lock:
            if name in self._running:
                return
            self._running.add(name)
        self.macro_started.emit(name)
        worker = threading.Thread(
            target=self._execute, args=(name, macro, False), daemon=True,
            name=f"xyron-{name}")
        worker.start()

    def run_test(self, name: str) -> None:
        """Ejecuta una macro aunque esté desactivada (botón «Probar»)."""
        macro = self.config.profile().get(name)
        if not macro:
            return
        self._abort.clear()
        with self._lock:
            if name in self._running:
                return
            self._running.add(name)
        self.macro_started.emit(name)
        threading.Thread(
            target=self._execute, args=(name, copy.deepcopy(macro), True),
            daemon=True, name=f"xyron-test-{name}").start()

    def stop_all(self) -> None:
        self._abort.set()
        self.activity.emit("warn", "Secuencias detenidas.")

    def is_running(self, name: str) -> bool:
        with self._lock:
            return name in self._running

    def _log(self, message: str, level: str = "info") -> None:
        self.activity.emit(level, message)

    def _tap(self, step: dict) -> None:
        if self._abort.is_set():
            return
        Sender.tap(step)

    def _execute(self, name: str, macro: dict, manual: bool) -> None:
        label = MACRO_LABELS["es"].get(name, name)
        try:
            self._log(f"{label}: ejecutando secuencia…" + (" (prueba)" if manual else ""))
            if name == "instabuild":
                steps = macro.get("steps", [])
            elif name == "drag":
                steps = list(macro.get("steps", []))
                steps.append({
                    "kind": macro.get("confirm", {}).get("kind", "button"),
                    "id": macro.get("confirm", {}).get("id", "right"),
                    "delay": int(macro.get("delay", 60)), "hold": 0,
                })
            else:
                steps = list(macro.get("actions", []))
                steps.append({
                    "kind": macro.get("object_key", {}).get("kind", "key"),
                    "id": macro.get("object_key", {}).get("id", "e"),
                    "delay": 0, "hold": 0,
                })

            for step in steps:
                if self._abort.is_set() or not self.config.setting("master_enabled", True):
                    break
                self._tap(step)
                delay = max(0, int(step.get("delay", 0)))
                if delay:
                    time.sleep(delay / 1000.0)
            self._log(f"{label}: secuencia completada.",
                      "warn" if self._abort.is_set() else "ok")
        except Exception as exc:
            self._log(f"{label}: error al ejecutar ({exc})", "error")
        finally:
            with self._lock:
                self._running.discard(name)
            self.macro_finished.emit(name)
            self.state_changed.emit()
