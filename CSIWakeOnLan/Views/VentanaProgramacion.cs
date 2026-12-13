using CSIWakeOnLan.Models;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using System.Globalization;
using Windows.UI;

namespace CSIWakeOnLan;

/// <summary>Formulario para programar el encendido de un equipo.</summary>
public sealed class VentanaProgramacion : Window
{
    private readonly TaskCompletionSource _cierre = new();

    public Task EsperarCierre => _cierre.Task;

    public VentanaProgramacion(Equipo equipo, Window owner, ElementTheme tema, int colorEnfasis, Action guardado)
    {
        Title = $"Programación · {equipo.Nombre}";
        var raiz = new Grid { RequestedTheme = tema, Padding = new Thickness(20), RowSpacing = 12 };
        raiz.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var oscuro = tema == ElementTheme.Dark || (tema == ElementTheme.Default && Application.Current.RequestedTheme == ApplicationTheme.Dark);
        var fondoDia = new SolidColorBrush(oscuro ? Color.FromArgb(255, 43, 43, 43) : Color.FromArgb(255, 205, 205, 205));
        var bordeDia = new SolidColorBrush(oscuro ? Color.FromArgb(255, 60, 60, 60) : Color.FromArgb(255, 178, 178, 178));
        var fondoDiaDeshabilitado = new SolidColorBrush(oscuro ? Color.FromArgb(255, 36, 36, 36) : Color.FromArgb(255, 214, 214, 214));
        var textoDia = new SolidColorBrush(oscuro ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 25, 25, 25));
        var textoDeshabilitado = new SolidColorBrush(oscuro ? Color.FromArgb(255, 140, 140, 140) : Color.FromArgb(255, 105, 105, 105));

        var activa = new CheckBox { Content = "Activar programación de encendido", IsChecked = equipo.ProgramacionActiva };
        var modo = new RadioButtons
        {
            Header = "Tipo de programación",
            ItemsSource = new[] { "Por días de la semana", "Fecha y hora concretas" },
            SelectedIndex = equipo.ModoProgramacion == 1 ? 1 : 0
        };
        var hora = new TimePicker
        {
            Header = "Hora",
            ClockIdentifier = "24HourClock",
            SelectedTime = TimeSpan.TryParse(equipo.HoraProgramacion, out var h) ? h : new TimeSpan(7, 0, 0)
        };

        DateTimeOffset fechaInicial = DateTimeOffset.Now.Date;
        if (DateTime.TryParseExact(equipo.FechaProgramacion, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fechaGuardada))
            fechaInicial = new DateTimeOffset(fechaGuardada);
        var fechaSeleccionada = fechaInicial;
        var textoFecha = new TextBlock { Text = fechaSeleccionada.ToString("dd/MM/yyyy"), VerticalAlignment = VerticalAlignment.Center };
        var botonFecha = new Button
        {
            MinWidth = 180,
            HorizontalAlignment = HorizontalAlignment.Left,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children = { new FontIcon { Glyph = "\uE787", FontSize = 14 }, textoFecha }
            }
        };
        var calendario = new CalendarView
        {
            FirstDayOfWeek = Windows.Globalization.DayOfWeek.Monday,
            SelectionMode = CalendarViewSelectionMode.Single,
            IsTodayHighlighted = true
        };
        calendario.SelectedDates.Add(fechaSeleccionada);
        var flyoutFecha = new Flyout { Content = calendario };
        calendario.SelectedDatesChanged += (_, _) =>
        {
            if (calendario.SelectedDates.Count == 0) return;
            fechaSeleccionada = calendario.SelectedDates[0];
            textoFecha.Text = fechaSeleccionada.ToString("dd/MM/yyyy");
            flyoutFecha.Hide();
        };
        botonFecha.Flyout = flyoutFecha;
        var panelFecha = new StackPanel
        {
            Spacing = 6,
            Children = { new TextBlock { Text = "Fecha", Opacity = .75 }, botonFecha }
        };

        var todos = new CheckBox { Content = "Todos los días", IsChecked = equipo.DiasProgramacion == 127 };
        var nombres = new[] { "L", "M", "X", "J", "V", "S", "D" };
        var seleccionados = new HashSet<int>();
        for (var i = 0; i < nombres.Length; i++)
            if ((equipo.DiasProgramacion & (1 << i)) != 0) seleccionados.Add(i);

        var colorAcento = AccentTheme.GetColor(colorEnfasis, oscuro);
        var colorDeshabilitado = Color.FromArgb(110, colorAcento.R, colorAcento.G, colorAcento.B);
        var colorTextoAcento = AccentTheme.TextoAcento(colorAcento);
        var textoAcento = new SolidColorBrush(colorTextoAcento);
        var textoAcentoDeshabilitado = new SolidColorBrush(Color.FromArgb(170, colorTextoAcento.R, colorTextoAcento.G, colorTextoAcento.B));
        var pincelHover = new SolidColorBrush(colorAcento) { Opacity = 0.9 };
        var pincelPulsado = new SolidColorBrush(colorAcento) { Opacity = 0.8 };
        var actualizando = false;

        var botones = new List<ToggleButton>();
        var filaDias = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        for (var i = 0; i < nombres.Length; i++)
        {
            var indice = i;
            var boton = new ToggleButton
            {
                Content = nombres[i],
                Width = 42,
                Height = 34,
                Padding = new Thickness(0),
                MinWidth = 0,
                CornerRadius = new CornerRadius(6),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                IsChecked = seleccionados.Contains(i)
            };
            boton.Resources["ToggleButtonBackground"] = fondoDia;
            boton.Resources["ToggleButtonBorderBrush"] = bordeDia;
            boton.Resources["ToggleButtonForeground"] = textoDia;
            boton.Resources["ToggleButtonBackgroundPointerOver"] = new SolidColorBrush(oscuro ? Color.FromArgb(255, 58, 58, 58) : Color.FromArgb(255, 219, 219, 219));
            boton.Resources["ToggleButtonBackgroundPressed"] = new SolidColorBrush(oscuro ? Color.FromArgb(255, 75, 75, 75) : Color.FromArgb(255, 195, 195, 195));
            boton.Resources["ToggleButtonBackgroundDisabled"] = fondoDiaDeshabilitado;
            boton.Resources["ToggleButtonBorderBrushDisabled"] = bordeDia;
            boton.Resources["ToggleButtonForegroundDisabled"] = textoDeshabilitado;
            boton.Resources["ToggleButtonBackgroundChecked"] = new SolidColorBrush(colorAcento);
            boton.Resources["ToggleButtonBorderBrushChecked"] = new SolidColorBrush(colorAcento);
            boton.Resources["ToggleButtonForegroundChecked"] = textoAcento;
            boton.Resources["ToggleButtonBackgroundCheckedPointerOver"] = pincelHover;
            boton.Resources["ToggleButtonBorderBrushCheckedPointerOver"] = pincelHover;
            boton.Resources["ToggleButtonForegroundCheckedPointerOver"] = textoAcento;
            boton.Resources["ToggleButtonBackgroundCheckedPressed"] = pincelPulsado;
            boton.Resources["ToggleButtonBorderBrushCheckedPressed"] = pincelPulsado;
            boton.Resources["ToggleButtonForegroundCheckedPressed"] = textoAcento;
            boton.Resources["ToggleButtonBackgroundCheckedDisabled"] = new SolidColorBrush(colorDeshabilitado);
            boton.Resources["ToggleButtonBorderBrushCheckedDisabled"] = new SolidColorBrush(colorDeshabilitado);
            boton.Resources["ToggleButtonForegroundCheckedDisabled"] = textoAcentoDeshabilitado;
            boton.Checked += (_, _) => { if (!actualizando) seleccionados.Add(indice); };
            boton.Unchecked += (_, _) => { if (!actualizando) seleccionados.Remove(indice); };
            botones.Add(boton);
            filaDias.Children.Add(boton);
        }

        var panelSemanal = new StackPanel { Spacing = 10, Children = {
            todos, new TextBlock { Text = "Días", Opacity = .75 }, filaDias,
            new TextBlock { Text = "Los días resaltados son los que se encienden.", Opacity = .6, FontSize = 12 } } };
        var panelUnica = new StackPanel { Spacing = 10, Children = { panelFecha,
            new TextBlock { Text = "Se enviará una sola vez; después la programación se desactiva sola.", Opacity = .65, FontSize = 12, TextWrapping = TextWrapping.Wrap } } };

        var error = new TextBlock { Foreground = new SolidColorBrush(Color.FromArgb(255, 200, 60, 60)), TextWrapping = TextWrapping.Wrap };

        void ActualizarDias()
        {
            var semanal = activa.IsChecked == true && modo.SelectedIndex == 0;
            actualizando = true;
            for (var i = 0; i < botones.Count; i++)
            {
                botones[i].IsChecked = todos.IsChecked == true || seleccionados.Contains(i);
                botones[i].IsEnabled = semanal && todos.IsChecked != true;
            }
            actualizando = false;
        }

        void Habilitar()
        {
            var activo = activa.IsChecked == true;
            modo.IsEnabled = activo;
            hora.IsEnabled = activo;
            todos.IsEnabled = activo && modo.SelectedIndex == 0;
            botonFecha.IsEnabled = activo && modo.SelectedIndex == 1;
            ActualizarDias();
        }
        void ActualizarModo()
        {
            panelSemanal.Visibility = modo.SelectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
            panelUnica.Visibility = modo.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
            Habilitar();
        }

        activa.Checked += (_, _) => Habilitar();
        activa.Unchecked += (_, _) => Habilitar();
        todos.Checked += (_, _) => Habilitar();
        todos.Unchecked += (_, _) => Habilitar();
        modo.SelectionChanged += (_, _) => ActualizarModo();

        var icono = new FontIcon { Glyph = "\uE787", FontSize = 24, VerticalAlignment = VerticalAlignment.Center };
        var textosEquipo = new StackPanel { Spacing = 2 };
        textosEquipo.Children.Add(new TextBlock { Text = equipo.Nombre, FontWeight = FontWeights.SemiBold, FontSize = 17 });
        textosEquipo.Children.Add(new TextBlock { Text = equipo.IP, Opacity = .7, FontSize = 12 });
        var encabezado = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        encabezado.Children.Add(icono);
        encabezado.Children.Add(textosEquipo);

        var contenido = new StackPanel { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch, Children = {
            encabezado,
            new TextBlock { Text = "Elige una programación por días de la semana o una fecha y hora concretas para enviar el paquete de encendido.", Opacity = .72, TextWrapping = TextWrapping.Wrap },
            activa, modo, hora, panelSemanal, panelUnica,
            new TextBlock { Text = "Al cerrar, la programación queda modificada. Se guarda con «Guardar cambios» en la ventana principal.", Opacity = .65, FontSize = 12, TextWrapping = TextWrapping.Wrap },
            error } };
        raiz.Children.Add(contenido);

        var cerrar = new Button { Content = "Cerrar", MinWidth = 120 };
        var pie = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        pie.Children.Add(cerrar);
        Grid.SetRow(pie, 1);
        raiz.Children.Add(pie);

        var firmaInicial = "";
        var cerrando = false;

        string Firma()
        {
            var dias = string.Join(",", seleccionados.OrderBy(x => x));
            return $"{activa.IsChecked}|{modo.SelectedIndex}|{hora.SelectedTime}|{todos.IsChecked}|{dias}|{fechaSeleccionada:yyyyMMdd}";
        }

        bool Aplicar()
        {
            error.Text = "";
            if (activa.IsChecked == true)
            {
                if (hora.SelectedTime is not TimeSpan seleccion) { error.Text = "Indica una hora."; return false; }
                equipo.HoraProgramacion = $"{seleccion.Hours:00}:{seleccion.Minutes:00}";
                if (modo.SelectedIndex == 1)
                {
                    var objetivo = fechaSeleccionada.Date + seleccion;
                    if (objetivo <= DateTime.Now) { error.Text = "La fecha y la hora deben ser futuras."; return false; }
                    equipo.ModoProgramacion = 1;
                    equipo.FechaProgramacion = objetivo.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                }
                else
                {
                    var mascara = 0;
                    if (todos.IsChecked == true) mascara = 127;
                    else foreach (var dia in seleccionados) mascara |= 1 << dia;
                    if (mascara == 0) { error.Text = "Elige al menos un día."; return false; }
                    equipo.ModoProgramacion = 0;
                    equipo.DiasProgramacion = mascara;
                }
                equipo.ProgramacionActiva = true;
            }
            else equipo.ProgramacionActiva = false;

            var firma = Firma();
            if (firma == firmaInicial) return true;
            firmaInicial = firma;
            guardado();
            return true;
        }

        cerrar.Click += (_, _) =>
        {
            if (!Aplicar()) return;
            cerrando = true;
            Close();
        };
        AppWindow.Closing += (_, args) =>
        {
            if (cerrando) return;
            if (Aplicar()) cerrando = true;
            else args.Cancel = true;
        };
        Content = raiz;
        ActualizarModo();
        firmaInicial = Firma();
        WindowIcon.Apply(this);

        WindowCentering.Over(this, owner, 560, 620);
        if (AppWindow.Presenter is OverlappedPresenter presentador)
        {
            presentador.IsResizable = false;
            presentador.IsMinimizable = false;
            presentador.IsMaximizable = false;
        }
        WindowOwnership.SetOwner(this, owner);
        TitleBarTheme.Apply(this, oscuro);
        try { SystemBackdrop = new MicaBackdrop(); } catch (Exception) { }
        raiz.Background = new SolidColorBrush(oscuro
            ? Color.FromArgb(255, 31, 31, 31)
            : Color.FromArgb(255, 239, 239, 239));
        WindowEffects.Show(this, raiz);
        Closed += (_, _) => _cierre.TrySetResult();
    }
}

