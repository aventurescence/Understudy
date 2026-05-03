using Dalamud.Interface.Textures.TextureWraps;
using System;
using System.Collections.Generic;

namespace Understudy.Managers;

/// <summary>
/// Loads and manages the stylized materia icons from the game's UI ULD file.
/// Based on logic from CopeSeetheMeld: https://github.com/xanunderscore/CopeSeetheMeld/blob/master/CopeSeetheMeld/UI/MeldUI.cs
/// </summary>
public class MateriaTextureManager : IDisposable
{
    public UnderstudyPlugin Plugin { get; }
    private static readonly int[] IconParts = [6, 5, 4, 3, 21, 23, 25, 27, 29, 31, 33, 35]; // Grades 1-12
    private static readonly int[] IconOvermeldParts = [20, 19, 18, 17, 22, 24, 26, 28, 30, 32, 34, 36]; // Grades 1-12 Overmeld

    private readonly List<IDalamudTextureWrap?> materiaIcons = [];
    private readonly dynamic? uldWrapper; // Using dynamic to avoid type dependency issues until confirmed
    private readonly Dictionary<uint, int> itemGradeLookup = new();

    public MateriaTextureManager(UnderstudyPlugin understudyPlugin)
    {
        Plugin = understudyPlugin;
        try
        {
            var uiBuilder = UnderstudyPlugin.PluginInterface.UiBuilder;
            var loadUldMethod = uiBuilder.GetType().GetMethod("LoadUld");
            
            if (loadUldMethod != null)
            {
                uldWrapper = loadUldMethod.Invoke(uiBuilder, ["ui/uld/ItemDetail.uld"]);
                
                if (uldWrapper != null)
                {
                    var loadTexPartMethod = uldWrapper.GetType().GetMethod("LoadTexturePart", new[] { typeof(string), typeof(int) });

                    if (loadTexPartMethod != null)
                    {
                        foreach (var partId in IconParts)
                        {
                            var tex = (IDalamudTextureWrap?)loadTexPartMethod.Invoke(uldWrapper, new object[] { "ui/uld/ItemDetail_hr1.tex", partId });
                            materiaIcons.Add(tex);
                        }
                    }
                }
            }
            
            if (materiaIcons.Count == 0)
            {
                UnderstudyPlugin.Log.Warning("Could not load stylized materia icons from ULD. Using fallbacks if available.");
            }

            var matSheet = UnderstudyPlugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Materia>();
            if (matSheet != null)
            {
                foreach (var row in matSheet)
                {
                     for(int g=0; g<row.Item.Count; g++)
                     {
                         var val = row.Item[g].Value;
                         if (val.RowId != 0) itemGradeLookup[val.RowId] = g;
                     }
                }
            }
        }
        catch (Exception ex)
        {
            UnderstudyPlugin.Log.Error(ex, "Failed to load materia textures from ULD.");
        }
    }

    public IDalamudTextureWrap? GetIcon(int grade)
    {
        if (grade < 0 || grade >= materiaIcons.Count) return null;
        return materiaIcons[grade];
    }

    public int GetGradeForItem(uint itemId)
    {
        return itemGradeLookup.GetValueOrDefault(itemId, -1);
    }

    public void Dispose()
    {
        foreach (var icon in materiaIcons)
        {
            icon?.Dispose();
        }
        materiaIcons.Clear();
        
        if (uldWrapper != null)
        {
            try { ((IDisposable)uldWrapper).Dispose(); }
            catch
            {
                // ignored
            }
        }
        GC.SuppressFinalize(this);
    }
}
