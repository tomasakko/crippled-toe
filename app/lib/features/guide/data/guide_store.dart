import 'package:shared_preferences/shared_preferences.dart';

import '../domain/guide.dart';

/// Remembers on this device which guides the user has already had.
class GuideStore {
  static String _key(Guide guide) => 'guide.seen.${guide.name}';

  /// A broken store counts as seen: no guide beats the same guide on every start.
  Future<bool> hasSeen(Guide guide) async {
    try {
      return (await SharedPreferences.getInstance()).getBool(_key(guide)) ?? false;
    } on Object {
      return true;
    }
  }

  Future<void> markSeen(Guide guide) async {
    try {
      await (await SharedPreferences.getInstance()).setBool(_key(guide), true);
    } on Object {
      // Not remembered, so the guide shows once more on the next start.
    }
  }
}
