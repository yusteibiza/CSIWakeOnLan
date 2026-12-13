import 'package:flutter/material.dart';

import 'estado.dart';
import 'notificaciones.dart';
import 'pantallas/equipos.dart';
import 'pantallas/servidores.dart';
import 'vigilancia.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await Notificaciones.inicializar();
  final estado = EstadoApp();
  await estado.cargar();
  VigilanciaNotificaciones.iniciar(estado);
  runApp(AppCSI(estado: estado));
}

class AppCSI extends StatelessWidget {
  const AppCSI({super.key, required this.estado});

  final EstadoApp estado;

  @override
  Widget build(BuildContext context) {
    return ListenableBuilder(
      listenable: estado,
      builder: (context, _) {
        return MaterialApp(
          title: 'CSIWakeOnLan',
          debugShowCheckedModeBanner: false,
          theme: estado.construirTema(Brightness.light),
          darkTheme: estado.construirTema(Brightness.dark),
          themeMode: estado.modoTema,
          builder: (context, child) {
            final medios = MediaQuery.of(context);
            return MediaQuery(
              data: medios.copyWith(textScaler: TextScaler.linear(estado.escala)),
              child: child ?? const SizedBox.shrink(),
            );
          },
          home: estado.servidorActivo == null
              ? ServidoresPantalla(estado: estado, bienvenida: true)
              : EquiposPantalla(
                  key: ValueKey(estado.servidorActivo!.id),
                  estado: estado,
                ),
        );
      },
    );
  }
}
