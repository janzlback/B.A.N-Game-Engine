using System.Numerics;
using ImGuiNET;
using BANEngine.Core;

namespace BANEngine.Editor;

public class ConsolePanel
{
    private bool _autoScroll = true;
    private bool _showInfo = true;
    private bool _showWarnings = true;
    private bool _showErrors = true;
    private string _filter = "";

    public void OnGUI()
    {
        if (ImGui.Begin("Console"))
        {
            // Toolbar
            if (ImGui.Button("Clear"))
                Logger.Clear();

            ImGui.SameLine();
            ImGui.Checkbox("Auto-scroll", ref _autoScroll);

            ImGui.SameLine();
            ImGui.Spacing();
            ImGui.SameLine();

            // Filter toggles with counts
            int infoCount = 0, warnCount = 0, errorCount = 0;
            foreach (var msg in Logger.Messages)
            {
                switch (msg.Level)
                {
                    case LogLevel.Info: case LogLevel.Success: infoCount++; break;
                    case LogLevel.Warning: warnCount++; break;
                    case LogLevel.Error: errorCount++; break;
                }
            }

            ImGui.PushStyleColor(ImGuiCol.Button, _showInfo ? new Vector4(0.2f, 0.4f, 0.7f, 1) : new Vector4(0.2f, 0.2f, 0.2f, 1));
            if (ImGui.Button($"Info ({infoCount})")) _showInfo = !_showInfo;
            ImGui.PopStyleColor();

            ImGui.SameLine();
            ImGui.PushStyleColor(ImGuiCol.Button, _showWarnings ? new Vector4(0.7f, 0.6f, 0.1f, 1) : new Vector4(0.2f, 0.2f, 0.2f, 1));
            if (ImGui.Button($"Warn ({warnCount})")) _showWarnings = !_showWarnings;
            ImGui.PopStyleColor();

            ImGui.SameLine();
            ImGui.PushStyleColor(ImGuiCol.Button, _showErrors ? new Vector4(0.7f, 0.2f, 0.2f, 1) : new Vector4(0.2f, 0.2f, 0.2f, 1));
            if (ImGui.Button($"Error ({errorCount})")) _showErrors = !_showErrors;
            ImGui.PopStyleColor();

            ImGui.SameLine();
            ImGui.SetNextItemWidth(200);
            ImGui.InputTextWithHint("##filter", "Filter...", ref _filter, 256);

            ImGui.Separator();

            // Messages
            if (ImGui.BeginChild("LogMessages"))
            {
                var messages = Logger.Messages;
                foreach (var msg in messages)
                {
                    // Filter by level
                    if (msg.Level == LogLevel.Info && !_showInfo) continue;
                    if (msg.Level == LogLevel.Success && !_showInfo) continue;
                    if (msg.Level == LogLevel.Warning && !_showWarnings) continue;
                    if (msg.Level == LogLevel.Error && !_showErrors) continue;

                    // Text filter
                    if (!string.IsNullOrEmpty(_filter) &&
                        !msg.Text.Contains(_filter, StringComparison.OrdinalIgnoreCase))
                        continue;

                    var color = msg.Level switch
                    {
                        LogLevel.Info => new Vector4(0.8f, 0.8f, 0.8f, 1),
                        LogLevel.Success => new Vector4(0.3f, 0.9f, 0.3f, 1),
                        LogLevel.Warning => new Vector4(1.0f, 0.85f, 0.3f, 1),
                        LogLevel.Error => new Vector4(1.0f, 0.3f, 0.3f, 1),
                        _ => new Vector4(0.8f, 0.8f, 0.8f, 1)
                    };

                    var icon = msg.Level switch
                    {
                        LogLevel.Info => "[i]",
                        LogLevel.Success => "[+]",
                        LogLevel.Warning => "[!]",
                        LogLevel.Error => "[X]",
                        _ => "[ ]"
                    };

                    ImGui.PushStyleColor(ImGuiCol.Text, color);
                    ImGui.TextWrapped($"{msg.Timestamp:HH:mm:ss} {icon} {msg.Text}");
                    ImGui.PopStyleColor();
                }

                if (_autoScroll && ImGui.GetScrollY() >= ImGui.GetScrollMaxY())
                    ImGui.SetScrollHereY(1.0f);
            }
            ImGui.EndChild();
        }
        ImGui.End();
    }
}
