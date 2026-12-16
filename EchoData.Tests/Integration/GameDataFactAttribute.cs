namespace EchoData.Tests.Integration;

public sealed class GameDataFactAttribute : FactAttribute
{
    public const string SqPackVariable = "ECHODATA_SQPACK";

    public GameDataFactAttribute()
    {
        var path = Environment.GetEnvironmentVariable(SqPackVariable);
        if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
            Skip = $"{SqPackVariable} does not point to a game sqpack folder";
    }
}
