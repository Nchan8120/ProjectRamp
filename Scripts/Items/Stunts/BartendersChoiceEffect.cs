using Godot;
using System.Collections.Generic;

public class BartendersChoiceEffect : StuntEffect
{
	// works in both the shop and the game scene
	public override bool CanUseInShop => true;

	public override bool Use()
	{
		// in a round, only balls that haven't been thrown yet are fair game.
		// in the shop RoundManager is null, so every ball is eligible
		int firstEligible = RoundManager != null ? RoundManager.CurrentBallIndex : 0;

		// collect the indices of balls we are allowed to destroy
		// (locked balls like the Bonus Ball are protected)
		List<int> candidates = new List<int>();
		for (int i = firstEligible; i < GameState.OwnedBalls.Count; i++)
		{
			if (!GameState.OwnedBalls[i].IsLocked)
				candidates.Add(i);
		}

		if (candidates.Count == 0)
		{
			GD.Print("Bartender's Choice: no ball to destroy, not consumed");
			return false;
		}

		// destroy one random candidate
		int destroyIndex = candidates[(int)GD.RandRange(0, candidates.Count - 1)];
		OwnedBall destroyed = GameState.OwnedBalls[destroyIndex];

		// log exactly which ball is being destroyed, and the bag size before
		GD.Print($"Bartender's Choice: destroying Ball {destroyed.BallNumber} ({destroyed.UpgradeType}) at bag position {destroyIndex}");
		GD.Print($"Bartender's Choice: bag size before = {GameState.OwnedBalls.Count}");
		GameState.OwnedBalls.RemoveAt(destroyIndex);

		// add 2 new balls, each with a random upgrade from the ball upgrade list
		for (int i = 0; i < 2; i++)
		{
			ItemData upgrade = ItemDatabase.BallUpgrades[
				(int)GD.RandRange(0, ItemDatabase.BallUpgrades.Count - 1)];

			int ballNumber = 1;
			foreach (OwnedBall b in GameState.OwnedBalls)
				ballNumber = Mathf.Max(ballNumber, b.BallNumber + 1);
			GameState.OwnedBalls.Add(new OwnedBall(ballNumber, upgrade.Name));
			GD.Print($"Bartender's Choice: added {upgrade.Name}");

		}

		// RoundManager's counters (_ballsRemaining) were set at round start,
		// so keep them in sync with the bag if we're mid-round
		RoundManager?.SyncBallsRemaining();

		RefreshBallBag();

				GD.Print($"Bartender's Choice: bag size after = {GameState.OwnedBalls.Count}");
		return true;
	}

	// redraws the Ball Bag list so the new balls show up
	private void RefreshBallBag()
	{
		SceneTree tree = (Engine.GetMainLoop() as SceneTree);
		BallBag ballBag = tree?.Root.FindChild("BallBag", true, false) as BallBag;
		ballBag?.BuildBallList();
	}
}
