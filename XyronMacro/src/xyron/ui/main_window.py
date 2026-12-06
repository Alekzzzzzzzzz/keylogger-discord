"""Ventana principal: barra de título, menú lateral, bandeja y transiciones."""

from __future__ import annotations

from PySide6.QtCore import (QEasingCurve, QPoint, QPropertyAnimation, Qt,
                           Signal)
from PySide6.QtGui import QAction, QCursor
from PySide6.QtWidgets import (QApplication, QFrame, QGraphicsOpacityEffect,
                               QHBoxLayout, QLabel, QMainWindow, QMenu, QPushButton,
                               QStackedWidget, QSystemTrayIcon, QVBoxLayout,
                               QWidget)

from .. import APP_NAME, __version__
from ..config import Config
from ..i18n import I18N
from ..macro_engine import MacroEngine
from ..utils import is_admin, make_icon
from .overlay import OverlayPanel
from .pages.dashboard import DashboardPage
from .pages.drag import DragPage
from .pages.editaction import EditActionPage
from .pages.instabuild import InstaBuildPage
from .pages.profiles import ProfilesPage
from .pages.settings import SettingsPage
from .theme import build_stylesheet

PAGE_KEYS = ("home", "instabuild", "drag", "editaction", "profiles", "settings")
NAV_KEYS = {
    "home": "nav.home", "instabuild": "nav.instabuild", "drag": "nav.drag",
    "editaction": "nav.edit", "profiles": "nav.profiles",
    "settings": "nav.settings",
}
NAV_ICONS = {
    "home": "◈", "instabuild": "▦", "drag": "⇄", "editaction": "✎",
    "profiles": "◉", "settings": "⚙",
}


class MainWindow(QMainWindow):
    quit_requested = Signal()

    def __init__(self, config: Config, engine: MacroEngine, i18n: I18N,
                 parent: QWidget | None = None):
        super().__init__(parent)
        self.config = config
        self.engine = engine
        self.i18n = i18n
        self._force_quit = False
        self._drag_origin: QPoint | None = None
        self._maximized = False

        self.setWindowTitle(APP_NAME)
        self.setWindowFlags(Qt.FramelessWindowHint | Qt.Window)
        self.setAttribute(Qt.WA_TranslucentBackground, True)
        self.setMinimumSize(1080, 720)
        self.resize(1240, 810)
        self.setWindowIcon(make_icon(self.config.setting("accent", "#F5353C")))

        root = QWidget(self)
        root.setObjectName("root")
        self.setCentralWidget(root)
        outer = QVBoxLayout(root)
        outer.setContentsMargins(0, 0, 0, 0)
        outer.setSpacing(0)

        self.title_bar = QFrame(root)
        self.title_bar.setObjectName("titleBar")
        self.title_bar.setFixedHeight(46)
        title_layout = QHBoxLayout(self.title_bar)
        title_layout.setContentsMargins(16, 0, 6, 0)
        title_layout.setSpacing(10)
        self.logo = QLabel(self.title_bar)
        self.logo.setPixmap(make_icon().pixmap(24, 24))
        self.brand = QLabel(APP_NAME)
        self.brand.setObjectName("brand")
        self.brand_sub = QLabel("MACRO CONTROL")
        self.brand_sub.setObjectName("brandSub")
        title_layout.addWidget(self.logo)
        title_layout.addWidget(self.brand)
        title_layout.addWidget(self.brand_sub)
        title_layout.addStretch(1)
        self.window_status = QLabel()
        self.window_status.setObjectName("muted")
        title_layout.addWidget(self.window_status)
        self.overlay_button = QPushButton("◱")
        self.overlay_button.setObjectName("overlayBtn")
        self.overlay_button.setToolTip(self.i18n.t("home.overlay"))
        self.overlay_button.clicked.connect(self._toggle_overlay)
        title_layout.addWidget(self.overlay_button)
        self.min_button = QPushButton("─")
        self.max_button = QPushButton("□")
        self.close_button = QPushButton("✕")
        for button in (self.min_button, self.max_button, self.close_button):
            button.setObjectName("winBtn")
            button.setCursor(QCursor(Qt.ArrowCursor))
            title_layout.addWidget(button)
        self.close_button.setProperty("close", True)
        self.min_button.clicked.connect(self.showMinimized)
        self.max_button.clicked.connect(self._toggle_maximize)
        self.close_button.clicked.connect(self.close)
        self.title_bar.mousePressEvent = self._title_press
        self.title_bar.mouseMoveEvent = self._title_move
        self.title_bar.mouseDoubleClickEvent = self._title_double_click

        self.accent_bar = QFrame(root)
        self.accent_bar.setObjectName("accentBar")
        self.accent_bar.setFixedHeight(2)

        body = QHBoxLayout()
        body.setContentsMargins(0, 0, 0, 0)
        body.setSpacing(0)
        outer.addLayout(body)

        self.side = QFrame(root)
        self.side.setObjectName("sidePanel")
        self.side.setFixedWidth(226)
        side_layout = QVBoxLayout(self.side)
        side_layout.setContentsMargins(14, 20, 14, 16)
        side_layout.setSpacing(6)
        self.nav_buttons: dict[str, QPushButton] = {}
        for key in PAGE_KEYS:
            button = QPushButton()
            button.setObjectName("navBtn")
            button.setCursor(QCursor(Qt.PointingHandCursor))
            button.clicked.connect(lambda _=False, k=key: self.navigate(k))
            side_layout.addWidget(button)
            self.nav_buttons[key] = button
        side_layout.addStretch(1)
        divider = QFrame()
        divider.setObjectName("divider")
        side_layout.addWidget(divider)
        self.side_status = QLabel()
        self.side_status.setObjectName("muted")
        self.side_status.setWordWrap(True)
        side_layout.addWidget(self.side_status)
        self.version_label = QLabel(f"v{__version__} · local build")
        self.version_label.setObjectName("muted")
        side_layout.addWidget(self.version_label)
        self.admin_label = QLabel()
        self.admin_label.setObjectName("accent")
        self.admin_label.setWordWrap(True)
        self.admin_label.setVisible(is_admin())
        side_layout.addWidget(self.admin_label)
        body.addWidget(self.side)

        self.content = QFrame(root)
        self.content.setObjectName("content")
        content_layout = QVBoxLayout(self.content)
        content_layout.setContentsMargins(0, 0, 0, 0)
        self.stack = QStackedWidget(self.content)
        content_layout.addWidget(self.stack)
        body.addWidget(self.content, 1)

        self.pages: dict[str, QWidget] = {
            "home": DashboardPage(config, engine, i18n, self.stack),
            "instabuild": InstaBuildPage(config, engine, i18n, self.stack),
            "drag": DragPage(config, engine, i18n, self.stack),
            "editaction": EditActionPage(config, engine, i18n, self.stack),
            "profiles": ProfilesPage(config, engine, i18n, self.stack),
            "settings": SettingsPage(config, engine, i18n, self.stack),
        }
        for key in PAGE_KEYS:
            self.stack.addWidget(self.pages[key])
        self.pages["home"].navigate_requested.connect(self.navigate)
        self.pages["home"].quit_requested.connect(self.quit)
        self.pages["settings"].theme_changed.connect(self.apply_theme)
        self.pages["settings"].opacity_changed.connect(self.apply_opacity)
        self.pages["settings"].quit_requested.connect(self.quit)

        # Sin padre: al ocultar la ventana principal el overlay debe seguir
        # visible encima del juego.
        self.overlay = OverlayPanel(config, engine, i18n)
        self.overlay.restore_requested.connect(self.restore_from_overlay)
        self.overlay.quit_requested.connect(self.quit)
        self.overlay.disable_requested.connect(
            lambda: config.set_setting("overlay_mode", False))

        self._fade = QGraphicsOpacityEffect(self.stack)
        self.stack.setGraphicsEffect(self._fade)
        self._fade_animation = QPropertyAnimation(self._fade, b"opacity", self)
        self._fade_animation.setDuration(170)
        self._fade_animation.setEasingCurve(QEasingCurve.OutQuad)
        self._fade_animation.setStartValue(0.35)
        self._fade_animation.setEndValue(1.0)

        self._setup_tray()
        self.engine.activity.connect(self._on_activity)
        self.engine.macro_started.connect(self._on_macro_started)
        self.engine.quit_shortcut.connect(self.quit)
        self.config.settings_changed.connect(self._on_setting_changed)
        self.config.profile_changed.connect(self._on_profile_changed)
        self.i18n.language_changed.connect(self.retranslate)

        self.apply_theme(config.setting("accent", "#F5353C"),
                         bool(config.setting("animations", True)))
        self.apply_opacity(int(config.setting("window_opacity", 100)))
        self.apply_always_on_top(bool(config.setting("always_on_top", False)))
        self.apply_overlay_mode(bool(config.setting("overlay_mode", False)))
        self.navigate("home", animate=False)
        self.retranslate()
        self.center()

    # ------------------------------------------------------------- navegación
    def navigate(self, key: str, animate: bool = True) -> None:
        if key not in self.pages:
            return
        page = self.pages[key]
        self.stack.setCurrentWidget(page)
        page.reload()
        for name, button in self.nav_buttons.items():
            button.setProperty("active", name == key)
            self._polish(button)
            button.setText(f"{NAV_ICONS[name]}  {self.i18n.t(NAV_KEYS[name])}")
        if animate and self.config.setting("animations", True):
            self._fade_animation.stop()
            self._fade_animation.start()

    def _polish(self, widget: QWidget) -> None:
        style = widget.style()
        style.unpolish(widget)
        style.polish(widget)
        widget.update()

    # ----------------------------------------------------------------- bandeja
    def _setup_tray(self) -> None:
        self.tray_icon = QSystemTrayIcon(
            make_icon(self.config.setting("accent", "#F5353C")), self)
        self.tray_menu = QMenu()
        self.tray_show = QAction(self.tray_menu)
        self.tray_toggle = QAction(self.tray_menu)
        self.tray_overlay = QAction(self.tray_menu)
        self.tray_always = QAction(self.tray_menu)
        self.tray_profiles = QMenu(self.tray_menu)
        self.tray_quit = QAction(self.tray_menu)
        self.tray_menu.addAction(self.tray_show)
        self.tray_menu.addAction(self.tray_toggle)
        self.tray_menu.addAction(self.tray_overlay)
        self.tray_menu.addAction(self.tray_always)
        self.tray_menu.addSeparator()
        self.tray_menu.addMenu(self.tray_profiles)
        self.tray_menu.addSeparator()
        self.tray_menu.addAction(self.tray_quit)
        self.tray_icon.setContextMenu(self.tray_menu)
        self.tray_show.triggered.connect(self._toggle_visibility)
        self.tray_toggle.triggered.connect(self._toggle_master)
        self.tray_overlay.triggered.connect(self._toggle_overlay)
        self.tray_always.triggered.connect(
            lambda: self.config.set_setting(
                "always_on_top", not bool(self.config.setting("always_on_top", False))))
        self.tray_quit.triggered.connect(self.quit)
        self.tray_icon.activated.connect(self._on_tray_activated)
        self._refresh_tray_profiles()
        if QSystemTrayIcon.isSystemTrayAvailable():
            self.tray_icon.show()

    def _refresh_tray_profiles(self) -> None:
        self.tray_profiles.clear()
        for name in self.config.profile_names():
            action = self.tray_profiles.addAction(name)
            action.setCheckable(True)
            action.setChecked(name == self.config.active_profile_name())
            action.triggered.connect(
                lambda _=False, n=name: self.config.set_active_profile(n))

    def _on_tray_activated(self, reason) -> None:
        if reason in (QSystemTrayIcon.DoubleClick, QSystemTrayIcon.Trigger):
            self._toggle_visibility()

    def _toggle_visibility(self) -> None:
        if self.isVisible():
            self.hide()
        else:
            self.show()
            self.raise_()
            self.activateWindow()

    def _toggle_master(self) -> None:
        current = bool(self.config.setting("master_enabled", True))
        self.config.set_setting("master_enabled", not current)

    def _show_notification(self, title: str, message: str) -> None:
        if self.config.setting("notifications", True) and \
                QSystemTrayIcon.isSystemTrayAvailable():
            self.tray_icon.showMessage(title, message, QSystemTrayIcon.Information, 2200)

    def _on_activity(self, level: str, message: str) -> None:
        self.window_status.setText(message[:46])
        if level == "error":
            self._show_notification(APP_NAME, message)

    def _on_macro_started(self, name: str) -> None:
        self._show_notification(APP_NAME, f"{name}: secuencia iniciada")

    def _on_setting_changed(self, key: str) -> None:
        if key in ("minimize_to_tray", "close_to_tray", "notifications",
                   "overlay_x", "overlay_y"):
            return
        if key == "accent":
            self.apply_theme(self.config.setting("accent", "#F5353C"),
                             bool(self.config.setting("animations", True)))
        if key == "always_on_top":
            enabled = bool(self.config.setting("always_on_top", False))
            self.tray_always.setChecked(enabled)
            self.apply_always_on_top(enabled)
        if key == "overlay_mode":
            enabled = bool(self.config.setting("overlay_mode", False))
            self.tray_overlay.setChecked(enabled)
            self.apply_overlay_mode(enabled)
        if key in ("master_enabled", "language", "exit_hotkey"):
            self._refresh_status_text()

    def _on_profile_changed(self, _name: str) -> None:
        self._refresh_tray_profiles()
        self._refresh_status_text()

    def _refresh_status_text(self) -> None:
        master = bool(self.config.setting("master_enabled", True))
        state = self.i18n.t("common.enabled" if master else "common.disabled")
        self.side_status.setText(
            f"{self.i18n.t('home.active_profile')}: "
            f"{self.config.active_profile_name()}\n{state}")

    # --------------------------------------------------------------- apariencia
    def apply_theme(self, accent: str, animations: bool) -> None:
        app = QApplication.instance()
        if app:
            app.setStyleSheet(build_stylesheet(accent, animations))
        self.tray_icon.setIcon(make_icon(accent))
        self.logo.setPixmap(make_icon(accent).pixmap(24, 24))
        self.accent_bar.setStyleSheet(f"background: {accent};")
        for button in self.nav_buttons.values():
            self._polish(button)
        self.overlay.retranslate()
        self._fade_animation.setDuration(170 if animations else 0)

    def apply_opacity(self, value: int) -> None:
        self.setWindowOpacity(max(0.5, min(1.0, value / 100.0)))

    def apply_always_on_top(self, enabled: bool) -> None:
        self.setWindowFlag(Qt.WindowStaysOnTopHint, enabled)
        if self.isVisible():
            self.show()
            self.raise_()

    def apply_overlay_mode(self, enabled: bool) -> None:
        if enabled:
            self.overlay.show()
            self.overlay.raise_()
            self.hide()
        else:
            self.overlay.save_position()
            self.overlay.hide()
            self.show()
            self.raise_()
        self.overlay_button.setText("◱" if not enabled else "◰")
        self.overlay_button.setToolTip(self.i18n.t("home.overlay"))

    def _toggle_overlay(self) -> None:
        enabled = not bool(self.config.setting("overlay_mode", False))
        self.config.set_setting("overlay_mode", enabled)

    def restore_from_overlay(self) -> None:
        self.config.set_setting("overlay_mode", False)
        self.show()
        self.raise_()
        self.activateWindow()

    def retranslate(self) -> None:
        for key, button in self.nav_buttons.items():
            button.setText(f"{NAV_ICONS[key]}  {self.i18n.t(NAV_KEYS[key])}")
        self.brand_sub.setText(self.i18n.t("app.subtitle").upper())
        self.overlay_button.setToolTip(self.i18n.t("home.overlay"))
        self.tray_show.setText(self.i18n.t(
            "tray.hide" if self.isVisible() else "tray.show"))
        self.tray_toggle.setText(self.i18n.t(
            "tray.disable" if self.config.setting("master_enabled", True)
            else "tray.enable"))
        self.tray_overlay.setText(self.i18n.t("tray.overlay"))
        self.tray_overlay.setChecked(bool(self.config.setting("overlay_mode", False)))
        self.tray_overlay.setCheckable(True)
        self.tray_always.setText(self.i18n.t("tray.always_top"))
        self.tray_always.setChecked(bool(self.config.setting("always_on_top", False)))
        self.tray_always.setCheckable(True)
        self.tray_quit.setText(self.i18n.t("tray.quit_hint"))
        key = str(self.config.setting("exit_hotkey", "q")).upper()
        self.admin_label.setText(
            self.i18n.t("settings.admin_notice") if is_admin()
            else self.i18n.t("overlay.hint").format(key=key))
        self._refresh_status_text()
        self.overlay.retranslate()
        for page in self.pages.values():
            page.retranslate()

    # ------------------------------------------------------------- barra/título
    def _title_press(self, event) -> None:
        if event.button() == Qt.LeftButton and not self._maximized:
            self._drag_origin = event.globalPosition().toPoint() - self.frameGeometry().topLeft()
            event.accept()

    def _title_move(self, event) -> None:
        if self._drag_origin is not None and event.buttons() & Qt.LeftButton:
            self.move(event.globalPosition().toPoint() - self._drag_origin)
            event.accept()

    def _title_double_click(self, _event) -> None:
        self._toggle_maximize()

    def _toggle_maximize(self) -> None:
        if self._maximized:
            self.showNormal()
            self._maximized = False
            self.max_button.setText("□")
        else:
            self.showMaximized()
            self._maximized = True
            self.max_button.setText("❐")

    def center(self) -> None:
        screen = QApplication.primaryScreen()
        if screen:
            geometry = screen.availableGeometry()
            self.move(geometry.center() - self.rect().center())

    # -------------------------------------------------------------------- salida
    def closeEvent(self, event) -> None:  # noqa: N802
        # Cuando se ejecuta elevado, el icono de bandeja puede quedar oculto:
        # el botón cerrar debe salir de verdad, no dejar un proceso huérfano.
        tray_ok = QSystemTrayIcon.isSystemTrayAvailable() and not is_admin()
        if not self._force_quit and self.config.setting("close_to_tray", True) \
                and tray_ok and self.isVisible():
            self.hide()
            self._show_notification(APP_NAME, self.i18n.t("tray.hide"))
            event.ignore()
            return
        self.overlay.save_position()
        self.overlay.hide()
        self.config.save_now()
        self.tray_icon.hide()
        event.accept()
        # QuitOnLastWindowClosed está desactivado para la bandeja: hay que
        # terminar el bucle explícitamente o quedaría un proceso huérfano.
        app = QApplication.instance()
        if app:
            app.quit()

    def quit(self) -> None:
        self._force_quit = True
        self.quit_requested.emit()
        self.close()
        QApplication.instance().quit()
