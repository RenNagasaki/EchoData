using System;

namespace EchoData.Dialogue;

/// <summary>Reads information out of the sheet keys (column 0, <c>TEXT_...</c>) of script sheet rows.</summary>
public static class CutsceneRowKeys
{
    private const string NoneVoiceSuffix = "_NONE_VOICE";
    private static readonly string[] SystemTokens = ["SYSTEM", "SYS"];
    private const int SpeakerTokensFrom = 3;

    /// <summary>
    /// The speaker named in a sheet key: after stripping a trailing <c>_NONE_VOICE</c>, the only token
    /// after the third <c>_</c>-separated one that is neither all ASCII digits nor a system marker
    /// (<c>SYSTEM</c>, <c>SYS</c>).
    /// </summary>
    /// <param name="sheetKey">The sheet key, e.g. <c>TEXT_KINGBA401_04836_RAHOLLJA_000_000</c>.</param>
    /// <returns>The speaker token as written in the key (<c>RAHOLLJA</c>), or null when there is none or more than one.</returns>
    public static string? KeySpeaker(string sheetKey)
    {
        ArgumentNullException.ThrowIfNull(sheetKey);
        var key = sheetKey.EndsWith(NoneVoiceSuffix, StringComparison.Ordinal)
            ? sheetKey[..^NoneVoiceSuffix.Length]
            : sheetKey;

        var tokens = key.Split('_');
        string? speaker = null;
        for (var i = SpeakerTokensFrom; i < tokens.Length; i++)
        {
            var token = tokens[i];
            if (token.Length == 0 || !token.AsSpan().ContainsAnyExceptInRange('0', '9')
                || Array.IndexOf(SystemTokens, token) >= 0)
                continue;
            if (speaker is not null)
                return null;
            speaker = token;
        }

        return speaker;
    }
}
