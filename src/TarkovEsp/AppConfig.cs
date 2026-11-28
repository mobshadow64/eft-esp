namespace TarkovEsp;

public sealed class AppConfig
{
    public string       Process     { get; set; } = "EscapeFromTarkov";
    public string       Module      { get; set; } = "GameAssembly.dll";
    public FeatureFlags Features    { get; set; } = new();
    public ColorConfig  Colors      { get; set; } = new();
    public float        MaxDistance { get; set; } = 500f;
}

public sealed class FeatureFlags
{
    public bool Box      { get; set; } = true;
    public bool Name     { get; set; } = true;
    public bool Distance { get; set; } = true;
    public bool Skeleton { get; set; } = false;
    public bool Self     { get; set; } = false;
}

public sealed class ColorConfig
{
    public string Box  { get; set; } = "#00FF88";
    public string Text { get; set; } = "#FFFFFF";
}
