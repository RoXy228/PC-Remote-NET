package com.pc.pcremotenet.network

import com.google.gson.JsonElement

data class RemoteResponse(
    val Ok: Boolean,
    val Message: String? = null,
    val ErrorCode: String? = null,
    val Data: JsonElement? = null
)
