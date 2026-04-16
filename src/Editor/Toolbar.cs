using System.Numerics;
using ImGuiNET;
using BANEngine.Core;

namespace BANEngine.Editor;

public enum PlayMode
{
    Edit,
    Playing,
    Paused
}

public class ToolbarPanel
{
    public PlayMode CurrentMode { get; private set; } = PlayMode.Edit;

    public event Action OnPlay;
    public event Action OnPause;
    public event Action OnStop;
    public event Action OnStep;

    public void OnGUI()
    {
        // Keep original OnGUI for backward compat if needed, but we'll use DrawToolbar in Viewport
        if (ImGui.Begin("Toolbar", ImGuiWindowFlags.NoScrollbar))
        {
            DrawToolbarControls(ImGui.GetWindowWidth());
        }
        ImGui.End();
    }

    public void DrawToolbarControls(float width)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(4, 0));

        float buttonSize = 32;
        float totalWidth = 50 * 3 + 8; // buttons are 50 wide
        ImGui.SetCursorPosX((width - totalWidth) * 0.5f);
        
        // Vertically center slightly in the header area if needed, 
        // but typically we'll set the cursor before calling this.

        // Play button
        bool isPlaying = CurrentMode == PlayMode.Playing;
        if (isPlaying)
            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.2f, 0.6f, 0.2f, 1.0f));

        if (ImGui.Button(isPlaying ? " Pause " : " Play ", new Vector2(50, buttonSize)))
        {
            if (CurrentMode == PlayMode.Edit)
            {
                CurrentMode = PlayMode.Playing;
                OnPlay?.Invoke();
            }
            else if (CurrentMode == PlayMode.Playing)
            {
                CurrentMode = PlayMode.Paused;
                OnPause?.Invoke();
            }
            else if (CurrentMode == PlayMode.Paused)
            {
                CurrentMode = PlayMode.Playing;
                OnPlay?.Invoke();
            }
        }

        if (isPlaying)
            ImGui.PopStyleColor();

        ImGui.SameLine();

        // Stop button
        bool canStop = CurrentMode != PlayMode.Edit;
        if (!canStop) ImGui.BeginDisabled();
        if (ImGui.Button(" Stop ", new Vector2(50, buttonSize)))
        {
            CurrentMode = PlayMode.Edit;
            OnStop?.Invoke();
        }
        if (!canStop) ImGui.EndDisabled();

        ImGui.SameLine();

        // Step button
        bool canStep = CurrentMode == PlayMode.Paused;
        if (!canStep) ImGui.BeginDisabled();
        if (ImGui.Button(" Step ", new Vector2(50, buttonSize)))
        {
            OnStep?.Invoke();
        }
        if (!canStep) ImGui.EndDisabled();

        ImGui.PopStyleVar();
    }
}
