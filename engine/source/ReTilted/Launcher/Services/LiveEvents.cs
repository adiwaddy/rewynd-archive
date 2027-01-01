using System.Collections.Generic;
using System.Linq;

namespace ReTilted.Launcher.Services;

public static class LiveEvents
{
	public sealed record LiveEvent(string Id, string Name, int From, int To, bool Own);

	public static readonly LiveEvent[] All = new LiveEvent[14]
	{
		new LiveEvent("rocket", "Rocket launch", 4159770, 4166199, Own: false),
		new LiveEvent("tomatoRift", "Tomato Town's rift", 4288479, 4288479, Own: false),
		new LiveEvent("cube", "The Cube", 4305896, 4363240, Own: false),
		new LiveEvent("butterfly", "The Butterfly", 4526925, 4526925, Own: false),
		new LiveEvent("iceKing", "The Ice Storm", 4727874, 4727874, Own: false),
		new LiveEvent("festivus", "Marshmello's concert", 4834550, 4834550, Own: true),
		new LiveEvent("earthquakes", "The earthquakes", 5046157, 5046157, Own: false),
		new LiveEvent("unvaulting", "The Unvaulting", 6165369, 6165369, Own: false),
		new LiveEvent("finalShowdown", "The Final Showdown", 7315705, 7609292, Own: false),
		new LiveEvent("theEnd", "The End", 9380822, 9380822, Own: true),
		new LiveEvent("galileoLive1130", "Live at Risky Reels", 10708866, 10708866, Own: true),
		new LiveEvent("astronomical1241", "Astronomical", 12905909, 12905909, Own: true),
		new LiveEvent("theDevice1261", "The Device", 13498980, 13498980, Own: true),
		new LiveEvent("galactusEvent1460", "The Devourer of Worlds", 14786821, 14786821, Own: true)
	};

	public static IReadOnlyList<LiveEvent> Of(int changelist)
	{
		return All.Where((LiveEvent e) => changelist >= e.From && changelist <= e.To).ToList();
	}

	public static string? NameOf(int? changelist)
	{
		if (changelist.HasValue)
		{
			int valueOrDefault = changelist.GetValueOrDefault();
			IReadOnlyList<LiveEvent> readOnlyList = Of(valueOrDefault);
			if (readOnlyList != null && readOnlyList.Count > 0)
			{
				return string.Join(", ", readOnlyList.Select((LiveEvent e) => e.Name));
			}
		}
		return null;
	}
}
