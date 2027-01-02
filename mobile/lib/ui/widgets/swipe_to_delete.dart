import 'package:flutter/gestures.dart';
import 'package:flutter/material.dart';
import 'package:flutter/semantics.dart';

import '../../core/theme.dart';

/// Sola kaydırınca sağında silme düğmesi açılan satır.
///
/// Kapalıyken yalnızca sola çekişi alır; sağa çekiş üstteki sayfa geçişine kalır.
class SwipeToDelete extends StatefulWidget {
  const SwipeToDelete({required this.id, required this.openId, required this.onDelete, required this.child, super.key});

  final String id;

  /// Açık satırın kimliği; listede aynı anda tek satır açık kalır.
  final ValueNotifier<String?> openId;
  final VoidCallback onDelete;
  final Widget child;

  @override
  State<SwipeToDelete> createState() => _SwipeToDeleteState();
}

class _SwipeToDeleteState extends State<SwipeToDelete> with SingleTickerProviderStateMixin {
  static const _width = 64.0;

  late final AnimationController _reveal = AnimationController(
    vsync: this,
    duration: const Duration(milliseconds: 180),
  );

  @override
  void initState() {
    super.initState();
    widget.openId.addListener(_closeIfOther);
  }

  @override
  void dispose() {
    widget.openId.removeListener(_closeIfOther);
    _reveal.dispose();
    super.dispose();
  }

  void _closeIfOther() {
    if (widget.openId.value != widget.id) {
      _reveal.reverse();
    }
  }

  void _settle(DragEndDetails details) {
    final velocity = details.primaryVelocity ?? 0;
    final open = velocity.abs() > 300 ? velocity < 0 : _reveal.value > 0.5;
    if (open) {
      widget.openId.value = widget.id;
      _reveal.forward();
    } else {
      _close();
    }
  }

  void _close() {
    if (widget.openId.value == widget.id) {
      widget.openId.value = null;
    }
    _reveal.reverse();
  }

  @override
  Widget build(BuildContext context) => Semantics(
    customSemanticsActions: {const CustomSemanticsAction(label: 'Sil'): widget.onDelete},
    child: RawGestureDetector(
      gestures: {
        _RevealDragRecognizer: GestureRecognizerFactoryWithHandlers<_RevealDragRecognizer>(
          () => _RevealDragRecognizer(isOpen: () => !_reveal.isDismissed),
          (recognizer) => recognizer
            ..gestureSettings = MediaQuery.maybeGestureSettingsOf(context)
            ..onUpdate = ((details) => _reveal.value -= details.primaryDelta! / _width)
            ..onEnd = _settle
            ..onCancel = (() => _reveal.value > 0.5 ? _reveal.forward() : _reveal.reverse()),
        ),
      },
      child: AnimatedBuilder(
        animation: _reveal,
        child: widget.child,
        builder: (context, child) => Stack(
          children: [
            if (!_reveal.isDismissed)
              Positioned(
                right: 0,
                top: 0,
                bottom: 0,
                width: _width,
                child: Center(
                  child: IconButton(
                    onPressed: widget.onDelete,
                    icon: const Icon(Icons.delete_outline, color: AtnColors.failed),
                    tooltip: 'Bildirimi sil',
                  ),
                ),
              ),
            Transform.translate(
              offset: Offset(-_reveal.value * _width, 0),
              // Açık satıra dokunmak görevi açmaz, satırı kapatır.
              child: GestureDetector(
                behavior: HitTestBehavior.opaque,
                onTap: _reveal.isDismissed ? null : _close,
                child: AbsorbPointer(absorbing: !_reveal.isDismissed, child: child),
              ),
            ),
          ],
        ),
      ),
    ),
  );
}

class _RevealDragRecognizer extends HorizontalDragGestureRecognizer {
  _RevealDragRecognizer({required this.isOpen});

  final bool Function() isOpen;

  @override
  bool hasSufficientGlobalDistanceToAccept(PointerDeviceKind pointerDeviceKind, double? deviceTouchSlop) =>
      (isOpen() || globalDistanceMoved < 0) &&
      super.hasSufficientGlobalDistanceToAccept(pointerDeviceKind, deviceTouchSlop);
}
