using System;
using System.Collections.Generic;

namespace ReTilted.Launcher.Services;

public sealed record ShopState(IReadOnlyList<ShopItem> Items, IReadOnlyList<VbucksPack> Packs, int Vbucks, DateTimeOffset? Refreshes);
