using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CSIWakeOnLan;

/// <summary>
/// Calcula el hueco que ocupan los botones nativos (maximizar/restaurar y cerrar)
/// en una barra de título extendida, para no colocar contenido debajo de ellos.
/// </summary>
internal static class HuecoTitulo
{
    public const int Ancho = 46;

    public static double AnchoReservado(Window ventana)
    {
        var escala = (ventana.Content as FrameworkElement)?.XamlRoot?.RasterizationScale ?? 1.0;
        var ancho = ventana.AppWindow.TitleBar.RightInset / escala;
        return ancho is < 40 or > 140 ? Ancho : ancho;
    }

    public static void ReservarHueco(Grid barra, Window ventana)
    {
        var margen = barra.Padding;
        barra.Padding = new Thickness(margen.Left, margen.Top, AnchoReservado(ventana), margen.Bottom);
    }
}
