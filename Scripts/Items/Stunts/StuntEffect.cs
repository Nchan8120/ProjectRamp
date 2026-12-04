using Godot;

public abstract class StuntEffect
{
	protected GameState GameState;

	// null when the stunt is used in the shop, so effects that
	// work in the shop must never touch it
	protected RoundManager RoundManager;

	// where this stunt can be used. Override in a stunt to change the default
	public virtual bool CanUseInRound => true;
	public virtual bool CanUseInShop => false;

	public virtual void Initialize(GameState gameState, RoundManager roundManager)
	{
		GameState = gameState;
		RoundManager = roundManager;
	}

	// returns true if the stunt was used and the item should be consumed
	public abstract bool Use();
}
