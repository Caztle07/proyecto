using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Semaforo.Models
{
    public class Vehiculo
    {
        public double VelocidadNormal { get; private set; }
        public double VelocidadActual { get; set; }
        public Direccion Direccion { get; private set; }
        public Direccion DireccionInicial { get; private set; }
        public bool PuedeAvanzar { get; set; }
        public Image Visual { get; private set; }
        public TipoVehiculo Tipo { get; private set; }
        public Giro GiroPendiente { get; private set; }

        private readonly Canvas lienzo;
        private double puntoDeDetencion;
        private bool haGirado = false;
        private bool ocupandoInterseccion = false;
        private readonly object lockInterseccion;
        private double rotacionObjetivo = 0;
        private readonly RotateTransform rotacion;
        private bool estaGirando = false;
        private readonly List<SemaforoLogico> semaforos;

        private Thread hiloMovimiento;
        public bool activo = true;

        public static List<Vehiculo> VehiculosEnSimulacion = new();
        public static Queue<Vehiculo> ColaEmergencia = new();
        public static Queue<Vehiculo> ColaNormal = new();
        public static object lockColas = new();

        private bool yaPasoSemaforoOrigen = false;

        // Parámetros de seguridad/realismo
        private const double GAP_MIN = 44;        // separación mínima entre autos (px)
        private const double LARGO = 34;          // largo aproximado del sprite (px)
        private const double PASO_GIRO = 5;       // grados por tick al girar
        private const double VMIN = 0.0;          // velocidad mínima cuando toca detenerse
        private const double VSEGUIMIENTO = 0.04; // ganancia de seguimiento (suaviza convoy)

        // Intersección (coincide con XAML)
        private const double IX_MIN = 465, IX_MAX = 535, IY_MIN = 275, IY_MAX = 345;

        // Random compartido (evita que todos giren igual)
        private static readonly Random rng = new();
        private static readonly object rngLock = new();

        public Vehiculo(Canvas lienzo, Direccion direccion, TipoVehiculo tipo, object lockInterseccion, List<SemaforoLogico> semaforos, double velocidad = 5)
        {
            this.lienzo = lienzo;
            this.Tipo = tipo;
            this.Direccion = direccion;
            this.DireccionInicial = direccion;
            this.lockInterseccion = lockInterseccion;
            this.semaforos = semaforos;
            this.VelocidadNormal = velocidad;
            this.VelocidadActual = velocidad;
            this.PuedeAvanzar = true;

            // Izquierda prohibida. Probabilidad de derecha baja para N/S.
            this.GiroPendiente = ElegirGiro(direccion);

            string rutaImagen = tipo == TipoVehiculo.Emergencia ? "Imagenes/carro_emergencia.png" : "Imagenes/carro_normal.png";
            Image imagen = new()
            {
                Width = direccion is Direccion.Norte or Direccion.Sur ? 30 : 40,
                Height = direccion is Direccion.Norte or Direccion.Sur ? 40 : 30,
                Stretch = Stretch.Fill,
                RenderTransformOrigin = new Point(0.5, 0.5),
                Source = new BitmapImage(new Uri($"pack://siteoforigin:,,,/{rutaImagen}"))
            };

            rotacion = new RotateTransform(GetAnguloDesdeDireccion(direccion));
            imagen.RenderTransform = rotacion;

            Visual = imagen;
            lienzo.Children.Add(Visual);
            InicializarPosicion();
            VehiculosEnSimulacion.Add(this);

            hiloMovimiento = new Thread(EjecutarMovimiento) { IsBackground = true };
            hiloMovimiento.Start();
        }

        private Giro ElegirGiro(Direccion dir)
        {
            // Más rectos en N/S
            double pRecto = dir is Direccion.Norte or Direccion.Sur ? 0.85 : 0.75;
            double r; lock (rngLock) r = rng.NextDouble();
            return r < pRecto ? Giro.Recto : Giro.Derecha;
        }

        private void EjecutarMovimiento()
        {
            while (activo)
            {
                Thread.Sleep(30);
                try
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        if (Visual == null || lienzo == null) return;

                        var semaforo = semaforos.FirstOrDefault(s => s.Direccion == this.DireccionInicial);
                        if (semaforo != null)
                            ActualizarEstadoSegunSemaforo(semaforo);

                        Mover();
                    });
                }
                catch { break; }
            }
        }

        // Compatibilidad con MainWindow
        public void ActualizarEstadoSemaforo(SemaforoLogico sem) => ActualizarEstadoSegunSemaforo(sem);

        public void ReiniciarSimulacion()
        {
            Detener();
            Thread.Sleep(50);
            Application.Current.Dispatcher.Invoke(() => InicializarPosicion());
            Iniciar();
        }

        public void Detener() => activo = false;

        public void Iniciar()
        {
            if (hiloMovimiento == null || !hiloMovimiento.IsAlive)
            {
                activo = true;
                hiloMovimiento = new Thread(EjecutarMovimiento) { IsBackground = true };
                hiloMovimiento.Start();
            }
            else
            {
                activo = true;
            }
        }

        public void Pausar() => activo = false;

        public void InicializarPosicion()
        {
            yaPasoSemaforoOrigen = false;
            haGirado = false;
            estaGirando = false;
            rotacion.Angle = GetAnguloDesdeDireccion(Direccion);

            // Línea de alto (antes del cuadro)
            switch (Direccion)
            {
                case Direccion.Este:
                    Canvas.SetLeft(Visual, -Visual.Width);
                    Canvas.SetTop(Visual, 315);
                    puntoDeDetencion = 430;
                    break;
                case Direccion.Oeste:
                    Canvas.SetLeft(Visual, lienzo.ActualWidth);
                    Canvas.SetTop(Visual, 285);
                    puntoDeDetencion = 470;
                    break;
                case Direccion.Norte:
                    Canvas.SetLeft(Visual, 485);
                    Canvas.SetTop(Visual, lienzo.ActualHeight);
                    puntoDeDetencion = 360;
                    break;
                case Direccion.Sur:
                    Canvas.SetLeft(Visual, 455);
                    Canvas.SetTop(Visual, -Visual.Height);
                    puntoDeDetencion = 260;
                    break;
            }
        }

        private bool DentroInterseccion()
        {
            double cx = Canvas.GetLeft(Visual) + Visual.Width / 2.0;
            double cy = Canvas.GetTop(Visual) + Visual.Height / 2.0;
            return (cx >= IX_MIN && cx <= IX_MAX && cy >= IY_MIN && cy <= IY_MAX);
        }

        private bool AntesDelPuntoDeDetencion()
        {
            double x = Canvas.GetLeft(Visual);
            double y = Canvas.GetTop(Visual);

            return Direccion switch
            {
                Direccion.Este => x + Visual.Width < puntoDeDetencion,
                Direccion.Oeste => x > puntoDeDetencion,
                Direccion.Norte => y > puntoDeDetencion,
                Direccion.Sur => y + Visual.Height < puntoDeDetencion,
                _ => false
            };
        }

        private bool PasoLaLineaDeAlto()
        {
            double x = Canvas.GetLeft(Visual);
            double y = Canvas.GetTop(Visual);

            return Direccion switch
            {
                Direccion.Este => x > puntoDeDetencion,
                Direccion.Oeste => x + Visual.Width < puntoDeDetencion,
                Direccion.Norte => y + Visual.Height < puntoDeDetencion,
                Direccion.Sur => y > puntoDeDetencion,
                _ => false
            };
        }

        private void ActualizarEstadoSegunSemaforo(SemaforoLogico sem)
        {
            // AMBULANCIAS: todo permitido
            if (Tipo == TipoVehiculo.Emergencia)
            {
                PuedeAvanzar = true;
                VelocidadActual = VelocidadNormal;
                return;
            }

            // SEGUIMIENTO (siempre): jamás adelantar, siempre guardar GAP_MIN
            AplicarSeguimientoSegunLider();

            // NORMA: en rojo o amarillo, si NO ha pasado la línea, se detiene (solo derecha en rojo para AMBULANCIA)
            if (!yaPasoSemaforoOrigen)
            {
                if (sem.EstadoActual is EstadoSemaforo.Rojo or EstadoSemaforo.Amarillo)
                {
                    if (AntesDelPuntoDeDetencion())
                    {
                        PuedeAvanzar = false;
                        VelocidadActual = VMIN;
                        return;
                    }
                }
            }

            // Verde: libre (respetando líder)
            if (sem.EstadoActual == EstadoSemaforo.Verde)
            {
                PuedeAvanzar = true;
                VelocidadActual = Math.Max(VelocidadActual, VelocidadNormal * 0.9);
            }

            // Marcar paso de línea SOLO con verde (normales)
            if (!yaPasoSemaforoOrigen && sem.EstadoActual == EstadoSemaforo.Verde && PasoLaLineaDeAlto())
                yaPasoSemaforoOrigen = true;
        }

        /// Mantiene distancia con el vehículo de delante, sin adelantar y sin solaparse.
        private void AplicarSeguimientoSegunLider()
        {
            var lider = VehiculoDelanteMismaVia();
            if (lider == null) return;

            // si el líder es ambulancia, igual no se puede adelantar: se respeta su posición
            double d = DistanciaFrontalA(lider);
            double dSegura = LARGO + GAP_MIN;

            if (d <= 0)
            {
                // estamos encima por cualquier razón -> forzar separación
                ForzarSeparacionDetrasDe(lider, dSegura);
                VelocidadActual = 0;
                PuedeAvanzar = false;
                return;
            }

            if (d < dSegura)
            {
                // muy cerca -> frenar y clipear posición si fuera necesario
                VelocidadActual = 0;
                PuedeAvanzar = false;
                ClipPosicionDetrasDe(lider, dSegura);
            }
            else
            {
                // ajustar suavemente hacia velocidad normal según “exceso” de distancia
                double exceso = d - dSegura;
                double vObjetivo = Math.Min(VelocidadNormal, VelocidadActual + exceso * VSEGUIMIENTO);
                VelocidadActual = Math.Max(vObjetivo, 0);
                PuedeAvanzar = true;
            }
        }

        private void ClipPosicionDetrasDe(Vehiculo lider, double dSegura)
        {
            double x = Canvas.GetLeft(Visual);
            double y = Canvas.GetTop(Visual);
            double xl = Canvas.GetLeft(lider.Visual);
            double yl = Canvas.GetTop(lider.Visual);

            switch (Direccion)
            {
                case Direccion.Norte:
                    // mi frente (y) no puede estar a menos de dSegura por detrás del líder
                    y = yl + dSegura;
                    Canvas.SetTop(Visual, y);
                    break;
                case Direccion.Sur:
                    y = yl - dSegura;
                    Canvas.SetTop(Visual, y);
                    break;
                case Direccion.Este:
                    x = xl - dSegura;
                    Canvas.SetLeft(Visual, x);
                    break;
                case Direccion.Oeste:
                    x = xl + dSegura;
                    Canvas.SetLeft(Visual, x);
                    break;
            }
        }

        private void ForzarSeparacionDetrasDe(Vehiculo lider, double dSegura)
        {
            // Igual que ClipPosicion..., pero garantizando que nunca “lo pase”
            ClipPosicionDetrasDe(lider, dSegura);
        }

        private Vehiculo VehiculoDelanteMismaVia()
        {
            double x = Canvas.GetLeft(Visual);
            double y = Canvas.GetTop(Visual);

            Vehiculo candidato = null;
            double mejor = double.MaxValue;

            foreach (var otro in VehiculosEnSimulacion)
            {
                if (otro == this || !otro.activo) continue;
                if (otro.Direccion != this.Direccion) continue;
                if (!MismoCarril(otro)) continue;

                double d = Direccion switch
                {
                    Direccion.Norte => y - Canvas.GetTop(otro.Visual),
                    Direccion.Sur => Canvas.GetTop(otro.Visual) - y,
                    Direccion.Este => Canvas.GetLeft(otro.Visual) - x,
                    Direccion.Oeste => x - Canvas.GetLeft(otro.Visual),
                    _ => double.MaxValue
                };

                if (d > 0 && d < mejor) { mejor = d; candidato = otro; }
            }

            return candidato;
        }

        private bool MismoCarril(Vehiculo otro)
        {
            double x = Canvas.GetLeft(Visual);
            double y = Canvas.GetTop(Visual);
            double xo = Canvas.GetLeft(otro.Visual);
            double yo = Canvas.GetTop(otro.Visual);

            return Direccion switch
            {
                Direccion.Norte or Direccion.Sur => Math.Abs(x - xo) < Visual.Width * 0.7,
                Direccion.Este or Direccion.Oeste => Math.Abs(y - yo) < Visual.Height * 0.7,
                _ => false
            };
        }

        private double DistanciaFrontalA(Vehiculo otro)
        {
            double x = Canvas.GetLeft(Visual);
            double y = Canvas.GetTop(Visual);
            double xo = Canvas.GetLeft(otro.Visual);
            double yo = Canvas.GetTop(otro.Visual);

            return Direccion switch
            {
                Direccion.Norte => y - yo,
                Direccion.Sur => yo - y,
                Direccion.Este => xo - x,
                Direccion.Oeste => x - xo,
                _ => double.MaxValue
            };
        }

        private double GetAnguloDesdeDireccion(Direccion dir) => dir switch
        {
            Direccion.Este => 0,
            Direccion.Sur => 90,
            Direccion.Oeste => 180,
            Direccion.Norte => 270,
            _ => 0
        };

        private Direccion GetNuevaDireccion()
        {
            // Izquierda prohibida: solo Recto o Derecha
            return Direccion switch
            {
                Direccion.Norte => GiroPendiente == Giro.Derecha ? Direccion.Este : Direccion.Sur,
                Direccion.Sur => GiroPendiente == Giro.Derecha ? Direccion.Oeste : Direccion.Norte,
                Direccion.Este => GiroPendiente == Giro.Derecha ? Direccion.Sur : Direccion.Oeste,
                Direccion.Oeste => GiroPendiente == Giro.Derecha ? Direccion.Norte : Direccion.Este,
                _ => Direccion
            };
        }

        public void Mover()
        {
            if (!activo) return;

            double delta = Math.Max(0, VelocidadActual);
            double posX = Canvas.GetLeft(Visual);
            double posY = Canvas.GetTop(Visual);

            bool dentroDeInterseccion = DentroInterseccion();

            // Entrada a la intersección: lock/colas
            if (dentroDeInterseccion && !ocupandoInterseccion)
            {
                bool puedeEntrar = false;

                lock (lockColas)
                {
                    if (Tipo == TipoVehiculo.Emergencia)
                    {
                        if (!ColaEmergencia.Contains(this)) ColaEmergencia.Enqueue(this);
                        if (ColaEmergencia.Peek() == this && Monitor.TryEnter(lockInterseccion, 100))
                        {
                            ColaEmergencia.Dequeue();
                            ocupandoInterseccion = true;
                            puedeEntrar = true;
                        }
                    }
                    else
                    {
                        if (ColaEmergencia.Count > 0) { VelocidadActual = 0; return; }
                        if (!ColaNormal.Contains(this)) ColaNormal.Enqueue(this);
                        if (ColaNormal.Peek() == this && Monitor.TryEnter(lockInterseccion, 100))
                        {
                            ColaNormal.Dequeue();
                            ocupandoInterseccion = true;
                            puedeEntrar = true;
                        }
                        else { VelocidadActual = 0; return; }
                    }
                }

                if (!puedeEntrar) { VelocidadActual = 0; return; }
            }

            // Inicia giro (solo derecha) dentro del cuadro
            if (dentroDeInterseccion && !haGirado && GiroPendiente == Giro.Derecha)
            {
                var nuevaDireccion = GetNuevaDireccion();
                rotacionObjetivo = GetAnguloDesdeDireccion(nuevaDireccion);
                estaGirando = true;
                Direccion = nuevaDireccion;
                haGirado = true;
            }

            // Rotación suave
            if (estaGirando)
            {
                double diferencia = rotacionObjetivo - rotacion.Angle;
                if (Math.Abs(diferencia) <= PASO_GIRO)
                {
                    rotacion.Angle = rotacionObjetivo;
                    estaGirando = false;
                }
                else
                {
                    rotacion.Angle += Math.Sign(diferencia) * PASO_GIRO;
                }
            }

            // Movimiento tentativo
            double nx = posX, ny = posY;
            switch (Direccion)
            {
                case Direccion.Norte: ny = posY - delta; break;
                case Direccion.Sur: ny = posY + delta; break;
                case Direccion.Este: nx = posX + delta; break;
                case Direccion.Oeste: nx = posX - delta; break;
            }

            // Evitar solapamiento/adelantamiento al aplicar el paso:
            var lider = VehiculoDelanteMismaVia();
            if (lider != null)
            {
                double xl = Canvas.GetLeft(lider.Visual);
                double yl = Canvas.GetTop(lider.Visual);

                switch (Direccion)
                {
                    case Direccion.Norte:
                        // mi y no puede ser menor que y_lider + dSegura
                        ny = Math.Max(ny, yl + (LARGO + GAP_MIN));
                        break;
                    case Direccion.Sur:
                        ny = Math.Min(ny, yl - (LARGO + GAP_MIN));
                        break;
                    case Direccion.Este:
                        nx = Math.Min(nx, xl - (LARGO + GAP_MIN));
                        break;
                    case Direccion.Oeste:
                        nx = Math.Max(nx, xl + (LARGO + GAP_MIN));
                        break;
                }
            }

            Canvas.SetLeft(Visual, nx);
            Canvas.SetTop(Visual, ny);

            // Marcar paso de línea al tener verde
            var semaforoOrigen = semaforos.FirstOrDefault(s => s.Direccion == DireccionInicial);
            if (!yaPasoSemaforoOrigen && semaforoOrigen != null && semaforoOrigen.EstadoActual == EstadoSemaforo.Verde)
            {
                if (PasoLaLineaDeAlto())
                    yaPasoSemaforoOrigen = true;
            }

            // Salida: liberar lock
            double xnew = Canvas.GetLeft(Visual);
            double ynew = Canvas.GetTop(Visual);
            bool fueraDelCuadro = xnew < IX_MIN - 50 || xnew > IX_MAX + 50 || ynew < IY_MIN - 50 || ynew > IY_MAX + 50;

            if (fueraDelCuadro && ocupandoInterseccion)
            {
                if (Monitor.IsEntered(lockInterseccion))
                    Monitor.Exit(lockInterseccion);

                ocupandoInterseccion = false;
                haGirado = false;
            }

            // Reciclar al salir de pantalla
            if (xnew > lienzo.ActualWidth || xnew < -Visual.Width || ynew > lienzo.ActualHeight || ynew < -Visual.Height)
            {
                activo = false;

                if (Monitor.IsEntered(lockInterseccion))
                    Monitor.Exit(lockInterseccion);

                ocupandoInterseccion = false;
                haGirado = false;

                ReiniciarSimulacion();
            }
        }
    }
}
