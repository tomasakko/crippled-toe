import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';

import '../../alerts/presentation/alerts_guide.dart';
import '../data/guide_store.dart';
import '../domain/guide.dart';
import 'app_guide.dart';

final guideStoreProvider = Provider<GuideStore>((ref) => GuideStore());

/// Opens the app tour on the very first start, and the alerts guide the first time Alerts opens.
class FirstVisitGuides extends ConsumerStatefulWidget {
  const FirstVisitGuides({super.key, required this.isAlertsOpen, required this.child});

  final bool isAlertsOpen;
  final Widget child;

  @override
  ConsumerState<FirstVisitGuides> createState() => _FirstVisitGuidesState();
}

class _FirstVisitGuidesState extends ConsumerState<FirstVisitGuides> {
  var _isBusy = false;

  @override
  void initState() {
    super.initState();
    _showAfterThisFrame();
  }

  @override
  void didUpdateWidget(FirstVisitGuides oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (widget.isAlertsOpen && !oldWidget.isAlertsOpen) _showAfterThisFrame();
  }

  void _showAfterThisFrame() =>
      WidgetsBinding.instance.addPostFrameCallback((_) => unawaited(_showUnseen()));

  Future<void> _showUnseen() async {
    if (_isBusy || !mounted) return;
    _isBusy = true;
    await _showOnce(Guide.app, showAppGuide);
    if (mounted && widget.isAlertsOpen) await _showOnce(Guide.alerts, showAlertsGuide);
    _isBusy = false;
  }

  Future<void> _showOnce(Guide guide, Future<void> Function(BuildContext context) show) async {
    final store = ref.read(guideStoreProvider);
    if (await store.hasSeen(guide) || !mounted) return;
    await show(context);
    await store.markSeen(guide);
  }

  @override
  Widget build(BuildContext context) => widget.child;
}
