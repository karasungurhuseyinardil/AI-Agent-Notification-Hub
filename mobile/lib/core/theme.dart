import 'package:flutter/material.dart';

/// Web paneliyle aynı renkler. Durum renkleri yalnızca durum anlatır; süs olarak kullanılmaz.
abstract final class AtnColors {
  static const background = Color(0xFF090D16);
  static const surface = Color(0xFF0F1626);
  static const surfaceRaised = Color(0xFF172033);
  static const line = Color(0xFF253047);

  static const text = Color(0xFFF1F5F9);
  static const textMuted = Color(0xFF94A3B8);

  static const primary = Color(0xFF1F8FFF);

  static const running = Color(0xFF60A5FA);
  static const waiting = Color(0xFFFBBF24);
  static const succeeded = Color(0xFF34D399);
  static const failed = Color(0xFFF87171);
  static const timedOut = Color(0xFFFB923C);
  static const interrupted = Color(0xFFA78BFA);
  static const neutral = Color(0xFF94A3B8);
}

/// Boşluk ölçeği; ekranlar bunun dışında değer kullanmaz.
abstract final class Gap {
  static const double xs = 4;
  static const double sm = 8;
  static const double md = 12;
  static const double lg = 16;
  static const double xl = 24;
  static const double xxl = 32;
}

const _tabular = [FontFeature.tabularFigures()];

ThemeData buildAtnTheme() {
  const scheme = ColorScheme.dark(
    primary: AtnColors.primary,
    onPrimary: Color(0xFF04101F),
    secondary: AtnColors.primary,
    onSecondary: Color(0xFF04101F),
    surface: AtnColors.background,
    onSurface: AtnColors.text,
    onSurfaceVariant: AtnColors.textMuted,
    surfaceContainer: AtnColors.surface,
    surfaceContainerHigh: AtnColors.surfaceRaised,
    outline: AtnColors.line,
    outlineVariant: AtnColors.line,
    error: AtnColors.failed,
    onError: Color(0xFF1F0505),
  );

  final base = ThemeData(colorScheme: scheme, scaffoldBackgroundColor: AtnColors.background);
  final text = base.textTheme
      .copyWith(
        headlineMedium: const TextStyle(fontSize: 28, height: 1.2, fontWeight: FontWeight.w700, letterSpacing: -0.6),
        titleLarge: const TextStyle(fontSize: 21, height: 1.3, fontWeight: FontWeight.w700, letterSpacing: -0.3),
        titleMedium: const TextStyle(fontSize: 15, height: 1.35, fontWeight: FontWeight.w600, letterSpacing: 0),
        titleSmall: const TextStyle(fontSize: 13, height: 1.35, fontWeight: FontWeight.w600, letterSpacing: 0),
        bodyLarge: const TextStyle(fontSize: 15, height: 1.5, letterSpacing: 0),
        bodyMedium: const TextStyle(fontSize: 14, height: 1.45, letterSpacing: 0),
        bodySmall: const TextStyle(fontSize: 12.5, height: 1.4, letterSpacing: 0, fontFeatures: _tabular),
        labelLarge: const TextStyle(fontSize: 14, fontWeight: FontWeight.w600),
      )
      .apply(bodyColor: AtnColors.text, displayColor: AtnColors.text);

  final radius = BorderRadius.circular(12);

  return base.copyWith(
    textTheme: text,
    dividerTheme: const DividerThemeData(color: AtnColors.line, thickness: 1, space: 1),
    appBarTheme: AppBarTheme(
      backgroundColor: AtnColors.background,
      surfaceTintColor: Colors.transparent,
      centerTitle: false,
      titleTextStyle: text.titleLarge,
    ),
    navigationBarTheme: NavigationBarThemeData(
      backgroundColor: AtnColors.surface,
      surfaceTintColor: Colors.transparent,
      indicatorColor: AtnColors.primary.withValues(alpha: 0.18),
      height: 68,
      iconTheme: WidgetStateProperty.resolveWith(
        (states) => IconThemeData(
          size: 23,
          color: states.contains(WidgetState.selected) ? AtnColors.primary : AtnColors.textMuted,
        ),
      ),
      labelTextStyle: WidgetStateProperty.resolveWith(
        (states) => TextStyle(
          fontSize: 12,
          fontWeight: FontWeight.w600,
          color: states.contains(WidgetState.selected) ? AtnColors.text : AtnColors.textMuted,
        ),
      ),
    ),
    inputDecorationTheme: InputDecorationTheme(
      filled: true,
      fillColor: AtnColors.surface,
      hintStyle: const TextStyle(color: AtnColors.textMuted),
      labelStyle: const TextStyle(color: AtnColors.textMuted),
      contentPadding: const EdgeInsets.symmetric(horizontal: Gap.lg, vertical: 14),
      border: OutlineInputBorder(
        borderRadius: radius,
        borderSide: const BorderSide(color: AtnColors.line),
      ),
      enabledBorder: OutlineInputBorder(
        borderRadius: radius,
        borderSide: const BorderSide(color: AtnColors.line),
      ),
      focusedBorder: OutlineInputBorder(
        borderRadius: radius,
        borderSide: const BorderSide(color: AtnColors.primary, width: 1.5),
      ),
    ),
    filledButtonTheme: FilledButtonThemeData(
      style: FilledButton.styleFrom(
        minimumSize: const Size(64, 50),
        shape: RoundedRectangleBorder(borderRadius: radius),
        textStyle: text.labelLarge,
      ),
    ),
    outlinedButtonTheme: OutlinedButtonThemeData(
      style: OutlinedButton.styleFrom(
        minimumSize: const Size(64, 48),
        foregroundColor: AtnColors.text,
        side: const BorderSide(color: AtnColors.line),
        shape: RoundedRectangleBorder(borderRadius: radius),
        textStyle: text.labelLarge,
      ),
    ),
    // Seçili parça dolu mavi değil: ekranda tek dolu mavi, ana düğme olsun.
    segmentedButtonTheme: SegmentedButtonThemeData(
      style: SegmentedButton.styleFrom(
        foregroundColor: AtnColors.textMuted,
        selectedForegroundColor: AtnColors.text,
        selectedBackgroundColor: AtnColors.surfaceRaised,
        side: const BorderSide(color: AtnColors.line),
        textStyle: text.labelLarge,
        minimumSize: const Size(0, 48),
      ),
    ),
    chipTheme: ChipThemeData(
      backgroundColor: AtnColors.surface,
      selectedColor: AtnColors.primary.withValues(alpha: 0.2),
      side: const BorderSide(color: AtnColors.line),
      shape: const StadiumBorder(),
      showCheckmark: false,
      labelStyle: text.titleSmall,
      padding: const EdgeInsets.symmetric(horizontal: Gap.sm, vertical: Gap.sm),
    ),
    dialogTheme: const DialogThemeData(backgroundColor: AtnColors.surfaceRaised, surfaceTintColor: Colors.transparent),
    snackBarTheme: SnackBarThemeData(
      backgroundColor: AtnColors.surfaceRaised,
      contentTextStyle: text.bodyMedium,
      behavior: SnackBarBehavior.floating,
      shape: RoundedRectangleBorder(borderRadius: radius),
    ),
  );
}
