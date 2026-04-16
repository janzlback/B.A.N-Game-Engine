namespace BANEngine.Core;

public static class Time
{
    public static float DeltaTime { get; internal set; }
    public static float TotalTime { get; internal set; }
    public static int FrameCount { get; internal set; }
    public static float FPS => DeltaTime > 0 ? 1.0f / DeltaTime : 0;

    internal static void Update(double deltaTime)
    {
        DeltaTime = (float)deltaTime;
        TotalTime += DeltaTime;
        FrameCount++;
    }
}
