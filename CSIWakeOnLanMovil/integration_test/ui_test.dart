import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'package:csi_wake_on_lan_movil/estado.dart';
import 'package:csi_wake_on_lan_movil/main.dart';

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  testWidgets('la lista carga y responde a favoritos y detalles', (tester) async {
    SharedPreferences.setMockInitialValues({
      'servidores': jsonEncode([
        {
          'id': 'prueba',
          'nombre': 'PC de casa',
          'url': 'http://192.168.1.2:5055',
          'token': 'probando123',
        }
      ]),
      'activoId': 'prueba',
    });

    final estado = EstadoApp();
    await estado.cargar();
    await tester.pumpWidget(AppCSI(estado: estado));
    await tester.pump(const Duration(seconds: 3));
    await tester.pumpAndSettle(const Duration(milliseconds: 200));

    expect(find.text('PC de casa'), findsWidgets);
    expect(find.text('PUESTO1'), findsOneWidget);
    expect(find.text('Servidor'), findsOneWidget);

    await tester.tap(find.byTooltip('Marcar como favorito').first);
    await tester.pumpAndSettle();
    expect(find.byTooltip('Quitar de favoritos'), findsWidgets);

    await tester.tap(find.text('Favoritos'));
    await tester.pumpAndSettle();
    expect(find.text('PUESTO1'), findsNothing);
    await tester.tap(find.text('Encendidos'));
    await tester.pumpAndSettle();
    expect(find.text('PUESTO1'), findsOneWidget);
    await tester.tap(find.text('Apagados'));
    await tester.pumpAndSettle();
    expect(find.text('PUESTO1'), findsNothing);
    await tester.tap(find.text('Todos'));
    await tester.pumpAndSettle();
    expect(find.text('PUESTO1'), findsOneWidget);

    await tester.tap(find.text('PUESTO1'));
    await tester.pumpAndSettle();
    expect(find.text('Dirección MAC'), findsOneWidget);
    expect(find.text('Apagar'), findsWidgets);

    // La imagen se amplía con dos dedos.
    final imagen = find.byType(InteractiveViewer);
    expect(imagen, findsOneWidget);
    final centro = tester.getCenter(imagen);
    final dedo1 = await tester.startGesture(centro - const Offset(30, 0));
    final dedo2 = await tester.startGesture(centro + const Offset(30, 0));
    await dedo1.moveTo(centro - const Offset(110, 0));
    await dedo2.moveTo(centro + const Offset(110, 0));
    await tester.pump();
    await dedo1.up();
    await dedo2.up();
    await tester.pumpAndSettle();
    expect(find.text('Pellizca para reducir; arrastra para mover la imagen'), findsOneWidget);

    // El detalle se desplaza sin errores de diseño.
    await tester.drag(find.byType(ListView).last, const Offset(0, -80));
    await tester.pumpAndSettle();
  });
}
