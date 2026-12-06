"""Página Insta Build: activación, secuencia y plantillas de construcción."""

from __future__ import annotations

from PySide6.QtCore import QSignalBlocker, Qt
from PySide6.QtWidgets import (QCheckBox, QFrame, QHBoxLayout, QLabel,
                               QPushButton, QScrollArea, QVBoxLayout, QWidget)

from ..widgets import KeyCaptureButton, SectionCard, SequenceEditor, ToggleSwitch
from .base import BasePage

PRESETS = (
    ("insta.preset.wall", [("q", 45)]),
    ("insta.preset.floor", [("w", 45)]),
    ("insta.preset.ramp", [("e", 45)]),
    ("insta.preset.cone", [("r", 45)]),
    ("insta.preset.full", [("q", 40), ("w", 40), ("e", 40), ("r", 40)]),
)


class InstaBuildPage(BasePage):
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

        self.toggle = ToggleSwitch(False)
        self.card = SectionCard("insta.title", "insta.desc", self.i18n, self.toggle)
        self.toggle.toggled.connect(self.save)

        activation_row = QHBoxLayout()
        self.activation_label = QLabel()
        self.activation_label.setObjectName("muted")
        self.activation = KeyCaptureButton(engine, i18n)
        self.activation.targetChanged.connect(self.save)
        self.block = QCheckBox()
        self.block.stateChanged.connect(self.save)
        activation_row.addWidget(self.activation_label)
        activation_row.addWidget(self.activation)
        activation_row.addWidget(self.block)
        activation_row.addStretch(1)
        self.card.add(activation_row)

        self.hint = QLabel()
        self.hint.setObjectName("cardDesc")
        self.card.add(self.hint)

        presets_label = QLabel()
        presets_label.setObjectName("muted")
        self.card.add(presets_label)
        preset_row = QHBoxLayout()
        self._preset_buttons = []
        for key, _steps in PRESETS:
            button = QPushButton()
            button.setObjectName("preset")
            button.clicked.connect(lambda _=False, k=key: self._apply(k))
            preset_row.addWidget(button)
            self._preset_buttons.append((button, key))
        preset_row.addStretch(1)
        self.card.add(preset_row)

        seq_label = QLabel()
        seq_label.setObjectName("muted")
        self.card.add(seq_label)
        self.editor = SequenceEditor(engine, i18n)
        self.editor.changed.connect(self.save)
        self.card.add(self.editor)

        footer = QHBoxLayout()
        self.test_button = QPushButton()
        self.test_button.setObjectName("primary")
        self.test_button.clicked.connect(lambda: engine.run_test("instabuild"))
        self.reset_button = QPushButton()
        self.reset_button.setObjectName("ghost")
        self.reset_button.clicked.connect(self._reset_module)
        footer.addWidget(self.test_button)
        footer.addWidget(self.reset_button)
        footer.addStretch(1)
        self.card.add(footer)
        layout.addWidget(self.card)
        layout.addStretch(1)

        config.profile_changed.connect(self.reload)
        self._preset_label = presets_label
        self._seq_label = seq_label
        self.retranslate()
        self.reload()

    # ------------------------------------------------------------------ datos
    def reload(self) -> None:
        self._loading = True
        macro = self.config.profile().get("instabuild", {})
        with QSignalBlocker(self.toggle):
            self.toggle.setChecked(bool(macro.get("enabled", False)))
        self.activation.set_target(macro.get("activation", {"kind": "key", "id": "f"}))
        with QSignalBlocker(self.block):
            self.block.setChecked(bool(macro.get("block_original", True)))
        self.editor.set_steps(macro.get("steps", []))
        self._loading = False

    def save(self, *_args) -> None:
        if self._loading:
            return
        macro = dict(self.config.profile().get("instabuild", {}))
        macro.update({
            "enabled": self.toggle.isChecked(),
            "activation": self.activation.target(),
            "block_original": self.block.isChecked(),
            "steps": self.editor.steps(),
        })
        self.config.update_macro("instabuild", macro)

    def _apply(self, key: str) -> None:
        self._loading = True
        preset = dict(PRESETS)[key]
        self.editor.set_steps([
            {"kind": "key", "id": key_id, "delay": delay, "hold": 0}
            for key_id, delay in preset
        ])
        self._loading = False
        self.save()

    def _reset_module(self) -> None:
        from ...config import default_macro_set
        self._loading = True
        macro = default_macro_set(self.config.active_profile_name())["instabuild"]
        with QSignalBlocker(self.toggle):
            self.toggle.setChecked(macro["enabled"])
        self.activation.set_target(macro["activation"])
        with QSignalBlocker(self.block):
            self.block.setChecked(macro["block_original"])
        self.editor.set_steps(macro["steps"])
        self._loading = False
        self.save()

    def retranslate(self) -> None:
        self.title.setText(self.tr("insta.title"))
        self.subtitle.setText(self.tr("insta.desc"))
        self.card.set_language()
        self.activation_label.setText(self.tr("common.activation"))
        self.block.setText(self.tr("common.block_original"))
        self.block.setToolTip(self.tr("common.block_hint"))
        self.hint.setText(self.tr("insta.activation_hint"))
        self._preset_label.setText(self.tr("insta.presets"))
        self._seq_label.setText(self.tr("common.sequence") + " · "
                                + self.tr("common.sequence_hint"))
        for button, key in self._preset_buttons:
            button.setText(self.tr(key))
        self.editor.set_language()
        self.test_button.setText(self.tr("common.test"))
        self.reset_button.setText(self.tr("common.reset"))
