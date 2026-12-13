using System.Text.Json;

namespace CSIWakeOnLanAGENT;

/// <summary>Configuración del agente. Se guarda en ProgramData para que el servicio
/// (que se ejecuta como LocalSystem) y la ventana de configuración lean lo mismo.</summary>
internal sealed class Configuracion
{
    public int Puerto { get; set; } = 5055;
    public string Token { get; set; } = "";

    public static string Carpeta => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "CSIWakeOnLanAGENT");

    public static string Ruta => Path.Combine(Carpeta, "agente.json");

    public static string TokenNuevo() => Guid.NewGuid().ToString("N");

    public static Configuracion Cargar()
    {
        try
        {
            if (File.Exists(Ruta))
                return JsonSerializer.Deserialize<Configuracion>(File.ReadAllText(Ruta)) ?? new Configuracion();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return new Configuracion();
    }

    public void Guardar()
    {
        Directory.CreateDirectory(Carpeta);
        File.WriteAllText(Ruta, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Escribe una línea en el registro del agente; nunca lanza excepciones.</summary>
    public static void Registrar(string texto)
    {
        try
        {
            Directory.CreateDirectory(Carpeta);
            File.AppendAllText(Path.Combine(Carpeta, "agente.log"), $"{DateTimeOffset.Now:O} {texto}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
