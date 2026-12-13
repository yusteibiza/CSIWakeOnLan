using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace CSIWakeOnLanAGENT;

/// <summary>Servidor HTTP del agente y host del servicio de Windows.</summary>
internal static class Servicio
{
    public const string Version = "1.0.0";

    public static async Task Ejecutar(string[] args)
    {
        var guardada = Configuracion.Cargar();
        var puerto = LeerNumero(args, "--puerto") ?? guardada.Puerto;
        var token = Leer(args, "--token") ?? guardada.Token;
        var simular = args.Any(a => a.Equals("--simular", StringComparison.OrdinalIgnoreCase));

        var constructor = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = Program.Nombre,
            ContentRootPath = AppContext.BaseDirectory
        });
        constructor.Host.UseWindowsService(opciones => opciones.ServiceName = Program.Nombre);
        constructor.Logging.ClearProviders();
        constructor.WebHost.ConfigureKestrel(opciones =>
        {
            opciones.AddServerHeader = false;
            opciones.ListenAnyIP(puerto);
        });

        var app = constructor.Build();
        app.Use(async (contexto, siguiente) =>
        {
            if (!Autorizada(contexto, token))
            {
                contexto.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await contexto.Response.WriteAsJsonAsync(new { ok = false, error = "Token no válido." });
                return;
            }
            await siguiente();
        });

        app.MapGet("/estado", () => Results.Json(new
        {
            ok = true,
            agente = Program.Nombre,
            version = Version,
            equipo = Environment.MachineName,
            sistema = Environment.OSVersion.VersionString,
            simulacion = simular
        }));

        app.MapPost("/apagar", () =>
        {
            if (simular)
            {
                Configuracion.Registrar("Orden de apagado simulada (no se apaga el equipo).");
                return Results.Json(new { ok = true, mensaje = "Simulación: el equipo no se apaga." });
            }
            try
            {
                Configuracion.Registrar("Orden de apagado recibida.");
                using var proceso = Process.Start(new ProcessStartInfo("shutdown.exe", "/s /f /t 2")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                return Results.Json(new { ok = true, mensaje = "Apagado programado." });
            }
            catch (Exception ex)
            {
                Configuracion.Registrar("Error al apagar: " + ex);
                return Results.Json(new { ok = false, error = ex.Message }, statusCode: 500);
            }
        });

        Configuracion.Registrar($"Agente iniciado en todas las interfaces, puerto {puerto} (simulación: {simular}).");
        if (string.IsNullOrWhiteSpace(token))
            Configuracion.Registrar("Aviso: no hay token configurado; se rechazarán todas las órdenes.");
        try
        {
            await app.RunAsync();
        }
        catch (Exception ex)
        {
            Configuracion.Registrar("El agente se ha detenido: " + ex);
            throw;
        }
    }

    private static bool Autorizada(HttpContext contexto, string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return false;
        var recibido = contexto.Request.Headers["X-Api-Key"].ToString();
        if (string.IsNullOrWhiteSpace(recibido))
        {
            var autorizacion = contexto.Request.Headers.Authorization.ToString();
            if (autorizacion.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                recibido = autorizacion["Bearer ".Length..].Trim();
        }
        return !string.IsNullOrEmpty(recibido) &&
               CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(recibido), Encoding.UTF8.GetBytes(token));
    }

    private static string? Leer(string[] args, string nombre)
    {
        var indice = Array.FindIndex(args, a => a.Equals(nombre, StringComparison.OrdinalIgnoreCase));
        return indice >= 0 && indice + 1 < args.Length ? args[indice + 1] : null;
    }

    private static int? LeerNumero(string[] args, string nombre) =>
        int.TryParse(Leer(args, nombre), out var valor) ? valor : null;
}
