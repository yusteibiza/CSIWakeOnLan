using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace CSIWakeOnLan;

/// <summary>
/// Zona de la imagen. Es un Button para que WinUI aplique el cursor de forma fiable;
/// cambia entre puntero normal y mano cerrada al arrastrar.
/// </summary>
public sealed class PanelMano : Button
{
    public PanelMano()
    {
        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        BorderThickness = new Thickness(0);
        Padding = new Thickness(0);
        IsTabStop = false;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        Resources["ButtonBackgroundPressed"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        Resources["ButtonBorderBrushPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        Resources["ButtonBorderBrushPressed"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Arrow);
    }

    /// <summary>Usa el cursor indicado; con null vuelve al puntero normal.</summary>
    public void UsarCursor(InputCursor? cursor)
    {
        ProtectedCursor = cursor ?? InputSystemCursor.Create(InputSystemCursorShape.Arrow);
    }
}
