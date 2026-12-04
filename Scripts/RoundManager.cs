using Godot;
using System.Collections.Generic;

public partial class RoundManager : Node3D
{
	[Export] public int StartingThreshold = 700;
	[Export] public int ThresholdIncrement = 200;
	[Export] public int TotalRounds = 10;
	[Export] public NodePath BallPath;
	[Export] public NodePath ScoreLabelPath;
	[Export] public NodePath BallsLabelPath;
	[Export] public NodePath ThresholdLabelPath;
	[Export] public NodePath RoundLabelPath;
	[Export] public NodePath MoneyLabelPath;
	
	public int CurrentBallIndex => _currentBallIndex;
	public BallController GetBallController() => _ball;
	public int BallsRemaining => _ballsRemaining;
	public int CurrentScore => _currentScore;
	public int CurrentThreshold => _currentThreshold;

	private int _ballsRemaining;
	private int _currentScore;
	private int _currentRound;
	private int _currentThreshold;
	private BallController _ball;
	private Label _scoreLabel;
	private Label _ballsLabel;
	private Label _thresholdLabel;
	private Label _roundLabel;
	private GameState _gameState;
	private Label _moneyLabel;
	private int _currentBallIndex = 0;
	private BallUpgradeEffect _currentBallEffect;
	private const float LeadBallMultiplier = 1.5f;
	
	public override void _Ready()
	{
		_gameState = GetNode<GameState>("/root/GameState");
		TotemManager totemManager = GetNode<TotemManager>("/root/TotemManager");
		totemManager.SetRoundManager(this);
		
		BallBag ballBag = GetTree().Root.FindChild("BallBag", true, false) as BallBag;
   	 	ballBag?.SetRoundManager(this);
		
		_ball = GetNode<BallController>(BallPath);
		_scoreLabel = GetNode<Label>(ScoreLabelPath);
		_ballsLabel = GetNode<Label>(BallsLabelPath);
		_thresholdLabel = GetNode<Label>(ThresholdLabelPath);
		_roundLabel = GetNode<Label>(RoundLabelPath);
		_moneyLabel = GetNode<Label>(MoneyLabelPath);
		_currentRound = _gameState.CurrentRound;
		StartRound();
	}

	public void StartRound()
	{
		_ballsRemaining = _gameState.OwnedBalls.Count; // use bag count
		_currentBallIndex = 0;
		_currentScore = 0;
		 // calculate threshold based on difficulty
		if (_currentRound == 1)
		{
			_currentThreshold = StartingThreshold;
		}
		else if (_gameState.UsesFlatThresholdScaling)
		{
			_currentThreshold = StartingThreshold + (ThresholdIncrement * (_currentRound - 1));
		}
		else
		{
			// use GameState stored threshold for multiplicative scaling
			_currentThreshold = Mathf.RoundToInt(_gameState.CurrentThreshold * _gameState.ThresholdMultiplier);
		}
		// save current threshold to GameState for next round
		_gameState.CurrentThreshold = _currentThreshold;
		UpdateCurrentBallEffect();
		
		TotemManager totemManager = GetNode<TotemManager>("/root/TotemManager");
		totemManager.BroadcastRoundStart();

		UpdateUI();
		GD.Print($"Round {_currentRound} | Threshold: {_currentThreshold}");
	}
	
	// each unthrown Lead Ball still in the bag multiplies the score by 1.5x
	private float GetLeadBallMultiplier()
	{
		float multiplier = 1.0f;
		for (int i = _currentBallIndex + 1; i < _gameState.OwnedBalls.Count; i++)
		{
			if (_gameState.OwnedBalls[i].UpgradeType == "Lead Ball")
				multiplier *= LeadBallMultiplier;
		}
		return multiplier;
	}

	public void OnBallScored(int points, int holeIndex)
	{
		// passive bonus from unthrown Lead Balls (checked first so Glass Ball removal doesn't shift the bag)
		points = Mathf.RoundToInt(points * GetLeadBallMultiplier());
		// apply ball upgrade effect
		if (_currentBallEffect != null && _currentBallIndex < _gameState.OwnedBalls.Count)
		{
			OwnedBall currentBall = _gameState.OwnedBalls[_currentBallIndex];
			points = _currentBallEffect.OnScore(points, currentBall);
		}
		
		// alchemist's touch conversion after scoring
		if (_currentBallIndex < _gameState.OwnedBalls.Count)
		{
			OwnedBall currentBall = _gameState.OwnedBalls[_currentBallIndex];
			foreach (OwnedTotem totem in _gameState.OwnedTotems)
			{
				if (totem?.Effect is AlchemistsTouchEffect alchemist)
				{
					alchemist.TryConvertBall(currentBall);
					break;
				}
			}
		}
		
		// cannibal totem - consume ball upgrade after scoring
		if (_currentBallIndex < _gameState.OwnedBalls.Count)
		{
			OwnedBall currentBall = _gameState.OwnedBalls[_currentBallIndex];
			foreach (OwnedTotem totem in _gameState.OwnedTotems)
			{
				if (totem?.Effect is CannibalEffect cannibal)
				{
					cannibal.TryConsumeBall(currentBall);
					break;
				}
			}
		}
		
		// notify deja vu of which hole was scored before processing
		GetNode<TotemManager>("/root/TotemManager").BroadcastHoleScored(holeIndex);
		
		// process totems in order - each totem transforms points sequentially
		TotemManager totemManager = GetNode<TotemManager>("/root/TotemManager");
		points = totemManager.ProcessScoreInOrder(points);

		// broadcast for non-score effects (economy, streaks etc)
		totemManager.BroadcastScore(points);
		_currentScore += points;
		_ballsRemaining--;
		
		if (_currentBallEffect == null || !_currentBallEffect.BallWasRemoved)
		_currentBallIndex++;
		
		_gameState.BallsThrown++;
		
		// update to next ball's effect
		UpdateCurrentBallEffect();
		
		string nextUpgradeType = _currentBallIndex < _gameState.OwnedBalls.Count 
			? _gameState.OwnedBalls[_currentBallIndex].UpgradeType 
			: "Standard";
		_ball.ApplyPhysicsMaterial(nextUpgradeType);
		_ball.BounceBonus = 0; // reset, RubberBallEffect.Initialize will set it again if needed
		
		TotemPanel totemPanel = GetTree().Root.FindChild("TotemPanel", true, false) as TotemPanel;
		totemPanel?.RefreshUI();
		
		BallBag ballBag = GetTree().Root.FindChild("BallBag", true, false) as BallBag;
		ballBag?.BuildBallList(); 
		
		UpdateUI();
		
		if (_currentScore >= _currentThreshold)
		{
			WinRound();
			return;
		}

		if (_ballsRemaining <= 0)
			EndRound();
	}

	public void OnBallMissed()
	{
		// apply ball upgrade miss effect
		if (_currentBallEffect != null && _currentBallIndex < _gameState.OwnedBalls.Count)
		{
			OwnedBall currentBall = _gameState.OwnedBalls[_currentBallIndex];
			_currentBallEffect.OnMiss(currentBall);
		}
		_ballsRemaining--;
		_currentBallIndex++;
		_gameState.BallsThrown++;
		
		// update to next ball's effect
		UpdateCurrentBallEffect();
		
		string nextUpgradeType = _currentBallIndex < _gameState.OwnedBalls.Count 
			? _gameState.OwnedBalls[_currentBallIndex].UpgradeType 
			: "Standard";
		_ball.ApplyPhysicsMaterial(nextUpgradeType);
		_ball.BounceBonus = 0; // reset, RubberBallEffect.Initialize will set it again if needed
	
		GetNode<TotemManager>("/root/TotemManager").BroadcastMiss();
		
		TotemPanel totemPanel = GetTree().Root.FindChild("TotemPanel", true, false) as TotemPanel;
		totemPanel?.RefreshUI();

		BallBag ballBag = GetTree().Root.FindChild("BallBag", true, false) as BallBag;
		ballBag?.BuildBallList();
	
		UpdateUI();
		
		if (_ballsRemaining <= 0)
			EndRound();
	}
	
	public void UpdateCurrentBallEffect()
	{
		if (_currentBallIndex < _gameState.OwnedBalls.Count)
		{
			OwnedBall currentBall = _gameState.OwnedBalls[_currentBallIndex];
			_currentBallEffect = BallUpgradeDatabase.GetEffect(currentBall.UpgradeType);
			_currentBallEffect?.Initialize(_gameState, this);
		}
		else
		{
			_currentBallEffect = null;
		}
	}

	private void UpdateUI()
	{
		_scoreLabel.Text = $"SCORE: {_currentScore}";
		_ballsLabel.Text = $"BALLS: {_ballsRemaining}";
		_thresholdLabel.Text = $"NEED: {_currentThreshold}";
		_roundLabel.Text = $"ROUND: {_currentRound}/{TotalRounds}";
		_moneyLabel.Text = $"${_gameState.Money}";
	}

	private void EndRound()
	{
		
		if (_currentScore > _gameState.HighestRoundScore)
		{
		_gameState.HighestRoundScore = _currentScore;
		}
		if (_currentScore >= _currentThreshold)
		{
			WinRound();
		}
		else
		{
			GameOver();
		}
	}

	private void WinRound()
	{
		GetNode<TotemManager>("/root/TotemManager").BroadcastRoundEnd(); // Broadcast for Gold Standard payout
		_currentBallIndex = 0;
		if (_gameState.CurrentRound > _gameState.HighestRoundReached)
			_gameState.HighestRoundReached = _gameState.CurrentRound;

		_gameState.LeftoverBalls = _ballsRemaining;
		_gameState.TotalScore += _currentScore;
		_gameState.CurrentRound++;

		IncrementVeteranBalls();
		if (_gameState.CurrentRound > _gameState.TotalRounds && !_gameState.IsEndlessMode)
		{
			GD.Print("YOU WIN!");
			// unlock next difficulty on victory
			SaveManager saveManager = GetNode<SaveManager>("/root/SaveManager");
			int currentDiffIndex = (int)_gameState.CurrentDifficulty;
			int nextDiffIndex = Mathf.Min(currentDiffIndex + 1, DifficultyDatabase.AllDifficulties.Count - 1);
			saveManager.SetHighestDifficultyUnlocked(_gameState.CurrentMachine, nextDiffIndex);
			GetTree().CallDeferred("change_scene_to_file", "res://scenes/run_end_screen.tscn");
		}
		else
		{
			GetTree().CallDeferred("change_scene_to_file", "res://scenes/shop_scene.tscn");
		}
	}
	
	private void GameOver()
	{
		IncrementVeteranBalls();
		if (_gameState.CurrentRound > _gameState.HighestRoundReached)
		_gameState.HighestRoundReached = _gameState.CurrentRound;
		GetTree().CallDeferred("change_scene_to_file", "res://scenes/run_end_screen.tscn");
	}
	
	// rubber ball upgrade bonus points
	public void AddBounceBonus(int bonus)
	{
		GD.Print($"AddBounceBonus called - bonus: {bonus}, score before: {_currentScore}");
		_currentScore += bonus;
		GD.Print($"Bounce bonus! +{bonus} points. Total: {_currentScore}");
		UpdateUI();
		TotemPanel totemPanel = GetTree().Root.FindChild("TotemPanel", true, false) as TotemPanel;
		totemPanel?.RefreshUI();
	}
	
	// Veteran Ball Upgrade
	private void IncrementVeteranBalls()
	{
		foreach (OwnedBall ball in _gameState.OwnedBalls)
		{
			if (ball.UpgradeType == "Veteran Ball")
			{
				ball.BonusPoints += 50;
				GD.Print($"Veteran Ball {ball.BallNumber} now has +{ball.BonusPoints} bonus points");
			}
		}
	}
	
	// called after the bag changes mid-round (for example Bartender's Choice)
	// recalculates how many balls are left to throw
	public void SyncBallsRemaining()
	{
		_ballsRemaining = _gameState.OwnedBalls.Count - _currentBallIndex;

		// the current ball may have changed upgrade, so reload its effect and physics
		UpdateCurrentBallEffect();
		string upgradeType = _currentBallIndex < _gameState.OwnedBalls.Count
			? _gameState.OwnedBalls[_currentBallIndex].UpgradeType
			: "Standard";
		_ball.ApplyPhysicsMaterial(upgradeType);

		UpdateUI();
	}
	
	// return a list of the scoring holes
	public List<ScoringHole> GetScoringHoles()
	{
		List<ScoringHole> holes = new List<ScoringHole>();
		foreach (Node node in GetTree().GetNodesInGroup("ScoringHole"))
		{
			if (node is ScoringHole hole)
				holes.Add(hole);
		}
		return holes;
	}
	
	// skip to the shop
	public void EjectRound()
	{
		if (_currentScore > _gameState.HighestRoundScore)
			_gameState.HighestRoundScore = _currentScore;
		WinRound();
	}
		
}
