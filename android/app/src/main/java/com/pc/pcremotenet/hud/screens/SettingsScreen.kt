package com.pc.pcremotenet.hud.screens

import android.Manifest
import android.widget.Toast
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.ArrowBack
import androidx.compose.material.icons.automirrored.rounded.KeyboardArrowRight
import androidx.compose.material.icons.rounded.Language
import androidx.compose.material.icons.rounded.Monitor
import androidx.compose.material.icons.rounded.QrCodeScanner
import androidx.compose.material.icons.rounded.Router
import androidx.compose.material.icons.rounded.Save
import androidx.compose.material.icons.rounded.Wifi
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Surface
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TextFieldDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.pc.pcremotenet.R
import com.pc.pcremotenet.data.AppPrefs
import com.pc.pcremotenet.hud.ui.AppBackground
import com.pc.pcremotenet.hud.ui.GlassCard
import com.pc.pcremotenet.hud.ui.GlassTitle
import com.pc.pcremotenet.hud.ui.IconBubble
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
@Composable
fun SettingsScreen(
    prefs: AppPrefs,
    onBack: () -> Unit,
    onOpenQr: () -> Unit,
    onOpenInstruction: () -> Unit
) {
    val externalIp by prefs.externalIp.collectAsState()
    val wolEnabled by prefs.wolEnabled.collectAsState()
    val pcName by prefs.pcName.collectAsState()
    val localIp by prefs.localIp.collectAsState()
    val useLocalIp by prefs.useLocalIp.collectAsState()
    val context = LocalContext.current

    var editedExternalIp by remember { mutableStateOf(externalIp) }
    var editedLocalIp by remember { mutableStateOf(localIp) }
    var editedPcName by remember { mutableStateOf(pcName) }

    LaunchedEffect(externalIp) {
        editedExternalIp = externalIp
    }

    LaunchedEffect(localIp) {
        editedLocalIp = localIp
    }

    LaunchedEffect(pcName) {
        editedPcName = pcName
    }

    val permissionLauncher =
        rememberLauncherForActivityResult(
            ActivityResultContracts.RequestPermission()
        ) { granted ->
            if (granted) {
                onOpenQr()
            } else {
                Toast.makeText(
                    context,
                    context.getString(R.string.toast_camera_permission_required),
                    Toast.LENGTH_SHORT
                ).show()
            }
        }

    AppBackground {
        Column(
            modifier = Modifier
                .fillMaxSize()
                .verticalScroll(rememberScrollState())
                .padding(horizontal = 24.dp)
                .padding(top = 40.dp, bottom = 24.dp),
            verticalArrangement = Arrangement.spacedBy(18.dp)
        ) {
            Row(
                verticalAlignment = Alignment.CenterVertically
            ) {
                IconButton(
                    onClick = onBack
                ) {
                    Icon(
                        imageVector = Icons.AutoMirrored.Rounded.ArrowBack,
                        contentDescription = null,
                        tint = Color.White
                    )
                }

                Spacer(modifier = Modifier.width(8.dp))

                GlassTitle(stringResource(R.string.settings_title))
            }

            GlassCard(
                onClick = {
                    permissionLauncher.launch(Manifest.permission.CAMERA)
                }
            ) {
                IconBubble(
                    icon = Icons.Rounded.QrCodeScanner,
                    background = Color(0xFF162033),
                    tint = Color(0xFF8FB4FF)
                )

                Spacer(modifier = Modifier.width(18.dp))

                Text(
                    text = stringResource(R.string.settings_bind_pc_qr),
                    color = Color(0xFF9BB7FF),
                    style = MaterialTheme.typography.headlineSmall,
                    modifier = Modifier.weight(1f)
                )

                Icon(
                    imageVector = Icons.AutoMirrored.Rounded.KeyboardArrowRight,
                    contentDescription = null,
                    tint = Color(0xFF9BB7FF)
                )
            }

            SettingInputCard(
                title = stringResource(R.string.settings_external_ip),
                value = editedExternalIp,
                onValueChange = { editedExternalIp = it },
                icon = Icons.Rounded.Language
            )

            if (
                !isPublicIp(editedExternalIp) &&
                !isDomain(editedExternalIp) &&
                editedExternalIp.isNotBlank()
            ) {
                Text(
                    text = stringResource(R.string.settings_public_ip_hint),
                    color = Color(0xFF64B5F6),
                    style = MaterialTheme.typography.bodySmall,
                    modifier = Modifier.padding(start = 4.dp, top = 2.dp)
                )
            }

            SettingInputCard(
                title = stringResource(R.string.settings_local_ip),
                value = editedLocalIp,
                onValueChange = { editedLocalIp = it },
                icon = Icons.Rounded.Wifi
            )

            SettingInputCard(
                title = stringResource(R.string.settings_pc_name),
                value = editedPcName,
                onValueChange = { editedPcName = it },
                icon = Icons.Rounded.Monitor
            )

            GlassCard {
                Column {
                    SettingSwitchRow(
                        title = stringResource(R.string.settings_use_local_network),
                        checked = useLocalIp,
                        onCheckedChange = {
                            prefs.setUseLocalIp(it)
                        }
                    )

                    Spacer(modifier = Modifier.height(20.dp))

                    SettingSwitchRow(
                        title = stringResource(R.string.settings_wol),
                        checked = wolEnabled,
                        onCheckedChange = {
                            prefs.setWolEnabled(it)
                        }
                    )
                }
            }

            GlassCard(
                onClick = onOpenInstruction
            ) {
                IconBubble(
                    icon = Icons.Rounded.Router,
                    background = Color(0xFF1B2230),
                    tint = Color(0xFF8FB4FF)
                )

                Spacer(modifier = Modifier.width(18.dp))

                Text(
                    text = stringResource(R.string.settings_instruction),
                    color = Color.White,
                    style = MaterialTheme.typography.headlineSmall,
                    modifier = Modifier.weight(1f)
                )

                Icon(
                    imageVector = Icons.AutoMirrored.Rounded.KeyboardArrowRight,
                    contentDescription = null,
                    tint = Color.White
                )
            }

            Button(
                modifier = Modifier
                    .fillMaxWidth()
                    .height(64.dp),
                shape = RoundedCornerShape(24.dp),
                colors = ButtonDefaults.buttonColors(
                    containerColor = Color(0xFF9FCCFF),
                    contentColor = Color.Black
                ),
                onClick = {
                    prefs.setExternalIp(editedExternalIp)
                    prefs.setLocalIp(editedLocalIp)
                    prefs.setPcName(editedPcName)
                    onBack()
                }
            ) {
                Icon(Icons.Rounded.Save, contentDescription = null)
                Spacer(modifier = Modifier.width(10.dp))
                Text(
                    text = stringResource(R.string.settings_save),
                    style = MaterialTheme.typography.titleMedium
                )
            }
        }
    }
}

@Composable
private fun SettingInputCard(
    title: String,
    value: String,
    onValueChange: (String) -> Unit,
    icon: androidx.compose.ui.graphics.vector.ImageVector
) {
    GlassCard {
        IconBubble(
            icon = icon,
            background = Color(0xFF1A2130),
            tint = Color(0xFF8FB4FF)
        )

        Spacer(modifier = Modifier.width(18.dp))

        Column(
            modifier = Modifier.weight(1f)
        ) {
            Text(
                text = title,
                color = Color.LightGray,
                style = MaterialTheme.typography.bodyMedium
            )

            Spacer(modifier = Modifier.height(6.dp))

            OutlinedTextField(
                value = value,
                onValueChange = onValueChange,
                modifier = Modifier.fillMaxWidth(),
                singleLine = true,
                colors = TextFieldDefaults.colors(
                    focusedContainerColor = Color.Transparent,
                    unfocusedContainerColor = Color.Transparent,
                    disabledContainerColor = Color.Transparent,
                    focusedIndicatorColor = Color.Transparent,
                    unfocusedIndicatorColor = Color.Transparent,
                    focusedTextColor = Color.White,
                    unfocusedTextColor = Color.White,
                    focusedLabelColor = Color(0xFF9BB7FF),
                    unfocusedLabelColor = Color(0xFF9BB7FF),
                    cursorColor = Color(0xFF9BB7FF)
                )
            )
        }
    }
}

@Composable
private fun SettingSwitchRow(
    title: String,
    checked: Boolean,
    onCheckedChange: (Boolean) -> Unit
) {
    Row(
        modifier = Modifier.fillMaxWidth(),
        verticalAlignment = Alignment.CenterVertically
    ) {
        Text(
            text = title,
            color = Color.White,
            style = MaterialTheme.typography.titleMedium,
            modifier = Modifier.weight(1f)
        )

        Switch(
            checked = checked,
            onCheckedChange = onCheckedChange
        )
    }
}

fun isPublicIp(ip: String): Boolean {
    if (ip.isBlank()) return false

    val parts = ip.split(".")
    if (parts.size != 4) return false

    val a = parts[0].toIntOrNull() ?: return false
    val b = parts[1].toIntOrNull() ?: return false

    if (a == 10) return false
    if (a == 127) return false
    if (a == 169 && b == 254) return false
    if (a == 192 && b == 168) return false
    if (a == 172 && b in 16..31) return false
    if (a == 100 && b in 64..127) return false

    if (ip == "0.0.0.0") return false
    if (ip == "255.255.255.255") return false

    return true
}

fun isDomain(input: String): Boolean {
    return input.contains(".") && input.any { it.isLetter() }
}