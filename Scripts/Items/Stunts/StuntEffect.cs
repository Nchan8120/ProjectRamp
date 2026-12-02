using Godot;

public abstract class StuntEffect
{
	protected GameState GameState;
	protected RoundManager RoundManager;

	public virtual void Initialize(GameState gameState, RoundManager roundManager)
	{
		GameState = gameState;
		RoundManager = roundManager;
	}

	// returns true if the stunt was used and the item should be consumed
	public abstract bool Use();
}
