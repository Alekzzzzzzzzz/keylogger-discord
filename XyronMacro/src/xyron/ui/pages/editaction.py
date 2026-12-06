"""Página Edit Action: acciones previas a la edición y atajos de inventario."""

from __future__ import annotations

from PySide6.QtCore import QSignalBlocker
from PySide6.QtWidgets import (QCheckBox, QFrame, QHBoxLayout, QLabel,
                               QPushButton, QScrollArea, QVBoxLayout, QWidget)

from ..widgets import KeyCaptureButton, SectionCard, SequenceEditor, ToggleSwitch
from .base import BasePage

INVENTORY_PRESETS = (
    ("edit.preset.pickaxe", "1"),
    ("edit.preset.shotgun", "2"),
    ("edit.preset.slot3", "3"),
    ("edit.preset.slot4", "4"),
    ("edit.preset.slot5", "5"),
)


class EditActionPage(BasePage):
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
        self.card = SectionCard("edit.title", "edit.desc", self.i18n, self.toggle)
        self.toggle.toggled.connect(self.save)

        keys_row = QHBoxLayout()
        self.edit_label = QLabel()
        self.edit_label.setObjectName("muted")
        self.edit_key = KeyCaptureButton(engine, i18n,
                                         {"kind": "button", "id": "right"})
        self.edit_key.targetChanged.connect(self.save)
        self.object_label = QLabel()
        self.object_label.setObjectName("muted")
        self.object_key = KeyCaptureButton(engine, i18n,
                                           {"kind": "key", "id": "e"})
        self.object_key.targetChanged.connect(self.save)
        keys_row.addWidget(self.edit_label)
        keys_row.addWidget(self.edit_key)
        keys_row.addSpacing(14)
        keys_row.addWidget(self.object_label)
        keys_row.addWidget(self.object_key)
        keys_row.addStretch(1)
        self.card.add(keys_row)

        self.hint = QLabel()
        self.hint.setObjectName("cardDesc")
        self.card.add(self.hint)

        self.block = QCheckBox()
        self.block.stateChanged.connect(self.save)
        self.card.add(self.block)

        self.presets_label = QLabel()
        self.presets_label.setObjectName("muted")
        self.card.add(self.presets_label)
        preset_row = QHBoxLayout()
        self._preset_buttons = []
        for key, slot in INVENTORY_PRESETS:
            button = QPushButton()
            button.setObjectName("preset")
            button.clicked.connect(lambda _=False, s=slot: self._add_slot(s))
            preset_row.addWidget(button)
            self._preset_buttons.append((button, key))
        preset_row.addStretch(1)
        self.card.add(preset_row)

        self.actions_label = QLabel()
        self.actions_label.setObjectName("muted")
        self.card.add(self.actions_label)
        self.editor = SequenceEditor(engine, i18n)
        self.editor.changed.connect(self.save)
        self.card.add(self.editor)

        footer = QHBoxLayout()
        self.test_button = QPushButton()
        self.test_button.setObjectName("primary")
        self.test_button.clicked.connect(lambda: engine.run_test("editaction"))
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
        self.retranslate()
        self.reload()

    def reload(self) -> None:
        self._loading = True
        macro = self.config.profile().get("editaction", {})
        with QSignalBlocker(self.toggle):
            self.toggle.setChecked(bool(macro.get("enabled", False)))
        self.edit_key.set_target(macro.get("edit_key", {"kind": "button", "id": "right"}))
        self.object_key.set_target(macro.get("object_key", {"kind": "key", "id": "e"}))
        with QSignalBlocker(self.block):
            self.block.setChecked(bool(macro.get("block_original", True)))
        self.editor.set_steps(macro.get("actions", []))
        self._loading = False

    def save(self, *_args) -> None:
        if self._loading:
            return
        macro = dict(self.config.profile().get("editaction", {}))
        macro.update({
            "enabled": self.toggle.isChecked(),
            "edit_key": self.edit_key.target(),
            "object_key": self.object_key.target(),
            "block_original": self.block.isChecked(),
            "actions": self.editor.steps(),
        })
        self.config.update_macro("editaction", macro)

    def _add_slot(self, slot: str) -> None:
        self.editor.add_step({"kind": "key", "id": slot, "delay": 70, "hold": 0})
        self.save()

    def _reset_module(self) -> None:
        from ...config import default_macro_set
        macro = default_macro_set(self.config.active_profile_name())["editaction"]
        self._loading = True
        with QSignalBlocker(self.toggle):
            self.toggle.setChecked(macro["enabled"])
        self.edit_key.set_target(macro["edit_key"])
        self.object_key.set_target(macro["object_key"])
        with QSignalBlocker(self.block):
            self.block.setChecked(macro["block_original"])
        self.editor.set_steps(macro["actions"])
        self._loading = False
        self.save()

    def retranslate(self) -> None:
        self.title.setText(self.tr("edit.title"))
        self.subtitle.setText(self.tr("edit.desc"))
        self.card.set_language()
        self.edit_label.setText(self.tr("edit.edit_key"))
        self.edit_label.setToolTip(self.tr("edit.edit_hint"))
        self.object_label.setText(self.tr("edit.object_key"))
        self.hint.setText(self.tr("edit.edit_hint"))
        self.block.setText(self.tr("common.block_original"))
        self.block.setToolTip(self.tr("common.block_hint"))
        self.presets_label.setText(self.tr("edit.presets"))
        self.actions_label.setText(self.tr("edit.actions"))
        for button, key in self._preset_buttons:
            button.setText(self.tr(key))
        self.editor.set_language()
        self.test_button.setText(self.tr("common.test"))
        self.reset_button.setText(self.tr("common.reset"))
