package com.pc.pcremotenet.hud.screens

import android.Manifest
import android.annotation.SuppressLint
import android.content.pm.PackageManager
import androidx.camera.core.*
import androidx.camera.lifecycle.ProcessCameraProvider
import androidx.camera.view.PreviewView
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.viewinterop.AndroidView
import androidx.core.content.ContextCompat
import androidx.lifecycle.compose.LocalLifecycleOwner
import com.google.mlkit.vision.barcode.BarcodeScanning
import com.google.mlkit.vision.common.InputImage
import com.pc.pcremotenet.R
import com.pc.pcremotenet.data.AppPrefs
import com.pc.pcremotenet.network.NetworkClient
import com.pc.pcremotenet.network.getErrorMessage
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import org.json.JSONObject
import java.util.concurrent.atomic.AtomicBoolean
import java.util.concurrent.Executors
import android.widget.Toast

@SuppressLint("UnsafeOptInUsageError")
@Composable
fun QrScannerScreen(
    prefs: AppPrefs,
    onFinished: () -> Unit
) {

    val context = LocalContext.current
    val lifecycleOwner = LocalLifecycleOwner.current

    val executor = remember { Executors.newSingleThreadExecutor() }
    val scope = rememberCoroutineScope()
    val scanHandled = remember { AtomicBoolean(false) }

    val hasCameraPermission =
        ContextCompat.checkSelfPermission(
            context,
            Manifest.permission.CAMERA
        ) == PackageManager.PERMISSION_GRANTED

    if (!hasCameraPermission) {
        return
    }

    AndroidView(
        modifier = Modifier.fillMaxSize(),
        factory = { ctx ->

            val previewView = PreviewView(ctx)

            val cameraProviderFuture =
                ProcessCameraProvider.getInstance(ctx)

            cameraProviderFuture.addListener({

                val cameraProvider = cameraProviderFuture.get()

                val preview = Preview.Builder().build().also {
                    it.setSurfaceProvider(previewView.surfaceProvider)
                }

                val scanner = BarcodeScanning.getClient()

                val analysis = ImageAnalysis.Builder()
                    .setBackpressureStrategy(
                        ImageAnalysis.STRATEGY_KEEP_ONLY_LATEST
                    )
                    .build()

                analysis.setAnalyzer(executor) { imageProxy ->

                    val mediaImage = imageProxy.image

                    if (mediaImage != null) {

                        val image = InputImage.fromMediaImage(
                            mediaImage,
                            imageProxy.imageInfo.rotationDegrees
                        )

                        scanner.process(image)
                            .addOnSuccessListener { barcodes ->

                                for (barcode in barcodes) {

                                    val raw = barcode.rawValue ?: continue

                                    try {

                                        val obj = JSONObject(raw)

                                        val externalIp = obj.getString("external_ip")
                                        val localIp = obj.getString("local_ip")
                                        val port = obj.getInt("port")
                                        val pairingKey = obj.optString("pairing_key")
                                        val tlsFingerprint = obj.optString("tls_fingerprint", "")
                                        val mac = obj.getString("mac")

                                        if (pairingKey.isBlank()) {
                                            continue
                                        }

                                        if (!scanHandled.compareAndSet(false, true)) {
                                            continue
                                        }

                                        val pairingHosts =
                                            buildPairingHosts(localIp, externalIp)

                                        scope.launch {
                                            val response = withContext(Dispatchers.IO) {
                                                NetworkClient.sendToHosts(
                                                    context,
                                                    pairingHosts,
                                                    port,
                                                    pairingKey,
                                                    tlsFingerprint,
                                                    "PAIR",
                                                    prefs
                                                )
                                            }

                                            if (response?.Ok == true) {
                                                val deviceTransportKey =
                                                    NetworkClient.extractTransportKey(response)
                                                        ?: pairingKey

                                                prefs.setExternalIp(externalIp)
                                                prefs.setLocalIp(localIp)
                                                prefs.setAesKey(deviceTransportKey)
                                                prefs.setTlsFingerprint(tlsFingerprint)
                                                prefs.port = port
                                                prefs.pcMac = mac
                                                prefs.setWolEnabled(true)

                                                Toast.makeText(
                                                    context,
                                                    context.getString(R.string.toast_pc_linked),
                                                    Toast.LENGTH_LONG
                                                ).show()

                                                onFinished()
                                            } else {
                                                scanHandled.set(false)

                                                Toast.makeText(
                                                    context,
                                                    getErrorMessage(context, response),
                                                    Toast.LENGTH_LONG
                                                ).show()
                                            }
                                        }

                                    } catch (_: Exception) {}

                                }

                            }
                            .addOnCompleteListener {
                                imageProxy.close()
                            }

                    } else {
                        imageProxy.close()
                    }

                }

                val cameraSelector =
                    CameraSelector.DEFAULT_BACK_CAMERA

                cameraProvider.unbindAll()

                cameraProvider.bindToLifecycle(
                    lifecycleOwner,
                    cameraSelector,
                    preview,
                    analysis
                )

            }, ContextCompat.getMainExecutor(ctx))

            previewView
        }
    )
}

private fun buildPairingHosts(
    localIp: String,
    externalIp: String
): List<String> {
    return buildList {
        if (localIp.isNotBlank()) {
            add(localIp)
        }

        if (externalIp.isNotBlank() &&
            !externalIp.equals(localIp, ignoreCase = true)
        ) {
            add(externalIp)
        }
    }
}
