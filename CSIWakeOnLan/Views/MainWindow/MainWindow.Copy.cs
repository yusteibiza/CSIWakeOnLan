using CSIWakeOnLan.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;

namespace CSIWakeOnLan;

public sealed partial class MainWindow
{
    private static readonly (string Titulo, string Campo)[] ColumnasCopiables =
    [
        ("SEL.", "Seleccionado"),
        ("EQUIPO", "Nombre"),
        ("DIRECCIÓN IP", "IP"),
        ("MAC", "MAC"),
        ("UDP", "Puerto"),
        ("TEAMVIEWER", "TeamViewer"),
        ("ESTADO", "Estado"),
        ("NOTAS", "Notas")
    ];

    private string? _columnaContexto;

    private void RegistrarCeldaContexto(object? origen)
    {
        _columnaContexto = null;
        for (DependencyObject? elemento = origen as DependencyObject; elemento is not null; elemento = VisualTreeHelper.GetParent(elemento))
        {
            if (elemento is FrameworkElement { Tag: string campo })
            {
                if (campo != "DetalleEquipo") _columnaContexto = campo;
                return;
            }
            if (elemento is ListViewItem) return;
        }
    }

    private static string Valor(Equipo equipo, string campo) => campo switch
    {
        "Seleccionado" => equipo.Seleccionado ? "Sí" : "No",
        "Nombre" => equipo.Nombre,
        "IP" => equipo.IP,
        "MAC" => equipo.MAC,
        "Puerto" => equipo.Puerto.ToString(),
        "TeamViewer" => equipo.TeamViewerId,
        "Estado" => equipo.EstadoTexto,
        "Notas" => equipo.Notas,
        _ => ""
    };

    private static string Limpiar(string valor) =>
        valor.Replace('\t', ' ').Replace("\r", " ").Replace("\n", " ");

    private static string FilaCopiable(Equipo equipo) =>
        string.Join("\t", ColumnasCopiables.Select(c => Limpiar(Valor(equipo, c.Campo))));

    private static void CopiarTexto(string texto)
    {
        // El portapapeles puede estar bloqueado por otro programa; se reintenta
        // unas veces en lugar de dejar que la excepción cierre la aplicación.
        for (var intento = 0; intento < 5; intento++)
        {
            try
            {
                var datos = new DataPackage();
                datos.SetText(texto);
                Clipboard.SetContent(datos);
                Clipboard.Flush();
                return;
            }
            catch (Exception)
            {
                System.Threading.Thread.Sleep(80);
            }
        }
    }

    private void CopiarCelda_Click(object sender, RoutedEventArgs e)
    {
        if (Lista.SelectedItem is not Equipo equipo) return;
        CopiarTexto(Valor(equipo, _columnaContexto ?? "Nombre"));
    }

    private void CopiarFila_Click(object sender, RoutedEventArgs e)
    {
        if (Lista.SelectedItem is not Equipo equipo) return;
        CopiarTexto(FilaCopiable(equipo));
    }

    private void CopiarColumna_Click(object sender, RoutedEventArgs e)
    {
        if (_visibles.Count == 0) return;
        var campo = _columnaContexto ?? "Nombre";
        CopiarTexto(string.Join(Environment.NewLine, _visibles.Select(e => Limpiar(Valor(e, campo)))));
    }

    private void CopiarTodo_Click(object sender, RoutedEventArgs e)
    {
        if (_visibles.Count == 0) return;
        var lineas = new List<string> { string.Join("\t", ColumnasCopiables.Select(c => c.Titulo)) };
        lineas.AddRange(_visibles.Select(FilaCopiable));
        CopiarTexto(string.Join(Environment.NewLine, lineas));
    }
}
