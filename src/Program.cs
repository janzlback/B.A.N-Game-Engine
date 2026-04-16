using BANEngine.Core;

namespace BANEngine;

class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        Logger.Info("=== BAN Engine v0.1.0 ===");
        Logger.Info("Starting engine...");

        var engine = new Engine();
        engine.Run();
    }
}
