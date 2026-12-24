import 'package:crippled_toe/features/guide/data/guide_store.dart';
import 'package:crippled_toe/features/guide/domain/guide.dart';

/// Remembers seen guides for one test only.
class FakeGuideStore implements GuideStore {
  FakeGuideStore(Set<Guide> seen) : _seen = {...seen};

  final Set<Guide> _seen;

  @override
  Future<bool> hasSeen(Guide guide) async => _seen.contains(guide);

  @override
  Future<void> markSeen(Guide guide) async => _seen.add(guide);
}
