namespace IdxMenu.App.ViewModels;

/// <summary>Receives drops from <c>DragReorder</c>.</summary>
public interface IDragDropHost
{
    bool CanDrop(object dragged, object? target);

    /// <param name="dragged">Data context of the dragged item.</param>
    /// <param name="target">Data context of the item below the pointer (null = empty area).</param>
    /// <param name="intoTarget">True when dropped onto the middle of the target (e.g. into a folder).</param>
    /// <param name="zone">Name of the drop zone (see <c>DragReorder.Zone</c>).</param>
    void Drop(object dragged, object? target, bool intoTarget, string? zone);
}
