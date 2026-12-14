using CSIWakeOnLan.Models;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace CSIWakeOnLan.Services;

public enum FormatoImportacion { AdvancedCsv, CsiCsv, AdvancedXml }

public static class ImportacionService
{
    private static readonly Regex MacSeparada = new("^([0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2}$", RegexOptions.Compiled);
    private static readonly Regex MacJunta = new("^[0-9A-Fa-f]{12}$", RegexOptions.Compiled);

    public static List<Equipo> Leer(string contenido, FormatoImportacion formato, char separador = ',', bool ignorarPrimeraFila = false)
    {
        contenido = (contenido ?? "").TrimStart('\uFEFF');
        return formato == FormatoImportacion.AdvancedXml
            ? LeerXml(contenido)
            : LeerCsv(contenido, formato, separador, ignorarPrimeraFila);
    }

    private static List<Equipo> LeerCsv(string contenido, FormatoImportacion formato, char separador, bool ignorarPrimeraFila)
    {
        var lineas = contenido
            .Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();
        if (lineas.Count == 0) return [];

        if (ignorarPrimeraFila && lineas.Count > 1) lineas.RemoveAt(0);

        // Si el separador elegido no da resultados, se prueban los habituales.
        var candidatos = separador == '\0'
            ? new[] { ',', ';', '\t' }
            : new[] { separador, ',', ';', '\t' }.Distinct().ToArray();
        var elegido = separador == '\0' ? ',' : separador;
        var mejorPuntuacion = -1;
        foreach (var candidato in candidatos)
        {
            var puntuacion = lineas
                .Select(linea => ParsearLinea(linea, candidato))
                .Count(campos => campos.Any(EsIp));
            if (puntuacion > mejorPuntuacion)
            {
                mejorPuntuacion = puntuacion;
                elegido = candidato;
            }
        }

        var filas = lineas.Select(linea => ParsearLinea(linea, elegido)).ToList();
        var mapa = filas.Count > 0 ? DetectarCabecera(filas[0]) : null;
        if (mapa is not null) filas.RemoveAt(0);

        var lista = new List<Equipo>();
        foreach (var campos in filas)
        {
            if (campos.All(string.IsNullOrWhiteSpace)) continue;

            var indiceIp = mapa?.Ip is int columnaIp && columnaIp < campos.Count && EsIp(campos[columnaIp])
                ? columnaIp
                : campos.FindIndex(EsIp);
            if (indiceIp < 0) continue;
            var ip = campos[indiceIp].Trim();

            var indiceMac = mapa?.Mac is int columnaMac && columnaMac < campos.Count
                ? columnaMac
                : campos.FindIndex(EsMac);
            var macTexto = indiceMac >= 0 ? campos[indiceMac].Trim() : "";
            var mac = EsMac(macTexto) || MacAddress.EsDesconocida(macTexto)
                ? MacAddress.Normalizar(macTexto)
                : MacAddress.Desconocida;

            var nombre = mapa?.Nombre is int columnaNombre && columnaNombre < campos.Count
                ? campos[columnaNombre].Trim()
                : "";
            if (nombre.Length == 0 && indiceIp > 0) nombre = campos[indiceIp - 1].Trim();
            if (nombre.Length == 0 || EsIp(nombre) || EsMac(nombre) || EsEstado(nombre))
                nombre = campos.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x) && !EsIp(x) && !EsMac(x) && !EsEstado(x))?.Trim() ?? "";
            if (nombre.Length == 0) nombre = ip;

            var estado = false;
            if (mapa?.Estado is int columnaEstado && columnaEstado < campos.Count)
            {
                estado = EsActivo(campos[columnaEstado]);
            }
            else
            {
                var indiceEstado = campos.FindIndex(EsEstado);
                if (indiceEstado >= 0) estado = EsActivo(campos[indiceEstado]);
            }

            var notas = "";
            if (mapa?.Notas is int columnaNotas && columnaNotas < campos.Count)
            {
                notas = campos[columnaNotas].Trim();
            }
            else if (formato == FormatoImportacion.CsiCsv)
            {
                var indiceNotas = indiceMac >= 0 ? indiceMac + 1 : campos.Count - 1;
                if (indiceNotas > indiceIp && indiceNotas < campos.Count &&
                    !EsIp(campos[indiceNotas]) && !EsMac(campos[indiceNotas]) && !EsEstado(campos[indiceNotas]))
                    notas = campos[indiceNotas].Trim();
            }

            var teamViewerId = mapa?.TeamViewer is int columnaTeamViewer && columnaTeamViewer < campos.Count
                ? NormalizarTeamViewerId(campos[columnaTeamViewer])
                : "";

            lista.Add(new Equipo
            {
                Nombre = nombre,
                IP = ip,
                MAC = mac,
                Puerto = 7,
                Estado = estado,
                TeamViewerId = teamViewerId,
                Notas = notas
            });
        }
        return lista;
    }

    private static List<Equipo> LeerXml(string contenido)
    {
        var doc = XDocument.Parse(contenido);
        var lista = new List<Equipo>();
        foreach (var nodo in doc.Descendants())
        {
            var atributos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var atributo in nodo.Attributes())
                atributos[NormalizarTexto(atributo.Name.LocalName).Replace(" ", "")] = atributo.Value.Trim();

            if (!atributos.TryGetValue("ip", out var ip) || !EsIp(ip)) continue;

            atributos.TryGetValue("mac", out var mac);
            if (string.IsNullOrWhiteSpace(mac)) atributos.TryGetValue("macaddress", out mac);
            if (string.IsNullOrWhiteSpace(mac)) atributos.TryGetValue("direccionfisica", out mac);
            var macFinal = EsMac(mac) || MacAddress.EsDesconocida(mac) ? MacAddress.Normalizar(mac) : MacAddress.Desconocida;

            atributos.TryGetValue("name", out var nombre);
            if (string.IsNullOrWhiteSpace(nombre)) atributos.TryGetValue("hostname", out nombre);
            if (string.IsNullOrWhiteSpace(nombre)) atributos.TryGetValue("host", out nombre);
            if (string.IsNullOrWhiteSpace(nombre)) nombre = ip;

            atributos.TryGetValue("status", out var estado);
            if (string.IsNullOrWhiteSpace(estado)) atributos.TryGetValue("state", out estado);

            atributos.TryGetValue("comments", out var notas);
            if (string.IsNullOrWhiteSpace(notas)) atributos.TryGetValue("comment", out notas);
            if (string.IsNullOrWhiteSpace(notas)) atributos.TryGetValue("notes", out notas);

            var teamViewerId = "";
            foreach (var clave in new[] { "teamviewer", "teamviewerid", "idteamviewer" })
            {
                if (!atributos.TryGetValue(clave, out var valorTeamViewer)) continue;
                teamViewerId = NormalizarTeamViewerId(valorTeamViewer);
                if (teamViewerId.Length > 0) break;
            }

            lista.Add(new Equipo
            {
                IP = ip,
                Nombre = nombre.Trim(),
                MAC = macFinal,
                Puerto = 7,
                Estado = EsActivo(estado ?? ""),
                TeamViewerId = teamViewerId,
                Notas = (notas ?? "").Trim()
            });
        }
        return lista;
    }

    private sealed class MapaColumnas
    {
        public int? Ip;
        public int? Nombre;
        public int? Mac;
        public int? Estado;
        public int? TeamViewer;
        public int? Notas;
    }

    private static MapaColumnas? DetectarCabecera(List<string> campos)
    {
        var mapa = new MapaColumnas();
        for (var i = 0; i < campos.Count; i++)
        {
            var nombre = NormalizarTexto(campos[i]);
            if (nombre.Length == 0) continue;
            if (mapa.Ip is null && (nombre is "ip" or "ip address" or "ipaddress" or "direccion ip" or "ip addr" or "host address"))
                mapa.Ip = i;
            else if (mapa.Mac is null && (nombre.Contains("mac") || nombre.Contains("direccion fisica") || nombre.Contains("physical address")))
                mapa.Mac = i;
            else if (mapa.Estado is null && (nombre is "status" or "estado" or "state" or "estado del equipo" or "estado de equipo"))
                mapa.Estado = i;
            else if (mapa.Nombre is null && (nombre is "name" or "nombre" or "host" or "hostname" or "host name" or "equipo" or "nombre de equipo" or "nombre del equipo" or "device name"))
                mapa.Nombre = i;
            else if (mapa.TeamViewer is null && (nombre is "teamviewer" or "team viewer" or "id teamviewer" or "id de teamviewer" or "teamviewer id" or "teamviewerid" or "idteamviewer"))
                mapa.TeamViewer = i;
            else if (mapa.Notas is null && (nombre.Contains("comment") || nombre.Contains("comentario") || nombre.Contains("notas") || nombre.Contains("notes") || nombre.Contains("observaciones")))
                mapa.Notas = i;
        }
        return mapa.Ip is not null || mapa.Mac is not null ? mapa : null;
    }

    private static List<string> ParsearLinea(string linea, char separador)
    {
        var campos = new List<string>();
        var actual = new StringBuilder();
        var entreComillas = false;
        for (var i = 0; i < linea.Length; i++)
        {
            var caracter = linea[i];
            if (caracter == '"')
            {
                if (entreComillas && i + 1 < linea.Length && linea[i + 1] == '"')
                {
                    actual.Append('"');
                    i++;
                }
                else entreComillas = !entreComillas;
            }
            else if (caracter == separador && !entreComillas)
            {
                campos.Add(actual.ToString().Trim());
                actual.Clear();
            }
            else actual.Append(caracter);
        }
        campos.Add(actual.ToString().Trim());
        return campos;
    }

    private static bool EsIp(string? valor)
    {
        return IPAddress.TryParse((valor ?? "").Trim().Trim('"'), out var ip) &&
               ip.AddressFamily == AddressFamily.InterNetwork;
    }

    private static bool EsMac(string? valor)
    {
        var texto = (valor ?? "").Trim().Trim('"');
        return MacSeparada.IsMatch(texto) || MacJunta.IsMatch(texto);
    }

    private static bool EsEstado(string? valor)
    {
        var texto = NormalizarTexto(valor);
        return texto is "1" or "0" or "true" or "false" or "alive" or "dead" or "active" or "inactive"
            or "up" or "down" or "online" or "offline" or "encendido" or "apagado" or "activo" or "inactivo"
            or "si" or "no" or "conectado" or "desconectado";
    }

    private static bool EsActivo(string? valor)
    {
        var texto = NormalizarTexto(valor);
        if (texto.Length == 0) return false;
        if (texto is "1" or "true" or "alive" or "active" or "up" or "online" or "encendido" or "activo" or "si" or "conectado")
            return true;
        if (texto is "0" or "false" or "dead" or "inactive" or "down" or "offline" or "apagado" or "inactivo" or "no" or "desconectado")
            return false;
        if (texto.Contains("inact") || texto.Contains("apag") || texto.Contains("offline") || texto.Contains("down") || texto.Contains("desconect"))
            return false;
        if (texto.Contains("activ") || texto.Contains("alive") || texto.Contains("encend") || texto.Contains("online") || texto.Contains("conect"))
            return true;
        return false;
    }

    private static string NormalizarTeamViewerId(string? valor)
    {
        var texto = (valor ?? "").Trim();
        if (texto.Length == 0) return "";
        return texto.All(c => char.IsDigit(c) || char.IsWhiteSpace(c)) ? texto : "";
    }

    private static string NormalizarTexto(string? valor)
    {
        var texto = (valor ?? "").Trim().Trim('"').ToLowerInvariant();
        var descompuesto = texto.Normalize(NormalizationForm.FormD);
        var limpio = new StringBuilder(descompuesto.Length);
        foreach (var caracter in descompuesto)
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) != UnicodeCategory.NonSpacingMark)
                limpio.Append(caracter);
        return limpio.ToString().Replace('_', ' ').Trim();
    }
}
