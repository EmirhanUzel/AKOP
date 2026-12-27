import 'package:flutter/widgets.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/config/api_config.dart';
import '../../auth/application/auth_controller.dart';
import '../data/work_order_repository.dart';
import '../domain/work_order.dart';

final workOrderRepositoryProvider = Provider<WorkOrderRepository>(
  (ref) => ApiWorkOrderRepository(ref.watch(apiDioProvider), workOrderApiBaseUrl, reportApiBaseUrl),
);

/// Anlık bildirim yok: uygulama öne gelince görevler yeniden istenir.
void _refreshOnResume(Ref ref) {
  final listener = AppLifecycleListener(onResume: ref.invalidateSelf);
  ref.onDispose(listener.dispose);
}

final myWorkOrdersProvider = FutureProvider.autoDispose<List<WorkOrder>>(
  (ref) {
    _refreshOnResume(ref);
    return ref.watch(workOrderRepositoryProvider).mine();
  },
  retry: (_, _) => null,
);

final workOrderDetailProvider = FutureProvider.autoDispose.family<WorkOrder, String>(
  (ref, id) {
    _refreshOnResume(ref);
    return ref.watch(workOrderRepositoryProvider).byId(id);
  },
  retry: (_, _) => null,
);

final workPlaceProvider = FutureProvider.autoDispose.family<WorkPlace?, String>(
  (ref, reportId) => ref.watch(workOrderRepositoryProvider).place(reportId),
  retry: (_, _) => null,
);
