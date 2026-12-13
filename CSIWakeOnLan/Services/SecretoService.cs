using System.Security.Cryptography;
using System.Text;

namespace CSIWakeOnLan.Services;

/// <summary>Cifrado de contraseñas con DPAPI para el usuario de Windows actual.</summary>
internal static class SecretoService
{
    private const string PrefijoCifrado = "dpapi:";

    /// <summary>Cifra un texto. Los valores vacíos se guardan vacíos.</summary>
    public static string Cifrar(string? texto)
    {
        if (string.IsNullOrEmpty(texto)) return "";
        var cifrado = ProtectedData.Protect(Encoding.UTF8.GetBytes(texto), null, DataProtectionScope.CurrentUser);
        return PrefijoCifrado + Convert.ToBase64String(cifrado);
    }

    /// <summary>Descifra un valor guardado. Los valores antiguos en texto se devuelven tal cual.</summary>
    public static string Descifrar(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor)) return "";
        if (!EstaCifrado(valor)) return valor;
        try
        {
            var datos = Convert.FromBase64String(valor[PrefijoCifrado.Length..]);
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(datos, null, DataProtectionScope.CurrentUser));
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException or NotSupportedException or ArgumentException)
        { return ""; }
    }

    public static bool EstaCifrado(string? valor) =>
        !string.IsNullOrEmpty(valor) && valor.StartsWith(PrefijoCifrado, StringComparison.Ordinal);
}
