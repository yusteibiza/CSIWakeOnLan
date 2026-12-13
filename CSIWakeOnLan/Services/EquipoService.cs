using CSIWakeOnLan.Models;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Diagnostics;

namespace CSIWakeOnLan.Services;

public static class EquipoService
{
    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern int SendARP(uint destinationIp, uint sourceIp, byte[] macAddress, ref int physicalAddressLength);

    public static async Task<string> NombreAsync(string ip)
    {
        try
        {
            var nombreDns = (await Dns.GetHostEntryAsync(ip)).HostName.TrimEnd('.');
            if (IPAddress.TryParse(nombreDns, out _)) return "?";
            var separador = nombreDns.IndexOf('.');
            return separador > 0 ? nombreDns[..separador] : nombreDns;
        }
        catch (SocketException) { return "?"; }
    }

    public static string MacDesdeArp(string ip)
    {
        try
        {
            var bytes = IPAddress.Parse(ip).GetAddressBytes();
            var direccion = BitConverter.ToUInt32(bytes);
            var mac = new byte[6]; var longitud = mac.Length;
            return SendARP(direccion, 0, mac, ref longitud) == 0 && longitud == 6
                ? string.Join("-", mac.Select(x => x.ToString("X2"))) : "XX:XX:XX:XX:XX:XX";
        }
        catch { return "XX:XX:XX:XX:XX:XX"; }
    }
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true, WriteIndented = true };

    public static async Task<List<Equipo>> CargarAsync(string ruta, CancellationToken cancelacion = default)
    {
        var contenido = await File.ReadAllTextAsync(ruta, cancelacion);
        cancelacion.ThrowIfCancellationRequested();
        contenido = Regex.Replace(contenido, @"\s*//total:\s*\d+\s*$", "", RegexOptions.IgnoreCase);
        return await Task.Run(() => JsonSerializer.Deserialize<List<Equipo>>(contenido, JsonOptions) ?? [], cancelacion).WaitAsync(cancelacion);
    }

    public static async Task GuardarAsync(string ruta, IEnumerable<Equipo> equipos, CancellationToken cancelacion = default)
    {
        var lista = equipos.ToList();
        var temporal = ruta + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var contenido = await Task.Run(() => JsonSerializer.Serialize(lista, JsonOptions) + "\r\n//total:" + lista.Count, cancelacion).WaitAsync(cancelacion);
            await File.WriteAllTextAsync(temporal, contenido, cancelacion);
            cancelacion.ThrowIfCancellationRequested();
            File.Move(temporal, ruta, true);
        }
        finally
        {
            if (File.Exists(temporal)) File.Delete(temporal);
        }
    }

    public static byte[] CrearPaqueteMagico(string mac)
    {
        var hex = Regex.Replace(mac, "[:-]", "");
        if (hex.Length != 12 || !Regex.IsMatch(hex, "^[0-9a-fA-F]{12}$"))
            throw new ArgumentException("La dirección MAC debe contener 12 dígitos hexadecimales.");
        var bytes = Convert.FromHexString(hex);
        var paquete = new byte[102];
        Array.Fill(paquete, (byte)0xFF, 0, 6);
        for (var i = 6; i < paquete.Length; i += 6) Buffer.BlockCopy(bytes, 0, paquete, i, 6);
        return paquete;
    }

    public static Task EncenderAsync(Equipo equipo) => EncenderAsync(equipo.IP, equipo.MAC, equipo.Puerto);

    public static async Task EncenderAsync(string ip, string mac, int puerto)
    {
        if (puerto is < 1 or > 65535) throw new ArgumentException("Puerto UDP no válido.");
        if (!IPAddress.TryParse(ip, out var destino))
            throw new ArgumentException("La dirección IP del equipo no es válida.");

        var paquete = CrearPaqueteMagico(mac);
        var interfaces = BuscarInterfaces(destino);
        if (interfaces.Count == 0) interfaces.Add((null, null));

        Exception? ultimoError = null;
        var enviado = false;
        int puertos = puerto;
        foreach (var (local, mascara) in interfaces)
        {
            var destinos = new List<IPEndPoint>
            {
                new(IPAddress.Broadcast, puertos),
                new(IPAddress.Broadcast, 9),
                new(IPAddress.Broadcast, 7),
                new(destino, puertos),
                new(destino, 9),
                new(destino, 7)
            };
            var difusion = DireccionDifusion(destino, mascara);
            if (difusion is not null && !difusion.Equals(IPAddress.Broadcast))
            {
                destinos.Add(new IPEndPoint(difusion, puertos));
                destinos.Add(new IPEndPoint(difusion, 9));
                destinos.Add(new IPEndPoint(difusion, 7));
            }

            using var cliente = new UdpClient(new IPEndPoint(local ?? IPAddress.Any, 0)) { EnableBroadcast = true };
            for (var ronda = 0; ronda < 3; ronda++)
            {
                foreach (var envio in destinos.Distinct())
                {
                    try
                    {
                        await cliente.SendAsync(paquete, envio);
                        enviado = true;
                    }
                    catch (SocketException ex) { ultimoError = ex; }
                }
                if (ronda < 2) await Task.Delay(120);
            }
        }
        if (!enviado) throw ultimoError ?? new SocketException((int)SocketError.NetworkUnreachable);
    }

    private static List<(IPAddress? Local, IPAddress? Mascara)> BuscarInterfaces(IPAddress destino)
    {
        var encontradas = new List<(IPAddress? Local, IPAddress? Mascara)>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var datos in nic.GetIPProperties().UnicastAddresses)
                {
                    if (datos.Address.AddressFamily != AddressFamily.InterNetwork || datos.IPv4Mask is null) continue;
                    if (!MismaSubred(destino, datos.Address, datos.IPv4Mask)) continue;
                    if (encontradas.Any(x => x.Local?.Equals(datos.Address) == true)) continue;
                    encontradas.Add((datos.Address, datos.IPv4Mask));
                }
            }
        }
        catch (NetworkInformationException) { }
        return encontradas;
    }

    private static bool MismaSubred(IPAddress izquierda, IPAddress derecha, IPAddress mascara)
    {
        var a = izquierda.GetAddressBytes();
        var b = derecha.GetAddressBytes();
        var m = mascara.GetAddressBytes();
        if (a.Length != 4 || b.Length != 4 || m.Length != 4) return false;
        for (var i = 0; i < 4; i++)
            if ((a[i] & m[i]) != (b[i] & m[i])) return false;
        return true;
    }

    private static IPAddress? DireccionDifusion(IPAddress destino, IPAddress? mascara)
    {
        var bytes = destino.GetAddressBytes();
        if (bytes.Length != 4) return null;
        var m = mascara?.GetAddressBytes() is { Length: 4 } valor ? valor : new byte[] { 255, 255, 255, 0 };
        var difusion = new byte[4];
        for (var i = 0; i < 4; i++) difusion[i] = (byte)(bytes[i] | ~m[i]);
        return new IPAddress(difusion);
    }

    public static async Task<bool> ComprobarAsync(Equipo equipo, int timeoutMs = 2000) =>
        (await PingDetalladoAsync(equipo.IP, timeoutMs)).Ok;

    public static async Task<bool> ComprobarAsync(string ip, int timeoutMs = 2000) =>
        (await PingDetalladoAsync(ip, timeoutMs)).Ok;

    public static async Task<(bool Ok, long Milisegundos, string? Error)> PingDetalladoAsync(string ip, int timeoutMs = 5000)
    {
        if (!IPAddress.TryParse(ip, out var direccion)) return (false, 0, "Dirección IP no válida.");
        using var ping = new Ping();
        try
        {
            var respuesta = await ping.SendPingAsync(direccion, timeoutMs);
            return (respuesta.Status == IPStatus.Success, respuesta.RoundtripTime,
                respuesta.Status == IPStatus.Success ? null : respuesta.Status.ToString());
        }
        catch (PingException ex) { return (false, 0, ex.Message); }
        catch (InvalidOperationException ex) { return (false, 0, ex.Message); }
    }

    public static async Task<bool> ComprobarNetBiosAsync(string ip)
    {
        if (!IPAddress.TryParse(ip, out _)) return false;
        try
        {
            using var proceso = new Process { StartInfo = new ProcessStartInfo("nbtstat.exe")
            { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true } };
            proceso.StartInfo.ArgumentList.Add("-A"); proceso.StartInfo.ArgumentList.Add(ip);
            proceso.Start();
            using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var salida = await proceso.StandardOutput.ReadToEndAsync(limite.Token);
            await proceso.WaitForExitAsync(limite.Token);
            return proceso.ExitCode == 0 && salida.Contains("<20>", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or OperationCanceledException or IOException) { return false; }
    }
}
