using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using System;
using System.Collections.Generic;
using System.Linq;
using Understudy.Models;

namespace Understudy.Managers;

public unsafe class RaidManager
{
    private readonly IDataManager dataManager;
    private const int WeeklyRaidsOffset = 0x600;
    private readonly Dictionary<string, uint> raidIds = new();
    private readonly Dictionary<string, uint> raidImageIds = new();
    private readonly string[] targetRaids = TierConfig.RaidNames;

    public RaidManager(IDataManager dataManager)
    {
        this.dataManager = dataManager;
        InitializeIds();
    }

    private void InitializeIds()
    {
        var sheet = dataManager.GetExcelSheet<ContentFinderCondition>();
        if (sheet == null) return;

        foreach (var raidName in targetRaids)
        {
            var row = sheet.FirstOrDefault(x => x.Name.ToString() == raidName);
            if (row.RowId != 0)
            {
                raidIds[raidName] = row.RowId;
                raidImageIds[raidName] = row.Image;
            }
        }
    }

    /// <summary>
    /// Gets the Icon ID of the raid image for UI display.
    /// </summary>
    public uint GetRaidImageId(string raidName)
    {
        return raidImageIds.TryGetValue(raidName, out var imageId) ? imageId : 0;
    }

    /// <summary>
    /// Gets all raid Icon IDs indexed by M1-M4.
    /// </summary>
    public Dictionary<string, uint> GetAllRaidImageIds()
    {
        var result = new Dictionary<string, uint>();
        for (var i = 0; i < targetRaids.Length; i++)
        {
            var key = $"M{i + 1}";
            result[key] = raidImageIds.TryGetValue(targetRaids[i], out var id) ? id : 0;
        }
        return result;
    }

    public RaidData GetRaidDataFromLockoutInfo()
    {
        var data = new RaidData { LastUpdated = DateTime.UtcNow };
        var playerState = FFXIVClientStructs.FFXIV.Client.Game.UI.PlayerState.Instance();
        
        if (playerState == null || !raidIds.TryGetValue(targetRaids[0], out _)) return data;

        // WeeklyLockoutInfo progress byte (Arcadion Savage):
        // 0x0A (10) = M1 clear
        // 0x14 (20) = M2 clear
        // 0x1E (30) = M3 clear
        // 0xFF (255) = M4 clear (All clear)
        var lockoutBase = (byte*)playerState + WeeklyRaidsOffset;

        data.M1 = ReadLockout(targetRaids[0], 0);
        data.M2 = ReadLockout(targetRaids[1], 1);
        data.M3 = ReadLockout(targetRaids[2], 2);
        data.M4 = ReadLockout(targetRaids[3], 3);
        
        return data;

        bool ReadLockout(string raidName, int floorIndex)
        {
            var val = *lockoutBase;
            bool cleared;

            if (val == 0xFF)
            {
                cleared = true;
            }
            else
            {
                var requiredVal = (floorIndex + 1) * 10;
                cleared = val >= requiredVal;
            }

            UnderstudyPlugin.Log.Debug("{Raid}: floor={Floor} -> byte=0x{Val:X2} cleared={Cleared}",
                             raidName, floorIndex, val, cleared);

            return cleared;
        }
    }
}
