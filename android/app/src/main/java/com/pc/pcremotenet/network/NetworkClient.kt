package com.pc.pcremotenet.network

import android.content.Context
import com.google.gson.Gson
import com.google.gson.JsonElement
import com.google.gson.JsonObject
import com.pc.pcremotenet.data.AppPrefs
import com.pc.pcremotenet.security.Crypto
import com.pc.pcremotenet.security.DeviceIdentity
import java.io.DataInputStream
import java.io.DataOutputStream
import java.net.InetSocketAddress
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.security.MessageDigest
import java.security.cert.X509Certificate
import java.util.Base64
import javax.net.ssl.SSLContext
import javax.net.ssl.SSLSocket
import javax.net.ssl.TrustManager
import javax.net.ssl.X509TrustManager

object NetworkClient {

    private const val EnvelopePrefix = "PCR2"
    private const val EnvelopeVersion = 2
    private const val MaxPacketSize = 64 * 1024

    fun sendToHosts(
        context: Context,
        hosts: List<String>,
        port: Int,
        keyBase64: String,
        tlsFingerprint: String,
        command: String,
        prefs: AppPrefs? = null
    ): RemoteResponse? {
        val uniqueHosts = hosts
            .asSequence()
            .map(String::trim)
            .filter(String::isNotBlank)
            .distinct()
            .toList()

        if (uniqueHosts.isEmpty()) {
            return null
        }

        for (host in uniqueHosts) {
            val response = send(
                context = context,
                ip = host,
                port = port,
                keyBase64 = keyBase64,
                tlsFingerprint = tlsFingerprint,
                command = command,
                prefs = prefs
            )

            if (response != null) {
                return response
            }
        }

        return null
    }

    fun send(
        context: Context,
        ip: String,
        port: Int,
        keyBase64: String,
        tlsFingerprint: String,
        command: String,
        prefs: AppPrefs? = null,
        timeoutMs: Int = 5000
    ): RemoteResponse? {

        return try {
            val key = Base64.getDecoder().decode(keyBase64)
            val expectedFingerprint = normalizeFingerprint(tlsFingerprint)
            if (expectedFingerprint.isEmpty()) {
                return null
            }

            val request = DeviceIdentity.createSignedRequest(
                context.applicationContext,
                command
            )

            val json = Gson().toJson(request)

            val encrypted = Crypto.encrypt(
                key,
                json.toByteArray(Charsets.UTF_8)
            )

            val envelopeBytes = buildEnvelope(
                deviceId = request.DeviceId,
                encryptedPayload = encrypted
            )

            createPinnedSocket(ip, port, expectedFingerprint, timeoutMs).use { socket ->
                socket.soTimeout = timeoutMs

                val output = DataOutputStream(socket.getOutputStream())
                val input = DataInputStream(socket.getInputStream())

                val lengthBytes = ByteBuffer
                    .allocate(4)
                    .order(ByteOrder.LITTLE_ENDIAN)
                    .putInt(envelopeBytes.size)
                    .array()

                output.write(lengthBytes)
                output.write(envelopeBytes)
                output.flush()

                val lenBuf = ByteArray(4)
                input.readFully(lenBuf)

                val len = ByteBuffer
                    .wrap(lenBuf)
                    .order(ByteOrder.LITTLE_ENDIAN)
                    .int

                if (len <= 0 || len > MaxPacketSize) {
                    return null
                }

                val data = ByteArray(len)
                input.readFully(data)

                val decrypted = Crypto.decrypt(key, data)
                val responseJson = String(decrypted, Charsets.UTF_8)
                val responseObject = Gson().fromJson(responseJson, JsonObject::class.java)
                val response = RemoteResponse(
                    Ok = responseObject?.get("Ok")?.takeIf { it.isJsonPrimitive }?.asBoolean ?: false,
                    Message = responseObject?.get("Message").readNullableString(),
                    ErrorCode = responseObject?.get("ErrorCode").readNullableString(),
                    Data = responseObject?.get("Data")
                )

                extractTransportKey(response)?.let { transportKey ->
                    prefs?.setAesKey(transportKey)
                }

                response
            }

        } catch (ex: Exception) {
            null
        }
    }

    fun extractTransportKey(response: RemoteResponse?): String? {
        val data = response?.Data
            ?.takeIf { it.isJsonObject }
            ?.asJsonObject
            ?: return null

        return listOf("transport_key", "transportKey", "TransportKeyBase64")
            .asSequence()
            .mapNotNull { name -> data.get(name) }
            .firstNotNullOfOrNull(::readStringValue)
            ?.takeIf { it.isNotBlank() }
    }

    private fun buildEnvelope(
        deviceId: String,
        encryptedPayload: ByteArray
    ): ByteArray {
        val envelopeJson = Gson().toJson(
            RequestEnvelope(
                Version = EnvelopeVersion,
                DeviceId = deviceId,
                PayloadBase64 = Base64.getEncoder().encodeToString(encryptedPayload)
            )
        )

        return EnvelopePrefix.toByteArray(Charsets.US_ASCII) +
            envelopeJson.toByteArray(Charsets.UTF_8)
    }

    private fun readStringValue(value: JsonElement): String? {
        return if (value.isJsonPrimitive && value.asJsonPrimitive.isString) {
            value.asString
        } else {
            null
        }
    }

    private fun JsonElement?.readNullableString(): String? {
        return this?.takeIf { it.isJsonPrimitive && it.asJsonPrimitive.isString }
            ?.asString
    }

    private fun createPinnedSocket(
        host: String,
        port: Int,
        expectedFingerprint: String,
        timeoutMs: Int
    ): SSLSocket {
        val trustManager = PinnedTrustManager(expectedFingerprint)
        val context = SSLContext.getInstance("TLS")
        context.init(null, arrayOf<TrustManager>(trustManager), null)

        val socket = context.socketFactory.createSocket() as SSLSocket
        socket.enabledProtocols = socket.enabledProtocols
            .filter { it == "TLSv1.3" || it == "TLSv1.2" }
            .toTypedArray()

        socket.soTimeout = timeoutMs
        socket.connect(InetSocketAddress(host, port), timeoutMs)
        socket.startHandshake()

        return socket
    }

    private fun normalizeFingerprint(value: String): String =
        value.filter { it.isLetterOrDigit() }.uppercase()

    private class PinnedTrustManager(
        private val expectedFingerprint: String
    ) : X509TrustManager {

        override fun checkClientTrusted(
            chain: Array<out X509Certificate>?,
            authType: String?
        ) = Unit

        override fun checkServerTrusted(
            chain: Array<out X509Certificate>?,
            authType: String?
        ) {
            val certificate = chain?.firstOrNull()
                ?: throw java.security.cert.CertificateException("Missing server certificate")

            val actualFingerprint = MessageDigest
                .getInstance("SHA-256")
                .digest(certificate.encoded)
                .joinToString("") { "%02X".format(it.toInt() and 0xFF) }

            if (actualFingerprint != expectedFingerprint) {
                throw java.security.cert.CertificateException("TLS certificate fingerprint mismatch")
            }
        }

        override fun getAcceptedIssuers(): Array<X509Certificate> =
            emptyArray()
    }

    private data class RequestEnvelope(
        val Version: Int,
        val DeviceId: String,
        val PayloadBase64: String
    )
}
