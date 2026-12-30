using System;

namespace MelvorModLoader;

/// <summary>
/// Clean-room compile-time contract stub matching community MelvorModLoader's public IMod API.
/// Never distributed in release packages (Private=false).
/// </summary>
public interface IMod
{
    void OnLoad(ModContext ctx);
}

public class ModContext
{
    public void Log(string message) { }
}
