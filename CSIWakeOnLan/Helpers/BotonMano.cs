using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;

namespace CSIWakeOnLan;

/// <summary>Botón con cursor de mano para las acciones sobre imágenes.</summary>
public sealed class BotonMano : Button
{
    public BotonMano()
    {
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Hand);
    }
}
