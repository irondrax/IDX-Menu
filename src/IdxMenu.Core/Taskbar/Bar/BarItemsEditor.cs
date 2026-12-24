namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>
/// Edits the pinned apps and named groups of the IDX bar (<see cref="BarSettings.Items"/>).
/// Groups hold apps only (no nesting); a group that becomes empty is removed.
/// </summary>
public static class BarItemsEditor
{
    /// <summary>Finds an item by id at the top level or inside a group.</summary>
    public static BarItem? Find(List<BarItem> items, string id, out BarItem? group)
    {
        group = null;
        foreach (var item in items)
        {
            if (item.Id == id) return item;
            if (item.Kind != BarItemKind.Group || item.Children is null) continue;
            var child = item.Children.FirstOrDefault(c => c.Id == id);
            if (child is null) continue;
            group = item;
            return child;
        }
        return null;
    }

    /// <summary>The pinned app the window belongs to, if any.</summary>
    public static BarItem? FindPinFor(List<BarItem> items, RunningWindow window) =>
        AllApps(items).FirstOrDefault(p => BarModel.Matches(p, window));

    /// <summary>The pin of the same app, if any; one pinned from its window may only know the path.</summary>
    public static BarItem? FindSame(List<BarItem> items, BarItem app) => AllApps(items).FirstOrDefault(p => SameApp(p, app));

    public static IEnumerable<BarItem> AllApps(List<BarItem> items) =>
        items.SelectMany(i => i.Kind == BarItemKind.Group ? i.Children ?? [] : [i]).Where(i => i.Kind == BarItemKind.App);

    /// <summary>Pins an app at the end of the bar (or into a group); returns the existing pin if it is pinned already.</summary>
    public static BarItem Pin(List<BarItem> items, BarItem app, string? groupId = null)
    {
        if (FindSame(items, app) is { } existing) return existing;
        var group = groupId is null ? null : items.FirstOrDefault(i => i.Id == groupId && i.Kind == BarItemKind.Group);
        if (group is not null) (group.Children ??= new()).Add(app);
        else items.Add(app);
        return app;
    }

    /// <summary>Removes an app or a whole group (with its apps).</summary>
    public static bool Remove(List<BarItem> items, string id)
    {
        var item = Find(items, id, out var group);
        if (item is null) return false;
        if (group is null) items.Remove(item);
        else
        {
            group.Children!.Remove(item);
            if (group.Children.Count == 0) items.Remove(group);
        }
        return true;
    }

    /// <summary>Puts the app into a new group at the app's position.</summary>
    public static BarItem? CreateGroup(List<BarItem> items, string appId, string title, string? color)
    {
        var app = Find(items, appId, out var oldGroup);
        if (app is null || app.Kind != BarItemKind.App) return null;
        var index = Math.Max(0, items.IndexOf(oldGroup ?? app));
        Remove(items, appId);
        // Out of another group: right after that group (if it still exists), else at the old position.
        if (oldGroup is not null && items.Contains(oldGroup)) index = items.IndexOf(oldGroup) + 1;
        var group = BarItem.Group(title, color, [app]);
        items.Insert(Math.Clamp(index, 0, items.Count), group);
        return group;
    }

    /// <summary>Moves an app into a group (at the end, or before <paramref name="beforeId"/>).</summary>
    public static bool MoveToGroup(List<BarItem> items, string appId, string groupId, string? beforeId = null)
    {
        var app = Find(items, appId, out _);
        var group = items.FirstOrDefault(i => i.Id == groupId && i.Kind == BarItemKind.Group);
        if (app is null || group is null || app.Kind != BarItemKind.App) return false;
        Detach(items, app, keepEmptyGroup: group);
        var children = group.Children ??= new();
        var index = beforeId is null ? -1 : children.FindIndex(c => c.Id == beforeId);
        if (index < 0) children.Add(app);
        else children.Insert(index, app);
        return true;
    }

    /// <summary>Takes an app out of its group and places it right after the group.</summary>
    public static bool MoveOutOfGroup(List<BarItem> items, string appId)
    {
        var app = Find(items, appId, out var group);
        if (app is null || group is null) return false;
        var index = items.IndexOf(group);
        group.Children!.Remove(app);
        items.Insert(index + 1, app);
        if (group.Children.Count == 0) items.Remove(group);
        return true;
    }

    /// <summary>Dissolves a group; its apps take its place.</summary>
    public static bool Ungroup(List<BarItem> items, string groupId)
    {
        var index = items.FindIndex(i => i.Id == groupId && i.Kind == BarItemKind.Group);
        if (index < 0) return false;
        var children = items[index].Children ?? new();
        items.RemoveAt(index);
        items.InsertRange(index, children);
        return true;
    }

    /// <summary>
    /// Moves an item before <paramref name="beforeId"/> (in the target's container); null = to the end of the bar.
    /// Groups and the Start button can only be moved at the top level.
    /// </summary>
    public static bool Move(List<BarItem> items, string id, string? beforeId)
    {
        if (id == beforeId) return false;
        var item = Find(items, id, out _);
        if (item is null) return false;

        BarItem? targetGroup = null;
        if (beforeId is not null)
        {
            if (Find(items, beforeId, out targetGroup) is null) return false;
            if (item.Kind != BarItemKind.App && targetGroup is not null)
            {
                beforeId = targetGroup.Id; // a group goes before the group of the target
                targetGroup = null;
            }
        }

        Detach(items, item, keepEmptyGroup: targetGroup);
        var list = targetGroup?.Children ?? items;
        var index = beforeId is null ? -1 : list.FindIndex(i => i.Id == beforeId);
        if (index < 0) list.Add(item);
        else list.Insert(index, item);
        return true;
    }

    /// <summary>
    /// Puts an item directly before or after another one, in the group of that one if it is in a group. Groups and the
    /// Start button stay at the top level: they go beside the whole group.
    /// </summary>
    public static bool MoveBeside(List<BarItem> items, string id, string neighborId, bool after)
    {
        if (Find(items, id, out _) is not { } item || Find(items, neighborId, out var group) is not { } neighbor) return false;
        if (group is not null && item.Kind != BarItemKind.App) (neighbor, group) = (group, null);
        if (item == neighbor) return false;

        // The last app of a group may go beside that group: it is only removed once the app has its place.
        Detach(items, item, keepEmptyGroup: group ?? neighbor);
        var list = group?.Children ?? items;
        list.Insert(list.IndexOf(neighbor) + (after ? 1 : 0), item);
        if (neighbor is { Kind: BarItemKind.Group, Children.Count: 0 }) items.Remove(neighbor);
        return true;
    }

    /// <summary>
    /// Moves an item to the place of the target: before it, or after it when it comes from before – so it can be
    /// moved in both directions by dropping it on a neighbor.
    /// </summary>
    public static bool MoveToPlaceOf(List<BarItem> items, string id, string targetId)
    {
        if (Find(items, targetId, out var group) is not { } target || Find(items, id, out _) is not { } item) return false;
        var from = items.IndexOf(item);
        var to = items.IndexOf(group ?? target);
        if (from < 0 || from == to) return false;
        items.RemoveAt(from);
        items.Insert(to, item);
        return true;
    }

    /// <summary>
    /// Makes sure there is exactly one Start item when the Start button stands with the apps (first, until it is
    /// moved), and none otherwise.
    /// </summary>
    public static void PlaceStart(List<BarItem> items, BarStartPlacement placement)
    {
        var start = items.Find(i => i.Kind == BarItemKind.Start);
        items.RemoveAll(i => i.Kind == BarItemKind.Start && (placement != BarStartPlacement.WithApps || i != start));
        if (placement == BarStartPlacement.WithApps && start is null)
            items.Insert(0, new BarItem { Kind = BarItemKind.Start });
    }

    private static void Detach(List<BarItem> items, BarItem item, BarItem? keepEmptyGroup)
    {
        if (items.Remove(item)) return;
        foreach (var group in items.Where(i => i.Kind == BarItemKind.Group).ToList())
        {
            if (group.Children is null || !group.Children.Remove(item)) continue;
            if (group.Children.Count == 0 && !ReferenceEquals(group, keepEmptyGroup)) items.Remove(group);
            return;
        }
    }

    private static bool SameApp(BarItem a, BarItem b) =>
        (!string.IsNullOrEmpty(a.AppId) && string.Equals(a.AppId, b.AppId, StringComparison.OrdinalIgnoreCase))
        || ((string.IsNullOrEmpty(a.AppId) || string.IsNullOrEmpty(b.AppId)) && !string.IsNullOrEmpty(a.Path)
            && string.Equals(a.Path, b.Path, StringComparison.OrdinalIgnoreCase));
}
