import 'package:flutter/material.dart';

import '../../core/format.dart';
import '../../core/theme.dart';
import '../../state/data_providers.dart';
import 'states.dart';

/// Güne göre başlıklanan, sona yaklaşınca devamını isteyen liste.
class PagedDayList<T> extends StatelessWidget {
  const PagedDayList({
    required this.state,
    required this.dateOf,
    required this.itemBuilder,
    required this.onRefresh,
    required this.onLoadMore,
    required this.empty,
    super.key,
  });

  final PagedState<T> state;
  final DateTime Function(T item) dateOf;
  final Widget Function(T item) itemBuilder;
  final Future<void> Function() onRefresh;
  final VoidCallback onLoadMore;
  final Widget empty;

  @override
  Widget build(BuildContext context) {
    final items = state.items;

    return RefreshIndicator(
      onRefresh: onRefresh,
      child: NotificationListener<ScrollNotification>(
        onNotification: (notification) {
          if (notification.metrics.extentAfter < 600 && !state.loadMoreFailed) {
            onLoadMore();
          }
          return false;
        },
        child: items.isEmpty
            // Boşken de çekip yenilenebilsin.
            ? LayoutBuilder(
                builder: (context, constraints) => SingleChildScrollView(
                  physics: const AlwaysScrollableScrollPhysics(),
                  child: SizedBox(height: constraints.maxHeight, child: empty),
                ),
              )
            : ListView.builder(
                physics: const AlwaysScrollableScrollPhysics(),
                padding: const EdgeInsets.only(bottom: Gap.xl),
                itemCount: items.length + 1,
                itemBuilder: (context, index) {
                  if (index == items.length) {
                    return _footer();
                  }
                  final item = items[index];
                  final day = formatDay(dateOf(item));
                  final startsDay = index == 0 || formatDay(dateOf(items[index - 1])) != day;

                  return Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [if (startsDay) SectionHeader(day) else const Divider(indent: 50), itemBuilder(item)],
                  );
                },
              ),
      ),
    );
  }

  Widget _footer() {
    if (state.loadMoreFailed) {
      return Padding(
        padding: const EdgeInsets.all(Gap.lg),
        child: OutlinedButton(onPressed: onLoadMore, child: const Text('Devamını yükle')),
      );
    }
    if (state.hasNext) {
      return const Padding(
        padding: EdgeInsets.all(Gap.xl),
        child: Center(child: CircularProgressIndicator()),
      );
    }
    return const SizedBox.shrink();
  }
}
