import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';

import 'package:csi_wake_on_lan_movil/api.dart';
import 'package:csi_wake_on_lan_movil/modelos.dart';

/// Prueba manual contra un CSIWakeOnLan real en la red local.
/// Ajusta la dirección y el token a los de Opciones > API antes de ejecutarla:
///   flutter test integration_test/api_test.dart -d `dispositivo`
void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  final servidor = Servidor(
    id: 'prueba',
    nombre: 'PC de prueba',
    url: const String.fromEnvironment('API_URL', defaultValue: 'http://192.168.1.2:5055'),
    token: const String.fromEnvironment('API_TOKEN', defaultValue: 'probando123'),
  );

  testWidgets('la API responde desde el móvil', (tester) async {
    final api = ApiCliente(servidor: servidor);

    final estado = await api.estado();
    expect(estado['estado'], 'ok');
    expect(estado['aplicacion'], 'CSIWakeOnLan');

    final lista = await api.equipos();
    expect(lista.equipos, isNotEmpty);
    expect(lista.version, isNotEmpty);

    final primero = lista.equipos.first;
    final comprobado = await api.comprobar(primero.id);
    expect(comprobado, isA<bool>());
  });
}

