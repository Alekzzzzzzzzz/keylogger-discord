using System.Windows;
using System.Windows.Controls;

namespace StarExecutor
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            // Inicializar la barra de estado
            StatusTextBlock.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(255, 180, 180, 255));
            UpdateStatus("Sistema iniciado. Listo para el desarrollo.");
        }

        private void UpdateStatus(string message)
        {
            StatusTextBlock.Text = message;
        }
    }
}