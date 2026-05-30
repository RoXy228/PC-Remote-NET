package com.pc.pcremotenet.network

import java.net.InetAddress
import java.util.concurrent.TimeUnit
import kotlin.math.max

object HostReachability {

    fun isHostReachable(host: String, timeoutMs: Int = 1500): Boolean {
        if (host.isBlank()) {
            return false
        }

        return trySystemPing(host, timeoutMs) || tryInetReachability(host, timeoutMs)
    }

    private fun trySystemPing(host: String, timeoutMs: Int): Boolean {
        val waitSeconds = max(1, timeoutMs / 1000)
        val commands = listOf(
            listOf("/system/bin/ping", "-c", "1", "-W", waitSeconds.toString(), host),
            listOf("ping", "-c", "1", "-W", waitSeconds.toString(), host)
        )

        for (command in commands) {
            var process: Process? = null

            try {
                process = ProcessBuilder(command)
                    .redirectErrorStream(true)
                    .start()

                val finished = process.waitFor((timeoutMs + 500).toLong(), TimeUnit.MILLISECONDS)
                if (finished && process.exitValue() == 0) {
                    return true
                }
            } catch (_: Exception) {
            } finally {
                process?.destroy()
            }
        }

        return false
    }

    private fun tryInetReachability(host: String, timeoutMs: Int): Boolean {
        return try {
            InetAddress.getByName(host).isReachable(timeoutMs)
        } catch (_: Exception) {
            false
        }
    }
}
