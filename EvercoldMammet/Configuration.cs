using System;
using Dalamud.Configuration;

namespace EvercoldMammet;

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    /// <summary>Countdown to early access in the server info bar.</summary>
    public bool ShowServerInfoBar = true;

    /// <summary>Hide checklist items that are already done.</summary>
    public bool HideDone = false;

    /// <summary>Show why each item matters (and where the advice comes from) under it.</summary>
    public bool ShowWhy = true;

    /// <summary>Write a progress file other tools on this PC can read.</summary>
    public bool ExportProgress = false;

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
