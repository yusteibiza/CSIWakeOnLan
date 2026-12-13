import 'package:flutter_test/flutter_test.dart';

import 'package:csi_wake_on_lan_movil/estado.dart';
import 'package:csi_wake_on_lan_movil/main.dart';

void main() {
  testWidgets('Sin servidores se muestra la pantalla de bienvenida', (tester) async {
    final estado = EstadoApp();
    await tester.pumpWidget(AppCSI(estado: estado));
    await tester.pumpAndSettle();

    expect(find.text('Conecta con tu PC'), findsOneWidget);
    expect(find.text('Añadir servidor'), findsWidgets);
  });
}
