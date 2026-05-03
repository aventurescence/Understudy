using System;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using Understudy.Models;

namespace Understudy.Managers;

public unsafe class TomestoneManager(IDataManager dataManager)
{
    private readonly IDataManager dataManager = dataManager;
    
    // TomestonesItem sheet Row IDs (not Item sheet IDs)
    private const uint MnemonicsId = 49;
    private const uint MathematicsId = 48;

    public static TomestoneData UpdateTomestones()
    {
        var manager = InventoryManager.Instance();
        if (manager == null) return new TomestoneData();

        var data = new TomestoneData
        {
            LastUpdated = DateTime.UtcNow,
            Mnemonics = (int)manager->GetTomestoneCount(MnemonicsId),
            MnemonicsCap = 2000,
            MnemonicsWeekly = manager->GetWeeklyAcquiredTomestoneCount(),
            MnemonicsWeeklyCap = InventoryManager.GetLimitedTomestoneWeeklyLimit(),
            Mathematics = (int)manager->GetTomestoneCount(MathematicsId),
            MathematicsCap = 2000,
            MathematicsWeekly = 0
        };

        return data;
    }
}
