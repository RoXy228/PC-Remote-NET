package com.pc.pcremotenet.network

import android.content.Context
import android.widget.Toast
import com.pc.pcremotenet.R

private const val ErrorPairingNotActive = "PAIRING_NOT_ACTIVE"
private const val ErrorDeviceNotTrusted = "DEVICE_NOT_TRUSTED"
private const val ErrorInvalidSignature = "INVALID_SIGNATURE"
private const val ErrorAuthenticationFailed = "AUTHENTICATION_FAILED"

fun showResult(
    context: Context,
    response: RemoteResponse?,
    successMessage: String
) {
    val message =
        if (response?.Ok == true) {
            successMessage
        } else {
            getErrorMessage(context, response)
        }

    Toast.makeText(
        context,
        message,
        if (response?.Ok == true) Toast.LENGTH_SHORT else Toast.LENGTH_LONG
    ).show()
}

fun getErrorMessage(
    context: Context,
    response: RemoteResponse?
): String {
    if (response == null) {
        return context.getString(R.string.toast_connection_error)
    }

    return when (response.ErrorCode) {
        ErrorPairingNotActive ->
            context.getString(R.string.toast_pairing_window_closed)

        ErrorDeviceNotTrusted,
        ErrorInvalidSignature,
        ErrorAuthenticationFailed ->
            context.getString(R.string.toast_pair_again)

        else ->
            context.getString(R.string.toast_invalid_key)
    }
}
