using Microsoft.UI.Xaml;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace CSIWakeOnLan;

public sealed partial class MainWindow
{
    private void Root_DragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            e.DragUIOverride.Caption = "Cargar lista .jeq";
            e.DragUIOverride.IsCaptionVisible = true;
            e.DragUIOverride.IsGlyphVisible = true;
        }
        else
        {
            e.AcceptedOperation = DataPackageOperation.None;
        }
        e.Handled = true;
    }

    private async void Root_Drop(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;

        string? ruta = null;
        var aplazamiento = e.GetDeferral();
        try
        {
            var elementos = await e.DataView.GetStorageItemsAsync();
            ruta = elementos
                .OfType<StorageFile>()
                .FirstOrDefault(a => string.Equals(a.FileType, ".jeq", StringComparison.OrdinalIgnoreCase))
                ?.Path;
        }
        catch (Exception)
        {
            // Si el origen del arrastre no permite leer los archivos, se ignora.
        }
        finally
        {
            aplazamiento.Complete();
        }

        if (string.IsNullOrWhiteSpace(ruta)) return;
        e.Handled = true;
        await CargarListaAsync(ruta);
    }
}
