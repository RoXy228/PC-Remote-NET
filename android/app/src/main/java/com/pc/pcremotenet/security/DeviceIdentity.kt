package com.pc.pcremotenet.security

import android.content.Context
import android.os.Build
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import com.pc.pcremotenet.network.RemoteRequest
import java.security.KeyPairGenerator
import java.security.KeyStore
import java.security.Signature
import java.security.spec.ECGenParameterSpec
import java.util.Base64
import java.util.UUID

object DeviceIdentity {

    private const val AndroidKeyStore = "AndroidKeyStore"
    private const val KeyAlias = "PCRemoteDeviceSigningKey"
    private const val PrefsName = "pcremote_device_identity"
    private const val DeviceIdKey = "device_id"

    fun createSignedRequest(context: Context, command: String): RemoteRequest {
        val identity = getIdentity(context)

        val unsignedRequest = RemoteRequest(
            Timestamp = System.currentTimeMillis() / 1000,
            Nonce = generateNonce(),
            Command = command,
            Data = null,
            DeviceId = identity.deviceId,
            DeviceName = identity.deviceName,
            DevicePublicKey = identity.publicKeyBase64
        )

        return unsignedRequest.copy(
            Signature = sign(buildSignaturePayload(unsignedRequest))
        )
    }

    private fun getIdentity(context: Context): Identity {
        val keyStore = KeyStore.getInstance(AndroidKeyStore).apply {
            load(null)
        }

        val prefs = context.getSharedPreferences(PrefsName, Context.MODE_PRIVATE)
        val hadKey = keyStore.containsAlias(KeyAlias)

        if (!hadKey) {
            generateKeyPair()
            prefs.edit()
                .putString(DeviceIdKey, UUID.randomUUID().toString())
                .apply()
        }

        val deviceId = prefs.getString(DeviceIdKey, null)
            ?: UUID.randomUUID().toString().also {
                prefs.edit().putString(DeviceIdKey, it).apply()
            }

        val publicKey = keyStore
            .getCertificate(KeyAlias)
            .publicKey
            .encoded

        return Identity(
            deviceId = deviceId,
            deviceName = buildDeviceName(),
            publicKeyBase64 = Base64.getEncoder().encodeToString(publicKey)
        )
    }

    private fun generateKeyPair() {
        val generator = KeyPairGenerator.getInstance(
            KeyProperties.KEY_ALGORITHM_EC,
            AndroidKeyStore
        )

        val spec = KeyGenParameterSpec.Builder(
            KeyAlias,
            KeyProperties.PURPOSE_SIGN or KeyProperties.PURPOSE_VERIFY
        )
            .setAlgorithmParameterSpec(ECGenParameterSpec("secp256r1"))
            .setDigests(KeyProperties.DIGEST_SHA256)
            .build()

        generator.initialize(spec)
        generator.generateKeyPair()
    }

    private fun sign(payload: ByteArray): String {
        val keyStore = KeyStore.getInstance(AndroidKeyStore).apply {
            load(null)
        }

        val entry = keyStore.getEntry(KeyAlias, null) as KeyStore.PrivateKeyEntry

        val signer = Signature.getInstance("SHA256withECDSA")
        signer.initSign(entry.privateKey)
        signer.update(payload)

        return Base64.getEncoder().encodeToString(signer.sign())
    }

    private fun buildSignaturePayload(request: RemoteRequest): ByteArray {
        val payload = listOf(
            request.Version.toString(),
            request.Timestamp.toString(),
            request.Nonce,
            request.Command,
            request.Data.orEmpty(),
            request.DeviceId,
            request.DeviceName,
            request.DevicePublicKey
        ).joinToString("\n")

        return payload.toByteArray(Charsets.UTF_8)
    }

    private fun buildDeviceName(): String {
        val parts = listOf(
            Build.MANUFACTURER.orEmpty().trim(),
            Build.MODEL.orEmpty().trim()
        ).filter { it.isNotBlank() }

        return parts.distinct().joinToString(" ").ifBlank {
            "Android device"
        }
    }

    private data class Identity(
        val deviceId: String,
        val deviceName: String,
        val publicKeyBase64: String
    )
}
