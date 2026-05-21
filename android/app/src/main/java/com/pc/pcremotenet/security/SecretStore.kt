package com.pc.pcremotenet.security

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import java.nio.charset.StandardCharsets
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

object SecretStore {

    private const val AndroidKeyStore = "AndroidKeyStore"
    private const val KeyAlias = "PCRemoteSecretStorageKey"
    private const val PrefsName = "pcremote_secure"
    private const val IvLengthBytes = 12
    private const val TagLengthBits = 128

    fun getString(context: Context, key: String): String {
        val prefs = context.getSharedPreferences(PrefsName, Context.MODE_PRIVATE)
        val encoded = prefs.getString(key, null) ?: return ""

        return runCatching {
            decrypt(encoded)
        }.getOrDefault("")
    }

    fun putString(context: Context, key: String, value: String) {
        val prefs = context.getSharedPreferences(PrefsName, Context.MODE_PRIVATE)

        if (value.isBlank()) {
            prefs.edit().remove(key).apply()
            return
        }

        val encryptedValue = encrypt(value)
        prefs.edit().putString(key, encryptedValue).apply()
    }

    private fun encrypt(value: String): String {
        val cipher = Cipher.getInstance("AES/GCM/NoPadding")
        cipher.init(Cipher.ENCRYPT_MODE, getOrCreateSecretKey())

        val ciphertext = cipher.doFinal(value.toByteArray(StandardCharsets.UTF_8))
        val payload = cipher.iv + ciphertext

        return Base64.encodeToString(payload, Base64.NO_WRAP)
    }

    private fun decrypt(encoded: String): String {
        val payload = Base64.decode(encoded, Base64.NO_WRAP)
        require(payload.size > IvLengthBytes) { "Encrypted payload is too short" }

        val iv = payload.copyOfRange(0, IvLengthBytes)
        val ciphertext = payload.copyOfRange(IvLengthBytes, payload.size)

        val cipher = Cipher.getInstance("AES/GCM/NoPadding")
        cipher.init(
            Cipher.DECRYPT_MODE,
            getOrCreateSecretKey(),
            GCMParameterSpec(TagLengthBits, iv)
        )

        val decrypted = cipher.doFinal(ciphertext)
        return String(decrypted, StandardCharsets.UTF_8)
    }

    private fun getOrCreateSecretKey(): SecretKey {
        val keyStore = KeyStore.getInstance(AndroidKeyStore).apply {
            load(null)
        }

        val existingKey = (keyStore.getEntry(KeyAlias, null) as? KeyStore.SecretKeyEntry)
            ?.secretKey

        if (existingKey != null) {
            return existingKey
        }

        val keyGenerator = KeyGenerator.getInstance(
            KeyProperties.KEY_ALGORITHM_AES,
            AndroidKeyStore
        )

        val spec = KeyGenParameterSpec.Builder(
            KeyAlias,
            KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT
        )
            .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
            .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
            .setKeySize(256)
            .build()

        keyGenerator.init(spec)
        return keyGenerator.generateKey()
    }
}
