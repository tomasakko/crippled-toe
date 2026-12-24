import 'package:crippled_toe/features/guide/presentation/widgets/guide_sheet.dart';
import 'package:material_ui/material_ui.dart';
import 'package:widgetbook/widgetbook.dart' as wb;

/// The step-by-step guides' own widget; the first knob walks through the steps.
final guideFolder = wb.WidgetbookFolder(
  name: 'Guide',
  children: [
    wb.WidgetbookComponent(
      name: 'GuideSheet',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Sample steps',
          builder: (context) => GuideSheet(
            title: 'QUICK TOUR',
            steps: _steps,
            step: context.knobs.int.slider(
              label: 'Step',
              initialValue: 0,
              min: 0,
              max: _steps.length - 1,
            ),
            onStep: (_) {},
          ),
        ),
      ],
    ),
  ],
);

const _steps = [
  GuideStep(
    icon: Icons.waving_hand_outlined,
    title: 'Welcome!',
    body: 'The first step has a Skip button.',
  ),
  GuideStep(
    icon: Icons.add_alert_outlined,
    title: 'Try it',
    body: 'A step with something to try can be skipped on its own.',
    isOptional: true,
  ),
  GuideStep(
    icon: Icons.check_circle_outline,
    title: 'Done',
    body: 'The last step closes the guide.',
  ),
];
