using System;
using System.Collections.Generic;

namespace ReTilted.Launcher.Services;

public sealed class Account
{
	public const string OwnerDiscordId = "815797413418893324";

	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public string DisplayName { get; set; } = "";

	public string Email { get; set; } = "";

	public string? LocalReceipt { get; set; }

	public string Provider { get; set; } = "local";

	public string SessionToken { get; set; } = "";

	public string? StarterPackId { get; set; }

	public string Entitlement { get; set; } = "public";

	public string EntitlementLabel { get; set; } = "Public Release";

	public bool IsTester { get; set; }

	public List<AccountRole> Roles { get; set; } = new List<AccountRole>();

	public string? DiscordId { get; set; }

	public string? DiscordName { get; set; }

	public List<string> DiscordRoles { get; set; } = new List<string>();

	public bool IsDev
	{
		get
		{
			string entitlement = Entitlement;
			if ((!(entitlement == "dev") && !(entitlement == "owner")) || 1 == 0)
			{
				RemoteAccounts.LauncherRoles? access = Access;
				if (access == null || !access.Dev)
				{
					return DiscordId == "815797413418893324";
				}
			}
			return true;
		}
	}

	public bool IsOwner
	{
		get
		{
			if (!(Entitlement == "owner"))
			{
				return Access?.Owner ?? false;
			}
			return true;
		}
	}

	public RemoteAccounts.LauncherRoles? Access { get; set; }

	public string? TesterColor { get; set; }

	public string? Invite { get; set; }

	public string? RoleSyncError { get; set; }

	public string? BanReason { get; set; }

	public long? BanUntil { get; set; }

	public string? PendingWarning { get; set; }

	public bool Banned { get; set; }

	public string PwHash { get; set; } = "";

	public string PwSalt { get; set; } = "";
}
