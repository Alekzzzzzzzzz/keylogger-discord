"""Página Drag Macro: botón de inicio, confirmación y secuencia de edición."""

from __future__ import annotations

from PySide6.QtCore import QSignalBlocker
from PySide6.QtWidgets import (QCheckBox, QFrame, QHBoxLayout, QLabel,
                               QPushButton, QScrollArea, QSpinBox,
                               QVBoxLayout, QWidget)

from ..widgets import KeyCaptureButton, SectionCard, SequenceEditor, ToggleSwitch
from .base import BasePage


class DragPage(BasePage):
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
        self.card = SectionCard("drag.title", "drag.desc", self.i18n, self.toggle)
        self.toggle.toggled.connect(self.save)

        self.start_label = QLabel()
        self.start_label.setObjectName("muted")
        self.start = KeyCaptureButton(engine, i18n, {"kind": "button", "id": "left"})
        self.start.targetChanged.connect(self.save)
        self.confirm_label = QLabel()
        self.confirm_label.setObjectName("muted")
        self.confirm = KeyCaptureButton(engine, i18n, {"kind": "button", "id": "right"})
        self.confirm.targetChanged.connect(self.save)

        row1 = QHBoxLayout()
        row1.addWidget(self.start_label)
        row1.addWidget(self.start)
        row1.addStretch(1)
        row2 = QHBoxLayout()
        row2.addWidget(self.confirm_label)
        row2.addWidget(self.confirm)
        row2.addStretch(1)
        self.card.add(row1)
        self.card.add(row2)

        self.block = QCheckBox()
        self.block.stateChanged.connect(self.save)
        self.card.add(self.block)

        delay_row = QHBoxLayout()
        self.delay_label = QLabel()
        self.delay_label.setObjectName("muted")
        self.delay = QSpinBox()
        self.delay.setRange(0, 5000)
        self.delay.valueChanged.connect(self.save)
        delay_row.addWidget(self.delay_label)
        delay_row.addWidget(self.delay)
        delay_row.addStretch(1)
        self.card.add(delay_row)

        self.seq_label = QLabel()
        self.seq_label.setObjectName("muted")
        self.card.add(self.seq_label)
        self.editor = SequenceEditor(engine, i18n)
        self.editor.changed.connect(self.save)
        self.card.add(self.editor)

        footer = QHBoxLayout()
        self.test_button = QPushButton()
        self.test_button.setObjectName("primary")
        self.test_button.clicked.connect(lambda: engine.run_test("drag"))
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
        self._seq_label_widget = self.seq_label
        self.retranslate()
        self.reload()

    def reload(self) -> None:
        self._loading = True
        macro = self.config.profile().get("drag", {})
        with QSignalBlocker(self.toggle):
            self.toggle.setChecked(bool(macro.get("enabled", False)))
        self.start.set_target(macro.get("start", {"kind": "button", "id": "left"}))
        self.confirm.set_target(macro.get("confirm", {"kind": "button", "id": "right"}))
        with QSignalBlocker(self.block):
            self.block.setChecked(bool(macro.get("block_original", True)))
        with QSignalBlocker(self.delay):
            self.delay.setValue(int(macro.get("delay", 60)))
        self.editor.set_steps(macro.get("steps", []))
        self._loading = False

    def save(self, *_args) -> None:
        if self._loading:
            return
        macro = dict(self.config.profile().get("drag", {}))
        macro.update({
            "enabled": self.toggle.isChecked(),
            "start": self.start.target(),
            "confirm": self.confirm.target(),
            "block_original": self.block.isChecked(),
            "delay": self.delay.value(),
            "steps": self.editor.steps(),
        })
        self.config.update_macro("drag", macro)

    def _reset_module(self) -> None:
        from ...config import default_macro_set
        macro = default_macro_set(self.config.active_profile_name())["drag"]
        self._loading = True
        with QSignalBlocker(self.toggle):
            self.toggle.setChecked(macro["enabled"])
        self.start.set_target(macro["start"])
        self.confirm.set_target(macro["confirm"])
        with QSignalBlocker(self.block):
            self.block.setChecked(macro["block_original"])
        with QSignalBlocker(self.delay):
            self.delay.setValue(macro["delay"])
        self.editor.set_steps(macro["steps"])
        self._loading = False
        self.save()

    def retranslate(self) -> None:
        self.title.setText(self.tr("drag.title"))
        self.subtitle.setText(self.tr("drag.desc"))
        self.card.set_language()
        self.start_label.setText(self.tr("drag.start"))
        self.start_label.setToolTip(self.tr("drag.start_hint"))
        self.confirm_label.setText(self.tr("drag.confirm"))
        self.confirm_label.setToolTip(self.tr("drag.confirm_hint"))
        self.block.setText(self.tr("common.block_original"))
        self.block.setToolTip(self.tr("common.block_hint"))
        self.delay_label.setText(self.tr("drag.global_delay"))
        self._seq_label_widget.setText(self.tr("common.sequence"))
        self.editor.set_language()
        self.test_button.setText(self.tr("common.test"))
        self.reset_button.setText(self.tr("common.reset"))
