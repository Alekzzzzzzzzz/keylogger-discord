"""Panel overlay compacto, siempre encima, para usar sobre el juego."""

from __future__ import annotations

from PySide6.QtCore import QPoint, QSignalBlocker, Qt, Signal
from PySide6.QtWidgets import (QCheckBox, QComboBox, QHBoxLayout, QLabel,
                               QPushButton, QVBoxLayout, QWidget)

from ..config import Config
from ..i18n import I18N
from ..macro_engine import MacroEngine
from .widgets import ToggleSwitch


class OverlayPanel(QWidget):
    restore_requested = Signal()
    quit_requested = Signal()
    disable_requested = Signal()

    def __init__(self, config: Config, engine: MacroEngine, i18n: I18N,
                 parent: QWidget | None = None):
        super().__init__(parent)
        self.config = config
        self.engine = engine
        self.i18n = i18n
        self._drag_origin: QPoint | None = None
        self.setObjectName("overlay")
        self.setAttribute(Qt.WA_TranslucentBackground, True)
        self.setAttribute(Qt.WA_StyledBackground, True)
        self.setWindowFlags(Qt.FramelessWindowHint | Qt.WindowStaysOnTopHint | Qt.Tool)
        self.setWindowTitle("Xyron Overlay")
        self.setFixedSize(306, 268)

        layout = QVBoxLayout(self)
        layout.setContentsMargins(16, 12, 16, 14)
        layout.setSpacing(9)

        title_row = QHBoxLayout()
        title = QLabel("XYRON")
        title.setObjectName("accent")
        title.setStyleSheet("font-weight: 800; letter-spacing: 2px; font-size: 14px;")
        self.state_pill = QLabel()
        self.state_pill.setObjectName("pill")
        self.state_pill.setAlignment(Qt.AlignCenter)
        hide = QPushButton("×")
        hide.setObjectName("iconBtn")
        hide.setToolTip("Cerrar overlay")
        hide.clicked.connect(self.disable_requested.emit)
        title_row.addWidget(title)
        title_row.addWidget(self.state_pill)
        title_row.addStretch(1)
        title_row.addWidget(hide)
        layout.addLayout(title_row)

        master_row = QHBoxLayout()
        self.master_label = QLabel()
        self.master_toggle = ToggleSwitch(bool(config.setting("master_enabled", True)))
        self.master_toggle.toggled.connect(
            lambda checked: config.set_setting("master_enabled", checked))
        master_row.addWidget(self.master_label)
        master_row.addStretch(1)
        master_row.addWidget(self.master_toggle)
        layout.addLayout(master_row)

        self.profile_combo = QComboBox()
        self.profile_combo.currentTextChanged.connect(self._on_profile)
        layout.addWidget(self.profile_combo)

        # Tres módulos activables sin salir del juego.
        self.module_checks: dict[str, QCheckBox] = {}
        self.module_labels: dict[str, QLabel] = {}
        for name, label_key in (("instabuild", "nav.instabuild"),
                                ("drag", "nav.drag"),
                                ("editaction", "nav.edit")):
            row = QHBoxLayout()
            label = QLabel()
            label.setObjectName("muted")
            check = QCheckBox()
            check.stateChanged.connect(
                lambda state, n=name: self._on_module(n, bool(state)))
            row.addWidget(label)
            row.addStretch(1)
            row.addWidget(check)
            layout.addLayout(row)
            self.module_checks[name] = check
            self.module_labels[name] = label

        self.hint = QLabel()
        self.hint.setObjectName("muted")
        self.hint.setWordWrap(True)
        layout.addWidget(self.hint)

        buttons = QHBoxLayout()
        self.open_button = QPushButton()
        self.open_button.setObjectName("ghost")
        self.open_button.clicked.connect(self.restore_requested.emit)
        self.exit_button = QPushButton()
        self.exit_button.setObjectName("danger")
        self.exit_button.clicked.connect(self.quit_requested.emit)
        buttons.addWidget(self.open_button, 1)
        buttons.addWidget(self.exit_button, 1)
        layout.addLayout(buttons)

        config.profile_changed.connect(self.refresh)
        config.settings_changed.connect(self._on_setting_changed)

        x = int(config.setting("overlay_x", -1))
        y = int(config.setting("overlay_y", -1))
        if x < 0 or y < 0:
            screen = self.screen()
            geometry = screen.availableGeometry() if screen else None
            pos = QPoint(geometry.right() - self.width() - 24, geometry.top() + 24) \
                if geometry else QPoint(900, 40)
        else:
            pos = QPoint(x, y)
        self.move(pos)
        self.retranslate()
        self.refresh()

    # ------------------------------------------------------------------ datos
    def refresh(self) -> None:
        master = bool(self.config.setting("master_enabled", True))
        with QSignalBlocker(self.master_toggle):
            self.master_toggle.setChecked(master)
        with QSignalBlocker(self.profile_combo):
            self.profile_combo.clear()
            self.profile_combo.addItems(self.config.profile_names())
            self.profile_combo.setCurrentText(self.config.active_profile_name())
        active = sum(1 for name in ("instabuild", "drag", "editaction")
                     if self.config.profile().get(name, {}).get("enabled") and master)
        self.state_pill.setText(
            f"{self.i18n.t('common.on') if master else self.i18n.t('common.off')}"
            f"  ·  {active}/3")
        self.state_pill.setObjectName("pillOn" if master else "pill")
        self.style().unpolish(self.state_pill)
        self.style().polish(self.state_pill)
        profile = self.config.profile()
        for name, check in self.module_checks.items():
            with QSignalBlocker(check):
                check.setChecked(bool(profile.get(name, {}).get("enabled", False)))
        self.setWindowOpacity(
            max(0.4, min(1.0, int(self.config.setting("overlay_opacity", 92)) / 100.0)))

    def _on_profile(self, name: str) -> None:
        if name and name != self.config.active_profile_name():
            self.config.set_active_profile(name)

    def _on_module(self, name: str, enabled: bool) -> None:
        macro = self.config.profile().get(name, {})
        macro["enabled"] = enabled
        self.config.update_macro(name, macro)
        self.refresh()

    def _on_setting_changed(self, key: str) -> None:
        if key in ("master_enabled", "overlay_opacity", "language"):
            self.refresh()

    def retranslate(self) -> None:
        self.master_label.setText(self.i18n.t("home.master"))
        for name, label in self.module_labels.items():
            label.setText(self.i18n.t(
                "nav." + ("edit" if name == "editaction" else name)))
        self.open_button.setText(self.i18n.t("overlay.open"))
        self.exit_button.setText(self.i18n.t("overlay.exit"))
        key = str(self.config.setting("exit_hotkey", "q")).upper()
        self.hint.setText(self.i18n.t("overlay.hint").format(key=key))
        self.refresh()

    def save_position(self) -> None:
        pos = self.pos()
        self.config.set_setting("overlay_x", pos.x())
        self.config.set_setting("overlay_y", pos.y())

    def hideEvent(self, event) -> None:  # noqa: N802
        self.save_position()
        super().hideEvent(event)

    # ------------------------------------------------------------------- arrastre
    def mousePressEvent(self, event) -> None:  # noqa: N802
        if event.button() == Qt.LeftButton:
            self._drag_origin = event.globalPosition().toPoint() - self.pos()
            event.accept()

    def mouseMoveEvent(self, event) -> None:  # noqa: N802
        if self._drag_origin is not None and event.buttons() & Qt.LeftButton:
            self.move(event.globalPosition().toPoint() - self._drag_origin)
            event.accept()

    def mouseReleaseEvent(self, event) -> None:  # noqa: N802
        if self._drag_origin is not None:
            self._drag_origin = None
            self.save_position()
        super().mouseReleaseEvent(event)
