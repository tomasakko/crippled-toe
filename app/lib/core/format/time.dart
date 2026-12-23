const _months = [
  'Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', //
  'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec',
];

/// Day and local time, for lists within one year: `3 Mar, 09:05`.
String formatDayAndTime(DateTime moment) {
  final local = moment.toLocal();
  String twoDigits(int value) => value.toString().padLeft(2, '0');
  return '${local.day} ${_months[local.month - 1]}, '
      '${twoDigits(local.hour)}:${twoDigits(local.minute)}';
}

/// "just now", "2 min ago", "3 h ago", "2 days ago".
String formatAgo(DateTime then, DateTime now) {
  final d = now.difference(then);
  if (d.inMinutes < 1) return 'just now';
  if (d.inHours < 1) return '${d.inMinutes} min ago';
  if (d.inDays < 1) return '${d.inHours} h ago';
  return d.inDays == 1 ? '1 day ago' : '${d.inDays} days ago';
}
