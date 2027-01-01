namespace Sudoku.Engine.Solving;

/// <summary>Ways a person can make progress, from easiest to hardest.</summary>
public enum Technique
{
    LastCell,
    CageLastCell,
    HiddenSingleInBox,
    CageOneCombination,
    HiddenSingleInLine,
    CageCombinations,
    RuleOf45,
    NakedSingle,
    PointingPair,
    BoxLineReduction,
    CageNeededDigit,
    CageArrangement,
    NakedPair,
    HiddenPair,
    NakedTriple,
    HiddenTriple,
    RuleOf45Wide,
    XWing,
    XYWing,
    SimpleColouring,
    Swordfish,
}

public static class TechniqueExtensions
{
    /// <summary>The level a player needs for each technique. Tune difficulty here.</summary>
    public static Level Level(this Technique technique) => technique switch
    {
        Technique.LastCell or Technique.HiddenSingleInBox or Technique.CageLastCell or Technique.CageOneCombination => Engine.Level.Beginner,
        Technique.HiddenSingleInLine or Technique.CageCombinations or Technique.RuleOf45 => Engine.Level.Easy,
        Technique.NakedSingle or Technique.PointingPair or Technique.BoxLineReduction
            or Technique.CageNeededDigit or Technique.CageArrangement => Engine.Level.Medium,
        Technique.NakedPair or Technique.HiddenPair or Technique.NakedTriple or Technique.HiddenTriple
            or Technique.RuleOf45Wide => Engine.Level.Hard,
        _ => Engine.Level.Expert,
    };
}
