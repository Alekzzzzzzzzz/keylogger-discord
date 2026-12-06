"""Prueba de interfaz sin escritorio real (QT_QPA_PLATFORM=offscreen)."""

from __future__ import annotations

import os
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "src"))

from PySide6.QtCore import Qt  # noqa: E402
from PySide6.QtGui import QCloseEvent  # noqa: E402
from PySide6.QtWidgets import QApplication, QPushButton  # noqa: E402

from xyron.config import Config  # noqa: E402
from xyron.i18n import I18N  # noqa: E402
from xyron.macro_engine import MacroEngine  # noqa: E402
from xyron.ui.main_window import PAGE_KEYS, MainWindow  # noqa: E402

app = QApplication.instance() or QApplication([])


class UISmokeTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        patcher = patch("xyron.config.data_directory",
                        return_value=Path(self.temp.name))
        patcher.start()
        self.addCleanup(patcher.stop)
        patcher2 = patch("xyron.ui.pages.settings.set_autostart", return_value=True)
        patcher2.start()
        self.addCleanup(patcher2.stop)
        self.config = Config(portable=False)
        self.i18n = I18N(self.config.setting("language", "es"))
        self.engine = MacroEngine(self.config)
        self.window = MainWindow(self.config, self.engine, self.i18n)
        self.addCleanup(self._close)

    def _close(self):
        self.window._force_quit = True
        self.window.close()

    def test_all_pages_load_and_navigate(self):
        for key in PAGE_KEYS:
            self.window.navigate(key, animate=False)
            self.assertIs(self.window.stack.currentWidget(), self.window.pages[key])
            page = self.window.pages[key]
            self.assertGreater(len(page.findChildren(QPushButton)), 0)

    def test_master_and_module_toggles(self):
        dashboard = self.window.pages["home"]
        self.assertTrue(self.config.setting("master_enabled"))
        dashboard.master_toggle.click()
        self.assertFalse(self.config.setting("master_enabled"))
        dashboard.master_toggle.click()
        self.assertTrue(self.config.setting("master_enabled"))
        insta = self.config.profile()["instabuild"]
        before = insta["enabled"]
        dashboard._module_toggles["instabuild"].click()
        self.assertEqual(
            self.config.profile()["instabuild"]["enabled"], not before)

    def test_instabuild_capture_and_sequence(self):
        self.window.navigate("instabuild", animate=False)
        page = self.window.pages["instabuild"]
        before = page.toggle.isChecked()
        page.toggle.click()
        self.assertEqual(page.toggle.isChecked(), not before)
        page.activation.start_capture()
        self.assertIsNotNone(self.engine.capture_token)
        self.engine.handle_event({"kind": "key", "id": "f9"})
        self.assertEqual(page.activation.target()["id"], "f9")
        self.assertEqual(
            self.config.profile()["instabuild"]["activation"]["id"], "f9")
        before = len(page.editor.rows)
        page.editor.add_button.click()
        self.assertEqual(len(page.editor.rows), before + 1)
        page.editor.rows[-1].delay.setValue(77)
        self.assertEqual(self.config.profile()["instabuild"]["steps"][-1]["delay"], 77)
        page.editor.rows[-1].removed.emit(len(page.editor.rows) - 1)
        self.assertEqual(len(page.editor.rows), before)

    def test_settings_language_and_theme(self):
        self.window.navigate("settings", animate=False)
        page = self.window.pages["settings"]
        index = page.language_combo.findData("en")
        page.language_combo.setCurrentIndex(index)
        self.assertEqual(self.i18n.language, "en")
        self.assertEqual(self.config.setting("language"), "en")
        self.assertIn("Home", self.window.nav_buttons["home"].text())
        index = page.accent_combo.findData("#35D6F5")
        page.accent_combo.setCurrentIndex(index)
        self.assertEqual(self.config.setting("accent"), "#35D6F5")
        page.animations.setChecked(False)
        self.assertFalse(self.config.setting("animations"))
        page.opacity_slider.setValue(80)
        self.assertEqual(self.config.setting("window_opacity"), 80)

    def test_persistence_after_ui_changes(self):
        self.window.pages["home"].master_toggle.click()
        self.config.save_now()
        fresh = Config(portable=False)
        self.assertFalse(fresh.setting("master_enabled"))

    def test_overlay_and_exit_ui(self):
        dashboard = self.window.pages["home"]
        self.assertFalse(self.config.setting("overlay_mode"))
        dashboard.overlay_button.click()
        self.assertTrue(self.config.setting("overlay_mode"))
        self.assertTrue(self.window.overlay.isVisible())
        self.window.overlay.profile_combo.setCurrentText("Personalizado")
        self.assertEqual(self.config.active_profile_name(), "Personalizado")
        self.window.overlay.restore_requested.emit()
        self.assertFalse(self.config.setting("overlay_mode"))

        self.window.navigate("settings", animate=False)
        page = self.window.pages["settings"]
        page.always_top.setChecked(True)
        self.assertTrue(self.config.setting("always_on_top"))
        page.overlay_mode.setChecked(True)
        self.assertTrue(self.config.setting("overlay_mode"))
        page.exit_hotkey_enabled.setChecked(False)
        self.assertFalse(self.config.setting("exit_hotkey_enabled"))
        page.overlay_opacity_slider.setValue(70)
        self.assertEqual(self.config.setting("overlay_opacity"), 70)

    def test_close_button_exits_when_elevated(self):
        self.config.set_setting("close_to_tray", True)
        self.window.show()
        event = QCloseEvent()
        with patch("xyron.ui.main_window.is_admin", return_value=True), \
                patch("xyron.ui.main_window.QApplication.instance") as instance:
            self.window.closeEvent(event)
            instance.return_value.quit.assert_called_once()
        self.assertTrue(event.isAccepted())

        self.window.show()
        event = QCloseEvent()
        with patch("xyron.ui.main_window.is_admin", return_value=False), \
                patch("xyron.ui.main_window.QSystemTrayIcon.isSystemTrayAvailable",
                      return_value=True):
            self.window.closeEvent(event)
        self.assertFalse(event.isAccepted())

    def test_overlay_module_toggles(self):
        dashboard = self.window.pages["home"]
        dashboard.overlay_button.click()
        overlay = self.window.overlay
        before = self.config.profile()["drag"]["enabled"]
        overlay.module_checks["drag"].click()
        self.assertEqual(self.config.profile()["drag"]["enabled"], not before)
        overlay.master_toggle.click()
        self.assertFalse(self.config.setting("master_enabled"))
        self.window.restore_from_overlay()

    def test_profile_switch_from_ui(self):
        self.config.create_profile("Prueba UI")
        page = self.window.pages["profiles"]
        page.reload()
        items = page.list.findItems("Prueba UI", Qt.MatchExactly)
        self.assertTrue(items)
        page.list.setCurrentItem(items[0])
        page.activate_button.click()
        self.assertEqual(self.config.active_profile_name(), "Prueba UI")


if __name__ == "__main__":
    unittest.main(verbosity=2)
