"""Gestión de perfiles: crear, renombrar, duplicar, importar y exportar."""

from __future__ import annotations

from pathlib import Path

from PySide6.QtCore import Qt, QSignalBlocker
from PySide6.QtWidgets import (QFrame, QHBoxLayout, QInputDialog, QLabel,
                               QListWidget, QMessageBox, QPushButton,
                               QScrollArea, QVBoxLayout, QWidget,
                               QFileDialog)

from ...config import data_directory
from ...utils import elide_path
from ..widgets import SectionCard
from .base import BasePage


class ProfilesPage(BasePage):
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

        self.card = SectionCard("profiles.title", "profiles.desc", self.i18n)
        self.list = QListWidget()
        self.list.setMaximumHeight(300)
        self.list.itemDoubleClicked.connect(self._activate)
        self.card.add(self.list)

        buttons = QHBoxLayout()
        self.new_button = QPushButton()
        self.new_button.setObjectName("primary")
        self.new_button.clicked.connect(self._new)
        self.rename_button = QPushButton()
        self.rename_button.setObjectName("ghost")
        self.rename_button.clicked.connect(self._rename)
        self.duplicate_button = QPushButton()
        self.duplicate_button.setObjectName("ghost")
        self.duplicate_button.clicked.connect(self._duplicate)
        self.delete_button = QPushButton()
        self.delete_button.setObjectName("danger")
        self.delete_button.clicked.connect(self._delete)
        buttons.addWidget(self.new_button)
        buttons.addWidget(self.rename_button)
        buttons.addWidget(self.duplicate_button)
        buttons.addWidget(self.delete_button)
        buttons.addStretch(1)
        self.card.add(buttons)

        io_row = QHBoxLayout()
        self.export_button = QPushButton()
        self.export_button.setObjectName("ghost")
        self.export_button.clicked.connect(self._export)
        self.import_button = QPushButton()
        self.import_button.setObjectName("ghost")
        self.import_button.clicked.connect(self._import)
        self.activate_button = QPushButton()
        self.activate_button.setObjectName("primary")
        self.activate_button.clicked.connect(self._activate)
        io_row.addWidget(self.export_button)
        io_row.addWidget(self.import_button)
        io_row.addWidget(self.activate_button)
        io_row.addStretch(1)
        self.card.add(io_row)
        layout.addWidget(self.card)

        self.info = QLabel()
        self.info.setObjectName("muted")
        self.info.setWordWrap(True)
        layout.addWidget(self.info)
        layout.addStretch(1)

        config.profile_changed.connect(self.reload)
        self.retranslate()
        self.reload()

    # -------------------------------------------------------------------- datos
    def reload(self) -> None:
        with QSignalBlocker(self.list):
            self.list.clear()
            for name in self.config.profile_names():
                self.list.addItem(name)
            items = self.list.findItems(self.config.active_profile_name(),
                                        Qt.MatchExactly)
            if items:
                self.list.setCurrentItem(items[0])

    def _selected(self) -> str | None:
        item = self.list.currentItem()
        return item.text() if item else None

    def _activate(self) -> None:
        name = self._selected()
        if name:
            self.config.set_active_profile(name)
            self.reload()

    def _new(self) -> None:
        name, ok = QInputDialog.getText(
            self, self.tr("profiles.new"), self.tr("profiles.ask_name"))
        if not ok or not name.strip():
            return
        created = self.config.create_profile(name)
        if created is None:
            QMessageBox.warning(self, self.tr("profiles.new"),
                                self.tr("msg.profile_exists"))
        else:
            self.engine.activity.emit("ok", self.tr("msg.profile_created", name=created))
            self.reload()

    def _rename(self) -> None:
        old = self._selected()
        if not old:
            return
        name, ok = QInputDialog.getText(
            self, self.tr("profiles.rename"), self.tr("profiles.ask_new_name"),
            text=old)
        if not ok or not name.strip() or name.strip() == old:
            return
        if not self.config.rename_profile(old, name):
            QMessageBox.warning(self, self.tr("profiles.rename"),
                                self.tr("msg.profile_exists"))
        else:
            self.reload()

    def _duplicate(self) -> None:
        old = self._selected()
        if not old:
            return
        name, ok = QInputDialog.getText(
            self, self.tr("profiles.duplicate"), self.tr("profiles.ask_name"),
            text=f"{old} (copia)")
        if not ok or not name.strip():
            return
        created = self.config.create_profile(name, template=old)
        if created is None:
            QMessageBox.warning(self, self.tr("profiles.duplicate"),
                                self.tr("msg.profile_exists"))
        else:
            self.reload()

    def _delete(self) -> None:
        name = self._selected()
        if not name:
            return
        answer = QMessageBox.question(
            self, self.tr("profiles.delete"),
            self.tr("profiles.confirm_delete", name=name),
            QMessageBox.Yes | QMessageBox.No, QMessageBox.No)
        if answer == QMessageBox.Yes and self.config.delete_profile(name):
            self.engine.activity.emit("ok", self.tr("msg.profile_deleted"))
            self.reload()

    def _export(self) -> None:
        name = self._selected()
        if not name:
            return
        path, _ = QFileDialog.getSaveFileName(
            self, self.tr("profiles.export"), f"{name}.json", "JSON (*.json)")
        if path and self.config.export_profile(name, Path(path)):
            self.engine.activity.emit("ok", self.tr("msg.exported"))

    def _import(self) -> None:
        path, _ = QFileDialog.getOpenFileName(
            self, self.tr("profiles.import"), "", "JSON (*.json)")
        if not path:
            return
        name = self.config.import_profile(Path(path))
        if name:
            self.engine.activity.emit("ok", self.tr("msg.imported", name=name))
            self.reload()
        else:
            QMessageBox.warning(self, self.tr("profiles.import"),
                                self.tr("msg.no_profile"))

    def retranslate(self) -> None:
        self.title.setText(self.tr("profiles.title"))
        self.subtitle.setText(self.tr("profiles.desc"))
        self.card.set_language()
        self.new_button.setText(self.tr("profiles.new"))
        self.rename_button.setText(self.tr("profiles.rename"))
        self.duplicate_button.setText(self.tr("profiles.duplicate"))
        self.delete_button.setText(self.tr("profiles.delete"))
        self.export_button.setText(self.tr("profiles.export"))
        self.import_button.setText(self.tr("profiles.import"))
        self.activate_button.setText(self.tr("profiles.activate"))
        self.info.setText(self.tr("profiles.location",
                                  path=elide_path(data_directory(self.config.portable))))
