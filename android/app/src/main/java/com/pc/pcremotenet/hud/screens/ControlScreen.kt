package com.pc.pcremotenet.hud.screens

import android.content.Context
import android.net.ConnectivityManager
import android.net.NetworkCapabilities
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Check
import androidx.compose.material.icons.filled.Close
import androidx.compose.material.icons.rounded.ArrowBack
import androidx.compose.material.icons.rounded.Lock
import androidx.compose.material.icons.rounded.Monitor
import androidx.compose.material.icons.rounded.PowerSettingsNew
import androidx.compose.material.icons.rounded.RestartAlt
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.OutlinedTextFieldDefaults
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SnackbarDuration
import androidx.compose.material3.SnackbarHost
import androidx.compose.material3.SnackbarHostState
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import com.pc.pcremotenet.R
import com.pc.pcremotenet.data.AppPrefs
import com.pc.pcremotenet.hud.ui.AppBackground
import com.pc.pcremotenet.network.HostReachability
import com.pc.pcremotenet.network.NetworkClient
import com.pc.pcremotenet.network.sendWakeOnLan
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

private const val PcStatusOffline = "offline"
private const val PcStatusReachable = "reachable"
private const val PcStatusOnline = "online"
private const val PcStatusBooting = "booting"
private const val HostProbeTimeoutMs = 800
private const val ServiceProbeTimeoutMs = 1200

@Composable
fun ControlScreen(
    prefs: AppPrefs,
    onBack: () -> Unit
) {
    val snackbarHostState = remember { SnackbarHostState() }

    var isSending by remember { mutableStateOf(false) }

    val externalIp by prefs.externalIp.collectAsState()
    val wolEnabled by prefs.wolEnabled.collectAsState()
    val aesKey by prefs.aesKey.collectAsState()
    val tlsFingerprint by prefs.tlsFingerprint.collectAsState()
    val localIp by prefs.localIp.collectAsState()
    val useLocalIp by prefs.useLocalIp.collectAsState()

    val scope = rememberCoroutineScope()
    val mac = prefs.pcMac
    val context = LocalContext.current

    val activeIp =
        if (useLocalIp && localIp.isNotBlank()) localIp else externalIp

    var minutes by remember { mutableStateOf("") }
    var pcStatus by remember { mutableStateOf(PcStatusOffline) }

    suspend fun showMessage(text: String) {
        snackbarHostState.showSnackbar(
            message = text,
            duration = SnackbarDuration.Short
        )
    }

    fun extractBooleanProperty(value: Any?, candidates: List<String>): Boolean? {
        if (value == null) return null

        val cls = value.javaClass
        for (name in candidates) {
            val methodNames = listOf(
                "get${name.replaceFirstChar { it.uppercase() }}",
                "is${name.replaceFirstChar { it.uppercase() }}",
                name
            )

            for (methodName in methodNames) {
                try {
                    val method = cls.methods.firstOrNull { it.name == methodName && it.parameterCount == 0 }
                    val result = method?.invoke(value)
                    if (result is Boolean) return result
                } catch (_: Throwable) {
                }
            }
        }
        return null
    }

    fun extractStringProperty(value: Any?, candidates: List<String>): String? {
        if (value == null) return null

        val cls = value.javaClass
        for (name in candidates) {
            val methodNames = listOf(
                "get${name.replaceFirstChar { it.uppercase() }}",
                name
            )

            for (methodName in methodNames) {
                try {
                    val method = cls.methods.firstOrNull { it.name == methodName && it.parameterCount == 0 }
                    val result = method?.invoke(value)
                    if (result is String) return result
                } catch (_: Throwable) {
                }
            }
        }
        return null
    }

    suspend fun showNetworkResult(
        response: Any?,
        successMessage: String
    ) {
        val ok = extractBooleanProperty(response, listOf("Ok", "ok"))

        when {
            response == null -> {
                showMessage(
                    context.getString(R.string.snackbar_connection_error)
                )
            }

            ok == true -> {
                showMessage(successMessage)
            }

            else -> {
                val errorText = extractStringProperty(
                    response,
                    listOf("Error", "error", "Message", "message")
                )

                showMessage(
                    errorText?.takeIf { it.isNotBlank() }
                        ?: context.getString(R.string.snackbar_unknown_error)
                )
            }
        }
    }

    suspend fun sendCommand(
        command: String,
        successMessage: String,
        successStatus: String? = null
    ) {
        val response = withContext(Dispatchers.IO) {
            NetworkClient.send(
                context,
                activeIp,
                prefs.port,
                aesKey,
                tlsFingerprint,
                command,
                prefs
            )
        }

        if (extractBooleanProperty(response, listOf("Ok", "ok")) == true && successStatus != null) {
            pcStatus = successStatus
        }

        showNetworkResult(response, successMessage)
    }

    fun hasInternet(context: Context): Boolean {
        val connectivityManager =
            context.getSystemService(Context.CONNECTIVITY_SERVICE) as ConnectivityManager

        val network = connectivityManager.activeNetwork ?: return false

        val capabilities = connectivityManager.getNetworkCapabilities(network) ?: return false

        return capabilities.hasCapability(NetworkCapabilities.NET_CAPABILITY_INTERNET)
    }

    suspend fun probePcStatus(): String {
        if (activeIp.isBlank()) {
            return PcStatusOffline
        }

        return coroutineScope {
            val hostReachableDeferred = async(Dispatchers.IO) {
                HostReachability.isHostReachable(activeIp, HostProbeTimeoutMs)
            }

            val serviceAliveDeferred = async(Dispatchers.IO) {
                if (aesKey.isBlank() || tlsFingerprint.isBlank()) {
                    false
                } else {
                    val response = NetworkClient.send(
                        context,
                        activeIp,
                        prefs.port,
                        aesKey,
                        tlsFingerprint,
                        "STATUS",
                        prefs,
                        timeoutMs = ServiceProbeTimeoutMs
                    )

                    extractBooleanProperty(response, listOf("Ok", "ok")) == true
                }
            }

            val hostReachable = runCatching { hostReachableDeferred.await() }.getOrDefault(false)
            val serviceAlive = runCatching { serviceAliveDeferred.await() }.getOrDefault(false)

            when {
                serviceAlive -> PcStatusOnline
                hostReachable -> PcStatusReachable
                else -> PcStatusOffline
            }
        }
    }

    LaunchedEffect(activeIp, aesKey, tlsFingerprint, prefs.port) {
        if (activeIp.isBlank()) {
            pcStatus = PcStatusOffline
            return@LaunchedEffect
        }

        while (true) {
            val nextStatus = try {
                probePcStatus()
            } catch (_: Exception) {
                PcStatusOffline
            }

            pcStatus = nextStatus
            delay(
                when (nextStatus) {
                    PcStatusOnline -> 5000L
                    PcStatusReachable -> 3000L
                    else -> 2000L
                }
            )
        }
    }

    AppBackground {
        Scaffold(
            containerColor = Color.Transparent,
            snackbarHost = {
                SnackbarHost(
                    hostState = snackbarHostState,
                    modifier = Modifier
                        .padding(horizontal = 18.dp, vertical = 22.dp)
                        .navigationBarsPadding()
                ) { snackbarData ->
                    Surface(
                        shape = RoundedCornerShape(24.dp),
                        color = Color(0xFF161B24).copy(alpha = 0.96f),
                        border = BorderStroke(
                            1.dp,
                            Color.White.copy(alpha = 0.08f)
                        ),
                        shadowElevation = 10.dp
                    ) {
                        Row(
                            modifier = Modifier
                                .fillMaxWidth()
                                .padding(horizontal = 18.dp, vertical = 16.dp),
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            Box(
                                modifier = Modifier
                                    .size(10.dp)
                                    .background(
                                        Color(0xFF5EA1FF),
                                        CircleShape
                                    )
                            )

                            Spacer(
                                modifier = Modifier.width(14.dp)
                            )

                            Text(
                                text = snackbarData.visuals.message,
                                color = Color.White,
                                style = MaterialTheme.typography.bodyLarge
                            )
                        }
                    }
                }
            }
        ) { paddingValues ->
            Column(
                modifier = Modifier
                    .fillMaxSize()
                    .verticalScroll(rememberScrollState())
                    .padding(paddingValues)
                    .padding(horizontal = 24.dp)
                    .padding(top = 42.dp, bottom = 24.dp),
                verticalArrangement = Arrangement.spacedBy(14.dp)
            ) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    IconButton(
                        onClick = onBack
                    ) {
                        Icon(
                            imageVector = Icons.Rounded.ArrowBack,
                            contentDescription = null,
                            tint = Color.White
                        )
                    }

                    Spacer(modifier = Modifier.width(8.dp))

                    Text(
                        text = stringResource(R.string.control_title),
                        color = Color.White,
                        style = MaterialTheme.typography.headlineMedium,
                        modifier = Modifier.weight(1f)
                    )

                    Row(
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Box(
                            modifier = Modifier
                                .size(12.dp)
                                .background(
                                    when (pcStatus) {
                                        PcStatusOnline -> Color(0xFF4CAF50)
                                        PcStatusReachable,
                                        PcStatusBooting -> Color(0xFFFFB300)
                                        else -> Color(0xFFF44336)
                                    },
                                    CircleShape
                                )
                        )

                        Spacer(modifier = Modifier.width(10.dp))

                        Icon(
                            painter = painterResource(R.drawable.ic_pc_server),
                            contentDescription = null,
                            tint = Color.Unspecified,
                            modifier = Modifier.size(22.dp)
                        )
                    }
                }

                if (wolEnabled && mac.isNotBlank()) {
                    ControlActionCard(
                        title = stringResource(R.string.control_power_on),
                        icon = Icons.Rounded.PowerSettingsNew,
                        gradient = listOf(
                            Color(0xFF0E5A57),
                            Color(0xFF15806F)
                        ),
                        enabled = !isSending,
                        onClick = {
                            isSending = true
                            pcStatus = PcStatusBooting

                            scope.launch {
                                if (!hasInternet(context)) {
                                    showMessage(
                                        context.getString(R.string.snackbar_no_internet)
                                    )
                                    isSending = false
                                    return@launch
                                }

                                try {
                                    withContext(Dispatchers.IO) {
                                        if (useLocalIp && localIp.isNotBlank()) {
                                            sendWakeOnLan(
                                                mac = mac,
                                                host = localIp,
                                                port = 40000,
                                                broadcastMode = true
                                            )
                                        } else {
                                            sendWakeOnLan(
                                                mac = mac,
                                                host = externalIp,
                                                port = 40000,
                                                broadcastMode = false
                                            )
                                        }
                                    }

                                    showMessage(
                                        context.getString(R.string.snackbar_wol_sent)
                                    )
                                } catch (_: Exception) {
                                    showMessage(
                                        context.getString(R.string.snackbar_connection_error)
                                    )
                                }

                                isSending = false
                            }
                        }
                    )
                } else if (wolEnabled && mac.isBlank()) {
                    Text(
                        text = stringResource(R.string.control_link_first),
                        color = Color.Gray
                    )
                }

                ControlActionCard(
                    title = stringResource(R.string.control_lock),
                    icon = Icons.Rounded.Lock,
                    gradient = listOf(
                        Color(0xFF234E12),
                        Color(0xFF457A1A)
                    ),
                    enabled = true,
                    onClick = {
                        scope.launch {
                            sendCommand(
                                "LOCK",
                                context.getString(R.string.snackbar_lock_sent)
                            )
                        }
                    }
                )

                ControlActionCard(
                    title = stringResource(R.string.control_screen_off),
                    icon = Icons.Rounded.Monitor,
                    gradient = listOf(
                        Color(0xFF405D12),
                        Color(0xFF6D8D1D)
                    ),
                    enabled = true,
                    onClick = {
                        scope.launch {
                            sendCommand(
                                "SCREEN_OFF",
                                context.getString(R.string.snackbar_monitor_sent)
                            )
                        }
                    }
                )

                ControlActionCard(
                    title = stringResource(R.string.control_reboot),
                    icon = Icons.Rounded.RestartAlt,
                    gradient = listOf(
                        Color(0xFF0F3D8C),
                        Color(0xFF1857C7)
                    ),
                    enabled = true,
                    onClick = {
                        scope.launch {
                            sendCommand(
                                "REBOOT",
                                context.getString(R.string.snackbar_reboot_sent),
                                PcStatusBooting
                            )
                        }
                    }
                )

                ControlActionCard(
                    title = stringResource(R.string.control_shutdown),
                    icon = Icons.Rounded.PowerSettingsNew,
                    gradient = listOf(
                        Color(0xFF7B1212),
                        Color(0xFFB71C1C)
                    ),
                    enabled = true,
                    onClick = {
                        scope.launch {
                            sendCommand(
                                "SHUTDOWN",
                                context.getString(R.string.snackbar_shutdown_sent),
                                PcStatusOffline
                            )
                        }
                    }
                )

                Spacer(modifier = Modifier.height(2.dp))

                Text(
                    text = stringResource(R.string.control_timer),
                    color = Color.White,
                    style = MaterialTheme.typography.titleLarge
                )

                Surface(
                    modifier = Modifier.fillMaxWidth(),
                    shape = RoundedCornerShape(28.dp),
                    color = Color(0xFF14161B).copy(alpha = 0.92f),
                    border = BorderStroke(
                        1.dp,
                        Color.White.copy(alpha = 0.05f)
                    )
                ) {
                    Column(
                        modifier = Modifier.padding(18.dp),
                        verticalArrangement = Arrangement.spacedBy(16.dp)
                    ) {
                        OutlinedTextField(
                            value = minutes,
                            onValueChange = {
                                minutes = it.filter { char -> char.isDigit() }.take(3)
                            },
                            label = {
                                Text(stringResource(R.string.control_minutes))
                            },
                            modifier = Modifier.fillMaxWidth(),
                            singleLine = true,
                            keyboardOptions = KeyboardOptions(
                                keyboardType = KeyboardType.Number,
                                imeAction = ImeAction.Done
                            ),
                            shape = RoundedCornerShape(18.dp),
                            colors = OutlinedTextFieldDefaults.colors(
                                focusedBorderColor = Color(0xFF7FB3FF),
                                unfocusedBorderColor = Color.White.copy(alpha = 0.15f),
                                focusedTextColor = Color.White,
                                unfocusedTextColor = Color.White,
                                focusedLabelColor = Color(0xFF9CC2FF),
                                unfocusedLabelColor = Color.LightGray,
                                cursorColor = Color(0xFF9CC2FF)
                            )
                        )

                        Row(
                            modifier = Modifier.fillMaxWidth(),
                            horizontalArrangement = Arrangement.spacedBy(12.dp)
                        ) {
                            Button(
                                modifier = Modifier
                                    .weight(1f)
                                    .height(58.dp),
                                enabled = minutes.toIntOrNull() != null,
                                shape = RoundedCornerShape(20.dp),
                                colors = ButtonDefaults.buttonColors(
                                    containerColor = Color(0xFF314936),
                                    contentColor = Color.White
                                ),
                                onClick = {
                                    val m = minutes.toIntOrNull() ?: return@Button

                                    scope.launch {
                                        sendCommand(
                                            "SHUTDOWN:$m",
                                            context.getString(R.string.snackbar_timer_sent)
                                        )
                                    }
                                }
                            ) {
                                Icon(Icons.Default.Check, null)
                                Spacer(modifier = Modifier.width(8.dp))
                                Text(stringResource(R.string.timer_start))
                            }

                            Button(
                                modifier = Modifier
                                    .weight(1f)
                                    .height(58.dp),
                                shape = RoundedCornerShape(20.dp),
                                colors = ButtonDefaults.buttonColors(
                                    containerColor = Color(0xFF303540),
                                    contentColor = Color.White
                                ),
                                onClick = {
                                    scope.launch {
                                        sendCommand(
                                            "CANCEL",
                                            context.getString(R.string.snackbar_timer_cancelled)
                                        )
                                    }
                                }
                            ) {
                                Icon(Icons.Default.Close, null)
                                Spacer(modifier = Modifier.width(8.dp))
                                Text(stringResource(R.string.timer_cancel))
                            }
                        }
                    }
                }

                Spacer(modifier = Modifier.height(6.dp))

                Surface(
                    modifier = Modifier
                        .fillMaxWidth()
                        .height(58.dp),
                    shape = RoundedCornerShape(22.dp),
                    color = Color(0xFF11151C),
                    border = BorderStroke(
                        1.dp,
                        Color.White.copy(alpha = 0.08f)
                    ),
                    onClick = onBack
                ) {
                    Row(
                        modifier = Modifier.fillMaxSize(),
                        horizontalArrangement = Arrangement.Center,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Icon(
                            imageVector = Icons.Rounded.ArrowBack,
                            contentDescription = null,
                            tint = Color(0xFFBFD7FF),
                            modifier = Modifier.size(20.dp)
                        )

                        Spacer(modifier = Modifier.width(10.dp))

                        Text(
                            text = stringResource(R.string.control_back),
                            color = Color(0xFFBFD7FF),
                            style = MaterialTheme.typography.titleMedium
                        )
                    }
                }
            }
        }
    }
}

@Composable
private fun ControlActionCard(
    title: String,
    icon: ImageVector,
    gradient: List<Color>,
    enabled: Boolean,
    onClick: () -> Unit
) {
    Surface(
        modifier = Modifier
            .fillMaxWidth()
            .height(88.dp),
        shape = RoundedCornerShape(26.dp),
        color = Color.Transparent,
        onClick = onClick,
        enabled = enabled
    ) {
        Row(
            modifier = Modifier
                .fillMaxSize()
                .background(
                    brush = Brush.horizontalGradient(gradient),
                    shape = RoundedCornerShape(26.dp)
                )
                .padding(horizontal = 18.dp),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Box(
                modifier = Modifier
                    .size(54.dp)
                    .background(
                        Color.White.copy(alpha = 0.13f),
                        CircleShape
                    ),
                contentAlignment = Alignment.Center
            ) {
                Icon(
                    imageVector = icon,
                    contentDescription = null,
                    tint = Color.White,
                    modifier = Modifier.size(24.dp)
                )
            }

            Spacer(modifier = Modifier.width(16.dp))

            Text(
                text = title,
                color = Color.White,
                style = MaterialTheme.typography.titleLarge,
                modifier = Modifier.weight(1f)
            )
        }
    }
}

private fun hasInternet(context: Context): Boolean {
    val connectivityManager =
        context.getSystemService(Context.CONNECTIVITY_SERVICE) as ConnectivityManager

    val network = connectivityManager.activeNetwork ?: return false

    val capabilities = connectivityManager.getNetworkCapabilities(network) ?: return false

    return capabilities.hasCapability(NetworkCapabilities.NET_CAPABILITY_INTERNET)
}
