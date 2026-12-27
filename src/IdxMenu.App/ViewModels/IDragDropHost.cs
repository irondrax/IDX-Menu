namespace IdxMenu.App.ViewModels;

/// <summary>Receives drops from <c>DragReorder</c>.</summary>
public interface IDragDropHost
{
    bool CanDrop(object dragged, object? target);

    /// <summary>True when dropping onto the middle of the target puts both into one folder or group.</summary>
    bool CanMerge(object dragged, object? target);

    /// <param name="dragged">Data context of the dragged item.</param>
    /// <param name="target">Data context of the item below the pointer (null = empty area).</param>
    /// <param name="intoTarget">True when dropped onto the middle of the target (e.g. into a folder).</param>
    /// <param name="zone">Name of the drop zone (see <c>DragReorder.Zone</c>).</param>
    void Drop(object dragged, object? target, bool intoTarget, string? zone);

    /// <summary>Puts the dragged item directly before or after another one (lists with <c>DragReorder.IsLive</c>).</summary>
    void Place(object dragged, object neighbor, bool after) => Drop(dragged, neighbor, false, null);

    /// <summary>The items glide to their places while one is dragged.</summary>
    bool AnimatesDrag => true;

    /// <summary>The dragged item floats under the pointer on a surface of its own (setting "Making room").</summary>
    bool FloatsDrag => false;

    /// <summary>An item is dragged from now on.</summary>
    void DragStarts() { }
}
