using System;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Semaforo.Models
{
    public enum EstadoSemaforo { Rojo, Verde, Amarillo }
    public enum Direccion { Norte, Sur, Este, Oeste }
    public enum TipoVehiculo { Normal, Emergencia }
    public enum Giro { Recto, Izquierda, Derecha }
    public enum ModoControlSemaforo { Automatico, Manual }

    public class SemaforoLogico
    {
        public EstadoSemaforo EstadoActual { get; private set; }
        public Direccion Direccion { get; private set; }
        public ModoControlSemaforo ModoControl { get; private set; } = ModoControlSemaforo.Automatico;

        private readonly Ellipse luzRoja, luzAmarilla, luzVerde;
        private readonly object lockEstado = new();
        private readonly int duracionVerde = 5000;
        private readonly int duracionAmarillo = 2000;
        private readonly int duracionRojo = 5000;
        private DateTime ultimoCambio;
        private Timer temporizador;

        public SemaforoLogico(Ellipse luzRoja, Ellipse luzAmarilla, Ellipse luzVerde, Direccion direccion)
        {
            this.luzRoja = luzRoja ?? throw new ArgumentNullException(nameof(luzRoja));
            this.luzAmarilla = luzAmarilla ?? throw new ArgumentNullException(nameof(luzAmarilla));
            this.luzVerde = luzVerde ?? throw new ArgumentNullException(nameof(luzVerde));
            Direccion = direccion;

            EstadoActual = EstadoSemaforo.Rojo;
            ultimoCambio = DateTime.Now;
            ActualizarVisual();

            temporizador = new Timer(TemporizadorCallback, null, 0, 1000);
        }

        private void TemporizadorCallback(object? state)
        {
            if (ModoControl != ModoControlSemaforo.Automatico) return;

            lock (lockEstado)
            {
                TimeSpan tiempoTranscurrido = DateTime.Now - ultimoCambio;
                switch (EstadoActual)
                {
                    case EstadoSemaforo.Verde:
                        if (tiempoTranscurrido.TotalMilliseconds >= duracionVerde)
                            CambiarEstadoInterno(EstadoSemaforo.Amarillo);
                        break;
                    case EstadoSemaforo.Amarillo:
                        if (tiempoTranscurrido.TotalMilliseconds >= duracionAmarillo)
                            CambiarEstadoInterno(EstadoSemaforo.Rojo);
                        break;
                    case EstadoSemaforo.Rojo:
                        if (tiempoTranscurrido.TotalMilliseconds >= duracionRojo)
                            CambiarEstadoInterno(EstadoSemaforo.Verde);
                        break;
                }
            }
        }

        private void CambiarEstadoInterno(EstadoSemaforo nuevoEstado)
        {
            EstadoActual = nuevoEstado;
            ultimoCambio = DateTime.Now;
            App.Current.Dispatcher.Invoke(() => ActualizarVisual());
        }

        public void CambiarEstado()
        {
            lock (lockEstado)
            {
                if (ModoControl != ModoControlSemaforo.Automatico) return;
                switch (EstadoActual)
                {
                    case EstadoSemaforo.Rojo:
                        CambiarEstadoInterno(EstadoSemaforo.Verde);
                        break;
                    case EstadoSemaforo.Verde:
                        CambiarEstadoInterno(EstadoSemaforo.Amarillo);
                        break;
                    case EstadoSemaforo.Amarillo:
                        CambiarEstadoInterno(EstadoSemaforo.Rojo);
                        break;
                }
            }
        }

        public void CambiarA(EstadoSemaforo nuevoEstado)
        {
            lock (lockEstado)
            {
                ModoControl = ModoControlSemaforo.Manual;
                EstadoActual = nuevoEstado;
                ultimoCambio = DateTime.Now;
                App.Current.Dispatcher.Invoke(() => ActualizarVisual());
            }
        }

        public void ActivarModoAutomatico()
        {
            lock (lockEstado)
            {
                ModoControl = ModoControlSemaforo.Automatico;
                ultimoCambio = DateTime.Now;
            }
        }

        public void ActualizarVisual()
        {
            void Apagar(Ellipse luz)
            {
                luz.Opacity = 0.3;
                if (luz.Effect is DropShadowEffect sombra)
                    sombra.Opacity = 0;
            }

            void Encender(Ellipse luz)
            {
                luz.Opacity = 1.0;
                if (luz.Effect is DropShadowEffect sombra)
                {
                    sombra.Color = Colors.White;
                    sombra.Opacity = 0.8;
                }
            }

            Apagar(luzRoja);
            Apagar(luzAmarilla);
            Apagar(luzVerde);

            switch (EstadoActual)
            {
                case EstadoSemaforo.Rojo:
                    Encender(luzRoja); break;
                case EstadoSemaforo.Amarillo:
                    Encender(luzAmarilla); break;
                case EstadoSemaforo.Verde:
                    Encender(luzVerde); break;
            }
        }
    }
}
