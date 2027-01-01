// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

package com.leha.clipsheet.ui.theme

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color

val ObsidianBg = Color(0xFF09090B)
val ObsidianSurface = Color(0xFF121216)
val ObsidianSurfaceVariant = Color(0xFF18181D)
val ObsidianOutline = Color(0xFF27272C)
val PlatinumText = Color(0xFFFAFAFA)
val SilverText = Color(0xFFA1A1AA)
val EmeraldAccent = Color(0xFF10B981)
val EmeraldContainerDark = Color(0xFF064E3B)

val LightBg = Color(0xFFF8FAFC)
val LightSurface = Color(0xFFFFFFFF)
val LightSurfaceVariant = Color(0xFFF1F5F9)
val LightOutline = Color(0xFFE2E8F0)
val InkText = Color(0xFF0F172A)
val SlateText = Color(0xFF475569)

private val DarkPalette = darkColorScheme(
    primary = EmeraldAccent,
    onPrimary = Color.White,
    primaryContainer = EmeraldContainerDark,
    onPrimaryContainer = Color(0xFFA7F3D0),
    background = ObsidianBg,
    onBackground = PlatinumText,
    surface = ObsidianSurface,
    onSurface = PlatinumText,
    surfaceVariant = ObsidianSurfaceVariant,
    onSurfaceVariant = SilverText,
    outline = ObsidianOutline
)

private val LightPalette = lightColorScheme(
    primary = EmeraldAccent,
    onPrimary = Color.White,
    primaryContainer = Color(0xFFD1FAE5),
    onPrimaryContainer = Color(0xFF065F46),
    background = LightBg,
    onBackground = InkText,
    surface = LightSurface,
    onSurface = InkText,
    surfaceVariant = LightSurfaceVariant,
    onSurfaceVariant = SlateText,
    outline = LightOutline
)

@Composable
fun LehaClipSheetTheme(darkTheme: Boolean, content: @Composable () -> Unit) {
    MaterialTheme(
        colorScheme = if (darkTheme) DarkPalette else LightPalette,
        content = content
    )
}
