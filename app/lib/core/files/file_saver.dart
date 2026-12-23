import 'dart:typed_data';

import 'package:file_picker/file_picker.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

/// Lets the user save a file: a save dialog, or a download in the browser. False when they
/// cancelled; a browser doesn't tell, so there it is false too.
typedef FileSaver = Future<bool> Function(String fileName, String mimeType, Uint8List bytes);

/// Tests swap it for one that opens no dialog.
final fileSaverProvider = Provider<FileSaver>(
  (ref) =>
      (fileName, mimeType, bytes) async =>
          await FilePicker.saveFile(fileName: fileName, mimeType: mimeType, bytes: bytes) != null,
);
