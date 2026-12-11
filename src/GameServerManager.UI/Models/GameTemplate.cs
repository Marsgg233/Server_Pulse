using System.Collections.Generic;

namespace GameServerManager.UI.Models;

public sealed record GameTemplate(
    string Name,
    string Image,
    int Port,
    string Description,
    bool IsUdp = false,
    Dictionary<string, string>? DefaultEnv = null);
