"""Ajustes generales: idioma, tema, sistema, restauración y salida."""

from __future__ import annotations

from PySide6.QtCore import Qt, QSignalBlocker, Signal
from PySide6.QtWidgets import (QCheckBox, QComboBox, QFrame, QHBoxLayout, QLabel,
                               QMessageBox, QPushButton, QScrollArea, QSlider,
                               QVBoxLayout, QWidget)

from ... import __version__
from ...config import data_directory
from ...utils import (autostart_enabled, elide_path, is_admin,
                      relaunch_as_admin, set_autostart)
from ..widgets import KeyCaptureButton, SectionCard
from .base import BasePage

ACCENTS = (
    ("Rojo Xyron", "#F5353C"),
    ("Rojo oscuro", "#C62832"),
    ("Blanco", "#E9ECF3"),
    ("Gris acero", "#9AA6B8"),
    ("Cian", "#35D6F5"),
    ("Violeta", "#9B7BFF"),
)
LANGUAGES = (("Español", "es"), ("English", "en"))


class SettingsPage(BasePage):
    theme_changed = Signal(str, bool)   # color, animaciones
    opacity_changed = Signal(int)
    quit_requested = Signal()

    def __init__(self, config, engine, i18n, parent=None):
        super().__init__(config, engine, i18n, parent)
        outer = QVBoxLayout(self)
        outer.setContentsMargins(28, 24, 28, 24)
        scroll = QScrollArea(self)
        scroll.setWidgetResizable(True)
        scroll.setFrameShape(QFrame.NoFrame)
        outer.addWidget(scroll)
        container = QWidget(scroll)
        scroll.setWidget(container)
        layout = QVBoxLayout(container)
        layout.setContentsMargins(0, 0, 8, 0)
        layout.setSpacing(18)

        self.title = QLabel()
        self.title.setObjectName("title")
        self.subtitle = QLabel()
        self.subtitle.setObjectName("subtitle")
        layout.addWidget(self.title)
        layout.addWidget(self.subtitle)

        # General
        self.general_card = SectionCard("settings.general", "settings.about_text",
                                        self.i18n)
        self.language_label = QLabel()
        self.language_label.setObjectName("muted")
        self.language_combo = QComboBox()
        for label, code in LANGUAGES:
            self.language_combo.addItem(label, code)
        self.language_combo.currentIndexChanged.connect(self._on_language)
        general_row = QHBoxLayout()
        general_row.addWidget(self.language_label)
        general_row.addWidget(self.language_combo)
        general_row.addStretch(1)
        self.general_card.add(general_row)
        layout.addWidget(self.general_card)

        # Sobre otras aplicaciones / overlay
        self.overlay_card = SectionCard("settings.overlay", "settings.overlay_hint",
                                        self.i18n)
        self.always_top = QCheckBox()
        self.always_top.stateChanged.connect(
            lambda state: config.set_setting("always_on_top", bool(state)))
        self.overlay_card.add(self.always_top)
        self.overlay_mode = QCheckBox()
        self.overlay_mode.stateChanged.connect(
            lambda state: config.set_setting("overlay_mode", bool(state)))
        self.overlay_card.add(self.overlay_mode)

        overlay_opacity_row = QHBoxLayout()
        self.overlay_opacity_label = QLabel()
        self.overlay_opacity_label.setObjectName("muted")
        self.overlay_opacity_slider = QSlider(Qt.Horizontal)
        self.overlay_opacity_slider.setRange(40, 100)
        self.overlay_opacity_slider.setSingleStep(5)
        self.overlay_opacity_slider.valueChanged.connect(self._on_overlay_opacity)
        self.overlay_opacity_value = QLabel()
        self.overlay_opacity_value.setMinimumWidth(42)
        overlay_opacity_row.addWidget(self.overlay_opacity_label)
        overlay_opacity_row.addWidget(self.overlay_opacity_slider)
        overlay_opacity_row.addWidget(self.overlay_opacity_value)
        self.overlay_card.add(overlay_opacity_row)

        self.exit_hotkey_enabled = QCheckBox()
        self.exit_hotkey_enabled.stateChanged.connect(
            lambda state: config.set_setting("exit_hotkey_enabled", bool(state)))
        self.overlay_card.add(self.exit_hotkey_enabled)
        hotkey_row = QHBoxLayout()
        self.hotkey_label = QLabel()
        self.hotkey_label.setObjectName("muted")
        self.exit_key = KeyCaptureButton(
            engine, i18n, {"kind": "key", "id": str(config.setting("exit_hotkey", "q"))})
        self.exit_key.targetChanged.connect(self._on_exit_key)
        self.hotkey_hint = QLabel()
        self.hotkey_hint.setObjectName("cardDesc")
        self.hotkey_hint.setWordWrap(True)
        hotkey_row.addWidget(self.hotkey_label)
        hotkey_row.addWidget(self.exit_key)
        hotkey_row.addStretch(1)
        self.overlay_card.add(hotkey_row)
        self.overlay_card.add(self.hotkey_hint)

        self.admin_hint = QLabel()
        self.admin_hint.setObjectName("cardDesc")
        self.admin_hint.setWordWrap(True)
        self.overlay_card.add(self.admin_hint)
        self.admin_button = QPushButton()
        self.admin_button.setObjectName("ghost")
        self.admin_button.clicked.connect(self._run_as_admin)
        self.overlay_card.add(self.admin_button)
        layout.addWidget(self.overlay_card)

        # Apariencia
        self.appearance_card = SectionCard("settings.appearance", "home.subtitle",
                                           self.i18n)
        accent_row = QHBoxLayout()
        self.accent_label = QLabel()
        self.accent_label.setObjectName("muted")
        self.accent_combo = QComboBox()
        for label, color in ACCENTS:
            self.accent_combo.addItem(label, color)
        self.accent_combo.currentIndexChanged.connect(self._on_accent)
        accent_row.addWidget(self.accent_label)
        accent_row.addWidget(self.accent_combo)
        accent_row.addStretch(1)
        self.appearance_card.add(accent_row)

        self.animations = QCheckBox()
        self.animations.stateChanged.connect(self._on_animations)
        self.appearance_card.add(self.animations)

        opacity_row = QHBoxLayout()
        self.opacity_label = QLabel()
        self.opacity_label.setObjectName("muted")
        self.opacity_slider = QSlider()
        self.opacity_slider.setOrientation(Qt.Horizontal)
        self.opacity_slider.setRange(50, 100)
        self.opacity_slider.setSingleStep(5)
        self.opacity_slider.valueChanged.connect(self._on_opacity)
        self.opacity_value = QLabel()
        self.opacity_value.setMinimumWidth(42)
        opacity_row.addWidget(self.opacity_label)
        opacity_row.addWidget(self.opacity_slider)
        opacity_row.addWidget(self.opacity_value)
        self.appearance_card.add(opacity_row)
        layout.addWidget(self.appearance_card)

        # Sistema
        self.system_card = SectionCard("settings.system", "settings.autostart_hint",
                                       self.i18n)
        self.autostart = QCheckBox()
        self.autostart.stateChanged.connect(self._on_autostart)
        self.system_card.add(self.autostart)
        self.tray = QCheckBox()
        self.tray.stateChanged.connect(
            lambda state: config.set_setting("minimize_to_tray", bool(state)))
        self.system_card.add(self.tray)
        self.close_tray = QCheckBox()
        self.close_tray.stateChanged.connect(
            lambda state: config.set_setting("close_to_tray", bool(state)))
        self.system_card.add(self.close_tray)
        self.notifications = QCheckBox()
        self.notifications.stateChanged.connect(
            lambda state: config.set_setting("notifications", bool(state)))
        self.system_card.add(self.notifications)
        layout.addWidget(self.system_card)

        # Seguridad / about
        self.safety_card = SectionCard("settings.danger", "settings.about_text",
                                       self.i18n)
        self.reset_button = QPushButton()
        self.reset_button.setObjectName("danger")
        self.reset_button.clicked.connect(self._reset)
        self.quit_button = QPushButton()
        self.quit_button.setObjectName("danger")
        self.quit_button.clicked.connect(self.quit_requested.emit)
        self.safety_card.add(self.reset_button)
        self.safety_card.add(self.quit_button)
        self.about = QLabel()
        self.about.setObjectName("muted")
        self.about.setWordWrap(True)
        self.safety_card.add(self.about)
        self.location = QLabel()
        self.location.setObjectName("muted")
        self.safety_card.add(self.location)
        layout.addWidget(self.safety_card)
        layout.addStretch(1)

        config.settings_changed.connect(self.reload)
        i18n.language_changed.connect(self.retranslate)
        self.retranslate()
        self.reload()

    # ------------------------------------------------------------------- datos
    def reload(self) -> None:
        self._loading = True
        settings = self.config.settings()
        with QSignalBlocker(self.language_combo):
            index = self.language_combo.findData(settings["language"])
            if index >= 0:
                self.language_combo.setCurrentIndex(index)
        with QSignalBlocker(self.accent_combo):
            index = self.accent_combo.findData(settings["accent"])
            if index >= 0:
                self.accent_combo.setCurrentIndex(index)
        for widget, key in (
            (self.animations, "animations"),
            (self.always_top, "always_on_top"),
            (self.overlay_mode, "overlay_mode"),
            (self.exit_hotkey_enabled, "exit_hotkey_enabled"),
            (self.autostart, "autostart"),
            (self.tray, "minimize_to_tray"),
            (self.close_tray, "close_to_tray"),
            (self.notifications, "notifications"),
        ):
            with QSignalBlocker(widget):
                widget.setChecked(bool(settings[key]))
        self.exit_key.set_target({"kind": "key", "id": settings["exit_hotkey"]})
        with QSignalBlocker(self.opacity_slider):
            self.opacity_slider.setValue(int(settings["window_opacity"]))
        self.opacity_value.setText(f"{self.opacity_slider.value()} %")
        with QSignalBlocker(self.overlay_opacity_slider):
            self.overlay_opacity_slider.setValue(int(settings["overlay_opacity"]))
        self.overlay_opacity_value.setText(f"{self.overlay_opacity_slider.value()} %")
        with QSignalBlocker(self.autostart):
            self.autostart.setChecked(autostart_enabled())
        self._loading = False

    def _on_language(self) -> None:
        if self._loading:
            return
        code = self.language_combo.currentData()
        self.config.set_setting("language", code)
        self.i18n.set_language(code)

    def _on_accent(self) -> None:
        if self._loading:
            return
        color = self.accent_combo.currentData()
        self.config.set_setting("accent", color)
        self.theme_changed.emit(color, bool(self.config.setting("animations", True)))

    def _on_animations(self, state: int) -> None:
        if self._loading:
            return
        enabled = bool(state)
        self.config.set_setting("animations", enabled)
        self.theme_changed.emit(self.config.setting("accent", "#F5353C"), enabled)

    def _on_opacity(self, value: int) -> None:
        self.opacity_value.setText(f"{value} %")
        if self._loading:
            return
        self.config.set_setting("window_opacity", value)
        self.opacity_changed.emit(value)

    def _on_overlay_opacity(self, value: int) -> None:
        self.overlay_opacity_value.setText(f"{value} %")
        if self._loading:
            return
        self.config.set_setting("overlay_opacity", value)

    def _on_exit_key(self, target: dict) -> None:
        if self._loading:
            return
        if target.get("kind") != "key":
            self.exit_key.set_target(
                {"kind": "key", "id": str(self.config.setting("exit_hotkey", "q"))})
            return
        self.config.set_setting("exit_hotkey", target["id"])
        self.hotkey_hint.setText(self.tr("settings.exit_hotkey_hint"))

    def _run_as_admin(self) -> None:
        if is_admin():
            return
        if relaunch_as_admin(["--admin"]):
            self.engine.activity.emit("ok", self.tr("msg.admin_done"))
            self.quit_requested.emit()
            return
        QMessageBox.warning(self, self.tr("settings.run_admin"),
                            self.tr("settings.admin_error"))

    def _on_autostart(self, state: int) -> None:
        if self._loading:
            return
        enabled = bool(state)
        if not set_autostart(enabled):
            QMessageBox.warning(self, self.tr("settings.system"),
                                self.tr("settings.autostart_error"))
            with QSignalBlocker(self.autostart):
                self.autostart.setChecked(not enabled)
            return
        self.config.set_setting("autostart", enabled)

    def _reset(self) -> None:
        answer = QMessageBox.question(
            self, self.tr("settings.reset"), self.tr("settings.reset_confirm"),
            QMessageBox.Yes | QMessageBox.No, QMessageBox.No)
        if answer != QMessageBox.Yes:
            return
        self.config.reset_defaults()
        self.engine.activity.emit("ok", self.tr("msg.reset_done"))
        self.reload()

    def retranslate(self) -> None:
        self.title.setText(self.tr("settings.title"))
        self.subtitle.setText(self.tr("home.subtitle"))
        for card in (self.general_card, self.overlay_card, self.appearance_card,
                     self.system_card, self.safety_card):
            card.set_language()
        self.language_label.setText(self.tr("settings.language"))
        self.always_top.setText(self.tr("settings.always_on_top"))
        self.overlay_mode.setText(self.tr("settings.overlay_mode"))
        self.overlay_opacity_label.setText(self.tr("settings.opacity"))
        self.exit_hotkey_enabled.setText(self.tr("settings.exit_hotkey"))
        self.hotkey_label.setText(self.tr("settings.exit_hotkey") + ": Ctrl+Shift")
        self.hotkey_hint.setText(self.tr("settings.exit_hotkey_hint"))
        elevated = is_admin()
        self.admin_hint.setText(
            self.tr("settings.admin_active") if elevated
            else self.tr("settings.run_admin_hint"))
        self.admin_button.setText(self.tr("settings.run_admin"))
        self.admin_button.setEnabled(not elevated)
        self.exit_key.set_language()
        self.accent_label.setText(self.tr("settings.accent"))
        self.animations.setText(self.tr("settings.animations"))
        self.opacity_label.setText(self.tr("settings.opacity"))
        self.autostart.setText(self.tr("settings.autostart"))
        self.autostart.setToolTip(self.tr("settings.autostart_hint"))
        self.tray.setText(self.tr("settings.tray"))
        self.close_tray.setText(self.tr("settings.close_tray"))
        self.notifications.setText(self.tr("settings.notifications"))
        self.reset_button.setText(self.tr("settings.reset"))
        self.quit_button.setText(self.tr("settings.quit"))
        self.about.setText(self.tr("settings.about_text", version=__version__))
        self.location.setText(
            self.tr("settings.data_location") + ": "
            + elide_path(data_directory(self.config.portable)))
