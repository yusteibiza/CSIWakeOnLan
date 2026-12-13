import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

import 'package:csi_wake_on_lan_movil/modelos.dart';
import 'package:csi_wake_on_lan_movil/pantallas/servidores.dart';

void main() {
  testWidgets('el formulario une la dirección y el puerto', (tester) async {
    Servidor? resultado;
    await tester.pumpWidget(
      MaterialApp(
        home: Builder(
          builder: (context) => Scaffold(
            body: Center(
              child: ElevatedButton(
                onPressed: () async {
                  resultado = await Navigator.of(context).push<Servidor>(
                    MaterialPageRoute(builder: (_) => const FormularioServidor()),
                  );
                },
                child: const Text('Abrir'),
              ),
            ),
          ),
        ),
      ),
    );
    await tester.tap(find.text('Abrir'));
    await tester.pumpAndSettle();

    final campos = find.byType(TextField);
    expect(campos, findsNWidgets(4));
    await tester.enterText(campos.at(0), 'Casa');
    await tester.enterText(campos.at(1), '192.168.1.2');
    await tester.enterText(campos.at(2), '5055');
    await tester.enterText(campos.at(3), 'probando123');
    await tester.tap(find.text('Guardar'));
    await tester.pumpAndSettle();

    expect(resultado, isNotNull);
    expect(resultado!.nombre, 'Casa');
    expect(resultado!.url, 'http://192.168.1.2:5055');
  });

  testWidgets('Probar muestra el mensaje en el propio formulario', (tester) async {
    await tester.pumpWidget(
      const MaterialApp(home: FormularioServidor()),
    );
    await tester.pumpAndSettle();

    await tester.ensureVisible(find.text('Probar conexión'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Probar conexión'));
    await tester.pumpAndSettle();

    expect(find.text('Escribe un nombre para el servidor.'), findsOneWidget);
    expect(find.text('Guardar'), findsOneWidget);
  });

  testWidgets('al editar separa el puerto de la dirección', (tester) async {
    final original = Servidor(
      id: '1',
      nombre: 'Casa',
      url: 'http://192.168.1.2:5055',
      token: 'probando123',
    );
    await tester.pumpWidget(
      MaterialApp(home: FormularioServidor(servidor: original)),
    );
    await tester.pumpAndSettle();

    final campos = find.byType(TextField);
    expect(tester.widget<TextField>(campos.at(1)).controller?.text, 'http://192.168.1.2');
    expect(tester.widget<TextField>(campos.at(2)).controller?.text, '5055');
  });
}
