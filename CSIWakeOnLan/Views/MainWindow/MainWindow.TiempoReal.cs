using CSIWakeOnLan.Models;
using CSIWakeOnLan.Services;
using Microsoft.UI.Xaml;

namespace CSIWakeOnLan;

public sealed partial class MainWindow
{
    private DispatcherTimer? _temporizadorTiempoReal;
    private CancellationTokenSource? _cancelacionTiempoReal;
    private bool _actualizandoTiempoReal;

    private void ConfigurarTiempoReal()
    {
        _temporizadorTiempoReal = new DispatcherTimer();
        _temporizadorTiempoReal.Tick += async (_, _) => await ActualizarEstadoTiempoRealAsync();
        SincronizarTiempoReal();
    }

    /// <summary>Arranca o detiene el temporizador según las opciones y la lista actual.</summary>
    private void SincronizarTiempoReal()
    {
        if (_temporizadorTiempoReal is null) return;
        if (!_opciones.ActualizacionTiempoReal || _equipos.Count == 0)
        {
            _temporizadorTiempoReal.Stop();
            _cancelacionTiempoReal?.Cancel();
            return;
        }
        var intervalo = TimeSpan.FromSeconds(Math.Clamp(_opciones.IntervaloActualizacion, 5, 3600));
        if (_temporizadorTiempoReal.Interval != intervalo) _temporizadorTiempoReal.Interval = intervalo;
        if (!_temporizadorTiempoReal.IsEnabled) _temporizadorTiempoReal.Start();
    }

    /// <summary>
    /// Comprueba el estado de todos los equipos en segundo plano. Los sondeos se reparten en
    /// varios hilos y la interfaz solo se refresca al final, de modo que no se bloquea.
    /// </summary>
    private async Task ActualizarEstadoTiempoRealAsync()
    {
        if (_actualizandoTiempoReal || _cancelacion is not null || _equipos.Count == 0) return;

        _actualizandoTiempoReal = true;
        var cancelacion = new CancellationTokenSource();
        _cancelacionTiempoReal = cancelacion;
        var token = cancelacion.Token;
        try
        {
            // Los equipos apagados se comprueban primero (es el caso habitual al encender uno)
            // y el sondeo en tiempo real usa más concurrencia y menos espera que el ping manual.
            var equipos = _equipos.OrderBy(e => e.Estado).ToArray();
            var resultados = new (Equipo? Equipo, bool Estado)[equipos.Length];
            var timeout = Math.Clamp(_opciones.VelocidadPing, 200, 1000);
            var paralelo = Math.Clamp(equipos.Length, 1, 32);
            using var semaforo = new SemaphoreSlim(paralelo);

            var tareas = new Task[equipos.Length];
            for (int i = 0; i < equipos.Length; i++)
            {
                int indice = i;
                tareas[i] = Task.Run(async () =>
                {
                    await semaforo.WaitAsync(token).ConfigureAwait(false);
                    try
                    {
                        var equipo = equipos[indice];
                        var estado = await EquipoService.ComprobarAsync(equipo, timeout).ConfigureAwait(false);
                        if (!estado && _opciones.SaltarBloqueoFirewall)
                            estado = await EquipoService.ComprobarNetBiosAsync(equipo.IP).ConfigureAwait(false);
                        resultados[indice] = (equipo, estado);
                    }
                    catch (OperationCanceledException) { }
                    catch (Exception) { }
                    finally
                    {
                        semaforo.Release();
                    }
                }, token);
            }

            await Task.WhenAll(tareas);
            token.ThrowIfCancellationRequested();

            var cambios = false;
            foreach (var (equipo, estado) in resultados)
            {
                if (equipo is null) continue;
                if (equipo.Estado != estado)
                {
                    equipo.Estado = estado;
                    cambios = true;
                }
                if (estado && MacAddress.EsDesconocida(equipo.MAC))
                {
                    CompletarMac(equipo);
                    if (!MacAddress.EsDesconocida(equipo.MAC)) cambios = true;
                }
            }
            if (cambios) RefrescarTrasTiempoReal();
        }
        catch (OperationCanceledException) { }
        finally
        {
            cancelacion.Dispose();
            if (ReferenceEquals(_cancelacionTiempoReal, cancelacion)) _cancelacionTiempoReal = null;
            _actualizandoTiempoReal = false;
        }
    }

    /// <summary>
    /// Refresca la información dependiente del estado sin reconstruir la tabla. Solo se
    /// regenera la lista cuando el filtro o el orden por estado hacen que cambie el contenido.
    /// </summary>
    private void RefrescarTrasTiempoReal()
    {
        if (FiltroEstado is not null && (FiltroEstado.SelectedIndex != 0 || _columnaOrden == "Estado"))
        {
            Actualizar();
            return;
        }
        ActualizarResumenEstado(_visibles.Count);
        ActualizarDashboard();
        ActualizarAcciones();
        PublicarApi();
    }
}
