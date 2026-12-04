using Godot;
using System.Collections.Generic;

public partial class ItemPanel : Control
{
	private GameState _gameState;
	private List<Panel> _slots = new List<Panel>();
	private List<Label> _nameLabels = new List<Label>();
	private List<Label> _typeLabels = new List<Label>();
	private List<Button> _sellButtons = new List<Button>();
	private int _selectedSlot = -1;
	private bool _isDragging = false;
	private int _dragSourceSlot = -1;
	private Control _dragPreview;
	private VBoxContainer _slotsContainer;
	private int _selectedBallIndex = -1;
	private List<Button> _useButtons = new List<Button>();
	private ItemTooltip _tooltip;

	public override void _Ready()
	{
		_gameState = GetNode<GameState>("/root/GameState");
		AddToGroup("ItemPanel");
		_tooltip = GetTree().Root.FindChild("ItemTooltip", true, false) as ItemTooltip;
		_slotsContainer = GetNode<VBoxContainer>("SlotsContainer");
		BuildSlots();
	}

	private void BuildSlots()
	{
		// clear existing slots
		foreach (Node child in _slotsContainer.GetChildren())
			child.QueueFree();

		_slots.Clear();
		_nameLabels.Clear();
		_typeLabels.Clear();
		_sellButtons.Clear();
		_useButtons.Clear();
		_selectedSlot = -1;
		
		 // show at least MaxItems slots, but more if currently overflowing
		int slotCount = Mathf.Max(_gameState.MaxItems, _gameState.OwnedItems.Count);

		// build slots dynamically based on MaxItems
		for (int i = 0; i < slotCount; i++)
		{
			Panel slot = new Panel();
			slot.CustomMinimumSize = new Vector2(120, 90);

			Label nameLabel = new Label();
			nameLabel.Position = new Vector2(6, 4);
			nameLabel.Size = new Vector2(108, 18);
			nameLabel.AutowrapMode = TextServer.AutowrapMode.Word;

			Label typeLabel = new Label();
			typeLabel.Position = new Vector2(6, 24);
			typeLabel.Size = new Vector2(108, 16);

			Button sellButton = new Button();
			sellButton.Position = new Vector2(62, 56);
			sellButton.Size = new Vector2(50, 28);
			sellButton.Visible = false;
			
			Button useButton = new Button();
			useButton.Text = "Use";
			useButton.Position = new Vector2(6, 56);
			useButton.Size = new Vector2(50, 28);
			useButton.Visible = false;

			slot.AddChild(nameLabel);
			slot.AddChild(typeLabel);
			slot.AddChild(sellButton);
			slot.AddChild(useButton);
			_slotsContainer.AddChild(slot);

			_slots.Add(slot);
			_nameLabels.Add(nameLabel);
			_typeLabels.Add(typeLabel);
			_sellButtons.Add(sellButton);
			_useButtons.Add(useButton);

			// capture index for lambda
			int index = i;
			sellButton.Pressed += () => OnSellPressed(index);
			useButton.Pressed += () => OnUsePressed(index);
			slot.GuiInput += (inputEvent) => OnSlotInput(inputEvent, index);
			slot.MouseEntered += () => OnSlotMouseEntered(index);
			slot.MouseExited += () => _tooltip?.Hide();
		}

		// populate with current data
		PopulateSlots();
	}

	private void PopulateSlots()
	{
		for (int i = 0; i < _slots.Count; i++)
		{
			bool hasItem = i < _gameState.OwnedItems.Count
						   && _gameState.OwnedItems[i] != null;

			if (hasItem)
			{
				OwnedItem item = _gameState.OwnedItems[i];
				_nameLabels[i].Text = item.Name;
				_typeLabels[i].Text = item.Type.ToString();
				_slots[i].SelfModulate = new Color(1f, 1f, 1f, 1f);
			}
			else
			{
				_nameLabels[i].Text = "[ empty ]";
				_typeLabels[i].Text = "";
				_slots[i].SelfModulate = new Color(1f, 1f, 1f, 0.4f);
			}

			_sellButtons[i].Visible = false;
		}

		_selectedSlot = -1;
		UpdateUseButtons();
	}

	public void RefreshUI()
	{
		int neededSlots = Mathf.Max(_gameState.MaxItems, _gameState.OwnedItems.Count);
		// rebuild slots if count changed (e.g. Juggler bought/sold)
		if (_slots.Count != _gameState.MaxItems)
			BuildSlots();
		else
			PopulateSlots();
	}

	private void OnSlotInput(InputEvent inputEvent, int slotIndex)
	{
		if (inputEvent is InputEventMouseButton mouseButton)
		{
			if (mouseButton.ButtonIndex == MouseButton.Left && mouseButton.Pressed)
			{
				bool hasItem = slotIndex < _gameState.OwnedItems.Count
							   && _gameState.OwnedItems[slotIndex] != null;

				if (hasItem)
				{
					if (_selectedSlot == slotIndex)
					{
						_selectedSlot = -1;
						_sellButtons[slotIndex].Visible = false;
					}
					else
					{
						if (_selectedSlot >= 0)
							_sellButtons[_selectedSlot].Visible = false;

						_selectedSlot = slotIndex;
						OwnedItem item = _gameState.OwnedItems[slotIndex];
						_sellButtons[slotIndex].Text = $"Sell ${item.GetSellPrice(_gameState.SellValueMultiplier)}";
						_sellButtons[slotIndex].Visible = true;
					}
				}
			}
		}

		if (inputEvent is InputEventMouseMotion && Input.IsMouseButtonPressed(MouseButton.Left))
		{
			bool hasItem = slotIndex < _gameState.OwnedItems.Count
						   && _gameState.OwnedItems[slotIndex] != null;
			if (hasItem && !_isDragging)
				StartDrag(slotIndex);
		}
	}

	private void StartDrag(int sourceSlot)
	{
		_isDragging = true;
		_dragSourceSlot = sourceSlot;

		_dragPreview = new Label();
		((Label)_dragPreview).Text = _gameState.OwnedItems[sourceSlot].Name;
		_dragPreview.Size = new Vector2(160, 40);
		AddChild(_dragPreview);
	}

	public override void _Process(double delta)
	{
		if (_isDragging && _dragPreview != null)
			_dragPreview.GlobalPosition = GetGlobalMousePosition() - new Vector2(80, 20);
	}

	public override void _Input(InputEvent inputEvent)
	{
		if (_isDragging && inputEvent is InputEventMouseButton mouseButton)
		{
			if (mouseButton.ButtonIndex == MouseButton.Left && !mouseButton.Pressed)
				FinishDrag();
		}
	}

	private void FinishDrag()
	{
		_isDragging = false;

		if (_dragPreview != null)
		{
			_dragPreview.QueueFree();
			_dragPreview = null;
		}

		int targetSlot = GetSlotUnderMouse();

		if (targetSlot >= 0 && targetSlot != _dragSourceSlot)
			SwapSlots(_dragSourceSlot, targetSlot);

		_dragSourceSlot = -1;
		PopulateSlots();
	}

	private int GetSlotUnderMouse()
	{
		Vector2 mousePos = GetGlobalMousePosition();

		for (int i = 0; i < _slots.Count; i++)
		{
			Rect2 slotRect = new Rect2(_slots[i].GlobalPosition, _slots[i].Size);
			if (slotRect.HasPoint(mousePos))
				return i;
		}

		return -1;
	}

	private void SwapSlots(int a, int b)
	{
		while (_gameState.OwnedItems.Count <= Mathf.Max(a, b))
			_gameState.OwnedItems.Add(null);

		OwnedItem temp = _gameState.OwnedItems[a];
		_gameState.OwnedItems[a] = _gameState.OwnedItems[b];
		_gameState.OwnedItems[b] = temp;

		while (_gameState.OwnedItems.Count > 0 &&
			   _gameState.OwnedItems[_gameState.OwnedItems.Count - 1] == null)
			_gameState.OwnedItems.RemoveAt(_gameState.OwnedItems.Count - 1);
	}

	private void OnSellPressed(int slotIndex)
	{
		if (slotIndex >= _gameState.OwnedItems.Count) return;
		if (_gameState.OwnedItems[slotIndex] == null) return;

		OwnedItem item = _gameState.OwnedItems[slotIndex];
		_gameState.AddMoney(item.GetSellPrice(_gameState.SellValueMultiplier));
		_gameState.OwnedItems.RemoveAt(slotIndex);

		RefreshMoneyLabel();

		CapsulePicker picker = GetTree().Root.FindChild("CapsulePicker", true, false) as CapsulePicker;
		picker?.RefreshConfirmButton();

		GD.Print($"Sold {item.Name} for ${item.GetSellPrice(_gameState.SellValueMultiplier)}");
		RefreshUI();
	}
	
	// Runs when the player presses the "Use" button on an item slot.
	private void OnUsePressed(int slotIndex)
	{
		if (slotIndex >= _gameState.OwnedItems.Count) return;
		if (_gameState.OwnedItems[slotIndex] == null) return;

		OwnedItem clicked = _gameState.OwnedItems[slotIndex];

		// Another Round turns into the last used item
		if (clicked.Name == "Another Round")
		{
			TransformAnotherRound(slotIndex);
			return;
		}

		// normal items: run the effect using the right helper for the item's type
		bool used = false;
		if (clicked.Type == ItemType.Stunt)
			used = TryRunStunt(clicked.Name);
		else if (clicked.Type == ItemType.BallUpgrade)
			used = TryApplyBallUpgrade(clicked.Name);

		// refused: keep the card
		if (!used) return;

		// remember this item so Another Round can turn into it later
		_gameState.LastItemUsed = clicked.Name;
		_gameState.LastItemType = clicked.Type;

		// the use succeeded, so remove the card and refresh the UI
		_gameState.OwnedItems.RemoveAt(slotIndex);
		_selectedBallIndex = -1;
		RefreshMoneyLabel();
		RefreshUI();
	}
	
	// Replaces the Another Round card in its slot with a copy of the last used item.
	private void TransformAnotherRound(int slotIndex)
	{
		// nothing used yet, so there is nothing to copy
		if (_gameState.LastItemUsed == null) return;

		// look up the full item data by name, searching the list for its type
		ItemData data = ItemDatabase.GetListByType(_gameState.LastItemType)
			.Find(i => i.Name == _gameState.LastItemUsed);
		if (data == null) return;

		// build the new card, then swap it into the same slot
		OwnedItem copy = new OwnedItem(data);

		// keep Another Round's purchase price so it can't be used to
		// turn a cheap card into a more valuable one to sell
		copy.PurchasePrice = _gameState.OwnedItems[slotIndex].PurchasePrice;

		_gameState.OwnedItems[slotIndex] = copy;

		GD.Print($"Another Round turned into {copy.Name}");
		RefreshUI();
	}

	public void SetSelectedBall(int ballIndex)
	{
		_selectedBallIndex = ballIndex;
		UpdateUseButtons();
	}
	// updates the on-screen money label (used after Highball or selling an item)
	private void RefreshMoneyLabel()
	{
		// the money label lives in the game or shop scene, so search the whole tree for it
		Label moneyLabel = GetTree().Root.FindChild("MoneyLabel", true, false) as Label;
		if (moneyLabel != null)
			moneyLabel.Text = $"${_gameState.Money}";
	}
	
	private void OnSlotMouseEntered(int slotIndex)
	{
		bool hasItem = slotIndex < _gameState.OwnedItems.Count
					   && _gameState.OwnedItems[slotIndex] != null;
		if (hasItem)
			_tooltip?.ShowItem(_gameState.OwnedItems[slotIndex], _slots[slotIndex]);
	}
	
	// Runs a stunt by name. Returns true if the stunt was used.
	private bool TryRunStunt(string stuntName)
	{
		// look up the effect class for this stunt (HighballEffect, etc.)
		StuntEffect effect = StuntDatabase.GetEffect(stuntName);
		if (effect == null)
		{
			// the stunt exists as a card but has no code yet
			GD.Print($"Stunt {stuntName} has no effect implemented yet");
			return false;
		}

		// refuse if the stunt doesn't work in the current scene
		if (!CanUseStuntHere(effect))
		{
			GD.Print($"{stuntName} can't be used here");
			return false;
		}

		// RoundManager is null in the shop, which is fine for shop-safe stunts
		RoundManager roundManager = GetTree().GetFirstNodeInGroup("RoundManager") as RoundManager;

		effect.Initialize(_gameState, roundManager);
		return effect.Use();
	}
	
	// true if the stunt is allowed in the scene we're currently in
	private bool CanUseStuntHere(StuntEffect effect)
	{
		// RoundManager only exists in the game scene
		bool inRound = GetTree().GetFirstNodeInGroup("RoundManager") != null;
		return inRound ? effect.CanUseInRound : effect.CanUseInShop;
	}
	
	// Applies a ball upgrade by name to the ball selected in the Ball Bag.
	// Returns true if the upgrade was applied.
	private bool TryApplyBallUpgrade(string upgradeName)
	{
		// ball upgrades need a target: the player must pick a ball in the bag first
		if (_selectedBallIndex < 0) return false;

		// locked balls (like the Bonus Ball) can't be modified
		OwnedBall targetBall = _gameState.OwnedBalls[_selectedBallIndex];
		if (targetBall.IsLocked)
		{
			GD.Print("This ball cannot be modified!");
			return false;
		}

		// find the upgrade's ItemData by name. Another Round only stores the name,
		// so we look the full data up again to build an OwnedItem
		ItemData data = ItemDatabase.BallUpgrades.Find(i => i.Name == upgradeName);

		// the Ball Bag UI is what actually changes the ball's UpgradeType
		BallBag ballBag = GetTree().Root.FindChild("BallBag", true, false) as BallBag;
		if (data == null || ballBag == null) return false;

		// apply the upgrade. A temporary OwnedItem is passed because
		// ApplyUpgradeToBall only reads its Name
		ballBag.ApplyUpgradeToBall(_selectedBallIndex, new OwnedItem(data));
		GD.Print($"Applied {upgradeName} to ball");
		return true;
	}
	
	// Decides which slots show their "Use" button.
	// Called whenever slots are populated or a ball is selected/deselected.
	private void UpdateUseButtons()
	{
		// RoundManager exists only in the game scene, so this tells us
		// whether we are in a round (true) or in the shop (false)
		bool inRound = GetTree().GetFirstNodeInGroup("RoundManager") != null;

		// true if the player has picked a ball in the Ball Bag
		bool ballSelected = _selectedBallIndex >= 0;

		for (int i = 0; i < _slots.Count; i++)
		{
			// start hidden, then turn on only if the rules below allow it
			bool visible = false;
			bool hasItem = i < _gameState.OwnedItems.Count && _gameState.OwnedItems[i] != null;

			if (hasItem)
			{
				OwnedItem item = _gameState.OwnedItems[i];

				if (item.Name == "Another Round")
				{
					// transforming works anywhere (round or shop, ball selected or not),
					// it only needs something to copy
					visible = _gameState.LastItemUsed != null;
				}
				else if (item.Type == ItemType.BallUpgrade)
				{
					// ball upgrades need a selected ball
					visible = ballSelected;
				}
				else if (item.Type == ItemType.Stunt)
				{
					// show the button only if the stunt has code and works in this scene
					StuntEffect effect = StuntDatabase.GetEffect(item.Name);
					visible = effect != null && CanUseStuntHere(effect);
				}
			}

			// apply the result to this slot's button
			if (_useButtons.Count > i)
				_useButtons[i].Visible = visible;
		}
	}
	
}
