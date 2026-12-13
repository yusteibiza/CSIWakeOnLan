using System.Net;
using System.Net.Http;
using System.Net.Sockets;

namespace CSIWakeOnLan.Services;

/// <summary>Envía la orden de apagado al agente CSIWakeOnLanAGENT instalado en el equipo remoto.</summary>
internal static class AgenteApagadoService
{
    private static readonly HttpClient Cliente = new() { Timeout = TimeSpan.FromSeconds(4) };

    public static async Task<(bool Ok, string Mensaje)> ApagarAsync(string ip, int puerto, string token, CancellationToken cancelacion = default)
    {
        if (!IPAddress.TryParse(ip, out _)) return (false, "La dirección IP del equipo no es válida.");
        if (puerto is < 1 or > 65535) return (false, "El puerto del agente no es válido.");
        if (string.IsNullOrWhiteSpace(token)) return (false, "No hay token del agente configurado.");

        try
        {
            using var peticion = new HttpRequestMessage(HttpMethod.Post, $"http://{ip}:{puerto}/apagar");
            peticion.Headers.Add("X-Api-Key", token);
            using var respuesta = await Cliente.SendAsync(peticion, cancelacion);
            var texto = await respuesta.Content.ReadAsStringAsync(cancelacion);
            if (respuesta.IsSuccessStatusCode) return (true, "Orden de apagado enviada al agente.");
            if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
                return (false, "El token del agente no es correcto. Debe coincidir con el de Opciones > Apagado.");
            return (false, $"El agente respondió {(int)respuesta.StatusCode}: {texto}");
        }
        catch (OperationCanceledException) when (cancelacion.IsCancellationRequested)
        {
            throw;
        }
        catch (TaskCanceledException)
        {
            return (false, $"El agente no responde en {ip}:{puerto}. Comprueba que el servicio CSIWakeOnLanAGENT esté iniciado y que el puerto esté permitido en el Firewall de ese equipo para redes privadas.");
        }
        catch (HttpRequestException ex)
        {
            return (false, $"No se pudo conectar con el agente en {ip}:{puerto}. Comprueba el servicio y el Firewall de ese equipo. ({ex.Message})");
        }
        catch (Exception ex) when (ex is SocketException or UriFormatException or InvalidOperationException)
        {
            return (false, ex.Message);
        }
    }
}
