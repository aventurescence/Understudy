using System;
using System.Collections.Generic;
using Understudy.Models;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.DutyState;
using Dalamud.Plugin.Services;
using Action = System.Action;

namespace Understudy.Managers;

public class CharacterTracker : IDisposable
{
    private readonly UnderstudyPlugin understudyPlugin;
    private readonly IClientState clientState;
    private readonly IObjectTable objectTable;
    private readonly IPlayerState playerState;
    private readonly IFramework framework;
    private readonly IDutyState dutyState;
    private readonly IPluginLog log;

    public ulong CurrentContentId { get; private set; }
    public uint CurrentJobId { get; private set; }
    public event Action<uint>? OnJobChanged;
    private bool jobWatchActive;

    private static readonly HashSet<uint> ExcludedJobs =
    [
        1,  // GLD
        2,  // PGL
        3,  // MRD
        4,  // LNC
        5,  // ARC
        6,  // CNJ
        7,  // THM
        26, // ACN
        29, // ROG
        36, // BLU

        // DoH
        8, 9, 10, 11, 12, 13, 14, 15,

        // DoL
        16, 17, 18
    ];

    public CharacterTracker(UnderstudyPlugin understudyPlugin, IClientState clientState, IObjectTable objectTable, IPlayerState playerState, IFramework framework, IDutyState dutyState, IPluginLog log)
    {
        this.understudyPlugin = understudyPlugin;
        this.clientState = clientState;
        this.objectTable = objectTable;
        this.playerState = playerState;
        this.framework = framework;
        this.dutyState = dutyState;
        this.log = log;

        this.clientState.Login += OnLogin;
        this.clientState.Logout += OnLogout;
        this.dutyState.DutyCompleted += OnDutyCompleted;

        if (this.clientState.IsLoggedIn)
        {
            this.framework.Update += OnFrameworkUpdate;
        }
    }

    private void OnFrameworkUpdate(IFramework frameworkUpdate)
    {
        framework.Update -= OnFrameworkUpdate;
        try 
        {
             OnLogin();
        }
        catch (Exception ex)
        {
             log.Error(ex, "Failed to initialize data on startup via Framework.Update.");
        }
    }

    private void OnLogin()
    {
        if (playerState.ContentId == 0)
        {
            log.Debug("Login detected but ContentId is 0, delaying refresh...");
            RunOnFramework(OnLogin);
            return;
        }

        CurrentContentId = playerState.ContentId;
        log.Information($"Logged in as character {CurrentContentId}, updating data.");
        UpdateCharacterData();

        if (!jobWatchActive)
        {
            jobWatchActive = true;
            framework.Update += OnJobWatchUpdate;
        }
    }

    private void OnLogout(int type, int code)
    {
        CurrentContentId = 0;
        CurrentJobId = 0;
        jobWatchActive = false;
        framework.Update -= OnJobWatchUpdate;
    }

    private void OnJobWatchUpdate(IFramework fw)
    {
        if (objectTable.Length == 0 || objectTable[0] is not IPlayerCharacter player) return;
        var jobId = player.ClassJob.RowId;
        if (jobId == 0 || jobId == CurrentJobId) return;

        CurrentJobId = jobId;
        OnJobChanged?.Invoke(jobId);
    }

    private void OnDutyCompleted(IDutyStateEventArgs args)
    {
        log.Information("Duty completed, refreshing character data.");
        UpdateCharacterData();
    }

    public static bool IsJobExcluded(uint jobId) => ExcludedJobs.Contains(jobId);

    public void UpdateCharacterData()
    {
        if (CurrentContentId == 0) return;
        
        if (!understudyPlugin.Configuration.Characters.ContainsKey(CurrentContentId))
        {
            var p = objectTable[0] as IPlayerCharacter;
            understudyPlugin.Configuration.Characters[CurrentContentId] = new CharacterData
            {
                Name = p?.Name.ToString() ?? "Unknown",
                WorldId = p?.HomeWorld.RowId ?? 0,
                ContentId = CurrentContentId
            };

            if (!understudyPlugin.Configuration.CharacterOrder.Contains(CurrentContentId))
                understudyPlugin.Configuration.CharacterOrder.Add(CurrentContentId);
        }
        
        var charData = understudyPlugin.Configuration.Characters[CurrentContentId];
        charData.Tomestones = TomestoneManager.UpdateTomestones();
        
        foreach (var id in ExcludedJobs)
        {
            charData.GearSets.Remove(id);
            charData.BisSets.Remove(id);
        }
        
        charData.RaidProgress = understudyPlugin.RaidManager.GetRaidDataFromLockoutInfo();
        charData.Miscellany = understudyPlugin.MiscellanyManager.ScanInventories();
        
        understudyPlugin.Configuration.Save();
    }

    /// <summary>
    /// Manually captures the currently equipped gearset and adds it to the
    /// specified character's tracked gear sets. Called when the user clicks "+".
    /// If no characterId is provided, defaults to the currently logged-in character.
    /// </summary>
    public void TrackCurrentGearset(ulong? characterId = null)
    {
        var targetId = characterId ?? CurrentContentId;
        if (targetId == 0) return;
        if (!understudyPlugin.Configuration.Characters.TryGetValue(targetId, out var charData)) return;

        var gear = understudyPlugin.GearManager.UpdateGear();
        if (gear.JobId == 0) return;

        if (ExcludedJobs.Contains(gear.JobId))
        {
            log.Information($"Skipping track for excluded job {gear.JobId}");
            return;
        }

        charData.GearSets[gear.JobId] = gear;
        understudyPlugin.Configuration.Save();
        log.Information("Tracked gearset for job {JobId} (IL {IL}) for character {CharId}", gear.JobId, gear.AverageItemLevel, targetId);
    }

    public void RunOnFramework(Action action)
    {
        var handler = new FrameworkHandler(action, this.framework, this.log);
        this.framework.Update += handler.OnUpdate;
    }

    private class FrameworkHandler(Action action, IFramework framework, IPluginLog log)
    {
        public void OnUpdate(IFramework _)
        {
            framework.Update -= OnUpdate;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                log.Error(ex, "Error in RunOnFramework action");
            }
        }
    }

    public void CheckAndTrackGear(uint jobId, ulong? characterId = null)
    {
        var targetId = characterId ?? CurrentContentId;
        RunOnFramework(() =>
        {
            if (targetId == 0) return;
            if (!understudyPlugin.Configuration.Characters.TryGetValue(targetId, out var charData)) return;

            if (charData.GearSets.ContainsKey(jobId)) return;
            if (targetId != CurrentContentId) return;

            if (objectTable.Length > 0 && objectTable[0] is IPlayerCharacter player && player.ClassJob.RowId == jobId)
            {
                log.Information("Auto-tracking gear for imported BiS job {JobId}", jobId);
                TrackCurrentGearset(targetId);
            }
        });
    }

    /// <summary>Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.</summary>
    public void Dispose()
    {
        clientState.Login -= OnLogin;
        clientState.Logout -= OnLogout;
        dutyState.DutyCompleted -= OnDutyCompleted;
        framework.Update -= OnJobWatchUpdate;
    }
}
