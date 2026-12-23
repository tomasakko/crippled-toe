import 'dart:async';

/// Collects the newest value per key from [source] and emits the whole map
/// at most once per [window], so a burst of updates costs one rebuild.
Stream<Map<K, V>> collectLatest<K, V>(
  Stream<V> source, {
  required K Function(V value) keyOf,
  required Duration window,
}) {
  final latest = <K, V>{};
  Timer? pendingEmit;
  StreamSubscription<V>? subscription;
  late final StreamController<Map<K, V>> controller;

  void emit() {
    pendingEmit = null;
    controller.add(Map.unmodifiable(latest));
  }

  controller = StreamController<Map<K, V>>(
    onListen: () => subscription = source.listen(
      (value) {
        latest[keyOf(value)] = value;
        pendingEmit ??= Timer(window, emit);
      },
      onError: (Object error, StackTrace stackTrace) {
        // The values before the error go first, or they would seem to come after it.
        if (pendingEmit != null) {
          pendingEmit!.cancel();
          emit();
        }
        controller.addError(error, stackTrace);
      },
      onDone: () {
        pendingEmit?.cancel();
        if (latest.isNotEmpty) emit();
        controller.close();
      },
    ),
    onCancel: () {
      pendingEmit?.cancel();
      return subscription?.cancel();
    },
  );
  return controller.stream;
}
