using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Understudy.Models;

namespace Understudy.Managers;

public class EtroBrowseManager(UnderstudyPlugin understudyPlugin, IDataManager dataManager, IPluginLog log)
{
    private readonly Dictionary<string, EtroGearsetDetail> cachedGearsetDetails = new();
    private readonly HashSet<string> inFlightDetailIds = [];
    private readonly SemaphoreSlim etroSemaphore = new(2, 2);
    private Task? foodMapLoadTask;

    private List<EtroBiSSet>? cachedEtroSets;
    private DateTime cachedEtroSetsTime = DateTime.MinValue;
    private static readonly TimeSpan EtroCacheDuration = TimeSpan.FromMinutes(5);

    // EtroResponse DTO shared with import — duplicated here for self-containment
    private class EtroResponse
    {
        public string? Name { get; init; }
        public uint? Weapon { get; init; }
        public uint? Head { get; init; }
        public uint? Body { get; init; }
        public uint? Hands { get; init; }
        public uint? Legs { get; init; }
        public uint? Feet { get; init; }
        public uint? OffHand { get; init; }
        public uint? Ears { get; init; }
        public uint? Neck { get; init; }
        public uint? Wrists { get; init; }
        public uint? FingerL { get; init; }
        public uint? FingerR { get; init; }
        public uint? Food { get; init; }
        public Dictionary<string, Dictionary<string, uint>>? Materia { get; init; }
    }

    public abstract class EtroFoodItem { public uint ID { get; set; } public uint Item { get; set; } }
    private Dictionary<uint, uint>? cachedEtroFoodMap;

    public EtroGearsetDetail? GetCachedGearsetDetail(string id)
    {
        return cachedGearsetDetails.GetValueOrDefault(id);
    }

    public void FetchEtroGearsetDetail(string id)
    {
        if (cachedGearsetDetails.ContainsKey(id)) return;
        lock (inFlightDetailIds)
        {
            if (!inFlightDetailIds.Add(id)) return;
        }
        Task.Run(async () =>
        {
            await etroSemaphore.WaitAsync();
            try
            {
                if (cachedGearsetDetails.ContainsKey(id)) return;
                var response = await understudyPlugin.HttpClient.GetStringAsync($"https://etro.gg/api/gearsets/{id}");
                var data = System.Text.Json.JsonSerializer.Deserialize<EtroResponse>(response);
                if (data == null) return;

                var detail = new EtroGearsetDetail();
                var itemSheet = dataManager.GetExcelSheet<Item>();

                void AddDetailSlot(int slotId, uint? itemId)
                {
                    if (itemId == null || itemId == 0 || itemSheet == null) return;
                    if (itemSheet.TryGetRow(itemId.Value, out var row))
                    {
                        detail.Items[slotId] = new EtroGearsetSlot
                        {
                            ItemId = itemId.Value,
                            Name = row.Name.ToString(),
                            ItemLevel = row.LevelItem.RowId
                        };
                    }
                }

                AddDetailSlot(0, data.Weapon);
                AddDetailSlot(1, data.OffHand);
                AddDetailSlot(2, data.Head);
                AddDetailSlot(3, data.Body);
                AddDetailSlot(4, data.Hands);
                AddDetailSlot(6, data.Legs);
                AddDetailSlot(7, data.Feet);
                AddDetailSlot(8, data.Ears);
                AddDetailSlot(9, data.Neck);
                AddDetailSlot(10, data.Wrists);
                AddDetailSlot(11, data.FingerR);
                AddDetailSlot(12, data.FingerL);

                detail.FoodId = await ResolveEtroFoodIdAsync(data.Food);

                cachedGearsetDetails[id] = detail;
            }
            catch (Exception ex)
            {
                log.Error(ex, $"Failed to fetch Etro gearset detail for {id}");
            }
            finally
            {
                etroSemaphore.Release();
                lock (inFlightDetailIds) { inFlightDetailIds.Remove(id); }
            }
        });
    }

    public async Task<List<EtroBiSSet>> GetEtroSets(uint jobId)
    {
        if (cachedEtroSets == null || DateTime.UtcNow - cachedEtroSetsTime > EtroCacheDuration)
        {
            try
            {
                var json = await understudyPlugin.HttpClient.GetStringAsync("https://etro.gg/api/gearsets/bis/");
                cachedEtroSets = System.Text.Json.JsonSerializer.Deserialize<List<EtroBiSSet>>(json);
                cachedEtroSetsTime = DateTime.UtcNow;
            }
            catch (Exception ex)
            {
                log.Error(ex, "Failed to fetch Etro BiS list");
                return new List<EtroBiSSet>();
            }
        }

        if (cachedEtroSets == null) return new List<EtroBiSSet>();

        foreach (var set in cachedEtroSets)
        {
            if (set.totalParams != null)
            {
                foreach (var param in set.totalParams)
                {
                    if (param.TryGetProperty("name", out var nameElem) &&
                        param.TryGetProperty("value", out var valElem) &&
                        valElem.ValueKind == System.Text.Json.JsonValueKind.Number)
                    {
                        var name = nameElem.GetString();
                        if (name == "GCD" && set.gcd == 0)
                        {
                            set.gcd = valElem.GetSingle();
                        }
                        else if (name == "Average Item Level")
                        {
                            set.AverageItemLevel = (int)valElem.GetSingle();
                        }
                    }
                }
            }
        }

        return cachedEtroSets.Where(s => s.job == (int)jobId).ToList();
    }

    private async Task<uint> ResolveEtroFoodIdAsync(uint? etroFoodId)
    {
        if (!etroFoodId.HasValue || etroFoodId.Value == 0) return 0;
        try
        {
            await EnsureEtroFoodMapLoaded();
            if (cachedEtroFoodMap != null && cachedEtroFoodMap.TryGetValue(etroFoodId.Value, out var mappedItem))
                return mappedItem;
        }
        catch (Exception ex)
        {
            UnderstudyPlugin.Log.Warning(ex, $"[Understudy] Failed to fetch Etro food mapping for id {etroFoodId}");
        }
        return 0;
    }

    private async Task EnsureEtroFoodMapLoaded()
    {
        if (cachedEtroFoodMap != null) return;

        Task loadTask;
        lock (inFlightDetailIds)
        {
            foodMapLoadTask ??= LoadFoodMapAsync();
            loadTask = foodMapLoadTask;
        }
        await loadTask;
    }

    private async Task LoadFoodMapAsync()
    {
        var foodJson = await understudyPlugin.HttpClient.GetStringAsync("https://etro.gg/api/food/");
        var foodList = System.Text.Json.JsonSerializer.Deserialize<List<EtroFoodItem>>(foodJson);
        if (foodList != null)
            cachedEtroFoodMap = foodList.ToDictionary(f => f.ID, f => f.Item);
    }
}
