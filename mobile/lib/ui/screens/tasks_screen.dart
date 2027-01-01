import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/theme.dart';
import '../../state/data_providers.dart';
import '../widgets/paged_list.dart';
import '../widgets/states.dart';
import '../widgets/task_row.dart';

class TasksScreen extends ConsumerStatefulWidget {
  const TasksScreen({super.key});

  @override
  ConsumerState<TasksScreen> createState() => _TasksScreenState();
}

class _TasksScreenState extends ConsumerState<TasksScreen> {
  final _searchController = TextEditingController();
  Timer? _searchDelay;
  TaskQuery _query = (filter: TaskFilter.all, search: '');

  @override
  void dispose() {
    _searchDelay?.cancel();
    _searchController.dispose();
    super.dispose();
  }

  void _searchChanged(String value) {
    _searchDelay?.cancel();
    _searchDelay = Timer(const Duration(milliseconds: 350), () {
      setState(() => _query = (filter: _query.filter, search: value.trim()));
    });
  }

  void _clearSearch() {
    _searchDelay?.cancel();
    _searchController.clear();
    setState(() => _query = (filter: _query.filter, search: ''));
  }

  @override
  Widget build(BuildContext context) {
    final provider = tasksProvider(_query);

    return Column(
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(Gap.lg, Gap.lg, Gap.lg, Gap.md),
          child: ValueListenableBuilder(
            valueListenable: _searchController,
            builder: (context, value, _) => TextField(
              controller: _searchController,
              onChanged: _searchChanged,
              textInputAction: TextInputAction.search,
              decoration: InputDecoration(
                hintText: 'Görevlerde ara',
                prefixIcon: const Icon(Icons.search, color: AtnColors.textMuted),
                suffixIcon: value.text.isEmpty
                    ? null
                    : IconButton(onPressed: _clearSearch, icon: const Icon(Icons.close), tooltip: 'Aramayı temizle'),
              ),
            ),
          ),
        ),
        SingleChildScrollView(
          scrollDirection: Axis.horizontal,
          padding: const EdgeInsets.symmetric(horizontal: Gap.lg),
          child: Row(
            children: [
              for (final filter in TaskFilter.values)
                Padding(
                  padding: const EdgeInsets.only(right: Gap.sm),
                  child: ChoiceChip(
                    label: Text(filter.label),
                    selected: _query.filter == filter,
                    onSelected: (_) => setState(() => _query = (filter: filter, search: _query.search)),
                  ),
                ),
            ],
          ),
        ),
        const SizedBox(height: Gap.sm),
        Expanded(
          child: AsyncBody(
            value: ref.watch(provider),
            onRetry: () => ref.invalidate(provider),
            builder: (state) => Column(
              children: [
                if (state.offline) const OfflineNotice('Sunucuya ulaşılamıyor. Son alınan liste gösteriliyor.'),
                Expanded(
                  child: PagedDayList(
                    state: state,
                    dateOf: (task) => task.startedAt,
                    itemBuilder: TaskRow.new,
                    onRefresh: ref.read(provider.notifier).refresh,
                    onLoadMore: ref.read(provider.notifier).loadMore,
                    empty: _query == (filter: TaskFilter.all, search: '')
                        ? const MessageView(
                            icon: Icons.inbox_outlined,
                            title: 'Henüz görev yok',
                            detail: 'Bilgisayarında bir agent çalıştırdığında burada görünür.',
                          )
                        : const MessageView(icon: Icons.search_off, title: 'Uyan görev yok'),
                  ),
                ),
              ],
            ),
          ),
        ),
      ],
    );
  }
}
