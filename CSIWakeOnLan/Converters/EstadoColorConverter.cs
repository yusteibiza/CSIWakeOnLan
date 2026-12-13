using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace CSIWakeOnLan;

public sealed class EstadoColorConverter : IValueConverter
{
    private static readonly Brush Encendido = new SolidColorBrush(Color.FromArgb(255, 31, 158, 111));
    private static readonly Brush Apagado = new SolidColorBrush(Color.FromArgb(255, 197, 125, 62));

    public object Convert(object value, Type targetType, object parameter, string language) => value is true ? Encendido : Apagado;

    public object ConvertBack(object value, Type targetType, object parameter, string language) => throw new NotSupportedException();
}
