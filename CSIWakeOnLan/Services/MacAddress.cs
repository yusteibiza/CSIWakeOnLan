using System.Text.RegularExpressions;

namespace CSIWakeOnLan.Services;

internal static class MacAddress
{
    public const string Desconocida = "XX:XX:XX:XX:XX:XX";

    public static string Normalizar(string? valor)
    {
        var mac = (valor ?? "").Trim().ToUpperInvariant().Replace('-', ':').Replace(' ', ':');
        if (Regex.IsMatch(mac, "^[0-9A-F]{12}$"))
            mac = string.Join(":", Enumerable.Range(0, 6).Select(i => mac.Substring(i * 2, 2)));
        if (mac.Replace(":", "") == "XXXXXXXXXXXX" || mac is "00:00:00:00:00:00") return Desconocida;
        return mac;
    }

    public static bool EsDesconocida(string? valor) => Normalizar(valor) == Desconocida;

    public static bool EsValida(string? valor)
    {
        var mac = Normalizar(valor);
        return mac == Desconocida || Regex.IsMatch(mac, "^([0-9A-F]{2}:){5}[0-9A-F]{2}$");
    }
}
