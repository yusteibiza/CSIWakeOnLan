using CSIWakeOnLan.Models;
using CSIWakeOnLan.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace CSIWakeOnLan;

public sealed partial class MainWindow
{
    private readonly Dictionary<Equipo, CancellationTokenSource> _pruebasEquipo = [];
    private ScrollViewer? _scrollLista;

    private void RecursosCompartidos_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is FrameworkElement elemento) AjustarAlturasDetalle(elemento);
    }

    private static T? BuscarPorTag<T>(DependencyObject raiz, string tag) where T : FrameworkElement
    {
        var hijos = VisualTreeHelper.GetChildrenCount(raiz);
        for (var i = 0; i < hijos; i++)
        {
            var hijo = VisualTreeHelper.GetChild(raiz, i);
            if (hijo is T elemento && elemento.Tag as string == tag) return elemento;
            var encontrado = BuscarPorTag<T>(hijo, tag);
            if (encontrado is not null) return encontrado;
        }
        return null;
    }

    private void Resultados_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is FrameworkElement elemento) AjustarAlturasDetalle(elemento);
    }

    /// <summary>
    /// Hace que el cuadro de recursos compartidos y el de resultados terminen a
    /// la misma altura, aunque uno empiece más arriba que el otro (por ejemplo,
    /// cuando el equipo no tiene imagen).
    /// </summary>
    private void AjustarAlturasDetalle(FrameworkElement origen)
    {
        FrameworkElement? detalle = origen;
        while (detalle is not null && detalle.Tag as string != "DetalleEquipo")
            detalle = VisualTreeHelper.GetParent(detalle) as FrameworkElement;
        if (detalle is null) return;
        var recursos = BuscarPorTag<Border>(detalle, "MarcoRecursos");
        var resultados = BuscarPorTag<Border>(detalle, "MarcoResultados");
        if (recursos is null || resultados is null) return;

        var abajoRecursos = AbajoRelativo(recursos, detalle);
        var abajoResultados = AbajoRelativo(resultados, detalle);
        if (abajoRecursos + 1.0 < abajoResultados)
        {
            var nueva = recursos.MinHeight + (abajoResultados - abajoRecursos);
            if (nueva > recursos.MinHeight + 1.0) recursos.MinHeight = Math.Max(125, nueva);
        }
        else if (abajoResultados + 1.0 < abajoRecursos)
        {
            var nueva = resultados.MinHeight + (abajoRecursos - abajoResultados);
            if (nueva > resultados.MinHeight + 1.0) resultados.MinHeight = Math.Max(125, nueva);
        }
    }

    private static double AbajoRelativo(FrameworkElement elemento, UIElement relativo)
    {
        var transformacion = elemento.TransformToVisual(relativo);
        return transformacion.TransformPoint(new Windows.Foundation.Point(0, elemento.ActualHeight)).Y;
    }

    private void DetalleBorder_PointerWheel(object sender, PointerRoutedEventArgs e)    {
        var delta = e.GetCurrentPoint(Root).Properties.MouseWheelDelta;
        var lista = _scrollLista ??= BuscarDescendiente<ScrollViewer>(Lista);
        if (lista is null) return;
        lista.ChangeView(null, lista.VerticalOffset - delta, null, true);
        e.Handled = true;
    }

    private static T? BuscarDescendiente<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var hijo = VisualTreeHelper.GetChild(root, i);
            if (hijo is T encontrado) return encontrado;
            var anidado = BuscarDescendiente<T>(hijo);
            if (anidado is not null) return anidado;
        }
        return null;
    }

    private async void ExpandirEquipo_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not Equipo equipo) return;
        equipo.Expandido = !equipo.Expandido;
        if (equipo.Expandido) await CargarRecursosAsync(equipo);
    }

    private async Task CargarRecursosAsync(Equipo equipo)
    {
        equipo.RecursosCompartidos.Clear();
        equipo.EstadoRecursos = "Cargando recursos compartidos...";
        var (recursos, error) = await RecursosService.ObtenerAsync(equipo.IP);
        if (!equipo.Expandido) return;
        foreach (var nombre in recursos)
            equipo.RecursosCompartidos.Add(new RecursoCompartido
            {
                Nombre = nombre,
                Ruta = $@"\\{equipo.IP}\{nombre}"
            });
        equipo.EstadoRecursos = error ?? "";
    }

    private void AbrirRecurso_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not RecursoCompartido recurso) return;
        try
        {
            var inicio = new ProcessStartInfo { FileName = "explorer.exe", UseShellExecute = true };
            inicio.ArgumentList.Add(recurso.Ruta);
            Process.Start(inicio);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            _ = Aviso("Recursos compartidos", "No se pudo abrir el recurso: " + ex.Message);
        }
    }

    private EditorImagenWindow? _editorImagenFila;

    private async void EditarImagenEquipo_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not Equipo equipo || string.IsNullOrWhiteSpace(equipo.ImagenBase64)) return;
        if (_editorImagenFila is not null)
        {
            _editorImagenFila.Activate();
            return;
        }
        byte[] bytes;
        try { bytes = Convert.FromBase64String(equipo.ImagenBase64); }
        catch (FormatException) { return; }

        var ventana = new EditorImagenWindow(bytes, this, Root.RequestedTheme, _opciones.ColorEnfasis);
        WindowOwnership.SetOwner(ventana, this);
        _editorImagenFila = ventana;
        ventana.Closed += (_, _) => _editorImagenFila = null;
        WindowEffects.Show(ventana, (FrameworkElement)ventana.Content, permitirMaximizar: false);
        var resultado = await ventana.Resultado;
        if (resultado is null) return;
        equipo.ImagenBase64 = Convert.ToBase64String(resultado);
        MarcarCambios();
        Actualizar();
    }

    private async void InstrumentoEquipo_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement) is not { DataContext: Equipo equipo, Tag: string tipo }) return;
        await AbrirCliente(tipo, equipo);
    }

    private async void PingEquipo_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not Equipo equipo || _pruebasEquipo.ContainsKey(equipo)) return;

        var cancelacion = new CancellationTokenSource();
        _pruebasEquipo[equipo] = cancelacion;
        equipo.PingEnCurso = true;

        var repeticiones = Math.Clamp((int)Math.Round(equipo.RepeticionesNumero), 1, 100);
        var texto = new StringBuilder();
        var crono = Stopwatch.StartNew();
        int enviados = 0, recibidos = 0, perdidos = 0;

        texto.AppendLine($"Ejecutando ping a... [{equipo.IP}]");
        texto.AppendLine(new string('-', 78));
        equipo.ResultadosPruebas = texto.ToString();

        try
        {
            for (var i = 1; i <= repeticiones; i++)
            {
                cancelacion.Token.ThrowIfCancellationRequested();
                enviados++;
                var (ok, milisegundos, error) = await EquipoService.PingDetalladoAsync(equipo.IP, 5000);
                if (ok) recibidos++; else perdidos++;
                texto.AppendLine($"   Paso: {i}, Respuesta desde [ {equipo.IP} ] / Tiempo (ms) [ {milisegundos} ] - ( {(ok ? "OK" : "KO")} )" +
                    (error is null ? "" : $" · {error}"));
                equipo.ResultadosPruebas = texto.ToString();
                if (i < repeticiones) await Task.Delay(1000, cancelacion.Token);
            }
        }
        catch (OperationCanceledException)
        {
            texto.AppendLine("   Prueba detenida.");
        }
        finally
        {
            crono.Stop();
            if (enviados > 0)
            {
                var porcentajeRecibidos = recibidos * 100 / enviados;
                var porcentajePerdidos = perdidos * 100 / enviados;
                texto.AppendLine(new string('-', 78));
                texto.AppendLine($"   Enviados: {enviados} / Recibidos: {recibidos} ({porcentajeRecibidos}%) / " +
                    $"Perdidos: {perdidos} ({porcentajePerdidos}%) / Tiempo: {crono.Elapsed:hh\\:mm\\:ss}");
            }
            equipo.ResultadosPruebas = texto.ToString();
            equipo.PingEnCurso = false;
            _pruebasEquipo.Remove(equipo);
            cancelacion.Dispose();
        }
    }

    private void DetenerPingEquipo_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is Equipo equipo &&
            _pruebasEquipo.TryGetValue(equipo, out var cancelacion))
            cancelacion.Cancel();
    }

    private void LimpiarResultadosEquipo_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is Equipo equipo) equipo.ResultadosPruebas = "";
    }
}
