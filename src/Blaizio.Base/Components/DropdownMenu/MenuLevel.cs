namespace Blaizio;

/// <summary>
/// The submenus that belong to one menu surface, by the id their sub-trigger carries
/// (<c>data-bz-dropdown-menu-sub-anchor</c>). Each surface cascades its own to the
/// <see cref="BaseDropdownMenuSub"/> components directly inside it, so the surface's script can
/// name a submenu to .NET: the surface, not the submenu, decides when the pointer has settled on a
/// sub-trigger and when the highlight has moved on from it.
/// </summary>
internal sealed class MenuLevel
{
    private readonly Dictionary<string, BaseDropdownMenuSub> _subs = [];

    public void Add(string anchorId, BaseDropdownMenuSub sub) => _subs[anchorId] = sub;

    public void Remove(string anchorId) => _subs.Remove(anchorId);

    public BaseDropdownMenuSub? Find(string anchorId) => _subs.GetValueOrDefault(anchorId);

    /// <summary>Every submenu of the level except the one named, with its id. A copy: closing one may remove it.</summary>
    public (string AnchorId, BaseDropdownMenuSub Sub)[] AllBut(string? anchorId) =>
        [.. _subs.Where(pair => pair.Key != anchorId).Select(pair => (pair.Key, pair.Value))];
}
