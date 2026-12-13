package com.csi.csi_wake_on_lan_movil

import android.content.Intent
import android.net.Uri
import android.os.Build
import android.os.PowerManager
import android.provider.Settings
import io.flutter.embedding.android.FlutterActivity
import io.flutter.embedding.engine.FlutterEngine
import io.flutter.plugin.common.MethodChannel

class MainActivity : FlutterActivity() {

    override fun configureFlutterEngine(flutterEngine: FlutterEngine) {
        super.configureFlutterEngine(flutterEngine)
        MethodChannel(flutterEngine.dartExecutor.binaryMessenger, "csi/segundo_plano")
            .setMethodCallHandler { llamada, resultado ->
                when (llamada.method) {
                    "sincronizar" -> {
                        val activo = llamada.argument<Boolean>("activo") ?: false
                        try {
                            val intent = Intent(this, VigilanciaServicio::class.java)
                            if (activo) {
                                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
                                    startForegroundService(intent)
                                } else {
                                    startService(intent)
                                }
                            } else {
                                stopService(intent)
                            }
                            resultado.success(true)
                        } catch (error: Exception) {
                            resultado.error("servicio", error.message, null)
                        }
                    }
                    "bateriaIgnorada" -> {
                        val gestor = getSystemService(PowerManager::class.java)
                        resultado.success(gestor.isIgnoringBatteryOptimizations(packageName))
                    }
                    "abrirAjustesBateria" -> {
                        try {
                            startActivity(Intent(Settings.ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS))
                            resultado.success(true)
                        } catch (error: Exception) {
                            resultado.error("bateria", error.message, null)
                        }
                    }
                    "solicitarBateria" -> {
                        val gestor = getSystemService(PowerManager::class.java)
                        if (gestor.isIgnoringBatteryOptimizations(packageName)) {
                            resultado.success(true)
                        } else {
                            try {
                                startActivity(
                                    Intent(
                                        Settings.ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS,
                                        Uri.parse("package:$packageName"),
                                    ),
                                )
                                resultado.success(true)
                            } catch (error: Exception) {
                                try {
                                    startActivity(Intent(Settings.ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS))
                                    resultado.success(true)
                                } catch (fallo: Exception) {
                                    resultado.error("bateria", fallo.message, null)
                                }
                            }
                        }
                    }
                    else -> resultado.notImplemented()
                }
            }
    }
}
