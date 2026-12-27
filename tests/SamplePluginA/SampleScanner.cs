using GameCont.Models;
using GameCont.Plugins;

namespace SamplePluginA;

public class SampleScanner : IGameScanner
{
    public string Platform => "Sample A";

    public IReadOnlyList<Game> Scan() => [];
}
