"""Persistencia local, perfiles y saneamiento de la configuración."""

from __future__ import annotations

import copy
import json
import os
import sys
import tempfile
from pathlib import Path

from PySide6.QtCore import QMutex, QMutexLocker, QObject, QTimer, Signal

from . import APP_NAME
from .keys import KEYBOARD, normalize_target

CONFIG_VERSION = 1
_VALID_HOTKEY_KEYS = frozenset(KEYBOARD)


def _step(key_id: str, delay: int = 40, hold: int = 0, kind: str = "key") -> dict:
    return {"kind": kind, "id": key_id, "delay": int(delay), "hold": int(hold)}


def default_macro_set(profile: str = "Fortnite") -> dict:
    """Devuelve los tres módulos con valores iniciales razonables."""
    if profile == "Fortnite":
        insta = {
            "enabled": True,
            "activation": {"kind": "key", "id": "f"},
            "block_original": True,
            "steps": [
                _step("q", 45), _step("w", 45), _step("e", 45), _step("r", 45),
            ],
        }
    else:
        insta = {
            "enabled": False,
            "activation": {"kind": "key", "id": "f"},
            "block_original": True,
            "steps": [_step("q", 60), _step("w", 60)],
        }
    return {
        "instabuild": insta,
        "drag": {
            "enabled": False,
            "start": {"kind": "button", "id": "left"},
            "confirm": {"kind": "button", "id": "right"},
            "block_original": True,
            "delay": 60,
            "steps": [
                _step("left", 30, kind="button"),
                _step("right", 30, kind="button"),
            ],
        },
        "editaction": {
            "enabled": False,
            "edit_key": {"kind": "button", "id": "right"},
            "object_key": {"kind": "key", "id": "e"},
            "block_original": True,
            "actions": [_step("1", 70)],
        },
    }


def default_settings() -> dict:
    return {
        "language": "es",
        "accent": "#F5353C",
        "animations": True,
        "autostart": False,
        "minimize_to_tray": True,
        "close_to_tray": True,
        "notifications": True,
        "master_enabled": True,
        "window_opacity": 100,
        "always_on_top": False,
        "overlay_mode": False,
        "overlay_opacity": 92,
        "overlay_x": -1,
        "overlay_y": -1,
        "exit_hotkey_enabled": True,
        "exit_hotkey": "q",
    }


def default_config() -> dict:
    return {
        "version": CONFIG_VERSION,
        "active_profile": "Fortnite",
        "settings": default_settings(),
        "profiles": {
            "Fortnite": default_macro_set("Fortnite"),
            "Personalizado": default_macro_set("Personalizado"),
        },
    }


def _clamp_int(value: object, low: int, high: int, fallback: int) -> int:
    try:
        return max(low, min(high, int(value)))  # type: ignore[arg-type]
    except (TypeError, ValueError):
        return fallback


def sanitize_step(raw: object, fallback: dict) -> dict:
    if not isinstance(raw, dict):
        return dict(fallback)
    target = normalize_target(
        {"kind": raw.get("kind", fallback.get("kind", "key")),
         "id": raw.get("id", fallback.get("id", "q"))},
        fallback,
    )
    return {
        "kind": target["kind"],
        "id": target["id"],
        "delay": _clamp_int(raw.get("delay"), 0, 5000, 40),
        "hold": _clamp_int(raw.get("hold"), 0, 2000, 0),
    }


def sanitize_profile(raw: object, name: str) -> dict:
    base = default_macro_set(name)
    if not isinstance(raw, dict):
        return base

    out: dict = {}
    insta = raw.get("instabuild", {})
    insta = insta if isinstance(insta, dict) else {}
    out["instabuild"] = {
        "enabled": bool(insta.get("enabled", base["instabuild"]["enabled"])),
        "activation": normalize_target(insta.get("activation"),
                                        base["instabuild"]["activation"]),
        "block_original": bool(insta.get("block_original", True)),
        "steps": [sanitize_step(s, _step("q", 45))
                  for s in insta.get("steps", [])[:64]
                  if isinstance(s, dict)],
    }
    if not out["instabuild"]["steps"]:
        out["instabuild"]["steps"] = copy.deepcopy(base["instabuild"]["steps"])

    drag = raw.get("drag", {})
    drag = drag if isinstance(drag, dict) else {}
    out["drag"] = {
        "enabled": bool(drag.get("enabled", False)),
        "start": normalize_target(drag.get("start"), base["drag"]["start"]),
        "confirm": normalize_target(drag.get("confirm"), base["drag"]["confirm"]),
        "block_original": bool(drag.get("block_original", True)),
        "delay": _clamp_int(drag.get("delay"), 0, 5000, 60),
        "steps": [sanitize_step(s, _step("left", 30, kind="button"))
                  for s in drag.get("steps", [])[:64]
                  if isinstance(s, dict)],
    }

    edit = raw.get("editaction", {})
    edit = edit if isinstance(edit, dict) else {}
    out["editaction"] = {
        "enabled": bool(edit.get("enabled", False)),
        "edit_key": normalize_target(edit.get("edit_key"),
                                     base["editaction"]["edit_key"]),
        "object_key": normalize_target(edit.get("object_key"),
                                       base["editaction"]["object_key"]),
        "block_original": bool(edit.get("block_original", True)),
        "actions": [sanitize_step(s, _step("1", 70))
                    for s in edit.get("actions", edit.get("steps", []))[:32]
                    if isinstance(s, dict)],
    }
    return out


def sanitize_config(raw: object) -> dict:
    defaults = default_config()
    if not isinstance(raw, dict):
        return defaults
    settings = raw.get("settings", {})
    settings = settings if isinstance(settings, dict) else {}
    clean_settings = default_settings()
    for key in ("language",):
        if settings.get(key) in ("es", "en"):
            clean_settings[key] = settings[key]
    accent = settings.get("accent")
    if isinstance(accent, str) and len(accent) == 7 and accent.startswith("#"):
        try:
            int(accent[1:], 16)
            clean_settings["accent"] = accent
        except ValueError:
            pass
    for key in ("animations", "autostart", "minimize_to_tray",
                "close_to_tray", "notifications", "master_enabled",
                "always_on_top", "overlay_mode", "exit_hotkey_enabled"):
        if key in settings:
            clean_settings[key] = bool(settings[key])
    clean_settings["window_opacity"] = _clamp_int(
        settings.get("window_opacity"), 50, 100, 100)
    clean_settings["overlay_opacity"] = _clamp_int(
        settings.get("overlay_opacity"), 40, 100, 92)
    clean_settings["overlay_x"] = _clamp_int(
        settings.get("overlay_x"), -2000, 4000, -1)
    clean_settings["overlay_y"] = _clamp_int(
        settings.get("overlay_y"), -2000, 4000, -1)
    hotkey = settings.get("exit_hotkey")
    if isinstance(hotkey, str) and hotkey in _VALID_HOTKEY_KEYS:
        clean_settings["exit_hotkey"] = hotkey

    raw_profiles = raw.get("profiles", {})
    if not isinstance(raw_profiles, dict):
        raw_profiles = {}
    profiles: dict[str, dict] = {}
    for name, value in raw_profiles.items():
        if isinstance(name, str) and name.strip():
            profiles[name.strip()[:40]] = sanitize_profile(value, name)
    if not profiles:
        profiles = copy.deepcopy(defaults["profiles"])

    active = raw.get("active_profile")
    if active not in profiles:
        active = "Fortnite" if "Fortnite" in profiles else next(iter(profiles))
    return {
        "version": CONFIG_VERSION,
        "active_profile": active,
        "settings": clean_settings,
        "profiles": profiles,
    }


def is_portable_mode() -> bool:
    """Modo portable: existe ``portable.flag`` junto al ejecutable o un nivel arriba."""
    base = Path(sys.executable).parent if getattr(sys, "frozen", False) \
        else Path(__file__).resolve().parents[2]
    return (base / "portable.flag").exists() or (base.parent / "portable.flag").exists()


def data_directory(portable: bool | None = None) -> Path:
    if portable is None:
        portable = is_portable_mode()
    if portable:
        # Junto al ejecutable: la carpeta portable es totalmente autocontenida.
        path = Path(sys.executable).parent if getattr(sys, "frozen", False) \
            else Path(__file__).resolve().parents[2]
    else:
        path = Path(os.environ.get(
            "APPDATA", str(Path.home() / "AppData" / "Roaming"))) / APP_NAME
    path.mkdir(parents=True, exist_ok=True)
    return path


class Config(QObject):
    """Configuración en memoria con guardado automático y atómico."""

    changed = Signal()
    profile_changed = Signal(str)
    settings_changed = Signal(str)

    def __init__(self, portable: bool | None = None, parent: QObject | None = None):
        super().__init__(parent)
        self.portable = is_portable_mode() if portable is None else portable
        self.path = data_directory(self.portable) / "config.json"
        self._mutex = QMutex()
        self._data = default_config()
        self._save_timer = QTimer(self)
        self._save_timer.setSingleShot(True)
        self._save_timer.setInterval(350)
        self._save_timer.timeout.connect(self.save_now)
        self.load()

    # ------------------------------------------------------------------ lectura
    def snapshot(self) -> dict:
        """Copia completa y segura para usar desde el hilo de hooks."""
        with QMutexLocker(self._mutex):
            return copy.deepcopy(self._data)

    def settings(self) -> dict:
        with QMutexLocker(self._mutex):
            return dict(self._data["settings"])

    def setting(self, key: str, fallback=None):
        with QMutexLocker(self._mutex):
            return self._data["settings"].get(key, fallback)

    def profile_names(self) -> list[str]:
        with QMutexLocker(self._mutex):
            return list(self._data["profiles"].keys())

    def active_profile_name(self) -> str:
        with QMutexLocker(self._mutex):
            return self._data["active_profile"]

    def profile(self, name: str | None = None) -> dict:
        with QMutexLocker(self._mutex):
            target = name or self._data["active_profile"]
            return copy.deepcopy(self._data["profiles"].get(target, {}))

    # ----------------------------------------------------------------- escritura
    def mark_changed(self, setting_key: str | None = None) -> None:
        self._save_timer.start()
        self.changed.emit()
        if setting_key:
            self.settings_changed.emit(setting_key)

    def set_setting(self, key: str, value) -> None:
        with QMutexLocker(self._mutex):
            if self._data["settings"].get(key) == value:
                return
            self._data["settings"][key] = value
        self.mark_changed(key)

    def set_profile_data(self, name: str, data: dict) -> None:
        with QMutexLocker(self._mutex):
            if name not in self._data["profiles"]:
                return
            self._data["profiles"][name] = sanitize_profile(data, name)
        self.mark_changed()

    def update_macro(self, macro: str, values: dict) -> None:
        """Actualiza un bloque completo del perfil activo."""
        with QMutexLocker(self._mutex):
            active = self._data["active_profile"]
            current = self._data["profiles"].setdefault(
                active, default_macro_set(active))
            current[macro] = sanitize_profile({macro: values}, active)[macro]
        self.mark_changed()

    def set_active_profile(self, name: str) -> bool:
        with QMutexLocker(self._mutex):
            if name not in self._data["profiles"]:
                return False
            if self._data["active_profile"] == name:
                return True
            self._data["active_profile"] = name
        self.mark_changed()
        self.profile_changed.emit(name)
        return True

    def create_profile(self, name: str, template: str | None = None) -> str | None:
        name = name.strip()[:40]
        if not name:
            return None
        with QMutexLocker(self._mutex):
            if name in self._data["profiles"]:
                return None
            source = self._data["profiles"].get(template or self._data["active_profile"])
            self._data["profiles"][name] = copy.deepcopy(
                source if source else default_macro_set(name))
        self.mark_changed()
        return name

    def rename_profile(self, old: str, new: str) -> bool:
        new = new.strip()[:40]
        if not new:
            return False
        with QMutexLocker(self._mutex):
            if old not in self._data["profiles"] or new in self._data["profiles"]:
                return False
            self._data["profiles"][new] = self._data["profiles"].pop(old)
            if self._data["active_profile"] == old:
                self._data["active_profile"] = new
        self.mark_changed()
        self.profile_changed.emit(self.active_profile_name())
        return True

    def delete_profile(self, name: str) -> bool:
        with QMutexLocker(self._mutex):
            if name not in self._data["profiles"] or len(self._data["profiles"]) <= 1:
                return False
            self._data["profiles"].pop(name)
            if self._data["active_profile"] == name:
                self._data["active_profile"] = next(iter(self._data["profiles"]))
        self.mark_changed()
        self.profile_changed.emit(self.active_profile_name())
        return True

    def reset_defaults(self) -> None:
        with QMutexLocker(self._mutex):
            self._data = default_config()
        self.mark_changed()
        self.profile_changed.emit(self.active_profile_name())

    # ------------------------------------------------------------ import/export
    def export_profile(self, name: str, destination: str | Path) -> bool:
        profile = self.profile(name)
        if not profile:
            return False
        payload = {"xyron_profile": name, "version": CONFIG_VERSION, "data": profile}
        try:
            Path(destination).write_text(
                json.dumps(payload, indent=2, ensure_ascii=False), encoding="utf-8")
            return True
        except OSError:
            return False

    def import_profile(self, source: str | Path) -> str | None:
        try:
            raw = json.loads(Path(source).read_text(encoding="utf-8"))
        except (OSError, json.JSONDecodeError):
            return None
        if not isinstance(raw, dict):
            return None
        name = str(raw.get("xyron_profile") or Path(source).stem).strip()[:40]
        if not name:
            return None
        data = sanitize_profile(raw.get("data", raw), name)
        with QMutexLocker(self._mutex):
            index = 2
            original = name
            while name in self._data["profiles"]:
                index += 1
                name = f"{original} ({index})"
            self._data["profiles"][name] = data
        self.mark_changed()
        return name

    # -------------------------------------------------------------- guardado IO
    def load(self) -> None:
        try:
            raw = json.loads(self.path.read_text(encoding="utf-8"))
        except (OSError, json.JSONDecodeError):
            with QMutexLocker(self._mutex):
                self._data = default_config()
            self.save_now()
            return
        with QMutexLocker(self._mutex):
            self._data = sanitize_config(raw)

    def save_now(self) -> None:
        self._save_timer.stop()
        snapshot = self.snapshot()
        try:
            fd, tmp_name = tempfile.mkstemp(
                prefix=".xyron-", suffix=".json", dir=str(self.path.parent))
            with os.fdopen(fd, "w", encoding="utf-8") as handle:
                json.dump(snapshot, handle, indent=2, ensure_ascii=False)
                handle.flush()
                os.fsync(handle.fileno())
            os.replace(tmp_name, self.path)
        except OSError:
            try:
                if "tmp_name" in locals() and os.path.exists(tmp_name):
                    os.remove(tmp_name)
            except OSError:
                pass

    def close(self) -> None:
        self.save_now()
