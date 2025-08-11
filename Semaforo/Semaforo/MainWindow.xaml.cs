using Semaforo.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Semaforo
{
    public partial class MainWindow : Window
    {
        private List<SemaforoLogico> semaforos = new();
        private readonly List<Vehiculo> vehiculos = new();
        private readonly object lockInterseccion = new();

        private DispatcherTimer timerControlFases;
        private DispatcherTimer timerContadores;

        private bool modoManualSemaforos = false;

        private enum FaseSemaforo
        {
            NorteSurVerde,
            NorteSurAmarillo,
            EsteOesteVerde,
            EsteOesteAmarillo
        }

        private FaseSemaforo faseActual = FaseSemaforo.NorteSurVerde;
        private DateTime tiempoFaseInicio;

        public MainWindow()
        {
            InitializeComponent();
            InicializarSemaforos();
            GenerarVehiculosAleatorios(10);

            // Timer de control de fases del semáforo
            timerControlFases = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            timerControlFases.Tick += TimerControlFases_Tick;
            timerControlFases.Start();

            // Timer para actualizar contadores
            timerContadores = new DispatcherTimer();
            timerContadores.Interval = TimeSpan.FromSeconds(1);
            timerContadores.Tick += (s, e) => ActualizarContadores();
            timerContadores.Start();

            tiempoFaseInicio = DateTime.Now;
            AplicarFase(faseActual);
        }

        private void InicializarSemaforos()
        {
            semaforos = new List<SemaforoLogico>
            {
                new SemaforoLogico(elipseNorte_Rojo, elipseNorte_Amarillo, elipseNorte_Verde, Direccion.Norte),
                new SemaforoLogico(elipseSur_Rojo, elipseSur_Amarillo, elipseSur_Verde, Direccion.Sur),
                new SemaforoLogico(elipseEste_Rojo, elipseEste_Amarillo, elipseEste_Verde, Direccion.Este),
                new SemaforoLogico(elipseOeste_Rojo, elipseOeste_Amarillo, elipseOeste_Verde, Direccion.Oeste),
            };
        }

        private void GenerarVehiculosAleatorios(int cantidad)
        {
            Random rnd = new();
            int maxVehiculos = 5;
            int vehiculosRestantes = maxVehiculos - vehiculos.Count;

            if (vehiculosRestantes <= 0)
                return;

            int cantidadAGenerar = Math.Min(cantidad, vehiculosRestantes);
            bool existeEmergencia = vehiculos.Any(v => v.Tipo == TipoVehiculo.Emergencia);

            for (int i = 0; i < cantidadAGenerar; i++)
            {
                Direccion dir = (Direccion)rnd.Next(0, 4);
                TipoVehiculo tipo = (!existeEmergencia && i == 0 && rnd.Next(100) < 20)
                    ? TipoVehiculo.Emergencia
                    : TipoVehiculo.Normal;

                if (tipo == TipoVehiculo.Emergencia)
                    existeEmergencia = true;

                Vehiculo v = new(LienzoInterseccion, dir, tipo, lockInterseccion, semaforos, rnd.Next(2, 6));
                vehiculos.Add(v);
            }
        }

        private void TimerControlFases_Tick(object sender, EventArgs e)
        {
            double tiempoFase = (DateTime.Now - tiempoFaseInicio).TotalSeconds;

            switch (faseActual)
            {
                case FaseSemaforo.NorteSurVerde:
                    if (tiempoFase >= 10)
                    {
                        faseActual = FaseSemaforo.NorteSurAmarillo;
                        tiempoFaseInicio = DateTime.Now;
                        AplicarFase(faseActual);
                    }
                    break;

                case FaseSemaforo.NorteSurAmarillo:
                    if (tiempoFase >= 3)
                    {
                        faseActual = FaseSemaforo.EsteOesteVerde;
                        tiempoFaseInicio = DateTime.Now;
                        AplicarFase(faseActual);
                    }
                    break;

                case FaseSemaforo.EsteOesteVerde:
                    if (tiempoFase >= 10)
                    {
                        faseActual = FaseSemaforo.EsteOesteAmarillo;
                        tiempoFaseInicio = DateTime.Now;
                        AplicarFase(faseActual);
                    }
                    break;

                case FaseSemaforo.EsteOesteAmarillo:
                    if (tiempoFase >= 3)
                    {
                        faseActual = FaseSemaforo.NorteSurVerde;
                        tiempoFaseInicio = DateTime.Now;
                        AplicarFase(faseActual);
                    }
                    break;
            }
        }

        private void AplicarFase(FaseSemaforo fase)
        {
            switch (fase)
            {
                case FaseSemaforo.NorteSurVerde:
                    semaforos[0].CambiarA(EstadoSemaforo.Verde);
                    semaforos[1].CambiarA(EstadoSemaforo.Verde);
                    semaforos[2].CambiarA(EstadoSemaforo.Rojo);
                    semaforos[3].CambiarA(EstadoSemaforo.Rojo);
                    break;

                case FaseSemaforo.NorteSurAmarillo:
                    semaforos[0].CambiarA(EstadoSemaforo.Amarillo);
                    semaforos[1].CambiarA(EstadoSemaforo.Amarillo);
                    semaforos[2].CambiarA(EstadoSemaforo.Rojo);
                    semaforos[3].CambiarA(EstadoSemaforo.Rojo);
                    break;

                case FaseSemaforo.EsteOesteVerde:
                    semaforos[0].CambiarA(EstadoSemaforo.Rojo);
                    semaforos[1].CambiarA(EstadoSemaforo.Rojo);
                    semaforos[2].CambiarA(EstadoSemaforo.Verde);
                    semaforos[3].CambiarA(EstadoSemaforo.Verde);
                    break;

                case FaseSemaforo.EsteOesteAmarillo:
                    semaforos[0].CambiarA(EstadoSemaforo.Rojo);
                    semaforos[1].CambiarA(EstadoSemaforo.Rojo);
                    semaforos[2].CambiarA(EstadoSemaforo.Amarillo);
                    semaforos[3].CambiarA(EstadoSemaforo.Amarillo);
                    break;
            }
        }

        private void BtnIniciar_Click(object sender, RoutedEventArgs e)
        {
            timerControlFases.Start();
            foreach (var v in vehiculos) v.Iniciar();
        }

        private void BtnPausar_Click(object sender, RoutedEventArgs e)
        {
            timerControlFases.Stop();
            foreach (var v in vehiculos) v.Pausar();
        }

        private void BtnReiniciar_Click(object sender, RoutedEventArgs e)
        {
            ReiniciarSimulacion();
        }

        private void ReiniciarSimulacion()
        {
            timerControlFases.Stop();
            foreach (var v in vehiculos) v.ReiniciarSimulacion();

            faseActual = FaseSemaforo.NorteSurVerde;
            tiempoFaseInicio = DateTime.Now;
            AplicarFase(faseActual);
            timerControlFases.Start();
        }

        private void BtnGenerarTráfico_Click(object sender, RoutedEventArgs e)
        {
            GenerarVehiculosAleatorios(5);
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            foreach (var v in Vehiculo.VehiculosEnSimulacion)
                v.Detener();

            Application.Current.Shutdown();
        }

        public void Log(string mensaje)
        {
            BitacoraEventos.Items.Add($"{DateTime.Now:HH:mm:ss} - {mensaje}");
            BitacoraEventos.ScrollIntoView(BitacoraEventos.Items[^1]);
        }

        private void BtnActivarManual_Click(object sender, RoutedEventArgs e)
        {
            modoManualSemaforos = true;
            timerControlFases.Stop();
            faseActual = FaseSemaforo.NorteSurVerde;

            foreach (var s in semaforos)
                s.CambiarA(s.EstadoActual);

            Log("Modo MANUAL habilitado");
        }

        private void BtnActivarAuto_Click(object sender, RoutedEventArgs e)
        {
            modoManualSemaforos = false;
            tiempoFaseInicio = DateTime.Now;
            faseActual = FaseSemaforo.NorteSurVerde;
            AplicarFase(faseActual);
            timerControlFases.Start();
            Log("Modo automático de semáforos activado");
        }

        private void CambiarSemaforo(Direccion dir, EstadoSemaforo estado)
        {
            if (!modoManualSemaforos) return;

            var sem = semaforos.FirstOrDefault(s => s.Direccion == dir);
            if (sem == null) return;

            sem.CambiarA(estado);
            Log($"Semáforo {dir} → {estado}");

            foreach (var v in vehiculos.Where(v => v.Direccion == dir))
                v.ActualizarEstadoSemaforo(sem);
        }

        private void ActualizarContadores()
        {
            int norte = Vehiculo.VehiculosEnSimulacion.Count(v => v.DireccionInicial == Direccion.Norte && v.activo);
            int sur = Vehiculo.VehiculosEnSimulacion.Count(v => v.DireccionInicial == Direccion.Sur && v.activo);
            int este = Vehiculo.VehiculosEnSimulacion.Count(v => v.DireccionInicial == Direccion.Este && v.activo);
            int oeste = Vehiculo.VehiculosEnSimulacion.Count(v => v.DireccionInicial == Direccion.Oeste && v.activo);
            int ambulancias = Vehiculo.VehiculosEnSimulacion.Count(v => v.Tipo == TipoVehiculo.Emergencia && v.activo);

            txtContadores.Text = $"Norte: {norte} | Sur: {sur} | Este: {este} | Oeste: {oeste} | Ambulancias: {ambulancias}";
        }

        // Botones manuales por dirección
        private void BtnNorte_R_Click(object sender, RoutedEventArgs e) => CambiarSemaforo(Direccion.Norte, EstadoSemaforo.Rojo);
        private void BtnNorte_A_Click(object sender, RoutedEventArgs e) => CambiarSemaforo(Direccion.Norte, EstadoSemaforo.Amarillo);
        private void BtnNorte_V_Click(object sender, RoutedEventArgs e) => CambiarSemaforo(Direccion.Norte, EstadoSemaforo.Verde);

        private void BtnSur_R_Click(object sender, RoutedEventArgs e) => CambiarSemaforo(Direccion.Sur, EstadoSemaforo.Rojo);
        private void BtnSur_A_Click(object sender, RoutedEventArgs e) => CambiarSemaforo(Direccion.Sur, EstadoSemaforo.Amarillo);
        private void BtnSur_V_Click(object sender, RoutedEventArgs e) => CambiarSemaforo(Direccion.Sur, EstadoSemaforo.Verde);

        private void BtnEste_R_Click(object sender, RoutedEventArgs e) => CambiarSemaforo(Direccion.Este, EstadoSemaforo.Rojo);
        private void BtnEste_A_Click(object sender, RoutedEventArgs e) => CambiarSemaforo(Direccion.Este, EstadoSemaforo.Amarillo);
        private void BtnEste_V_Click(object sender, RoutedEventArgs e) => CambiarSemaforo(Direccion.Este, EstadoSemaforo.Verde);

        private void BtnOeste_R_Click(object sender, RoutedEventArgs e) => CambiarSemaforo(Direccion.Oeste, EstadoSemaforo.Rojo);
        private void BtnOeste_A_Click(object sender, RoutedEventArgs e) => CambiarSemaforo(Direccion.Oeste, EstadoSemaforo.Amarillo);
        private void BtnOeste_V_Click(object sender, RoutedEventArgs e) => CambiarSemaforo(Direccion.Oeste, EstadoSemaforo.Verde);
    }
}
