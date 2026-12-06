"""Pruebas de configuración, perfiles, mapas de teclas y motor de macros."""

from __future__ import annotations

import json
import os
import sys
import tempfile
import threading
import time
import unittest
from pathlib import Path
from unittest.mock import patch

os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "src"))

from PySide6.QtCore import Qt  # noqa: E402
from PySide6.QtWidgets import QApplication  # noqa: E402

from xyron.config import Config, default_config, sanitize_config  # noqa: E402
from xyron.keys import describe, normalize_target, vk_for  # noqa: E402
from xyron.macro_engine import MacroEngine  # noqa: E402

app = QApplication.instance() or QApplication([])


class ConfigTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.path = Path(self.temp.name)
        self.patcher = patch("xyron.config.data_directory", return_value=self.path)
        self.patcher.start()
        self.addCleanup(self.patcher.stop)
        self.config = Config(portable=False)
        self.addCleanup(self.config.close)

    def test_defaults(self):
        self.assertEqual(self.config.active_profile_name(), "Fortnite")
        self.assertEqual(set(self.config.profile_names()),
                         {"Fortnite", "Personalizado"})
        self.assertTrue(self.config.setting("master_enabled"))

    def test_save_load_roundtrip(self):
        macro = self.config.profile("Fortnite")["instabuild"]
        macro["activation"] = {"kind": "key", "id": "f8"}
        macro["steps"][0]["delay"] = 123
        self.config.update_macro("instabuild", macro)
        self.config.set_setting("language", "en")
        self.config.save_now()
        raw = json.loads((self.path / "config.json").read_text(encoding="utf-8"))
        self.assertEqual(raw["settings"]["language"], "en")
        fresh = Config(portable=False)
        self.assertEqual(fresh.setting("language"), "en")
        self.assertEqual(fresh.profile()["instabuild"]["steps"][0]["delay"], 123)
        self.assertEqual(fresh.profile()["instabuild"]["activation"]["id"], "f8")

    def test_profiles(self):
        self.assertEqual(self.config.create_profile("Beta"), "Beta")
        self.assertIsNone(self.config.create_profile("Beta"))
        self.assertTrue(self.config.rename_profile("Beta", "Gamma"))
        self.assertFalse(self.config.rename_profile("Gamma", "Fortnite"))
        self.assertTrue(self.config.set_active_profile("Gamma"))
        self.assertEqual(self.config.active_profile_name(), "Gamma")
        self.assertTrue(self.config.delete_profile("Gamma"))
        self.assertNotIn("Gamma", self.config.profile_names())
        self.assertEqual(self.config.active_profile_name(), "Fortnite")
        self.assertFalse(self.config.delete_profile("Fortnite") if
                         len(self.config.profile_names()) == 1 else False)

    def test_export_import(self):
        target = self.path / "export.json"
        self.assertTrue(self.config.export_profile("Fortnite", target))
        self.config.set_active_profile("Personalizado")
        imported = self.config.import_profile(target)
        self.assertIsNotNone(imported)
        self.assertIn(imported, self.config.profile_names())

    def test_sanitizes_bad_input(self):
        raw = {"settings": {"language": "xx", "accent": "no", "window_opacity": 999},
               "profiles": {"Rota": {"instabuild": {
                   "activation": {"kind": "key", "id": "__invalid__"},
                   "steps": [{"id": "q", "delay": -50, "kind": "key"}]}}},
               "active_profile": "Inexistente"}
        clean = sanitize_config(raw)
        self.assertEqual(clean["settings"]["language"], "es")
        self.assertEqual(clean["settings"]["window_opacity"], 100)
        self.assertEqual(clean["active_profile"], "Rota")
        self.assertEqual(clean["profiles"]["Rota"]["instabuild"]["activation"]["id"], "f")

    def test_overlay_defaults_and_sanitizing(self):
        self.assertFalse(self.config.setting("always_on_top"))
        self.assertFalse(self.config.setting("overlay_mode"))
        self.assertEqual(self.config.setting("exit_hotkey"), "q")
        raw = default_config()
        raw["settings"].update({
            "always_on_top": True, "overlay_mode": True,
            "overlay_opacity": 999, "exit_hotkey": "__invalid__",
        })
        clean = sanitize_config(raw)
        self.assertTrue(clean["settings"]["always_on_top"])
        self.assertTrue(clean["settings"]["overlay_mode"])
        self.assertEqual(clean["settings"]["overlay_opacity"], 100)
        self.assertEqual(clean["settings"]["exit_hotkey"], "q")

    def test_independent_profiles(self):
        self.config.set_active_profile("Personalizado")
        macro = self.config.profile()["instabuild"]
        macro["steps"] = [{"kind": "key", "id": "z", "delay": 10, "hold": 0}]
        self.config.update_macro("instabuild", macro)
        self.config.set_active_profile("Fortnite")
        self.assertEqual(self.config.profile()["instabuild"]["steps"][0]["id"], "q")


class KeyTests(unittest.TestCase):
    def test_vk_mapping(self):
        self.assertEqual(vk_for("a"), 0x41)
        self.assertEqual(vk_for("f12"), 0x7B)
        self.assertEqual(normalize_target({"kind": "button", "id": "x1"}),
                         {"kind": "button", "id": "x1"})
        self.assertEqual(normalize_target({"kind": "key", "id": "nope"})["id"], "f")
        self.assertEqual(describe({"kind": "key", "id": "space"}, "en"), "Space")
        self.assertEqual(describe({"kind": "button", "id": "x1"}, "es"),
                         "Lateral 1 (atrás)")


class EngineTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        patcher = patch("xyron.config.data_directory", return_value=Path(self.temp.name))
        patcher.start()
        self.addCleanup(patcher.stop)
        self.config = Config(portable=False)
        self.addCleanup(self.config.close)
        self.engine = MacroEngine(self.config)
        self.calls: list[dict] = []
        self.finished = threading.Event()
        self.engine.macro_finished.connect(
            lambda _name: self.finished.set(), Qt.DirectConnection)
        patcher2 = patch("xyron.macro_engine.Sender.tap",
                         side_effect=lambda step: self.calls.append(dict(step)))
        patcher2.start()
        self.addCleanup(patcher2.stop)

    def _profile(self, name="Fortnite"):
        return self.config.profile(name)

    def _wait(self):
        self.assertTrue(self.finished.wait(2), "La macro no terminó a tiempo")
        self.finished.clear()

    def test_instabuild_trigger(self):
        profile = self._profile()
        profile["instabuild"]["steps"] = [
            {"kind": "key", "id": "q", "delay": 0, "hold": 0},
            {"kind": "key", "id": "w", "delay": 0, "hold": 0},
        ]
        self.config.set_profile_data("Fortnite", profile)
        blocked = self.engine.handle_event({"kind": "key", "id": "f"})
        self.assertTrue(blocked)
        self._wait()
        self.assertEqual([c["id"] for c in self.calls], ["q", "w"])

    def test_disabled_and_wrong_key(self):
        profile = self._profile()
        profile["instabuild"]["enabled"] = False
        self.config.set_profile_data("Fortnite", profile)
        self.assertFalse(self.engine.handle_event({"kind": "key", "id": "f"}))
        time.sleep(0.1)
        self.assertEqual(self.calls, [])

    def test_drag_confirm(self):
        profile = self._profile()
        profile["drag"]["enabled"] = True
        profile["drag"]["steps"] = [
            {"kind": "key", "id": "e", "delay": 0, "hold": 0}]
        profile["drag"]["delay"] = 0
        self.config.set_profile_data("Fortnite", profile)
        self.engine.handle_event({"kind": "button", "id": "left"})
        self._wait()
        self.assertEqual([c["id"] for c in self.calls], ["e", "right"])

    def test_edit_action_order(self):
        profile = self._profile()
        profile["editaction"]["enabled"] = True
        profile["editaction"]["actions"] = [
            {"kind": "key", "id": "1", "delay": 0, "hold": 0},
            {"kind": "key", "id": "2", "delay": 0, "hold": 0},
        ]
        self.config.set_profile_data("Fortnite", profile)
        self.engine.handle_event({"kind": "button", "id": "right"})
        self._wait()
        self.assertEqual([c["id"] for c in self.calls], ["1", "2", "e"])

    def test_master_switch(self):
        self.config.set_setting("master_enabled", False)
        self.assertFalse(self.engine.handle_event({"kind": "key", "id": "f"}))
        time.sleep(0.1)
        self.assertEqual(self.calls, [])

    def test_global_exit_shortcut(self):
        quits = []
        self.engine.quit_shortcut.connect(lambda: quits.append(1), Qt.DirectConnection)
        event = {"kind": "key", "id": "q", "modifiers": {"ctrl", "shift"}}
        self.assertTrue(self.engine.handle_event(event))
        self.assertEqual(len(quits), 1)
        self.assertFalse(self.engine.handle_event({"kind": "key", "id": "q"}))
        self.assertEqual(len(quits), 1)
        self.config.set_setting("exit_hotkey_enabled", False)
        self.assertFalse(self.engine.handle_event(event))
        self.assertEqual(len(quits), 1)

    def test_capture(self):
        captured = []
        token = object()
        self.engine.capture_done.connect(
            lambda tok, target: captured.append((tok, target)))
        self.engine.begin_capture(token)
        self.assertTrue(self.engine.handle_event({"kind": "button", "id": "x2"}))
        self.assertEqual(captured[0][0], token)
        self.assertEqual(captured[0][1], {"kind": "button", "id": "x2"})
        self.assertIsNone(self.engine.capture_token)


if __name__ == "__main__":
    unittest.main(verbosity=2)
