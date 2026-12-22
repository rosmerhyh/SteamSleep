using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SteamSleep
{
    public class MainForm : Form
    {
        // Llamada a la API de Windows para impedir la suspensión por inactividad
        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint estado);
        private const uint ES_CONTINUOUS = 0x80000000;
        private const uint ES_SYSTEM_REQUIRED = 0x00000001;

        private readonly TextBox txtCarpeta = new TextBox { ReadOnly = true, Width = 300 };
        private readonly Button btnExaminar = new Button { Text = "Examinar...", Width = 90 };
        private readonly ComboBox cmbJuegos = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
        private readonly Button btnActualizar = new Button { Text = "Actualizar", Width = 90 };
        private readonly NumericUpDown numMinutos = new NumericUpDown { Minimum = 1, Maximum = 120, Value = 2, Width = 60 };
        private readonly CheckBox chkDespierto = new CheckBox { Text = "Evitar que el equipo se suspenda", Checked = true, AutoSize = true };
        private readonly ProgressBar barra = new ProgressBar { Width = 396, Maximum = 1000 };
        private readonly Label lblEstado = new Label { Width = 396, Height = 36 };
        private readonly Button btnIniciar = new Button { Text = "Iniciar", Width = 195, Height = 32 };
        private readonly Button btnCancelar = new Button { Text = "Cancelar", Width = 195, Height = 32, Enabled = false };
        private readonly Timer reloj = new Timer();

        private string manifiesto;        // archivo del juego que se está vigilando
        private DateTime? horaApagado;    // null mientras la descarga no haya terminado

        public MainForm()
        {
            Text = "SteamSleep";
            Font = new Font("Segoe UI", 9F);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            var panel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown, AutoSize = true,
                Padding = new Padding(12), WrapContents = false
            };
            panel.Controls.Add(new Label { Text = "Carpeta steamapps", AutoSize = true });
            panel.Controls.Add(Fila(txtCarpeta, btnExaminar));
            panel.Controls.Add(new Label { Text = "Juego", AutoSize = true });
            panel.Controls.Add(Fila(cmbJuegos, btnActualizar));
            panel.Controls.Add(Fila(
                new Label { Text = "Apagar después de (minutos):", AutoSize = true, Margin = new Padding(3, 6, 3, 0) },
                numMinutos));
            panel.Controls.Add(chkDespierto);
            panel.Controls.Add(barra);
            panel.Controls.Add(lblEstado);
            panel.Controls.Add(Fila(btnIniciar, btnCancelar));
            Controls.Add(panel);

            btnExaminar.Click += (s, e) => ElegirCarpeta();
            btnActualizar.Click += (s, e) => CargarJuegos();
            btnIniciar.Click += (s, e) => Iniciar();
            btnCancelar.Click += (s, e) => Detener("Cancelado. El equipo no se apagará.");
            reloj.Tick += (s, e) => Revisar();
            FormClosed += (s, e) => SetThreadExecutionState(ES_CONTINUOUS);

            txtCarpeta.Text = CarpetaPorDefecto();
            CargarJuegos();
        }

        private static FlowLayoutPanel Fila(params Control[] controles)
        {
            var fila = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            fila.Controls.AddRange(controles);
            return fila;
        }

        // Steam guarda su ruta de instalación en el registro de Windows
        private static string CarpetaPorDefecto()
        {
            var ruta = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            return ruta == null ? "" : Path.GetFullPath(Path.Combine(ruta, "steamapps"));
        }

        private void ElegirCarpeta()
        {
            using (var dialogo = new FolderBrowserDialog { Description = "Selecciona la carpeta steamapps" })
            {
                dialogo.SelectedPath = txtCarpeta.Text;
                if (dialogo.ShowDialog(this) != DialogResult.OK) return;
                txtCarpeta.Text = dialogo.SelectedPath;
                CargarJuegos();
            }
        }

        private void CargarJuegos()
        {
            cmbJuegos.Items.Clear();
            foreach (var juego in SteamLibrary.Listar(txtCarpeta.Text))
                cmbJuegos.Items.Add(juego);

            barra.Value = 0;
            if (cmbJuegos.Items.Count > 0)
            {
                cmbJuegos.SelectedIndex = 0;
                lblEstado.Text = "Selecciona el juego y pulsa Iniciar.";
            }
            else
                lblEstado.Text = "No hay juegos en esta carpeta. Elige la carpeta steamapps.";
        }

        private void Iniciar()
        {
            if (!(cmbJuegos.SelectedItem is Juego elegido)) return;

            // Se vuelve a leer por si cambió desde que se cargó la lista
            var actual = SteamLibrary.Leer(elegido.Manifiesto);
            if (actual != null && actual.Instalado)
            {
                lblEstado.Text = "Ese juego ya está instalado. Inicia la descarga en Steam y vuelve a intentarlo.";
                return;
            }

            manifiesto = elegido.Manifiesto;
            horaApagado = null;
            Bloquear(true);
            if (chkDespierto.Checked) SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED);
            reloj.Interval = 5000;   // revisa cada 5 segundos
            reloj.Start();
            Revisar();
        }

        private void Revisar()
        {
            // Fase 2: la descarga terminó y corre la cuenta regresiva
            if (horaApagado != null)
            {
                var resta = horaApagado.Value - DateTime.Now;
                if (resta > TimeSpan.Zero)
                {
                    lblEstado.Text = $"Descarga completa. Apagando en {(int)resta.TotalMinutes:00}:{resta.Seconds:00}";
                    return;
                }
                Detener("Apagando el equipo...");
                Process.Start(new ProcessStartInfo("shutdown", "/s /t 0") { CreateNoWindow = true, UseShellExecute = false });
                return;
            }

            // Fase 1: esperando a que termine la descarga
            if (!File.Exists(manifiesto))
            {
                Detener("El juego ya no está en la carpeta. No se apagará el equipo.");
                return;
            }
            var juego = SteamLibrary.Leer(manifiesto);
            if (juego == null) return;   // Steam está escribiendo; se reintenta luego

            if (juego.Instalado)
            {
                barra.Value = barra.Maximum;
                horaApagado = DateTime.Now.AddMinutes((double)numMinutos.Value);
                reloj.Interval = 1000;
                Activate();
                Revisar();
                return;
            }

            if (juego.BytesTotales > 0)
            {
                double avance = Math.Min(1.0, (double)juego.BytesDescargados / juego.BytesTotales);
                barra.Value = (int)(avance * barra.Maximum);
                const double GB = 1024.0 * 1024 * 1024;
                lblEstado.Text = avance >= 1.0
                    ? "Descarga lista. Esperando a que Steam termine de instalar..."
                    : $"Descargando: {avance:P1}  ({juego.BytesDescargados / GB:F1} de {juego.BytesTotales / GB:F1} GB)";
            }
            else
                lblEstado.Text = "Esperando información de la descarga...";
        }

        private void Detener(string mensaje)
        {
            reloj.Stop();
            horaApagado = null;
            SetThreadExecutionState(ES_CONTINUOUS);   // Windows recupera su comportamiento normal
            Bloquear(false);
            lblEstado.Text = mensaje;
        }

        private void Bloquear(bool vigilando)
        {
            btnIniciar.Enabled = btnExaminar.Enabled = btnActualizar.Enabled = !vigilando;
            cmbJuegos.Enabled = numMinutos.Enabled = chkDespierto.Enabled = !vigilando;
            btnCancelar.Enabled = vigilando;
        }
    }
}
