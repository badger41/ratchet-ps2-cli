using RatchetPs2.Core.Games;

namespace RatchetPs2.Games.SM;

public sealed class SMGameModule : IGameModule
{
	public GameId Id => GameId.SM;
	public string DisplayName => "Size Matters";
}
