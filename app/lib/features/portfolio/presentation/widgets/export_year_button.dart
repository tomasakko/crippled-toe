import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/files/file_saver.dart';
import '../portfolio_providers.dart';

/// Saves a year as an Excel file: the wallet at the start and end, and every trade.
class ExportYearButton extends ConsumerStatefulWidget {
  const ExportYearButton({super.key, required this.year});

  final int year;

  @override
  ConsumerState<ExportYearButton> createState() => _ExportYearButtonState();
}

class _ExportYearButtonState extends ConsumerState<ExportYearButton> {
  static const _excelType = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet';
  static const _contents =
      'With your wallet at the start and end of the year, for your tax return. Not tax advice.';

  bool _isBusy = false;
  bool _isSaved = false;
  String? _error;

  Future<void> _export() async {
    setState(() {
      _isBusy = true;
      _isSaved = false;
      _error = null;
    });
    var isSaved = false;
    String? error;
    try {
      final file = await ref.read(portfolioRepositoryProvider).exportTradeYear(widget.year);
      // The sheet may be closed by now; then nobody is waiting for a save dialog.
      if (!mounted) return;
      isSaved = await ref.read(fileSaverProvider)(
        'crippled-toe-${widget.year}.xlsx',
        _excelType,
        file,
      );
    } on Exception catch (e) {
      error = '$e';
    }
    if (!mounted) return;
    setState(() {
      _isBusy = false;
      _isSaved = isSaved;
      _error = error;
    });
  }

  @override
  Widget build(BuildContext context) {
    final error = _error;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        FilledButton(
          key: const Key('export-year'),
          onPressed: _isBusy ? null : _export,
          child: Text(_isBusy ? 'Making the file…' : 'Save ${widget.year} as Excel file'),
        ),
        const SizedBox(height: Tokens.space3),
        if (error != null)
          SuiteNotice(text: error)
        else
          Text(
            _isSaved ? 'Saved.' : _contents,
            key: const Key('export-note'),
            style: Theme.of(context).textTheme.bodySmall,
          ),
      ],
    );
  }
}
