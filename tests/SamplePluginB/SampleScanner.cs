using GameCont.Models;
using GameCont.Plugins;

namespace SamplePluginB;

public class SampleScanner : IGameScanner
{
    public string Platform => "Sample B";

    public IReadOnlyList<Game> Scan() => [];
}
