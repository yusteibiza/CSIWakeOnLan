using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using System.Text.Json;

namespace CSIWakeOnLan;

/// <summary>
/// Recuerda el tamaño de las ventanas secundarias entre ejecuciones.
/// La posición no se guarda: cada ventana se centra sobre su propietaria.
/// Solo la ventana principal guarda tamaño y posición (WindowPlacementService).
/// </summary>
internal static class WindowSizeMemory
{
    private static readonly Dictionary<string, (int Ancho, int Alto)> Tamanos = [];
    private static bool _cargado;
    private static DispatcherQueueTimer? _guardado;

    private static string Ruta => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CSIWakeOnLan", "ventanas.json");

    public static bool Existe(string clave)
    {
        Cargar();
        return Tamanos.ContainsKey(clave);
    }

    public static bool TryGet(string clave, out (int Ancho, int Alto) tamano)
    {
        Cargar();
        return Tamanos.TryGetValue(clave, out tamano);
    }

    public static void Vigilar(string clave, Window ventana)
    {
        Cargar();
        var app = ventana.AppWindow;
        app.Changed += (_, args) =>
        {
            if (!args.DidSizeChange) return;
            if (!RecordarTamano(clave, ventana)) return;
            ProgramarGuardado(ventana);
        };
        ventana.Closed += (_, _) =>
        {
            try { RecordarTamano(clave, ventana); } catch (Exception) { }
            Guardar();
        };
    }

    private static bool RecordarTamano(string clave, Window ventana)
    {
        // No se guarda el tamaño maximizado: al reabrir debe verse el tamaño normal.
        if (BotonMaximizar.EstaMaximizada(ventana)) return false;
        var app = ventana.AppWindow;
        if (app.Size.Width < 400 || app.Size.Height < 300) return false;
        var nuevo = (app.Size.Width, app.Size.Height);
        if (Tamanos.TryGetValue(clave, out var actual) && actual == nuevo) return false;
        Tamanos[clave] = nuevo;
        return true;
    }

    /// <summary>Guarda poco después del último cambio, para no escribir en cada píxel al redimensionar.</summary>
    private static void ProgramarGuardado(Window ventana)
    {
        if (_guardado is null)
        {
            _guardado = ventana.DispatcherQueue.CreateTimer();
            _guardado.Interval = TimeSpan.FromMilliseconds(500);
            _guardado.IsRepeating = false;
            _guardado.Tick += (_, _) =>
            {
                _guardado?.Stop();
                Guardar();
            };
        }
        _guardado.Stop();
        _guardado.Start();
    }

    private static void Cargar()
    {
        if (_cargado) return;
        _cargado = true;
        try
        {
            if (!File.Exists(Ruta)) return;
            var datos = JsonSerializer.Deserialize<Dictionary<string, int[]>>(File.ReadAllText(Ruta));
            if (datos is null) return;
            foreach (var par in datos)
            {
                if (par.Value is not { Length: 2 }) continue;
                if (par.Value[0] < 400 || par.Value[1] < 300) continue;
                Tamanos[par.Key] = (par.Value[0], par.Value[1]);
            }
        }
        catch (Exception) { }
    }

    private static void Guardar()
    {
        try
        {
            var carpeta = Path.GetDirectoryName(Ruta);
            if (!string.IsNullOrEmpty(carpeta)) Directory.CreateDirectory(carpeta);
            var datos = Tamanos.ToDictionary(x => x.Key, x => new[] { x.Value.Ancho, x.Value.Alto });
            File.WriteAllText(Ruta, JsonSerializer.Serialize(datos));
        }
        catch (Exception) { }
    }
}
