using RatchetPs2.Core.Games;

namespace RatchetPs2.Games.SAC;

public sealed class SACGameModule : IGameModule
{
	public GameId Id => GameId.SAC;
	public string DisplayName => "Secret Agent Clank";
}
