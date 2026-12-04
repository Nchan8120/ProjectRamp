using Godot;

public class HighballEffect : StuntEffect
{
	public const int MaxBonus = 20;
	public override bool CanUseInShop => true;

	public override bool Use()
	{
		if (GameState.Money <= 0)
		{
			GD.Print("Highball: no money to double, not consumed");
			return false;
		}

		int bonus = Mathf.Min(GameState.Money, MaxBonus);
		GameState.AddMoney(bonus);
		GD.Print($"Highball: +${bonus}");
		return true;
	}
}
