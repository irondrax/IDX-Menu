namespace IdxMenu.App.ViewModels;

/// <summary>Receives drops from <c>DragReorder</c>.</summary>
public interface IDragDropHost
{
    bool CanDrop(object dragged, object? target);

    /// <summary>True when dropping onto the middle of the target puts both into one folder or group.</summary>
    bool CanMerge(object dragged, object? target);

    /// <summary>False when a list inside an item (e.g. a group) never takes this in: the list around it gets the drag then.</summary>
    /// <param name="owner">Data context of the inner list.</param>
    bool CanEnter(object dragged, object owner) => true;

    /// <param name="dragged">Data context of the dragged item.</param>
    /// <param name="target">Data context of the item below the pointer (null = empty area).</param>
    /// <param name="intoTarget">True when dropped onto the middle of the target (e.g. into a folder).</param>
    /// <param name="zone">Name of the drop zone (see <c>DragReorder.Zone</c>).</param>
    void Drop(object dragged, object? target, bool intoTarget, string? zone);

    /// <summary>Puts the dragged item directly before or after another one (lists with <c>DragReorder.IsLive</c>).</summary>
    void Place(object dragged, object neighbor, bool after) => Drop(dragged, neighbor, false, null);
}
