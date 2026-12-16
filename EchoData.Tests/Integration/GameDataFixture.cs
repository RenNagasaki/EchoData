using Lumina;
using Lumina.Excel;

namespace EchoData.Tests.Integration;

public sealed class GameDataFixture : IDisposable
{
    public const string CollectionName = "GameData";

    private readonly Lazy<GameData> _gameData = new(Open);

    public GameData GameData => _gameData.Value;

    public ExcelModule Excel => GameData.Excel;

    public void Dispose()
    {
        if (_gameData.IsValueCreated)
            _gameData.Value.Dispose();
    }

    // Lazy so that skipped tests never touch a missing install.
    private static GameData Open() =>
        new(Environment.GetEnvironmentVariable(GameDataFactAttribute.SqPackVariable)!,
            new LuminaOptions { PanicOnSheetChecksumMismatch = false });
}

[CollectionDefinition(GameDataFixture.CollectionName)]
public sealed class GameDataCollection : ICollectionFixture<GameDataFixture>;
