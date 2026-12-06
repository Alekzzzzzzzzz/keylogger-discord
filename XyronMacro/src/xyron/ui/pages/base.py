"""Clase base común para todas las páginas."""

from __future__ import annotations

from PySide6.QtWidgets import QWidget

from ...config import Config
from ...i18n import I18N
from ...macro_engine import MacroEngine


class BasePage(QWidget):
    def __init__(self, config: Config, engine: MacroEngine, i18n: I18N,
                 parent: QWidget | None = None):
        super().__init__(parent)
        self.config = config
        self.engine = engine
        self.i18n = i18n
        self._loading = False

    def tr(self, key: str, **kwargs) -> str:
        return self.i18n.t(key, **kwargs)

    def reload(self) -> None:
        """Se llama al mostrar la página o al cambiar de perfil."""

    def retranslate(self) -> None:
        """Se llama cuando cambia el idioma."""
