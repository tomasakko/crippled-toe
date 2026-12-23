/// Whether fired alerts reach this device when the app is closed, and if not, what is in the way.
enum PushStatus {
  on,

  /// The browser may be asked for permission, but only from a tap.
  needsPermission,

  /// The user said no; only the device's own settings can undo that.
  blocked,

  /// iPhone and iPad allow push only for a web app on the Home Screen.
  needsHomeScreen,

  /// Allowed, but subscribing or telling the backend went wrong.
  failed,

  /// This device or the backend's setup has no push.
  unavailable,
}
