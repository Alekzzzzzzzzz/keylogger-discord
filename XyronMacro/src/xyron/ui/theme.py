"""Hoja de estilos centralizada: tema oscuro gaming con acento configurable."""

from __future__ import annotations


def build_stylesheet(accent: str = "#F5353C", animations: bool = True) -> str:
    """Devuelve el QSS completo de la aplicación."""
    transition = "160ms ease-out" if animations else "0ms"
    return f"""
* {{
    font-family: "Segoe UI", "Segoe UI Variable", "Inter", sans-serif;
    font-size: 13px;
}}
QWidget#root {{
    background: qlineargradient(x1:0, y1:0, x2:1, y2:1,
        stop:0 #0C1017, stop:0.55 #0A0D13, stop:1 #07090E);
    border: 1px solid #242A37;
    border-radius: 16px;
}}
QWidget#sidePanel {{
    background: qlineargradient(x1:0, y1:0, x2:0, y2:1,
        stop:0 #12161F, stop:1 #0B0E14);
    border-right: 1px solid #222836;
}}
QWidget#titleBar {{
    background: qlineargradient(x1:0, y1:0, x2:1, y2:0,
        stop:0 #151A24, stop:1 #0E1118);
    border-bottom: 1px solid #222836;
}}
QFrame#accentBar {{ background: {accent}; border: 0; max-height: 2px; min-height: 2px; }}
QWidget#content {{ background: transparent; }}
QLabel {{ color: #E9ECF3; background: transparent; }}
QLabel#muted {{ color: #8790A1; }}
QLabel#accent {{ color: {accent}; }}
QLabel#title {{ font-size: 27px; font-weight: 800; letter-spacing: 0.3px; }}
QLabel#subtitle {{ color: #8E97A8; font-size: 13px; }}
QLabel#brand {{ font-size: 18px; font-weight: 800; letter-spacing: 1.2px; }}
QLabel#brandSub {{ color: {accent}; font-size: 10px; font-weight: 700; letter-spacing: 2px; }}
QLabel#cardTitle {{ font-size: 15px; font-weight: 700; }}
QLabel#cardDesc {{ color: #8790A1; font-size: 12px; }}
QLabel#stepIndex {{ color: {accent}; font-weight: 700; min-width: 22px; }}
QLabel#statusDot {{ border-radius: 5px; max-width: 10px; min-width: 10px;
                    max-height: 10px; min-height: 10px; }}
QLabel#pill {{
    color: #DDE2EC; background: #1A202B; border: 1px solid #303849;
    border-radius: 13px; padding: 4px 12px; font-size: 12px; font-weight: 600;
}}
QLabel#pillOn {{
    color: #FFFFFF; background: {accent}; border: 1px solid {accent};
    border-radius: 13px; padding: 4px 12px; font-size: 12px; font-weight: 700;
}}

QPushButton {{
    color: #E9ECF3;
    background: #1A1F2A;
    border: 1px solid #2B3140;
    border-radius: 9px;
    padding: 8px 14px;
    transition: background {transition}, border {transition}, color {transition};
}}
QPushButton:hover {{ background: #242B38; border-color: {accent}; color: #FFFFFF; }}
QPushButton:pressed {{ background: #2E3645; }}
QPushButton:disabled {{ color: #5C6474; background: #14181F; border-color: #222733; }}
QPushButton#navBtn {{
    background: transparent; border: 0px solid transparent; border-radius: 9px;
    padding: 11px 14px; text-align: left; font-size: 14px; font-weight: 600;
    color: #9AA3B3;
}}
QPushButton#navBtn:hover {{ background: #1A202B; color: #FFFFFF; border-color: transparent; }}
QPushButton#navBtn[active="true"] {{
    background: qlineargradient(x1:0, y1:0, x2:1, y2:0,
        stop:0 #252B39, stop:1 #181D27);
    color: #FFFFFF; border-left: 3px solid {accent}; padding-left: 11px;
}}
QPushButton#primary {{
    background: qlineargradient(x1:0, y1:0, x2:1, y2:1,
        stop:0 {accent}, stop:1 #B71F29);
    color: #FFFFFF; border: 1px solid {accent}; font-weight: 700;
}}
QPushButton#primary:hover {{
    background: qlineargradient(x1:0, y1:0, x2:1, y2:1,
        stop:0 #FF555B, stop:1 #D42731);
    border-color: #FF555B;
}}
QPushButton#ghost {{ background: #151A23; border: 1px solid #303747; }}
QPushButton#ghost:hover {{ background: #1D2430; }}
QPushButton#danger {{ background: #2A171B; border-color: #6E2B33; color: #FF9298; }}
QPushButton#danger:hover {{ background: #3A1D23; border-color: {accent}; }}
QPushButton#iconBtn {{
    background: transparent; border: 1px solid transparent; border-radius: 6px;
    padding: 4px 8px; color: #98A1B1; font-size: 13px;
}}
QPushButton#iconBtn:hover {{ background: #262D3A; color: #FFFFFF; border-color: transparent; }}
QPushButton#winBtn {{
    background: transparent; border: 0; border-radius: 0; padding: 0;
    color: #A7AFBD; font-size: 13px; min-width: 42px; min-height: 34px;
}}
QPushButton#winBtn:hover {{ background: #232936; color: #FFFFFF; }}
QPushButton#winBtn[close="true"]:hover {{ background: {accent}; color: #FFFFFF; }}
QPushButton#overlayBtn {{
    background: transparent; border: 1px solid #303747; border-radius: 6px;
    padding: 3px 9px; color: #AAB3C4; font-size: 12px; min-width: 30px;
}}
QPushButton#overlayBtn:hover {{ border-color: {accent}; color: #FFFFFF; background: #232936; }}
QPushButton#keyCap {{
    background: #11151D; border: 1px solid #333B4B; border-radius: 7px;
    padding: 7px 12px; font-weight: 600; min-width: 130px;
}}
QPushButton#keyCap:hover {{ border-color: {accent}; background: #171C26; }}
QPushButton#keyCap[listening="true"] {{ border-color: {accent}; color: {accent}; }}
QPushButton#preset {{
    background: #151922; border: 1px solid #2A3040; border-radius: 20px;
    padding: 5px 12px; font-size: 12px;
}}

QFrame#card, QFrame#stepRow {{
    background: qlineargradient(x1:0, y1:0, x2:0, y2:1,
        stop:0 #151A23, stop:1 #11151D);
    border: 1px solid #262D3A; border-radius: 13px;
}}
QFrame#statCard {{ background: #141922; border: 1px solid #262D3A;
                   border-radius: 12px; padding: 10px; }}
QFrame#divider {{ background: #262D3A; max-height: 1px; min-height: 1px; border: 0; }}
QFrame#accentLine {{ background: {accent}; border: 0; border-radius: 2px;
                    max-height: 3px; min-height: 3px; }}

QWidget#overlay {{
    background: qlineargradient(x1:0, y1:0, x2:1, y2:1,
        stop:0 #171C26, stop:1 #0D1016);
    border: 1px solid {accent}; border-radius: 14px;
}}

QCheckBox {{ color: #C9D0DC; spacing: 8px; }}
QCheckBox::indicator {{
    width: 17px; height: 17px; border-radius: 4px;
    background: #151A23; border: 1px solid #3A4252;
}}
QCheckBox::indicator:checked {{ background: {accent}; border-color: {accent}; }}
QCheckBox:hover {{ color: #FFFFFF; }}

QSpinBox, QComboBox, QLineEdit, QListWidget, QPlainTextEdit {{
    background: #11151D; color: #E9ECF3; border: 1px solid #2C3342;
    border-radius: 7px; padding: 6px 8px; selection-background-color: {accent};
}}
QSpinBox:hover, QComboBox:hover, QLineEdit:hover, QListWidget:hover {{
    border-color: #3E475A;
}}
QSpinBox:focus, QComboBox:focus, QLineEdit:focus {{ border-color: {accent}; }}
QComboBox::drop-down {{ border: 0; width: 22px; }}
QComboBox::down-arrow {{ image: none; border-left: 5px solid transparent;
                         border-right: 5px solid transparent;
                         border-top: 6px solid #9AA3B3; margin-right: 8px; }}
QComboBox QAbstractItemView {{
    background: #151922; border: 1px solid #2C3342;
    selection-background-color: {accent}; selection-color: #FFFFFF;
    border-radius: 6px; padding: 4px;
}}
QListWidget {{ border-radius: 10px; padding: 6px; }}
QListWidget::item {{ padding: 9px; border-radius: 7px; }}
QListWidget::item:hover {{ background: #1A202B; }}
QListWidget::item:selected {{ background: #252B38; border-left: 3px solid {accent};
                              color: #FFFFFF; }}
QScrollBar:vertical {{ background: transparent; width: 9px; margin: 0; }}
QScrollBar::handle:vertical {{ background: #333B4B; border-radius: 4px; min-height: 30px; }}
QScrollBar::handle:vertical:hover {{ background: #485266; }}
QScrollBar::add-line:vertical, QScrollBar::sub-line:vertical {{ height: 0; }}
QScrollBar:horizontal {{ background: transparent; height: 9px; }}
QScrollBar::handle:horizontal {{ background: #333B4B; border-radius: 4px; }}
QToolTip {{ background: #1B202B; border: 1px solid #333B4B; color: #E9ECF3;
            padding: 5px; border-radius: 6px; }}
QMessageBox {{ background: #12161F; color: #E9ECF3; }}
"""
