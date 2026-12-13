using CSIWakeOnLan.Models;
using CSIWakeOnLan.Services;

namespace CSIWakeOnLan;

public sealed partial class MainWindow
{
    private const int MaxVigilanciasEncendido = 16;
    private static readonly TimeSpan DuracionVigilanciaEncendido = TimeSpan.FromSeconds(120);
    private static readonly TimeSpan IntervaloVigilanciaEncendido = TimeSpan.FromSeconds(2);
    private readonly Dictionary<int, CancellationTokenSource> _vigilanciasEncendido = new();

    /// <summary>
    /// Tras enviar un Wake-on-LAN, comprueba solo ese equipo cada 2 segundos para
    /// detectar el encendido cuanto antes sin esperar al sondeo general. Termina
    /// en cuanto lo encuentra o a los 2 minutos si no llega a encenderse.
    /// </summary>
    private void VigilarEncendido(Equipo equipo)
    {
        if (equipo.Estado || string.IsNullOrWhiteSpace(equipo.IP)) return;
        lock (_vigilanciasEncendido)
        {
            if (_vigilanciasEncendido.ContainsKey(equipo.ID) ||
                _vigilanciasEncendido.Count >= MaxVigilanciasEncendido)
                return;
            var cancelacion = new CancellationTokenSource();
            _vigilanciasEncendido[equipo.ID] = cancelacion;
            _ = VigilarEncendidoAsync(equipo, cancelacion);
        }
    }

    /// <summary>Variante para la API, que trabaja con una instantánea del equipo.</summary>
    private void VigilarEncendido(int id, string ip)
    {
        if (string.IsNullOrWhiteSpace(ip)) return;
        Root.DispatcherQueue.TryEnqueue(() =>
        {
            var equipo = _equipos.FirstOrDefault(x => x.ID == id);
            if (equipo is not null) VigilarEncendido(equipo);
        });
    }

    private async Task VigilarEncendidoAsync(Equipo equipo, CancellationTokenSource cancelacion)
    {
        var token = cancelacion.Token;
        try
        {
            var limite = DateTime.UtcNow + DuracionVigilanciaEncendido;
            while (!token.IsCancellationRequested && DateTime.UtcNow < limite)
            {
                await Task.Delay(IntervaloVigilanciaEncendido, token);
                if (equipo.Estado) return;

                var encendido = false;
                try
                {
                    var timeout = Math.Clamp(_opciones.VelocidadPing, 200, 1000);
                    encendido = await EquipoService.ComprobarAsync(equipo.IP, timeout);
                    if (!encendido && _opciones.SaltarBloqueoFirewall)
                        encendido = await EquipoService.ComprobarNetBiosAsync(equipo.IP);
                }
                catch (OperationCanceledException) { return; }
                catch (Exception) { }
                if (!encendido) continue;

                try
                {
                    await EnUiAsync(() =>
                    {
                        var actual = _equipos.FirstOrDefault(x => x.ID == equipo.ID);
                        if (actual is null || actual.Estado) return;
                        actual.Estado = true;
                        Actualizar();
                    });
                }
                catch (Exception) { }
                return;
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            lock (_vigilanciasEncendido)
            {
                if (_vigilanciasEncendido.TryGetValue(equipo.ID, out var actual) &&
                    ReferenceEquals(actual, cancelacion))
                    _vigilanciasEncendido.Remove(equipo.ID);
            }
            cancelacion.Dispose();
        }
    }

    private void CancelarVigilanciasEncendido()
    {
        CancellationTokenSource[] copia;
        lock (_vigilanciasEncendido)
        {
            copia = _vigilanciasEncendido.Values.ToArray();
            _vigilanciasEncendido.Clear();
        }
        foreach (var cancelacion in copia)
        {
            try { cancelacion.Cancel(); }
            catch (ObjectDisposedException) { }
        }
    }
}
