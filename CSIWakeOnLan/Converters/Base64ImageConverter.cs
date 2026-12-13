using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace CSIWakeOnLan;

public sealed class Base64ImageConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is not string base64 || string.IsNullOrWhiteSpace(base64)) return null;
        try
        {
            var imagen = new BitmapImage();
            _ = CargarAsync(imagen, System.Convert.FromBase64String(base64));
            return imagen;
        }
        catch
        {
            return null;
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();

    private static async Task CargarAsync(BitmapImage imagen, byte[] bytes)
    {
        var stream = new InMemoryRandomAccessStream();
        try
        {
            using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
            {
                writer.WriteBytes(bytes);
                await writer.StoreAsync();
                await writer.FlushAsync();
                writer.DetachStream();
            }
            stream.Seek(0);
            await imagen.SetSourceAsync(stream);
        }
        catch
        {
        }
        finally
        {
            stream.Dispose();
        }
    }
}
