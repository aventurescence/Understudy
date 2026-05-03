using System;
using System.Numerics;
using Dalamud.Interface.Windowing;
using Understudy.Windows.Components;

namespace Understudy.Windows;

public class MainWindow : Window, IDisposable
{
    private readonly UnderstudyPlugin understudyPlugin;
    private readonly Sidebar sidebar;
    private readonly LoadoutPopup loadoutPopup;
    private readonly Dashboard dashboard;
    private readonly CharacterDetail characterDetail;
    private readonly Settings settings;
    private enum ViewType { Dashboard, Character, Settings }

    private ViewType CurrentView
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                RefreshSizeConstraints();
            }
        }
    } = ViewType.Dashboard;

    public ulong? SelectedCharacterId { get; private set; }

    public MainWindow(UnderstudyPlugin understudyPlugin) : base($"Understudy v{understudyPlugin.GetType().Assembly.GetName().Version?.ToString(3)}")
    {
        this.understudyPlugin = understudyPlugin;
        loadoutPopup = new LoadoutPopup(understudyPlugin);
        settings = new Settings(understudyPlugin);
        
        characterDetail = new CharacterDetail(understudyPlugin,
            () => // On Back
            {
                CurrentView = ViewType.Dashboard;
                SelectedCharacterId = null;
                sidebar?.UpdateSelection(null);
                understudyPlugin.Configuration.Save();
            },
            loadoutPopup
        );
        
        dashboard = new Dashboard(understudyPlugin,
            id => // On Select Character
            {
                SelectedCharacterId = id;
                CurrentView = ViewType.Character;
                sidebar?.UpdateSelection(id);
                characterDetail.SetCharacter(id);
            }
        );
        dashboard.OnSelectedCharacterDeleted += () =>
        {
            SelectedCharacterId = null;
            CurrentView = ViewType.Dashboard;
            sidebar?.UpdateSelection(null);
        };
        
        sidebar = new Sidebar(understudyPlugin,
            id => // On Selection Changed (Character)
            {
                if (id != null)
                {
                    SelectedCharacterId = id;
                    CurrentView = ViewType.Character;
                    characterDetail.SetCharacter(id.Value);
                    sidebar?.UpdateSelection(id);
                }
                else
                {
                    SelectedCharacterId = null;
                    CurrentView = ViewType.Dashboard;
                    sidebar?.UpdateSelection(null);
                }
            },
            () => // On Settings/Config Requested
            {
                CurrentView = ViewType.Settings;
                SelectedCharacterId = null;
                sidebar?.UpdateSelection(null, true); // Clear character selection visual
            }
        );

        RefreshSizeConstraints();
    }

    private void RefreshSizeConstraints()
    {
        var scale = ImGui.GetIO().FontGlobalScale;
        if (CurrentView is ViewType.Dashboard or ViewType.Settings)
        {
            SizeConstraints = new WindowSizeConstraints
            {
                MinimumSize = new Vector2(600f * scale, 400f * scale),
                MaximumSize = new Vector2(float.MaxValue, float.MaxValue)
            };
        }
        else
        {
            // Keep the larger constraint for Character Detail as requested
            SizeConstraints = new WindowSizeConstraints
            {
                MinimumSize = new Vector2(1250, 650),
                MaximumSize = new Vector2(float.MaxValue, float.MaxValue)
            };
        }
    }

    /// <summary>
    /// Called by the windowing system when the window becomes visible.
    /// Refreshes character data so the dashboard is always up-to-date.
    /// </summary>
    public override void OnOpen()
    {
        understudyPlugin.CharacterTracker.UpdateCharacterData();
        RefreshSizeConstraints(); // Ensure constraints match scale on open
    }

    /// <summary>
    /// Forces the window to open directly to the Settings tab.
    /// </summary>
    public void OpenSettings()
    {
        CurrentView = ViewType.Settings;
        sidebar.UpdateSelection(null, true);
        IsOpen = true;
    }
    
    public override void Draw()
    {
        // ── Sidebar ──────────────────────────────────────────────────
        var sidebarWidth = 240f * ImGui.GetIO().FontGlobalScale; // Increased width
        
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.BgDark);
        ImGui.BeginChild("Sidebar", new Vector2(sidebarWidth, 0), true);
        
        sidebar.Draw();
        
        ImGui.EndChild();
        ImGui.PopStyleColor();
        
        ImGui.SameLine(0, 4f);
        
        // ── Content Area ─────────────────────────────────────────────
        ImGui.BeginGroup();
        
        ImGui.BeginChild("Content", new Vector2(0, 0));

        switch (CurrentView)
        {
            case ViewType.Dashboard:
            default:
                dashboard.Draw();
                break;
            case ViewType.Character:
                characterDetail.Draw();
                break;
            case ViewType.Settings:
                settings.Draw();
                break;
        }

        ImGui.EndChild();
        ImGui.EndGroup();
        
        loadoutPopup.Draw();
    }

    public void Dispose()
    {
        characterDetail.Dispose();
        loadoutPopup.Dispose();
        GC.SuppressFinalize(this);
    }
}
