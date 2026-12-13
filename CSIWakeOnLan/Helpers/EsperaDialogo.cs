using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;

namespace CSIWakeOnLan;

/// <summary>
/// Diálogo modal de espera: aparece antes de lanzar la operación, bloquea la
/// ventana principal y permite cancelarla. Al terminar se cierra solo, con lo
/// que el botón Cancelar desaparece y se muestra el resultado.
/// </summary>
internal static class EsperaDialogo
{
    public static async Task<(bool Cancelado, T? Resultado)> EjecutarAsync<T>(
        FrameworkElement raiz, string titulo, string mensaje, Func<CancellationToken, Task<T>> trabajo,
        bool mostrarResultado = false,
        Func<T, CancellationToken, Task>? mientrasEspera = null,
        string? mensajeSiguiente = null)
    {
        var contenido = new StackPanel { Spacing = 14, MinWidth = 330 };
        var fila = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        fila.Children.Add(new Image
        {
            Source = new BitmapImage(new Uri("ms-appx:///Assets/CSIWakeOnLan.png")),
            Width = 28, Height = 28, Stretch = Stretch.Uniform
        });
        fila.Children.Add(new ProgressRing { IsActive = true, Width = 24, Height = 24 });
        contenido.Children.Add(fila);
        var mensajeBloque = new TextBlock { Text = mensaje, TextWrapping = TextWrapping.Wrap, Opacity = .85 };
        contenido.Children.Add(mensajeBloque);

        var cancelacion = new CancellationTokenSource();
        var dialogo = new ContentDialog
        {
            Title = titulo,
            Content = contenido,
            CloseButtonText = "Cancelar",
            XamlRoot = raiz.XamlRoot,
            RequestedTheme = raiz.ActualTheme
        };

        var abierto = new TaskCompletionSource<bool>();
        dialogo.Opened += (_, _) => abierto.TrySetResult(true);
        var mostrar = dialogo.ShowAsync().AsTask();
        await abierto.Task;

        var tarea = trabajo(cancelacion.Token);
        var primera = await Task.WhenAny(tarea, mostrar);
        if (primera == mostrar)
        {
            cancelacion.Cancel();
            try { await tarea; } catch (Exception) { }
            return (true, default);
        }

        T? resultado;
        try
        {
            resultado = await tarea;
        }
        catch (OperationCanceledException)
        {
            dialogo.Hide();
            return (true, default);
        }
        catch
        {
            dialogo.Hide();
            throw;
        }

        // Trabajo que debe terminar antes de cerrar el diálogo (por ejemplo,
        // cargar el mapa de Geolocalización en la ventana que se abrirá después).
        if (mientrasEspera is not null)
        {
            if (mensajeSiguiente is not null) mensajeBloque.Text = mensajeSiguiente;
            var extra = mientrasEspera(resultado, cancelacion.Token);
            var primeraExtra = await Task.WhenAny(extra, mostrar);
            if (primeraExtra == mostrar)
            {
                cancelacion.Cancel();
                try { await extra; } catch (Exception) { }
                return (true, default);
            }
            try { await extra; }
            catch (OperationCanceledException)
            {
                dialogo.Hide();
                return (true, default);
            }
            catch
            {
                dialogo.Hide();
                throw;
            }
        }

        // Si se pide, el resultado se muestra en este mismo diálogo y el botón
        // Cancelar desaparece, quedando solo Aceptar.
        if (mostrarResultado && resultado is string texto)
        {
            contenido.Children.Clear();
            contenido.Children.Add(new ScrollViewer
            {
                Content = new TextBlock { Text = texto, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true },
                MaxHeight = 420,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            });
            dialogo.CloseButtonText = "Aceptar";
            await mostrar;
            return (false, resultado);
        }

        dialogo.Hide();
        // Se espera a que el diálogo termine de cerrarse antes de abrir la ventana
        // con la información, para que no compitan por el foco ni por el orden Z.
        try { await mostrar; } catch (Exception) { }
        return (false, resultado);
    }
}
