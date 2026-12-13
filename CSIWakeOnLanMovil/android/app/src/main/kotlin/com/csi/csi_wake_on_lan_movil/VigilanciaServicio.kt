package com.csi.csi_wake_on_lan_movil

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.SharedPreferences
import android.content.pm.ServiceInfo
import android.os.Build
import android.os.IBinder
import android.os.PowerManager
import org.json.JSONArray
import org.json.JSONObject
import java.net.HttpURLConnection
import java.net.URL
import java.util.Locale

/**
 * Servicio en primer plano que consulta los servidores configurados aunque la
 * aplicación esté cerrada y muestra un aviso cuando un equipo cambia de estado.
 *
 * Lee la configuración directamente del archivo de preferencias de Flutter,
 * así no depende de que el motor de Flutter siga vivo.
 */
class VigilanciaServicio : Service() {

    private companion object {
        const val CANAL_AVISOS = "estado_equipos"
        const val CANAL_VIGILANCIA = "vigilancia_segundo_plano"
        const val ID_VIGILANCIA = 9001
        const val PREFS_APP = "FlutterSharedPreferences"
        const val PREFS_ESTADO = "vigilancia_estado"
        const val ESPERA_AVISO_MS = 90_000L
        const val LIMPIEZA_AVISOS_MS = 10 * 60_000L
    }

    private data class Servidor(
        val id: String,
        val nombre: String,
        val urlBase: String,
        val token: String,
    )

    private data class Equipo(
        val id: Int,
        val nombre: String,
        val ip: String,
        val mac: String,
        val estado: Boolean,
    )

    private data class Ajustes(
        val servidores: List<Servidor>,
        val encendidos: Boolean,
        val apagados: Boolean,
        val intervalo: Int,
    ) {
        val activo: Boolean get() = servidores.isNotEmpty() && (encendidos || apagados)
    }

    @Volatile
    private var ejecutando = false
    private var hilo: Thread? = null
    private var intervaloAplicado = -1
    private var bloqueo: PowerManager.WakeLock? = null

    override fun onCreate() {
        super.onCreate()
        crearCanales()
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        val intervalo = leerAjustes().intervalo
        iniciarPrimerPlano(intervalo)
        mantenerCpuDespierta()
        if (hilo?.isAlive != true) {
            ejecutando = true
            hilo = Thread { bucle() }.also {
                it.isDaemon = true
                it.start()
            }
        }
        return START_STICKY
    }

    override fun onDestroy() {
        ejecutando = false
        hilo?.interrupt()
        hilo = null
        liberarCpu()
        super.onDestroy()
    }

    override fun onBind(intent: Intent?): IBinder? = null

    private fun bucle() {
        while (ejecutando) {
            val ajustes = leerAjustes()
            if (!ajustes.activo) {
                detener()
                return
            }
            if (ajustes.intervalo != intervaloAplicado) {
                intervaloAplicado = ajustes.intervalo
                getSystemService(NotificationManager::class.java).notify(
                    ID_VIGILANCIA,
                    notificacionVigilancia(ajustes.intervalo),
                )
            }
            consultar(ajustes)
            try {
                Thread.sleep(ajustes.intervalo.coerceIn(5, 3600) * 1000L)
            } catch (_: InterruptedException) {
                return
            }
        }
    }

    private fun detener() {
        ejecutando = false
        liberarCpu()
        stopForeground(STOP_FOREGROUND_REMOVE)
        stopSelf()
    }

    /**
     * Android suspende el CPU con la pantalla apagada aunque el servicio siga
     * en primer plano. El bloqueo parcial mantiene el hilo de sondeo vivo.
     */
    private fun mantenerCpuDespierta() {
        if (bloqueo?.isHeld == true) return
        try {
            val gestor = getSystemService(PowerManager::class.java)
            bloqueo = gestor.newWakeLock(
                PowerManager.PARTIAL_WAKE_LOCK,
                "CSIWakeOnLan:vigilancia",
            ).apply {
                setReferenceCounted(false)
                acquire()
            }
        } catch (_: Exception) {
            // Si no se puede adquirir, se sigue intentando con el sondeo normal.
        }
    }

    private fun liberarCpu() {
        try {
            if (bloqueo?.isHeld == true) bloqueo?.release()
        } catch (_: Exception) {
            // El bloqueo ya se liberó.
        }
        bloqueo = null
    }

    private fun crearCanales() {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.O) return
        val gestor = getSystemService(NotificationManager::class.java)
        gestor.createNotificationChannel(
            NotificationChannel(
                CANAL_AVISOS,
                "Estado de los equipos",
                NotificationManager.IMPORTANCE_HIGH,
            ).apply {
                description = "Avisos cuando un equipo se enciende o se apaga."
            },
        )
        gestor.createNotificationChannel(
            NotificationChannel(
                CANAL_VIGILANCIA,
                "Vigilancia en segundo plano",
                NotificationManager.IMPORTANCE_LOW,
            ).apply {
                description = "Mantiene los avisos activos aunque la aplicación esté cerrada."
                setShowBadge(false)
            },
        )
    }

    private fun iniciarPrimerPlano(intervalo: Int) {
        intervaloAplicado = intervalo
        val notificacion = notificacionVigilancia(intervalo)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE) {
            startForeground(
                ID_VIGILANCIA,
                notificacion,
                ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE,
            )
        } else {
            startForeground(ID_VIGILANCIA, notificacion)
        }
    }

    private fun notificacionVigilancia(intervalo: Int): Notification = crearNotificacion(
        canal = CANAL_VIGILANCIA,
        titulo = "CSIWakeOnLan vigila tus equipos",
        texto = "Avisos de encendido y apagado cada $intervalo segundos.",
        prioridad = Notification.PRIORITY_LOW,
        ongoing = true,
    )

    private fun crearNotificacion(
        canal: String,
        titulo: String,
        texto: String,
        prioridad: Int,
        ongoing: Boolean,
    ): Notification {
        val constructor = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            Notification.Builder(this, canal)
        } else {
            @Suppress("DEPRECATION")
            Notification.Builder(this)
        }
        constructor
            .setContentTitle(titulo)
            .setContentText(texto)
            .setStyle(Notification.BigTextStyle().bigText(texto))
            .setSmallIcon(R.drawable.ic_estado_equipo)
            .setColor(0xFF0078D4.toInt())
            .setAutoCancel(!ongoing)
            .setOngoing(ongoing)

        packageManager.getLaunchIntentForPackage(packageName)?.let { intent ->
            val pendiente = PendingIntent.getActivity(
                this,
                0,
                intent,
                PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE,
            )
            constructor.setContentIntent(pendiente)
        }
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.O) {
            @Suppress("DEPRECATION")
            constructor.setPriority(prioridad)
        }
        return constructor.build()
    }

    private fun leerAjustes(): Ajustes {
        val prefs = getSharedPreferences(PREFS_APP, Context.MODE_PRIVATE)
        val servidores = mutableListOf<Servidor>()
        val texto = prefs.all["flutter.servidores"] as? String
        if (!texto.isNullOrEmpty()) {
            try {
                val lista = JSONArray(texto)
                for (i in 0 until lista.length()) {
                    val objeto = lista.optJSONObject(i) ?: continue
                    val id = objeto.optString("id").trim()
                    var url = objeto.optString("url").trim()
                    if (id.isEmpty() || url.isEmpty()) continue
                    if (!url.startsWith("http://", ignoreCase = true) &&
                        !url.startsWith("https://", ignoreCase = true)
                    ) {
                        url = "http://$url"
                    }
                    servidores.add(
                        Servidor(
                            id = id,
                            nombre = objeto.optString("nombre"),
                            urlBase = url.trimEnd('/'),
                            token = objeto.optString("token"),
                        ),
                    )
                }
            } catch (_: Exception) {
                // Configuración ilegible: se trata como si no hubiera servidores.
            }
        }
        val encendidos = prefs.all["flutter.notificarEncendidos"] as? Boolean ?: false
        val apagados = prefs.all["flutter.notificarApagados"] as? Boolean ?: false
        val intervalo = when (val valor = prefs.all["flutter.intervaloAvisos"]) {
            is Number -> valor.toInt()
            else -> 15
        }.coerceIn(5, 3600)
        return Ajustes(servidores, encendidos, apagados, intervalo)
    }

    private fun consultar(ajustes: Ajustes) {
        val ahora = System.currentTimeMillis()
        for (servidor in ajustes.servidores) {
            try {
                val equipos = descargar(servidor) ?: continue
                comparar(servidor, equipos, ajustes, ahora)
            } catch (_: Exception) {
                // Sin conexión: se conserva el último estado conocido.
            }
        }
    }

    private fun descargar(servidor: Servidor): List<Equipo>? {
        val conexion = (URL("${servidor.urlBase}/api/equipos").openConnection() as HttpURLConnection).apply {
            requestMethod = "GET"
            connectTimeout = 8_000
            readTimeout = 8_000
            setRequestProperty("X-Api-Key", servidor.token)
            setRequestProperty("Accept", "application/json")
        }
        return try {
            if (conexion.responseCode !in 200..299) return null
            val texto = conexion.inputStream.bufferedReader().use { it.readText() }
            val lista = JSONObject(texto).optJSONArray("equipos") ?: return emptyList()
            val equipos = mutableListOf<Equipo>()
            for (i in 0 until lista.length()) {
                val objeto = lista.optJSONObject(i) ?: continue
                equipos.add(
                    Equipo(
                        id = objeto.optInt("id"),
                        nombre = objeto.optString("nombre"),
                        ip = objeto.optString("ip"),
                        mac = objeto.optString("mac"),
                        estado = objeto.optBoolean("estado", false),
                    ),
                )
            }
            equipos
        } finally {
            conexion.disconnect()
        }
    }

    private fun comparar(
        servidor: Servidor,
        equipos: List<Equipo>,
        ajustes: Ajustes,
        ahora: Long,
    ) {
        val prefs = getSharedPreferences(PREFS_ESTADO, Context.MODE_PRIVATE)
        val claveServidor = "estado_${servidor.id}"
        val textoAnterior = prefs.getString(claveServidor, null)
        val anteriores = mutableMapOf<Int, Boolean>()
        if (textoAnterior != null) {
            try {
                val objeto = JSONObject(textoAnterior)
                for (id in objeto.keys()) {
                    val numero = id.toIntOrNull() ?: continue
                    anteriores[numero] = objeto.optBoolean(id, false)
                }
            } catch (_: Exception) {
                // Estado anterior ilegible: se empieza de cero sin avisar.
            }
        }

        val ultimos = cargarUltimos(prefs, ahora)
        if (textoAnterior != null) {
            for (equipo in equipos) {
                val antes = anteriores[equipo.id] ?: continue
                if (antes == equipo.estado) continue
                val huella = huella(equipo)
                if (equipo.estado && ajustes.encendidos) {
                    if (!puedeAvisar(ultimos, huella, ahora)) continue
                    mostrarAviso(servidor, equipo, encendido = true)
                } else if (!equipo.estado && ajustes.apagados) {
                    if (!puedeAvisar(ultimos, huella, ahora)) continue
                    mostrarAviso(servidor, equipo, encendido = false)
                }
            }
        }

        val nuevo = JSONObject()
        for (equipo in equipos) nuevo.put(equipo.id.toString(), equipo.estado)
        prefs.edit().putString(claveServidor, nuevo.toString()).apply()
        guardarUltimos(prefs, ultimos)
    }

    private fun cargarUltimos(prefs: SharedPreferences, ahora: Long): MutableMap<String, Long> {
        val mapa = mutableMapOf<String, Long>()
        try {
            val texto = prefs.getString("ultimos", null)
            if (!texto.isNullOrEmpty()) {
                val objeto = JSONObject(texto)
                for (clave in objeto.keys()) mapa[clave] = objeto.optLong(clave, 0L)
            }
        } catch (_: Exception) {
            // Registro ilegible: se empieza limpio.
        }
        mapa.entries.removeAll { ahora - it.value > LIMPIEZA_AVISOS_MS }
        return mapa
    }

    private fun guardarUltimos(prefs: SharedPreferences, mapa: Map<String, Long>) {
        val objeto = JSONObject()
        for ((clave, valor) in mapa) objeto.put(clave, valor)
        prefs.edit().putString("ultimos", objeto.toString()).apply()
    }

    private fun puedeAvisar(mapa: MutableMap<String, Long>, clave: String, ahora: Long): Boolean {
        val ultimo = mapa[clave]
        if (ultimo != null && ahora - ultimo < ESPERA_AVISO_MS) return false
        mapa[clave] = ahora
        return true
    }

    private fun huella(equipo: Equipo): String {
        val mac = equipo.mac.trim().uppercase(Locale.ROOT).replace('-', ':')
        if (mac.isNotEmpty() && mac != "XX:XX:XX:XX:XX:XX" && mac != "00:00:00:00:00:00") {
            return "mac:$mac"
        }
        return "ip:${equipo.ip.trim().lowercase(Locale.ROOT)}|${equipo.nombre.trim().lowercase(Locale.ROOT)}"
    }

    private fun mostrarAviso(servidor: Servidor, equipo: Equipo, encendido: Boolean) {
        val titulo = if (encendido) "Equipo encendido" else "Equipo apagado"
        val accion = if (encendido) "encendido" else "apagado"
        val texto = "${equipo.nombre} (${equipo.ip}) se ha $accion en ${servidor.nombre}."
        var id = ((servidor.id.hashCode() * 31) + equipo.id) and 0x7fffffff
        if (id == 0) id = 1
        val notificacion = crearNotificacion(
            canal = CANAL_AVISOS,
            titulo = titulo,
            texto = texto,
            prioridad = Notification.PRIORITY_HIGH,
            ongoing = false,
        )
        getSystemService(NotificationManager::class.java).notify(id, notificacion)
    }
}
