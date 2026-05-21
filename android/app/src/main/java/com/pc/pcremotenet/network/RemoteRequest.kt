package com.pc.pcremotenet.network

data class RemoteRequest(
    val Version: Int = 2,
    val Timestamp: Long,
    val Nonce: String,
    val Command: String,
    val Data: String? = null,
    val DeviceId: String = "",
    val DeviceName: String = "",
    val DevicePublicKey: String = "",
    val Signature: String = ""
)
