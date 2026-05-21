package com.pc.pcremotenet.hud.screens

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.KeyboardArrowRight
import androidx.compose.material.icons.rounded.Monitor
import androidx.compose.material.icons.rounded.Settings
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp
import com.pc.pcremotenet.R
import com.pc.pcremotenet.data.AppPrefs
import com.pc.pcremotenet.hud.ui.AppBackground
import com.pc.pcremotenet.hud.ui.GlassCard
import com.pc.pcremotenet.hud.ui.GlassTitle
import com.pc.pcremotenet.hud.ui.IconBubble
import androidx.compose.material3.CardDefaults
import androidx.compose.foundation.clickable
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.layout.Box
import androidx.compose.ui.Alignment
import androidx.compose.ui.res.stringResource

@Composable
fun HomeScreen(
    prefs: AppPrefs,
    onOpenSettings: () -> Unit,
    onOpenControl: () -> Unit
) {
    val externalIp by prefs.externalIp.collectAsState()
    val pcName by prefs.pcName.collectAsState()

    val isLinked = externalIp.isNotBlank()

    AppBackground {
        Column(
            modifier = Modifier
                .fillMaxSize()
                .verticalScroll(rememberScrollState())
                .padding(horizontal = 24.dp)
                .padding(top = 70.dp, bottom = 24.dp),
            verticalArrangement = Arrangement.spacedBy(22.dp)
        ) {
            GlassTitle(stringResource(R.string.home_title))

            GlassCard(
                onClick = {
                    if (isLinked) onOpenControl()
                }
            ) {
                IconBubble(
                    icon = Icons.Rounded.Monitor,
                    background = Color(0xFF121A2D),
                    tint = Color(0xFF6EA8FF)
                )

                Spacer(modifier = Modifier.width(18.dp))

                Column(
                    modifier = Modifier.weight(1f)
                ) {
                    Text(
                        text = if (isLinked) pcName else stringResource(R.string.home_pc_not_linked),
                        color = Color.White,
                        style = MaterialTheme.typography.headlineSmall
                    )

                    if (isLinked) {
                        Spacer(modifier = Modifier.height(4.dp))
                        Text(
                            text = stringResource(R.string.home_tap_to_control),
                            color = Color.LightGray
                        )
                    }
                }

                Icon(
                    imageVector = Icons.AutoMirrored.Rounded.KeyboardArrowRight,
                    contentDescription = null,
                    tint = Color(0xFF6EA8FF)
                )
            }

            GlassCard(onClick = onOpenSettings) {
                IconBubble(
                    icon = Icons.Rounded.Settings,
                    background = Color(0xFF161B28),
                    tint = Color(0xFF7AA2FF)
                )

                Spacer(modifier = Modifier.width(18.dp))

                Text(
                    text = stringResource(R.string.settings_title),
                    color = Color(0xFF9BB7FF),
                    style = MaterialTheme.typography.headlineSmall,
                    modifier = Modifier.weight(1f)
                )

                Icon(
                    imageVector = Icons.AutoMirrored.Rounded.KeyboardArrowRight,
                    contentDescription = null,
                    tint = Color(0xFF7AA2FF)
                )
            }
        }
    }
}