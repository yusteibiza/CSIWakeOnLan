import 'package:flutter/material.dart';

import '../estado.dart';
import '../notificaciones.dart';
import '../servicio_segundo_plano.dart';

class AjustesPantalla extends StatelessWidget {
  const AjustesPantalla({super.key, required this.estado});

  final EstadoApp estado;

  @override
  Widget build(BuildContext context) {
    return AnimatedBuilder(
      animation: estado,
      builder: (context, _) {
        final tema = Theme.of(context);
        return Scaffold(
          appBar: AppBar(
            title: const Text('Ajustes'),
            actions: [
              IconButton(
                tooltip: 'Ayuda',
                icon: const Icon(Icons.help_outline),
                onPressed: () => mostrarAyuda(context, estado),
              ),
              const SizedBox(width: 4),
            ],
          ),
          body: ListView(
            padding: const EdgeInsets.fromLTRB(16, 12, 16, 32),
            children: [
              _Seccion(
                titulo: 'Tema',
                descripcion: 'Elige cómo se ven las pantallas de la aplicación.',
                hijo: _SelectorTema(estado: estado),
              ),
              const SizedBox(height: 14),
              _Seccion(
                titulo: 'Color de énfasis',
                descripcion: 'Se aplica a botones, avisos y detalles destacados.',
                hijo: _SelectorAcento(estado: estado),
              ),
              const SizedBox(height: 14),
              _Seccion(
                titulo: 'Tamaño de letra',
                descripcion: 'Aumenta el texto de la lista y de los detalles.',
                hijo: _SelectorTamano(estado: estado),
              ),
              const SizedBox(height: 14),
              _Seccion(
                titulo: 'Orden por defecto',
                descripcion: 'Cómo se ordena la lista de equipos al abrirla.',
                hijo: _SelectorOrden(estado: estado),
              ),
              const SizedBox(height: 14),
              _Seccion(
                titulo: 'Actualización de la lista',
                descripcion: 'Cada cuánto se consulta el servidor para actualizar los equipos.',
                hijo: _SelectorIntervaloLista(estado: estado),
              ),
              const SizedBox(height: 14),
              _Seccion(
                titulo: 'Notificaciones',
                descripcion: 'Avisa cuando un equipo se enciende o se apaga.',
                hijo: _SelectorNotificaciones(estado: estado),
              ),
              const SizedBox(height: 14),
              _AyudaCard(estado: estado),
              const SizedBox(height: 14),
              _AcercaDe(estado: estado),
              const SizedBox(height: 14),
              Text(
                'La API se activa y se configura desde la aplicación de Windows, en Opciones > API. '
                'Solo funciona mientras CSIWakeOnLan esté abierto o en la bandeja del sistema.',
                textAlign: TextAlign.center,
                style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
              ),
            ],
          ),
        );
      },
    );
  }
}

class _SelectorTema extends StatelessWidget {
  const _SelectorTema({required this.estado});
  final EstadoApp estado;

  @override
  Widget build(BuildContext context) {
    final opciones = [
      (0, 'Sistema', Icons.brightness_auto_outlined),
      (1, 'Claro', Icons.light_mode_outlined),
      (2, 'Oscuro', Icons.dark_mode_outlined),
    ];
    return SizedBox(
      width: double.infinity,
      child: Wrap(
        alignment: WrapAlignment.center,
        spacing: 8,
        runSpacing: 8,
        children: [
          for (final (valor, texto, icono) in opciones)
            ChoiceChip(
              avatar: Icon(icono, size: 18),
              label: Text(texto),
              selected: estado.tema == valor,
              onSelected: (_) => estado.cambiarTema(valor),
            ),
        ],
      ),
    );
  }
}

class _SelectorAcento extends StatelessWidget {
  const _SelectorAcento({required this.estado});
  final EstadoApp estado;

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    const columnas = 4;
    final filas = (acentos.length / columnas).ceil();
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            for (var columna = 0; columna < columnas; columna++)
              Expanded(
                child: Column(
                  children: [
                    for (var fila = 0; fila < filas; fila++)
                      if (columna * filas + fila < acentos.length)
                        _CeldaAcento(
                          acento: acentos[columna * filas + fila],
                          elegido: estado.acento == columna * filas + fila,
                          alPulsar: () => estado.cambiarAcento(columna * filas + fila),
                        ),
                  ],
                ),
              ),
          ],
        ),
        const SizedBox(height: 10),
        SizedBox(
          width: double.infinity,
          child: Text(
            'Color seleccionado: ${estado.acentoNombre}',
            textAlign: TextAlign.center,
            style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
          ),
        ),
      ],
    );
  }
}

class _CeldaAcento extends StatelessWidget {
  const _CeldaAcento({required this.acento, required this.elegido, required this.alPulsar});

  final Acento acento;
  final bool elegido;
  final VoidCallback alPulsar;

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    final colorTexto = acento.color.computeLuminance() > 0.55 ? Colors.black : Colors.white;
    return InkWell(
      borderRadius: BorderRadius.circular(12),
      onTap: alPulsar,
      child: AnimatedContainer(
        duration: const Duration(milliseconds: 150),
        padding: const EdgeInsets.symmetric(vertical: 8, horizontal: 2),
        decoration: BoxDecoration(
          borderRadius: BorderRadius.circular(12),
          color: elegido ? tema.colorScheme.primaryContainer.withValues(alpha: 0.55) : Colors.transparent,
          border: Border.all(
            color: elegido ? tema.colorScheme.primary : Colors.transparent,
            width: 2,
          ),
        ),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Container(
              width: 36,
              height: 36,
              decoration: BoxDecoration(
                color: acento.color,
                shape: BoxShape.circle,
                border: Border.all(color: tema.colorScheme.outlineVariant),
              ),
              child: elegido ? Icon(Icons.check, size: 20, color: colorTexto) : null,
            ),
            const SizedBox(height: 6),
            Text(
              acento.nombre,
              textAlign: TextAlign.center,
              softWrap: true,
              style: tema.textTheme.bodySmall,
            ),
          ],
        ),
      ),
    );
  }
}

class _SelectorTamano extends StatelessWidget {
  const _SelectorTamano({required this.estado});
  final EstadoApp estado;

  @override
  Widget build(BuildContext context) {
    const nombres = ['Pequeña', 'Normal', 'Grande', 'Máxima'];
    final actual = escalasTexto.indexOf(estado.escala);
    return SizedBox(
      width: double.infinity,
      child: Wrap(
        alignment: WrapAlignment.center,
        spacing: 8,
        runSpacing: 8,
        children: [
          for (var indice = 0; indice < nombres.length; indice++)
            ChoiceChip(
              label: Text(nombres[indice]),
              selected: actual == indice,
              onSelected: (_) => estado.cambiarEscala(escalasTexto[indice]),
            ),
        ],
      ),
    );
  }
}

class _SelectorOrden extends StatelessWidget {
  const _SelectorOrden({required this.estado});
  final EstadoApp estado;

  @override
  Widget build(BuildContext context) {
    return SizedBox(
      width: double.infinity,
      child: Wrap(
        alignment: WrapAlignment.center,
        spacing: 8,
        runSpacing: 8,
        children: [
          for (var indice = 0; indice < nombresOrden.length; indice++)
            ChoiceChip(
              label: Text(nombresOrden[indice]),
              selected: estado.orden == indice,
              onSelected: (_) => estado.cambiarOrden(indice),
            ),
        ],
      ),
    );
  }
}

class _SelectorIntervaloLista extends StatelessWidget {
  const _SelectorIntervaloLista({required this.estado});
  final EstadoApp estado;

  @override
  Widget build(BuildContext context) {
    return SizedBox(
      width: double.infinity,
      child: Wrap(
        alignment: WrapAlignment.center,
        spacing: 8,
        runSpacing: 8,
        children: [
          for (final segundos in intervalosLista)
            ChoiceChip(
              label: Text('$segundos s'),
              selected: estado.intervaloLista == segundos,
              onSelected: (_) => estado.cambiarIntervaloLista(segundos),
            ),
        ],
      ),
    );
  }
}

class _SelectorNotificaciones extends StatelessWidget {
  const _SelectorNotificaciones({required this.estado});
  final EstadoApp estado;

  Future<void> _cambiar(BuildContext context, bool encendidos, bool valor) async {
    if (valor) {
      final permiso = await Notificaciones.pedirPermiso();
      if (!permiso) {
        if (context.mounted) {
          ScaffoldMessenger.of(context).showSnackBar(
            const SnackBar(content: Text('Activa el permiso de notificaciones en los ajustes de Android.')),
          );
        }
        return;
      }
    }
    if (encendidos) {
      await estado.cambiarNotificarEncendidos(valor);
    } else {
      await estado.cambiarNotificarApagados(valor);
    }
    if (valor && context.mounted) {
      final exenta = await ServicioSegundoPlano.sinRestriccionesDeBateria();
      if (!exenta && context.mounted) {
        await ServicioSegundoPlano.solicitarExencionDeBateria();
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    return Column(
      children: [
        SwitchListTile(
          contentPadding: EdgeInsets.zero,
          secondary: const Icon(Icons.power_outlined),
          title: const Text('Cuando un equipo se encienda'),
          subtitle: const Text('Avisa al pasar de apagado a encendido.'),
          value: estado.notificarEncendidos,
          onChanged: (valor) => _cambiar(context, true, valor),
        ),
        SwitchListTile(
          contentPadding: EdgeInsets.zero,
          secondary: const Icon(Icons.power_off_outlined),
          title: const Text('Cuando un equipo se apague'),
          subtitle: const Text('Avisa al pasar de encendido a apagado.'),
          value: estado.notificarApagados,
          onChanged: (valor) => _cambiar(context, false, valor),
        ),
        const SizedBox(height: 8),
        Align(
          alignment: Alignment.centerLeft,
          child: Text('Revisar todos los servidores cada:', style: tema.textTheme.labelLarge),
        ),
        const SizedBox(height: 6),
        Wrap(
          alignment: WrapAlignment.center,
          spacing: 8,
          runSpacing: 6,
          children: [
            for (final segundos in intervalosAvisos)
              ChoiceChip(
                label: Text('$segundos s'),
                selected: estado.intervaloAvisos == segundos,
                onSelected: (_) => estado.cambiarIntervaloAvisos(segundos),
              ),
          ],
        ),
        const SizedBox(height: 8),
        Text(
          'Se vigilan todos los servidores configurados cada ${estado.intervaloAvisos} segundos, también con la aplicación cerrada. Android mantiene una notificación fija mientras la vigilancia está activa. Con la pantalla apagada, permite la exención de batería para que no se detenga.',
          style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
        ),
        if (estado.notificarEncendidos || estado.notificarApagados) const _AvisoBateria(),
        if (!estado.notificarEncendidos && !estado.notificarApagados)
          Padding(
            padding: const EdgeInsets.only(top: 6),
            child: Row(
              children: [
                Icon(Icons.notifications_off_outlined, size: 18, color: tema.colorScheme.onSurfaceVariant),
                const SizedBox(width: 8),
                Expanded(
                  child: Text(
                    'Vigilancia desactivada: el servicio se cierra y no se envían avisos.',
                    style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
                  ),
                ),
              ],
            ),
          ),
      ],
    );
  }
}

class _AvisoBateria extends StatefulWidget {
  const _AvisoBateria();

  @override
  State<_AvisoBateria> createState() => _AvisoBateriaState();
}

class _AvisoBateriaState extends State<_AvisoBateria> with WidgetsBindingObserver {
  bool? _exenta;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    _consultar();
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    super.dispose();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) _consultar();
  }

  Future<void> _consultar() async {
    final exenta = await ServicioSegundoPlano.sinRestriccionesDeBateria();
    if (mounted) setState(() => _exenta = exenta);
  }

  Future<void> _solicitar() async {
    await ServicioSegundoPlano.solicitarExencionDeBateria();
    await Future<void>.delayed(const Duration(seconds: 1));
    await _consultar();
  }

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    if (_exenta == null) return const SizedBox.shrink();
    if (_exenta == true) {
      return Padding(
        padding: const EdgeInsets.only(top: 6),
        child: Row(
          children: [
            Icon(Icons.check_circle_outline, size: 18, color: tema.colorScheme.primary),
            const SizedBox(width: 8),
            Expanded(
              child: Text(
                'Avisos permitidos con la pantalla apagada.',
                style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
              ),
            ),
          ],
        ),
      );
    }
    return Container(
      margin: const EdgeInsets.only(top: 8),
      padding: const EdgeInsets.fromLTRB(12, 10, 12, 8),
      decoration: BoxDecoration(
        color: tema.colorScheme.secondaryContainer,
        borderRadius: BorderRadius.circular(12),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Icon(Icons.battery_alert_outlined, size: 18, color: tema.colorScheme.onSecondaryContainer),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  'Con la pantalla apagada, Android puede cortar la vigilancia.',
                  style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSecondaryContainer),
                ),
              ),
            ],
          ),
          Align(
            alignment: Alignment.centerRight,
            child: TextButton(
              onPressed: _solicitar,
              child: const Text('Permitir avisos con la pantalla apagada'),
            ),
          ),
        ],
      ),
    );
  }
}

class _AyudaCard extends StatelessWidget {
  const _AyudaCard({required this.estado});
  final EstadoApp estado;

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    return Card(
      child: Padding(
        padding: const EdgeInsets.fromLTRB(16, 14, 16, 16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Icon(Icons.help_outline, color: tema.colorScheme.primary),
                const SizedBox(width: 8),
                Text('Ayuda', style: tema.textTheme.titleMedium),
              ],
            ),
            const SizedBox(height: 4),
            Text(
              'Qué es esta app, servidores, token, tema y acciones.',
              style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
            ),
            const SizedBox(height: 12),
            SizedBox(
              width: double.infinity,
              child: FilledButton.tonalIcon(
                onPressed: () => mostrarAyuda(context, estado),
                icon: const Icon(Icons.help_outline),
                label: const Text('Ver ayuda'),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

void mostrarAyuda(BuildContext context, EstadoApp estado) {
  final servidor = estado.servidorActivo;
  showModalBottomSheet<void>(
    context: context,
    isScrollControlled: true,
    showDragHandle: true,
    builder: (contexto) {
      final tema = Theme.of(contexto);
      return SafeArea(
        child: ConstrainedBox(
          constraints: BoxConstraints(maxHeight: MediaQuery.sizeOf(contexto).height * 0.85),
          child: SingleChildScrollView(
            padding: const EdgeInsets.fromLTRB(20, 0, 20, 20),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text('Ayuda', style: tema.textTheme.headlineSmall),
                const SizedBox(height: 4),
                Text(
                  'Cómo funciona y para qué sirve cada ajuste.',
                  style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
                ),
                if (servidor != null) ...[
                  const SizedBox(height: 6),
                  Text(
                    'Servidor actual: ${servidor.nombre} · ${servidor.urlBase}',
                    style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
                  ),
                ],
                const SizedBox(height: 18),
                const _AyudaSeccion(
                  titulo: 'Qué es esta app',
                  texto: 'Es un mando para CSIWakeOnLan, el programa de Windows. No guarda equipos ni contraseñas de Windows: solo la dirección y el token del PC al que se conecta.',
                ),
                const _AyudaSeccion(
                  titulo: 'Servidores',
                  texto: 'Añade uno o varios PCs. En cada uno: la dirección (http://192.168.1.2 o tu dominio, con http:// o https://), el puerto en su campo (5055 por defecto) y el token de Opciones > API. El puerto se añade solo a la dirección: se guarda como http://192.168.1.2:5055. El formulario es una pantalla completa; Guardar está en la barra superior. Cambia de servidor pulsando el nombre en la parte superior de la lista. En el menú de cada servidor puedes editarlo, duplicarlo, probar la conexión, ver su geolocalización o eliminarlo. La geolocalización es la ubicación aproximada de la conexión a Internet del servidor. En el formulario, Probar muestra el resultado (correcto o error) en la propia pantalla.',
                ),
                const _AyudaSeccion(
                  titulo: 'Token',
                  texto: 'Es la llave del PC de Windows. Sin el token correcto no se puede leer la lista ni mandar órdenes. Se copia de CSIWakeOnLan > Opciones > API.',
                ),
                const _AyudaSeccion(
                  titulo: 'Tema',
                  texto: 'Sistema usa el modo del móvil. Claro u Oscuro lo fuerzan.',
                ),
                const _AyudaSeccion(
                  titulo: 'Color de énfasis',
                  texto: 'Pinta botones, bordes, el botón flotante y los elementos seleccionados. La cuadrícula tiene cuatro columnas de cuatro filas; la última columna son cuatro colores más.',
                ),
                const _AyudaSeccion(
                  titulo: 'Tamaño de letra',
                  texto: 'Pequeña, Normal, Grande o Máxima. Se aplica a toda la aplicación.',
                ),
                const _AyudaSeccion(
                  titulo: 'Orden por defecto',
                  texto: 'En Ajustes eliges cómo se ordena la lista al abrirla: nombre, dirección IP o encendidos primero. El botón de ordenar de la lista lo cambia al momento y se recuerda.',
                ),
                const _AyudaSeccion(
                  titulo: 'Actualización de la lista',
                  texto: 'Elige cada cuánto se consulta el servidor para actualizar la lista mientras la aplicación está abierta: 5, 10, 15, 30 o 60 segundos. Consultar cada 5 segundos gasta algo más de batería; 30 o 60 segundos es más suave. La consulta solo lee la lista del servidor, no hace ping a cada equipo.',
                ),
                const _AyudaSeccion(
                  titulo: 'Notificaciones',
                  texto: 'Avisa cuando un equipo pasa de apagado a encendido o al contrario. Puedes activar solo los encendidos, solo los apagados o ambos. Elige también cada cuánto se revisan todos los servidores: 15, 30 o 60 segundos. Los avisos funcionan también con la aplicación cerrada: Android mantiene un servicio en primer plano con una notificación fija mientras la vigilancia está activa. Mientras la app está abierta no se muestra esa notificación: el servicio se inicia al salir y se cierra al volver. Si desactivas los dos avisos, el servicio se detiene. Cada aviso indica el equipo y el servidor y suena con el tono de notificaciones de Android, salvo que el móvil esté en silencio o en No molestar. Para evitar ráfagas, no se repite el aviso del mismo equipo en 90 segundos, aunque aparezca en varios servidores. Con la pantalla apagada hay que permitir la exención de batería con el botón de esta pantalla; en Xiaomi/HyperOS permite también el inicio automático.',
                ),
                const _AyudaSeccion(
                  titulo: 'Lista de equipos',
                  texto: 'Busca por nombre, IP o MAC en el cuadro redondeado. La estrella de cada equipo marca favoritos. Los botones Todos, Favoritos, Encendidos y Apagados filtran la lista. La lista se actualiza cada 5 segundos. Pulsa un equipo para ver su imagen y sus notas. En el detalle, pellizca la imagen para ampliarla y arrástrala cuando esté ampliada. El equipo donde se ejecuta CSIWakeOnLan se marca con la etiqueta Servidor y muestra Encender, Apagar y Comprobar en gris. Si se pierde la conexión, los equipos muestran Estado desconocido y los botones se deshabilitan hasta que vuelva.',
                ),
                const _AyudaSeccion(
                  titulo: 'Encender, apagar y comprobar',
                  texto: 'Encender envía Wake-on-LAN: la MAC debe ser real y el equipo debe tenerlo activado en la BIOS. Apagar pide al PC de Windows que apague el equipo (usa el agente o WMI); el móvil no necesita la contraseña de Windows. Comprobar hace ping. Los botones se muestran en gris cuando no aplican: Encender con el equipo ya encendido y Apagar con el equipo ya apagado. El equipo donde se ejecuta CSIWakeOnLan se marca con la etiqueta Servidor y está protegido: no se puede encender, apagar ni comprobar desde el móvil.',
                ),
                const _AyudaSeccion(
                  titulo: 'Si no conecta',
                  texto: 'Comprueba que CSIWakeOnLan esté abierto o en la bandeja, que el móvil esté en la misma red o VPN y que el puerto 5055 esté permitido en el Firewall. Si usas un dominio externo, comprueba que apunta a tu router y que el puerto está abierto o que estás conectado a la VPN. Si estás dentro de casa y el dominio no responde, prueba la dirección local: algunos routers no permiten volver a entrar por el dominio desde dentro. Mientras no haya conexión, los equipos muestran Estado desconocido y los botones aparecen en gris.',
                ),
                const _AyudaSeccion(
                  titulo: 'Seguridad',
                  texto: 'Usa un token largo. No expongas la API a Internet sin VPN.',
                ),
                const SizedBox(height: 8),
                SizedBox(
                  width: double.infinity,
                  child: FilledButton(
                    onPressed: () => Navigator.of(contexto).pop(),
                    child: const Text('Entendido'),
                  ),
                ),
              ],
            ),
          ),
        ),
      );
    },
  );
}

class _AyudaSeccion extends StatelessWidget {
  const _AyudaSeccion({required this.titulo, required this.texto});
  final String titulo;
  final String texto;

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    return Padding(
      padding: const EdgeInsets.only(bottom: 14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(titulo, style: tema.textTheme.titleSmall),
          const SizedBox(height: 2),
          Text(
            texto,
            style: tema.textTheme.bodyMedium?.copyWith(color: tema.colorScheme.onSurfaceVariant),
          ),
        ],
      ),
    );
  }
}

class _AcercaDe extends StatelessWidget {
  const _AcercaDe({required this.estado});
  final EstadoApp estado;

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    final servidor = estado.servidorActivo;
    return Card(
      child: Padding(
        padding: const EdgeInsets.fromLTRB(16, 14, 16, 16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                CircleAvatar(
                  backgroundColor: tema.colorScheme.primaryContainer,
                  child: Icon(Icons.desktop_windows_outlined, color: tema.colorScheme.onPrimaryContainer),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text('CSIWakeOnLan', style: tema.textTheme.titleMedium),
                      Text(
                        'Gestión de equipos y Wake-on-LAN',
                        style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
                      ),
                    ],
                  ),
                ),
              ],
            ),
            const Divider(height: 24),
            _Dato(etiqueta: 'Aplicación', valor: 'CSIWakeOnLan · Android'),
            _Dato(etiqueta: 'Versión', valor: '1.0.0'),
            _Dato(
              etiqueta: 'Servidor',
              valor: servidor == null
                  ? 'Sin servidor configurado'
                  : '${servidor.nombre}\n${servidor.urlBase}',
            ),
          ],
        ),
      ),
    );
  }
}

class _Dato extends StatelessWidget {
  const _Dato({required this.etiqueta, required this.valor});
  final String etiqueta;
  final String valor;

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 3),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          SizedBox(
            width: 88,
            child: Text(
              etiqueta,
              style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
            ),
          ),
          Expanded(child: Text(valor, style: tema.textTheme.bodyMedium)),
        ],
      ),
    );
  }
}

class _Seccion extends StatelessWidget {
  const _Seccion({required this.titulo, required this.descripcion, required this.hijo});

  final String titulo;
  final String descripcion;
  final Widget hijo;

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    return Card(
      child: Padding(
        padding: const EdgeInsets.fromLTRB(16, 14, 16, 16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(titulo, style: tema.textTheme.titleMedium),
            const SizedBox(height: 4),
            Text(
              descripcion,
              style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
            ),
            const SizedBox(height: 12),
            hijo,
          ],
        ),
      ),
    );
  }
}
