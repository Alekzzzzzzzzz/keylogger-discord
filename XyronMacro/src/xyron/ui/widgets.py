"""Widgets reutilizables: interruptores, capturador de teclas y editor de pasos."""

from __future__ import annotations

from PySide6.QtCore import (Property, QEasingCurve, QPropertyAnimation, QSize,
                           Qt, QTimer, Signal)
from PySide6.QtGui import QBrush, QColor, QPainter, QPen
from PySide6.QtWidgets import (QAbstractButton, QFrame, QHBoxLayout, QLabel,
                               QLayout, QPushButton, QScrollArea, QSpinBox,
                               QVBoxLayout, QWidget)

from ..i18n import I18N
from ..keys import describe
from ..macro_engine import MacroEngine


class ToggleSwitch(QAbstractButton):
    """Interruptor animado sin depender de QSS de indicator."""

    def __init__(self, checked: bool = False, parent: QWidget | None = None):
        super().__init__(parent)
        self.setCheckable(True)
        self.setChecked(checked)
        self.setCursor(Qt.PointingHandCursor)
        self.setFixedSize(50, 27)
        self._offset = 1.0 if checked else 0.0
        self._hover = False
        self._animation = QPropertyAnimation(self, b"offset", self)
        self._animation.setDuration(140)
        self._animation.setEasingCurve(QEasingCurve.OutCubic)
        self.toggled.connect(self._animate)

    def hitButton(self, pos) -> bool:  # noqa: N802 - API de Qt
        return self.rect().contains(pos)

    def enterEvent(self, event):  # noqa: N802
        self._hover = True
        self.update()
        super().enterEvent(event)

    def leaveEvent(self, event):  # noqa: N802
        self._hover = False
        self.update()
        super().leaveEvent(event)

    def _get_offset(self) -> float:
        return self._offset

    def _set_offset(self, value: float) -> None:
        self._offset = float(value)
        self.update()

    offset = Property(float, _get_offset, _set_offset)

    def _animate(self, checked: bool) -> None:
        self._animation.stop()
        self._animation.setStartValue(self._offset)
        self._animation.setEndValue(1.0 if checked else 0.0)
        self._animation.start()

    def paintEvent(self, event):  # noqa: N802
        painter = QPainter(self)
        painter.setRenderHint(QPainter.Antialiasing)
        rect = self.rect()
        track = rect.adjusted(1, 1, -1, -1)
        if self.isChecked():
            color = QColor("#F5353C" if not self._hover else "#FF555B")
        else:
            color = QColor("#454E5E" if self._hover else "#363E4C")
        painter.setBrush(QBrush(color))
        painter.setPen(Qt.NoPen)
        painter.drawRoundedRect(track, track.height() / 2, track.height() / 2)
        diameter = track.height() - 6
        x = 3 + self._offset * (track.width() - diameter - 6)
        knob = rect.adjusted(int(x), 3, int(x) + int(diameter),
                             int(-(rect.height() - 3 - diameter)))
        painter.setBrush(QBrush(QColor("#FFFFFF")))
        painter.drawEllipse(knob)


class KeyCaptureButton(QPushButton):
    """Botón que espera una pulsación real capturada por el hook global."""

    targetChanged = Signal(dict)

    def __init__(self, engine: MacroEngine, i18n: I18N,
                 target: dict | None = None, parent: QWidget | None = None):
        super().__init__(parent)
        self.engine = engine
        self.i18n = i18n
        self.token = object()
        self._target = dict(target or {"kind": "key", "id": "f"})
        self._listening = False
        self.setObjectName("keyCap")
        self.setCursor(Qt.PointingHandCursor)
        self.clicked.connect(self.start_capture)
        self.engine.capture_done.connect(self._on_capture)
        self.refresh()

    def target(self) -> dict:
        return dict(self._target)

    def set_target(self, target: dict, emit: bool = False) -> None:
        self._target = {
            "kind": target.get("kind", "key"),
            "id": target.get("id", "f"),
        }
        self.refresh()
        if emit:
            self.targetChanged.emit(self.target())

    def start_capture(self) -> None:
        if self._listening:
            return
        # Si otro widget estaba capturando, se cancela automáticamente.
        self.engine.cancel_capture()
        self._listening = True
        self.setText("…")
        self.setProperty("listening", True)
        self.style().unpolish(self)
        self.style().polish(self)
        self.engine.begin_capture(self.token)
        QTimer.singleShot(6000, self._timeout)

    def _timeout(self) -> None:
        if not self._listening:
            return
        self._listening = False
        self.engine.cancel_capture()
        self.refresh()

    def _on_capture(self, token: object, target: dict) -> None:
        if token != self.token or not self._listening:
            return
        self._listening = False
        self.setProperty("listening", False)
        self.style().unpolish(self)
        self.style().polish(self)
        if target.get("kind") == "key" and target.get("id") == "esc":
            self.refresh()
            return
        self.set_target(target, emit=True)

    def refresh(self) -> None:
        if self._listening:
            self.setText("…")
        else:
            self.setText(describe(self._target, self.i18n.language))

    def set_language(self) -> None:
        self.refresh()


class StepRow(QFrame):
    """Una acción de la secuencia con tecla, espera, mantenimiento y orden."""

    changed = Signal()
    move_up = Signal(int)
    move_down = Signal(int)
    removed = Signal(int)

    def __init__(self, index: int, step: dict, engine: MacroEngine,
                 i18n: I18N, parent: QWidget | None = None):
        super().__init__(parent)
        self.setObjectName("stepRow")
        self.index = index
        self.i18n = i18n
        self.key_button = KeyCaptureButton(engine, i18n, step)
        self.key_button.targetChanged.connect(self._on_target_changed)

        self.delay = QSpinBox(self)
        self.delay.setRange(0, 5000)
        self.delay.setValue(int(step.get("delay", 40)))
        self.delay.setSuffix(" ms")
        self.delay.setFixedWidth(90)
        self.delay.valueChanged.connect(lambda _value: self.changed.emit())

        self.hold = QSpinBox(self)
        self.hold.setRange(0, 2000)
        self.hold.setValue(int(step.get("hold", 0)))
        self.hold.setSuffix(" ms")
        self.hold.setFixedWidth(80)
        self.hold.valueChanged.connect(lambda _value: self.changed.emit())

        self.type_label = QLabel(self)
        self.type_label.setObjectName("muted")

        up = QPushButton("▲", self)
        down = QPushButton("▼", self)
        delete = QPushButton("✕", self)
        for button in (up, down, delete):
            button.setObjectName("iconBtn")
            button.setFixedWidth(28)
        up.clicked.connect(lambda: self.move_up.emit(self.index))
        down.clicked.connect(lambda: self.move_down.emit(self.index))
        delete.clicked.connect(lambda: self.removed.emit(self.index))

        layout = QHBoxLayout(self)
        layout.setContentsMargins(10, 7, 10, 7)
        layout.setSpacing(8)
        self.number = QLabel(str(index + 1))
        self.number.setObjectName("stepIndex")
        layout.addWidget(self.number)
        layout.addWidget(self.type_label)
        layout.addWidget(self.key_button)
        layout.addStretch(1)
        layout.addWidget(self.delay)
        layout.addWidget(self.hold)
        layout.addWidget(up)
        layout.addWidget(down)
        layout.addWidget(delete)
        self.set_language()

    def set_index(self, index: int) -> None:
        self.index = index
        self.number.setText(str(index + 1))

    def _on_target_changed(self, _target: dict) -> None:
        self.set_language()
        self.changed.emit()

    def data(self) -> dict:
        target = self.key_button.target()
        return {
            "kind": target["kind"],
            "id": target["id"],
            "delay": self.delay.value(),
            "hold": self.hold.value(),
        }

    def set_language(self) -> None:
        self.key_button.set_language()
        lang = self.i18n.language
        self.delay.setToolTip(self.i18n.t("common.delay"))
        self.hold.setToolTip(self.i18n.t("common.hold"))
        self.type_label.setText(
            self.i18n.t("common.key") if self.key_button.target()["kind"] == "key"
            else self.i18n.t("common.button"))

class SequenceEditor(QFrame):
    """Lista editable de pasos con botón de añadir."""

    changed = Signal()

    def __init__(self, engine: MacroEngine, i18n: I18N,
                 parent: QWidget | None = None):
        super().__init__(parent)
        self.setObjectName("card")
        self.engine = engine
        self.i18n = i18n
        self.rows: list[StepRow] = []

        self.scroll = QScrollArea(self)
        self.scroll.setWidgetResizable(True)
        self.scroll.setFrameShape(QFrame.NoFrame)
        self.scroll.setHorizontalScrollBarPolicy(Qt.ScrollBarAlwaysOff)
        self.scroll.setMinimumHeight(170)
        self.container = QWidget(self.scroll)
        self.list_layout = QVBoxLayout(self.container)
        self.list_layout.setContentsMargins(10, 10, 10, 4)
        self.list_layout.setSpacing(7)
        self.list_layout.addStretch(1)
        self.scroll.setWidget(self.container)

        self.add_button = QPushButton(self)
        self.add_button.setObjectName("ghost")
        self.add_button.clicked.connect(self.add_step)

        layout = QVBoxLayout(self)
        layout.setContentsMargins(0, 0, 0, 0)
        layout.setSpacing(8)
        layout.addWidget(self.scroll, 1)
        layout.addWidget(self.add_button)
        self.set_language()

    def set_steps(self, steps: list[dict]) -> None:
        for row in self.rows:
            self.list_layout.removeWidget(row)
            row.deleteLater()
        self.rows.clear()
        for step in steps:
            self._append_row(step)

    def _append_row(self, step: dict) -> None:
        row = StepRow(len(self.rows), step, self.engine, self.i18n, self.container)
        row.changed.connect(self.changed.emit)
        row.move_up.connect(lambda idx: self.move(idx, idx - 1))
        row.move_down.connect(lambda idx: self.move(idx, idx + 1))
        row.removed.connect(self._remove_row)
        self.list_layout.insertWidget(self.list_layout.count() - 1, row)
        self.rows.append(row)
        self.changed.emit()

    def add_step(self, step: dict | None = None) -> None:
        if len(self.rows) >= 64:
            return
        self._append_row(step or {"kind": "key", "id": "q", "delay": 40, "hold": 0})

    def _remove_row(self, index: int) -> None:
        if 0 <= index < len(self.rows):
            row = self.rows.pop(index)
            self.list_layout.removeWidget(row)
            row.deleteLater()
            self._reindex()
            self.changed.emit()

    def move(self, source: int, destination: int) -> None:
        if not (0 <= source < len(self.rows)) or not (0 <= destination < len(self.rows)):
            return
        row = self.rows.pop(source)
        self.rows.insert(destination, row)
        self.list_layout.removeWidget(row)
        self.list_layout.insertWidget(destination, row)
        self._reindex()
        self.changed.emit()

    def _reindex(self) -> None:
        for index, row in enumerate(self.rows):
            row.set_index(index)

    def steps(self) -> list[dict]:
        return [row.data() for row in self.rows]

    def set_language(self) -> None:
        self.add_button.setText("+ " + self.i18n.t("common.add_step"))
        for row in self.rows:
            row.set_language()


class SectionCard(QFrame):
    """Tarjeta con cabecera, descripción, interruptor y zona de contenido."""

    def __init__(self, title_key: str, desc_key: str, i18n: I18N,
                 toggle: ToggleSwitch | None = None,
                 parent: QWidget | None = None):
        super().__init__(parent)
        self.setObjectName("card")
        self.i18n = i18n
        self.title_key = title_key
        self.desc_key = desc_key

        self.title = QLabel(self)
        self.title.setObjectName("cardTitle")
        self.desc = QLabel(self)
        self.desc.setObjectName("cardDesc")
        self.desc.setWordWrap(True)
        header = QHBoxLayout()
        texts = QVBoxLayout()
        texts.setSpacing(2)
        texts.addWidget(self.title)
        texts.addWidget(self.desc)
        header.addLayout(texts, 1)
        if toggle:
            header.addWidget(toggle, 0, Qt.AlignTop)

        self.content_layout = QVBoxLayout()
        self.content_layout.setContentsMargins(0, 6, 0, 0)
        self.content_layout.setSpacing(10)

        outer = QVBoxLayout(self)
        outer.setContentsMargins(18, 15, 18, 16)
        outer.setSpacing(8)
        outer.addLayout(header)
        outer.addLayout(self.content_layout)
        self.set_language()

    def add(self, widget: QWidget | QLayout) -> None:
        if isinstance(widget, QLayout):
            self.content_layout.addLayout(widget)
        else:
            self.content_layout.addWidget(widget)

    def set_language(self) -> None:
        self.title.setText(self.i18n.t(self.title_key))
        self.desc.setText(self.i18n.t(self.desc_key))


class StatCard(QFrame):
    def __init__(self, label: str, value: str = "—", parent: QWidget | None = None):
        super().__init__(parent)
        self.setObjectName("statCard")
        self.label = QLabel(label)
        self.label.setObjectName("muted")
        self.value = QLabel(value)
        self.value.setStyleSheet("font-size: 21px; font-weight: 700;")
        layout = QVBoxLayout(self)
        layout.setContentsMargins(14, 12, 14, 12)
        layout.setSpacing(4)
        layout.addWidget(self.label)
        layout.addWidget(self.value)
        self.setMinimumHeight(78)
