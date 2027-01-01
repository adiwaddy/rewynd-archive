namespace ReTilted.Launcher.Services;

public sealed record ShopItem(string OfferId, string Section, string TemplateId, int Price, string Name, string Type, string Rarity, string ImageUrl, bool Owned);
