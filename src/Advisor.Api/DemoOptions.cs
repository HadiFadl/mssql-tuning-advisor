namespace Advisor.Api;

public sealed class DemoOptions
{
    public const string SectionName = "Advisor:Demo";

    public bool Enabled { get; set; } = true;

    public string Fixture { get; set; } = "raw";
}
