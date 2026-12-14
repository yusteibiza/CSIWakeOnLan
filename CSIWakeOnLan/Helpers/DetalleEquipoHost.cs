using CSIWakeOnLan.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CSIWakeOnLan;

/// <summary>
/// Crea el panel de detalle de una fila solo cuando está desplegado. Así las
/// filas plegadas no cargan imagen, recursos, instrumentos ni pruebas, y el
/// desplazamiento de la tabla es más fluido.
/// </summary>
public sealed class DetalleEquipoHost : ContentControl
{
    public static readonly DependencyProperty ExpandidoProperty = DependencyProperty.Register(
        nameof(Expandido), typeof(bool), typeof(DetalleEquipoHost),
        new PropertyMetadata(false, (d, _) => ((DetalleEquipoHost)d).Actualizar()));

    public bool Expandido
    {
        get => (bool)GetValue(ExpandidoProperty);
        set => SetValue(ExpandidoProperty, value);
    }

    /// <summary>Plantilla del detalle; se asigna desde XAML con StaticResource.</summary>
    public DataTemplate? Plantilla { get; set; }

    public DetalleEquipoHost()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Visibility = Visibility.Collapsed;
        DataContextChanged += (_, _) => Actualizar();
        Loaded += (_, _) => Actualizar();
    }

    private void Actualizar()
    {
        var expandido = DataContext is Equipo equipo ? equipo.Expandido : Expandido;
        if (expandido && Plantilla is not null && DataContext is not null)
        {
            if (!ReferenceEquals(Content, DataContext)) Content = DataContext;
            if (!ReferenceEquals(ContentTemplate, Plantilla)) ContentTemplate = Plantilla;
            Visibility = Visibility.Visible;
            return;
        }
        Visibility = Visibility.Collapsed;
        if (ContentTemplate is not null) ContentTemplate = null;
        if (Content is not null) Content = null;
    }
}
