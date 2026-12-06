"""Panel principal con interruptor maestro, estado de módulos y registro."""

from __future__ import annotations

from PySide6.QtCore import QSignalBlocker, Qt, Signal
from PySide6.QtGui import QColor
from PySide6.QtWidgets import (QComboBox, QFrame, QHBoxLayout, QLabel,
                               QListWidget, QListWidgetItem, QPushButton,
                               QScrollArea, QVBoxLayout, QWidget)

from ... import APP_NAME, __version__
from ...macro_engine import MACRO_LABELS, MACRO_NAMES
from ...utils import timestamp
from ..widgets import SectionCard, StatCard, ToggleSwitch
from .base import BasePage


class DashboardPage(BasePage):
    navigate_requested = Signal(str)
    quit_requested = Signal()

    def __init__(self, config, engine, i18n, parent=None):
        super().__init__(config, engine, i18n, parent)
        self._module_toggles: dict[str, ToggleSwitch] = {}
        self._module_labels: dict[str, QLabel] = {}
        self._module_dots: dict[str, QLabel] = {}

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

        header = QHBoxLayout()
        header_text = QVBoxLayout()
        header_text.setSpacing(2)
        self.title = QLabel()
        self.title.setObjectName("title")
        self.subtitle = QLabel()
        self.subtitle.setObjectName("subtitle")
        header_text.addWidget(self.title)
        header_text.addWidget(self.subtitle)
        header.addLayout(header_text, 1)
        self.state_pill = QLabel()
        self.state_pill.setObjectName("pill")
        self.state_pill.setAlignment(Qt.AlignCenter)
        header.addWidget(self.state_pill, 0, Qt.AlignTop)
        layout.addLayout(header)

        hero = QFrame()
        hero.setObjectName("card")
        hero_layout = QVBoxLayout(hero)
        hero_layout.setContentsMargins(22, 20, 22, 20)
        hero_layout.setSpacing(16)

        master_row = QHBoxLayout()
        master_text = QVBoxLayout()
        master_text.setSpacing(2)
        self.master_label = QLabel()
        self.master_label.setStyleSheet("font-size: 16px; font-weight: 700;")
        self.master_hint = QLabel()
        self.master_hint.setObjectName("cardDesc")
        master_text.addWidget(self.master_label)
        master_text.addWidget(self.master_hint)
        master_row.addLayout(master_text, 1)
        self.master_toggle = ToggleSwitch(True)
        self.master_toggle.toggled.connect(self._on_master)
        master_row.addWidget(self.master_toggle)
        hero_layout.addLayout(master_row)

        profile_row = QHBoxLayout()
        self.profile_label = QLabel()
        self.profile_label.setObjectName("muted")
        self.profile_combo = QComboBox()
        self.profile_combo.setMinimumWidth(200)
        self.profile_combo.currentTextChanged.connect(self._on_profile)
        profile_row.addWidget(self.profile_label)
        profile_row.addWidget(self.profile_combo)
        profile_row.addStretch(1)
        hero_layout.addLayout(profile_row)

        stats_row = QHBoxLayout()
        self.stat_modules = StatCard("—", "0/3")
        self.stat_profile = StatCard("—", "—")
        self.stat_state = StatCard("—", "—")
        self.stat_overlay = StatCard("—", "OFF")
        for card in (self.stat_modules, self.stat_profile,
                     self.stat_state, self.stat_overlay):
            stats_row.addWidget(card, 1)
        hero_layout.addLayout(stats_row)
        layout.addWidget(hero)

        # Estado de los módulos
        self.status_card = SectionCard("home.status", "home.tip", self.i18n)
        for name in MACRO_NAMES:
            row = QFrame()
            row.setObjectName("stepRow")
            row_layout = QHBoxLayout(row)
            row_layout.setContentsMargins(14, 10, 14, 10)
            dot = QLabel()
            dot.setObjectName("statusDot")
            label = QLabel(MACRO_LABELS["es"][name])
            label.setStyleSheet("font-weight: 600; min-width: 110px;")
            state = QLabel()
            state.setObjectName("muted")
            toggle = ToggleSwitch(False)
            toggle.toggled.connect(lambda checked, n=name: self._on_module(n, checked))
            open_button = QPushButton()
            open_button.setObjectName("ghost")
            open_button.clicked.connect(
                lambda _=False, n=name: self.navigate_requested.emit(n))
            row_layout.addWidget(dot)
            row_layout.addWidget(label)
            row_layout.addWidget(state)
            row_layout.addStretch(1)
            row_layout.addWidget(open_button)
            row_layout.addWidget(toggle)
            self.status_card.add(row)
            self._module_toggles[name] = toggle
            self._module_labels[name] = label
            self._module_dots[name] = dot
            self._module_open = getattr(self, "_module_open", {})
            self._module_open[name] = open_button
        layout.addWidget(self.status_card)

        # Accesos rápidos
        self.quick_card = SectionCard("home.quick", "home.subtitle", self.i18n)
        quick_row = QHBoxLayout()
        self.stop_button = QPushButton()
        self.stop_button.setObjectName("danger")
        self.stop_button.clicked.connect(self.engine.stop_all)
        quick_row.addWidget(self.stop_button)
        self.overlay_button = QPushButton()
        self.overlay_button.setObjectName("primary")
        self.overlay_button.clicked.connect(self._toggle_overlay)
        quick_row.addWidget(self.overlay_button)
        for name, key in (("instabuild", "nav.instabuild"),
                          ("drag", "nav.drag"),
                          ("editaction", "nav.edit")):
            button = QPushButton()
            button.setObjectName("ghost")
            button.clicked.connect(
                lambda _=False, n=name: self.navigate_requested.emit(n))
            quick_row.addWidget(button)
            setattr(self, f"_quick_{name}", button)
            self._quick_keys = getattr(self, "_quick_keys", {})
            self._quick_keys[name] = key
        self.quit_button = QPushButton()
        self.quit_button.setObjectName("danger")
        self.quit_button.clicked.connect(self.quit_requested.emit)
        quick_row.addStretch(1)
        quick_row.addWidget(self.quit_button)
        self.quick_card.add(quick_row)
        layout.addWidget(self.quick_card)

        # Registro
        self.log_card = SectionCard("home.log", "home.tip", self.i18n)
        self.log_list = QListWidget()
        self.log_list.setMaximumHeight(180)
        self.log_card.add(self.log_list)
        layout.addWidget(self.log_card)
        layout.addStretch(1)

        self.config.profile_changed.connect(self.reload)
        self.engine.activity.connect(self._append_log)
        self.engine.macro_started.connect(
            lambda name: self._set_running(name, True))
        self.engine.macro_finished.connect(
            lambda name: self._set_running(name, False))
        self.retranslate()
        self.reload()

    # ------------------------------------------------------------ actualización
    def reload(self) -> None:
        self._loading = True
        settings = self.config.settings()
        with QSignalBlocker(self.master_toggle):
            self.master_toggle.setChecked(bool(settings["master_enabled"]))
        with QSignalBlocker(self.profile_combo):
            self.profile_combo.clear()
            self.profile_combo.addItems(self.config.profile_names())
            self.profile_combo.setCurrentText(self.config.active_profile_name())
        profile = self.config.profile()
        for name in MACRO_NAMES:
            enabled = bool(profile.get(name, {}).get("enabled", False))
            with QSignalBlocker(self._module_toggles[name]):
                self._module_toggles[name].setChecked(enabled)
        self._loading = False
        self._refresh_status()

    def _refresh_status(self) -> None:
        profile = self.config.profile()
        master = bool(self.config.setting("master_enabled", True))
        active_count = sum(
            1 for name in MACRO_NAMES
            if profile.get(name, {}).get("enabled") and master)
        self.stat_modules.value.setText(f"{active_count}/3")
        self.stat_profile.value.setText(self.config.active_profile_name())
        self.stat_state.value.setText(
            self.tr("common.enabled") if master else self.tr("common.disabled"))
        overlay_on = bool(self.config.setting("overlay_mode", False))
        self.stat_overlay.label.setText(self.tr("home.overlay"))
        self.stat_overlay.value.setText(
            self.tr("common.on") if overlay_on else self.tr("common.off"))
        self.state_pill.setText(
            f"{self.tr('common.on') if master else self.tr('common.off')}"
            f"  ·  {self.config.active_profile_name()}")
        self.state_pill.setObjectName("pillOn" if master else "pill")
        self.style().unpolish(self.state_pill)
        self.style().polish(self.state_pill)
        for name in MACRO_NAMES:
            enabled = bool(profile.get(name, {}).get("enabled", False)) and master
            color = "#F5353C" if enabled else "#3B4352"
            self._module_dots[name].setStyleSheet(
                f"background: {color}; border-radius: 5px;")
            self._module_labels[name].setText(MACRO_LABELS[self.i18n.language][name])
            if enabled:
                text = (self.tr("home.stop") if self.engine.is_running(name)
                        else self.tr("common.active"))
            else:
                text = self.tr("common.inactive")
            self._module_labels[name].setToolTip(text)

    def _set_running(self, name: str, running: bool) -> None:
        self._refresh_status()
        if running:
            self._append_log("info", f"{MACRO_LABELS['es'][name]} ▶")

    def _toggle_overlay(self) -> None:
        enabled = not bool(self.config.setting("overlay_mode", False))
        self.config.set_setting("overlay_mode", enabled)

    def _on_master(self, checked: bool) -> None:
        if self._loading:
            return
        self.config.set_setting("master_enabled", checked)
        self._refresh_status()

    def _on_module(self, name: str, checked: bool) -> None:
        if self._loading:
            return
        macro = dict(self.config.profile().get(name, {}))
        macro["enabled"] = checked
        self.config.update_macro(name, macro)
        self._refresh_status()

    def _on_profile(self, name: str) -> None:
        if not self._loading and name:
            self.config.set_active_profile(name)

    def _append_log(self, level: str, message: str) -> None:
        colors = {"ok": "#5ED49B", "warn": "#FFCE67",
                  "error": "#FF6B73", "info": "#AAB3C4"}
        item = QListWidgetItem(f"{timestamp()}  {message}")
        item.setForeground(QColor(colors.get(level, colors["info"])))
        self.log_list.insertItem(0, item)
        while self.log_list.count() > 100:
            self.log_list.takeItem(self.log_list.count() - 1)

    # --------------------------------------------------------------- idioma/i18n
    def retranslate(self) -> None:
        self.title.setText(f"{APP_NAME}  v{__version__}")
        self.subtitle.setText(self.tr("home.subtitle"))
        self.master_label.setText(self.tr("home.master"))
        self.master_hint.setText(self.tr("home.master_hint"))
        self.profile_label.setText(self.tr("home.active_profile"))
        self.stat_modules.label.setText(self.tr("home.modules"))
        self.stat_profile.label.setText(self.tr("home.active_profile"))
        self.stat_state.label.setText(self.tr("home.master"))
        self.status_card.set_language()
        self.quick_card.set_language()
        self.log_card.set_language()
        self.stop_button.setText(self.tr("home.stop"))
        self.overlay_button.setText(self.tr("home.overlay"))
        self.quit_button.setText(self.tr("settings.quit"))
        for name, key in getattr(self, "_quick_keys", {}).items():
            getattr(self, f"_quick_{name}").setText(self.tr(key))
        for name, button in getattr(self, "_module_open", {}).items():
            button.setText(self.tr("nav." + ("edit" if name == "editaction" else name)))
        self._refresh_status()
