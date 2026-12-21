using System;
using System.Threading;
using EchoData.Sharing;
using Lumina;
using Lumina.Data;
using Lumina.Excel;

namespace EchoData.Dialogue;

/// <summary>
/// Entry point of the cutscene text index. One index per language is built once in the background
/// and shared between plugins through the data share (see <see cref="SharedBuildRegistry"/>).
/// </summary>
public static class CutsceneTextShare
{
    /// <summary>
    /// Version of the shared payload, part of the tag so plugins with different EchoData builds never
    /// share an index. Bump it when the payload shape, the normalization or the sheet text evaluation
    /// changes, but only once the current format has been released; v1 is unreleased, so changes to it
    /// stay v1.
    /// </summary>
    public const int FormatVersion = 1;

    /// <summary>Data share tag of the index of one language.</summary>
    /// <param name="language">Index language.</param>
    public static string Tag(Language language) => $"EchoData.CutsceneText.v{FormatVersion}.{language}";

    /// <summary>
    /// Acquires the shared index of <paramref name="language"/>, starting its background build when no
    /// plugin holds it. Dispose the handle in the plugin's own Dispose; the build is cancelled when
    /// the last plugin releases it.
    /// </summary>
    /// <param name="registry">The plugin's registry.</param>
    /// <param name="share">The plugin's data share adapter.</param>
    /// <param name="gameData">Game data (Dalamud: <c>IDataManager.GameData</c>).</param>
    /// <param name="language">Index language.</param>
    public static ICutsceneTextLookupHandle Acquire(
        SharedBuildRegistry registry, IDataShare share, GameData gameData, Language language)
    {
        ArgumentNullException.ThrowIfNull(gameData);
        return Acquire(registry, share, language, () => PrivateSheets(gameData));
    }

    /// <summary>Builds the index of <paramref name="language"/> on the calling thread, without sharing.</summary>
    /// <param name="gameData">Game data (Dalamud: <c>IDataManager.GameData</c>).</param>
    /// <param name="language">Index language.</param>
    /// <param name="ct">Cancels the build between sheets.</param>
    public static ICutsceneTextLookup Build(GameData gameData, Language language, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(gameData);
        return new CutsceneTextLookup(CutsceneTextIndexBuilder.Build(PrivateSheets(gameData), language, ct), language);
    }

    internal static ICutsceneTextLookupHandle Acquire(
        SharedBuildRegistry registry, IDataShare share, Language language, Func<ICutsceneSheets> sheets)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(share);
        var handle = registry.Acquire(share, Tag(language), ct => CutsceneTextIndexBuilder.Build(sheets(), language, ct));
        return new CutsceneTextLookupHandle(handle, language);
    }

    // GameData.Excel caches every sheet it reads until the game closes (about 140 MB per language
    // here); a private module goes away with the build.
    private static LuminaCutsceneSheets PrivateSheets(GameData gameData) => new(new ExcelModule(gameData));
}
