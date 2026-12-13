import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'package:csi_wake_on_lan_movil/estado.dart';
import 'package:csi_wake_on_lan_movil/pantallas/ajustes.dart';

void main() {
  test('el color de énfasis se aplica tal cual', () async {
    SharedPreferences.setMockInitialValues({});
    final estado = EstadoApp();
    await estado.cargar();

    for (var indice = 0; indice < acentos.length; indice++) {
      await estado.cambiarAcento(indice);
      expect(estado.construirTema(Brightness.light).colorScheme.primary, acentos[indice].color);
      expect(estado.construirTema(Brightness.dark).colorScheme.primary, acentos[indice].color);
    }
  });

  for (final ancho in [360.0, 320.0]) {
    testWidgets('Ajustes no desborda a ${ancho.toInt()} px con letra grande', (tester) async {
      SharedPreferences.setMockInitialValues({'escala': 1.3});
      final estado = EstadoApp();
      await estado.cargar();
      await tester.binding.setSurfaceSize(Size(ancho, 2400));
      addTearDown(() => tester.binding.setSurfaceSize(null));

      await tester.pumpWidget(
        MaterialApp(
          theme: estado.construirTema(Brightness.light),
          builder: (context, child) => MediaQuery(
            data: MediaQuery.of(context).copyWith(textScaler: const TextScaler.linear(1.3)),
            child: child ?? const SizedBox.shrink(),
          ),
          home: AjustesPantalla(estado: estado),
        ),
      );
      await tester.pumpAndSettle();

      expect(tester.takeException(), isNull);
      expect(find.text('Color de énfasis'), findsOneWidget);
      expect(find.text('Tamaño de letra'), findsOneWidget);
    });
  }

  testWidgets('la paleta se muestra en cuatro columnas de cuatro filas', (tester) async {
    SharedPreferences.setMockInitialValues({});
    final estado = EstadoApp();
    await estado.cargar();
    await tester.binding.setSurfaceSize(const Size(400, 2400));
    addTearDown(() => tester.binding.setSurfaceSize(null));

    await tester.pumpWidget(
      MaterialApp(
        theme: estado.construirTema(Brightness.light),
        home: AjustesPantalla(estado: estado),
      ),
    );
    await tester.pumpAndSettle();

    final gris = tester.getCenter(find.text('Gris'));
    final violeta = tester.getCenter(find.text('Violeta'));
    final naranja = tester.getCenter(find.text('Naranja'));
    final cian = tester.getCenter(find.text('Cian'));

    // La primera columna tiene Gris, Azul, Verde y Violeta.
    expect((gris.dx - violeta.dx).abs(), lessThan(1));
    expect(violeta.dy, greaterThan(gris.dy));
    // Cian abre la cuarta columna, a la derecha de la tercera.
    expect(cian.dx, greaterThan(naranja.dx));
  });

  testWidgets('la ayuda de Ajustes se abre', (tester) async {
    SharedPreferences.setMockInitialValues({});
    final estado = EstadoApp();
    await estado.cargar();

    await tester.pumpWidget(
      MaterialApp(
        theme: estado.construirTema(Brightness.light),
        home: AjustesPantalla(estado: estado),
      ),
    );
    await tester.pumpAndSettle();
    await tester.tap(find.byTooltip('Ayuda'));
    await tester.pumpAndSettle();

    expect(find.text('Qué es esta app'), findsOneWidget);
    expect(find.text('Entendido'), findsOneWidget);
  });
}
