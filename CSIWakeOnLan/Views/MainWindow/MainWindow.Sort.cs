using CSIWakeOnLan.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Net;

namespace CSIWakeOnLan;

public sealed partial class MainWindow
{
    private string? _columnaOrden;
    private bool _ordenDescendente;

    private void OrdenarColumna_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string columna }) return;
        _ordenDescendente = _columnaOrden == columna && !_ordenDescendente;
        _columnaOrden = columna;
        ActualizarIndicadoresOrden();
        Actualizar(conservarIndiceSeleccionado: true);
    }

    private void ActualizarIndicadoresOrden()
    {
        OrdenNombre.Text = _columnaOrden == "Nombre" ? Flecha() : "";
        OrdenIP.Text = _columnaOrden == "IP" ? Flecha() : "";
        OrdenMAC.Text = _columnaOrden == "MAC" ? Flecha() : "";
        OrdenPuerto.Text = _columnaOrden == "Puerto" ? Flecha() : "";
        OrdenTeamViewer.Text = _columnaOrden == "TeamViewer" ? Flecha() : "";
        OrdenEstado.Text = _columnaOrden == "Estado" ? Flecha() : "";
    }

    private string Flecha() => _ordenDescendente ? "▼" : "▲";

    private void OrdenarEquipos(List<Equipo> equipos)
    {
        IComparer<Equipo>? comparador = _columnaOrden switch
        {
            "Nombre" => Comparer<Equipo>.Create((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.Nombre, b.Nombre)),
            "IP" => Comparer<Equipo>.Create((a, b) => CompararIP(a.IP, b.IP)),
            "MAC" => Comparer<Equipo>.Create((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.MAC, b.MAC)),
            "Puerto" => Comparer<Equipo>.Create((a, b) => a.Puerto.CompareTo(b.Puerto)),
            "TeamViewer" => Comparer<Equipo>.Create((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.TeamViewerId, b.TeamViewerId)),
            "Estado" => Comparer<Equipo>.Create((a, b) => a.Estado.CompareTo(b.Estado)),
            _ => null
        };
        if (comparador is null) return;
        var ordenados = _ordenDescendente ? equipos.OrderDescending(comparador).ToList() : equipos.Order(comparador).ToList();
        equipos.Clear();
        equipos.AddRange(ordenados);
    }

    private static int CompararIP(string izquierda, string derecha)
    {
        bool validaIzquierda = IPAddress.TryParse(izquierda, out var ipIzquierda);
        bool validaDerecha = IPAddress.TryParse(derecha, out var ipDerecha);
        if (!validaIzquierda || !validaDerecha)
        {
            if (validaIzquierda != validaDerecha) return validaIzquierda ? -1 : 1;
            return StringComparer.OrdinalIgnoreCase.Compare(izquierda, derecha);
        }
        var bytesIzquierda = ipIzquierda!.GetAddressBytes();
        var bytesDerecha = ipDerecha!.GetAddressBytes();
        int comparacion = bytesIzquierda.Length.CompareTo(bytesDerecha.Length);
        if (comparacion != 0) return comparacion;
        for (int i = 0; i < bytesIzquierda.Length; i++)
        {
            comparacion = bytesIzquierda[i].CompareTo(bytesDerecha[i]);
            if (comparacion != 0) return comparacion;
        }
        return 0;
    }
}
