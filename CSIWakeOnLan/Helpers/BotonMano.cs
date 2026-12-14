using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace CSIWakeOnLan;

/// <summary>Botón con cursor de mano para acciones y cabeceras ordenables.</summary>
public sealed class BotonMano : Button
{
    private static readonly InputCursor CursorMano = InputSystemCursor.Create(InputSystemCursorShape.Hand);

    public BotonMano()
    {
        ProtectedCursor = CursorMano;
        Loaded += (_, _) => ProtectedCursor = CursorMano;
    }

    protected override void OnPointerEntered(PointerRoutedEventArgs e)
    {
        ProtectedCursor = CursorMano;
        base.OnPointerEntered(e);
    }
}
