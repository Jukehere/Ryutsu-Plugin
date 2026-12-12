using System.Collections.Generic;
using Ryutsu.Core;

namespace Ryutsu;

public sealed class Configuration
{
    public int Version { get; set; } = 1;

    /// <summary>Last shopping list text, restored when the window opens.</summary>
    public string LastQuery { get; set; } = string.Empty;

    /// <summary>NQ or HQ preference for the whole list.</summary>
    public bool HqOnly { get; set; }

    /// <summary>Worlds of the current data center, or every reachable world in the region.</summary>
    public ScopeMode ScopeMode { get; set; } = ScopeMode.ThisDataCenter;

    public List<SavedList> SavedLists { get; set; } = [];
}

public sealed class SavedList
{
    public string Name { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public bool HqOnly { get; set; }
    public ScopeMode ScopeMode { get; set; } = ScopeMode.ThisDataCenter;
}
