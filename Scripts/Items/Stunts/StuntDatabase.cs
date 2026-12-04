public static class StuntDatabase
{
	public static StuntEffect GetEffect(string name)
	{
		return name switch
		{
			"Highball" => new HighballEffect(),
			"Bartender's Choice" => new BartendersChoiceEffect(),
			_ => null
		};
	}
}
