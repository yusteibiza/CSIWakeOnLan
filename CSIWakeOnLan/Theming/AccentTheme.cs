using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System.Collections.Generic;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace CSIWakeOnLan;

internal static class AccentTheme
{
    private static readonly UISettings Sistema = new();
    private static readonly Dictionary<string, SolidColorBrush> PincelesGlobales = [];

    public static Color GetColor(int valor, bool oscuro) => valor switch
    {
        1 => Color.FromArgb(255, 35, 91, 157),
        2 => Color.FromArgb(255, 30, 112, 82),
        3 => Color.FromArgb(255, 107, 70, 165),
        4 => Color.FromArgb(255, 152, 88, 30),
        5 => Color.FromArgb(255, 24, 111, 121),
        6 => Color.FromArgb(255, 157, 41, 41),
        7 => Color.FromArgb(255, 145, 49, 96),
        8 => Color.FromArgb(255, 76, 65, 151),
        9 => Color.FromArgb(255, 139, 98, 16),
        10 => oscuro ? Sistema.GetColorValue(UIColorType.AccentLight2) : Sistema.GetColorValue(UIColorType.AccentDark1),
        11 => Color.FromArgb(255, 178, 82, 17),
        _ => Color.FromArgb(255, 95, 95, 95)
    };

    public static void Apply(Button button, int valor, bool oscuro)
    {
        var color = GetColor(valor, oscuro);
        button.Background = new SolidColorBrush(color);
        button.BorderBrush = button.Background;

        // WinUI usa texto negro sobre acentos claros (modo oscuro) y blanco
        // sobre acentos oscuros (modo claro).
        var texto = new SolidColorBrush(TextoAcento(color));
        button.Foreground = texto;

        // WinUI usa el mismo acento con opacidad para hover (0,9) y pulsado (0,8).
        var hover = new SolidColorBrush(color) { Opacity = 0.9 };
        var pulsado = new SolidColorBrush(color) { Opacity = 0.8 };
        button.Resources["ButtonBackgroundPointerOver"] = hover;
        button.Resources["ButtonBackgroundPressed"] = pulsado;
        button.Resources["ButtonBorderBrushPointerOver"] = hover;
        button.Resources["ButtonBorderBrushPressed"] = pulsado;
        button.Resources["ButtonForegroundPointerOver"] = texto;
        button.Resources["ButtonForegroundPressed"] = texto;
        var fondoDeshabilitado = oscuro ? Color.FromArgb(255, 58, 58, 58) : Color.FromArgb(255, 225, 225, 225);
        var textoDeshabilitado = oscuro ? Color.FromArgb(255, 150, 150, 150) : Color.FromArgb(255, 120, 120, 120);
        button.Resources["ButtonBackgroundDisabled"] = new SolidColorBrush(fondoDeshabilitado);
        button.Resources["ButtonBorderBrushDisabled"] = new SolidColorBrush(fondoDeshabilitado);
        button.Resources["ButtonForegroundDisabled"] = new SolidColorBrush(textoDeshabilitado);
    }

    /// <summary>Color de texto que WinUI usa sobre un relleno de acento.</summary>
    public static Color TextoAcento(Color color)
    {
        static double Lineal(byte valor)
        {
            var canal = valor / 255.0;
            return canal <= 0.03928 ? canal / 12.92 : Math.Pow((canal + 0.055) / 1.055, 2.4);
        }
        var luminancia = 0.2126 * Lineal(color.R) + 0.7152 * Lineal(color.G) + 0.0722 * Lineal(color.B);
        return luminancia > 0.45
            ? Color.FromArgb(255, 0, 0, 0)
            : Color.FromArgb(255, 255, 255, 255);
    }

    /// <summary>Aplica el color de énfasis a las casillas y botones de opción de toda la aplicación.</summary>
    public static void AplicarGlobal(int valor, bool oscuro)
    {
        var color = GetColor(valor, oscuro);
        var deshabilitado = Color.FromArgb(90, color.R, color.G, color.B);
        var texto = TextoAcento(color);
        var textoDeshabilitado = Color.FromArgb(170, texto.R, texto.G, texto.B);
        var recursos = Application.Current.Resources;

        void Poner(string clave, Color tono, double opacidad = 1.0)
        {
            // Se reutiliza el mismo pincel para que los controles ya creados
            // (por ejemplo, los checks de la tabla) cambien de color al momento.
            if (PincelesGlobales.TryGetValue(clave, out var pincel))
            {
                pincel.Color = tono;
                pincel.Opacity = opacidad;
                return;
            }
            pincel = new SolidColorBrush(tono) { Opacity = opacidad };
            PincelesGlobales[clave] = pincel;
            recursos[clave] = pincel;
        }

        Poner("AccentFillColorDefaultBrush", color);
        Poner("AccentFillColorSecondaryBrush", color, 0.9);
        Poner("AccentFillColorTertiaryBrush", color, 0.8);
        Poner("AccentFillColorDisabledBrush", deshabilitado);

        Poner("CheckBoxCheckBackgroundFillChecked", color);
        Poner("CheckBoxCheckBackgroundFillCheckedPointerOver", color, 0.9);
        Poner("CheckBoxCheckBackgroundFillCheckedPressed", color, 0.8);
        Poner("CheckBoxCheckBackgroundFillCheckedDisabled", deshabilitado);
        Poner("CheckBoxCheckBackgroundStrokeChecked", color);
        Poner("CheckBoxCheckBackgroundStrokeCheckedPointerOver", color, 0.9);
        Poner("CheckBoxCheckBackgroundStrokeCheckedPressed", color, 0.8);
        Poner("CheckBoxCheckBackgroundStrokeCheckedDisabled", deshabilitado);
        Poner("CheckBoxCheckGlyphForegroundChecked", texto);
        Poner("CheckBoxCheckGlyphForegroundCheckedPointerOver", texto);
        Poner("CheckBoxCheckGlyphForegroundCheckedPressed", texto);
        Poner("CheckBoxCheckGlyphForegroundCheckedDisabled", textoDeshabilitado);
        Poner("CheckBoxCheckBackgroundFillIndeterminate", color);
        Poner("CheckBoxCheckBackgroundFillIndeterminatePointerOver", color, 0.9);
        Poner("CheckBoxCheckBackgroundFillIndeterminatePressed", color, 0.8);
        Poner("CheckBoxCheckBackgroundFillIndeterminateDisabled", deshabilitado);
        Poner("CheckBoxCheckBackgroundStrokeIndeterminate", color);
        Poner("CheckBoxCheckBackgroundStrokeIndeterminatePointerOver", color, 0.9);
        Poner("CheckBoxCheckBackgroundStrokeIndeterminatePressed", color, 0.8);
        Poner("CheckBoxCheckBackgroundStrokeIndeterminateDisabled", deshabilitado);
        Poner("CheckBoxCheckGlyphForegroundIndeterminate", texto);
        Poner("CheckBoxCheckGlyphForegroundIndeterminatePointerOver", texto);
        Poner("CheckBoxCheckGlyphForegroundIndeterminatePressed", texto);
        Poner("CheckBoxCheckGlyphForegroundIndeterminateDisabled", textoDeshabilitado);

        Poner("RadioButtonOuterEllipseCheckedFill", color);
        Poner("RadioButtonOuterEllipseCheckedFillPointerOver", color, 0.9);
        Poner("RadioButtonOuterEllipseCheckedFillPressed", color, 0.8);
        Poner("RadioButtonOuterEllipseCheckedFillDisabled", deshabilitado);
        Poner("RadioButtonOuterEllipseCheckedStroke", color);
        Poner("RadioButtonOuterEllipseCheckedStrokePointerOver", color, 0.9);
        Poner("RadioButtonOuterEllipseCheckedStrokePressed", color, 0.8);
        Poner("RadioButtonOuterEllipseCheckedStrokeDisabled", deshabilitado);
        Poner("RadioButtonCheckGlyphFill", texto);
        Poner("RadioButtonCheckGlyphFillPointerOver", texto);
        Poner("RadioButtonCheckGlyphFillPressed", texto);
        Poner("RadioButtonCheckGlyphFillDisabled", textoDeshabilitado);
    }
}

