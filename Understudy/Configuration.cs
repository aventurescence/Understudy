using Dalamud.Configuration;
using System;
using System.Collections.Generic;
using Understudy.Models;

namespace Understudy;

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public string LastChangelogVersion { get; set; } = string.Empty;
    public bool ShowJobCategoryInDashboard { get; set; } = true;
    public bool CompactMode { get; set; }
    public bool VerboseLogging { get; set; }
    public bool ReorderUnlocked { get; set; }

    public Dictionary<ulong, CharacterData> Characters { get; set; } = new();
    public List<ulong> CharacterOrder { get; set; } = [];

    public uint DashboardFrameImageId { get; set; }
    public float DashboardFrameOpacity { get; set; } = 0.6f;

    public void Save()
    {
        UnderstudyPlugin.PluginInterface.SavePluginConfig(this);
    }
}
