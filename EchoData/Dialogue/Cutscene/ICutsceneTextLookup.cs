using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Lumina.Data;

namespace EchoData.Dialogue;

/// <summary>
/// Cutscene text index of one language: normalized Talk text of the <c>cut_scene/*</c> and
/// <c>quest/*</c> script sheets (both gender forms, player name as <see cref="DialogueText.PlayerPlaceholder"/>)
/// -> row keys, without the speaker prefix; plus the displayed and the key speaker per row key.
/// Whole texts match through <see cref="FindRowKeys"/>, single Talk pages of a longer row through
/// <see cref="FindRowKeysForPage"/>.
/// </summary>
public interface ICutsceneTextLookup
{
    /// <summary>Language the index was built for.</summary>
    Language Language { get; }

    /// <summary>Number of distinct normalized texts in the index.</summary>
    int EntryCount { get; }

    /// <summary>
    /// Rows left out per reason (<c>journal</c>, <c>choice</c>, <c>unreadable</c>, <c>empty</c>, or the
    /// macro code name that could not be evaluated) and counters over indexed rows: <c>pc-adjacent</c>
    /// (player placeholder next to an ASCII letter or digit), <c>prefixed</c> (with a displayed speaker),
    /// <c>prefix-unclosed</c> (a <c>(-</c> prefix without <c>-)</c>, kept in the text) and
    /// <c>prefix-unsupported</c> (a macro in the speaker prefix could not be evaluated).
    /// </summary>
    IReadOnlyDictionary<string, int> Counts { get; }

    /// <summary>Game data problems met while building (<c>sheet:</c>, <c>column:</c> prefixes).</summary>
    IReadOnlyList<string> Diagnostics { get; }

    /// <summary>Row keys of a displayed line (exact match), normalized with <see cref="DialogueText.Normalize"/>.</summary>
    /// <param name="displayedText">The text as the Talk addon shows it.</param>
    /// <param name="name">The local player's name.</param>
    /// <returns>Row keys in ordinal sheet name then row id order; empty when unknown.</returns>
    IReadOnlyList<string> FindRowKeys(string displayedText, PlayerName name);

    /// <summary>Row keys of an already normalized text.</summary>
    /// <param name="normalizedText">Text as <see cref="DialogueText.Normalize"/> returns it.</param>
    /// <returns>Row keys in ordinal sheet name then row id order; empty when unknown or empty.</returns>
    IReadOnlyList<string> FindRowKeysNormalized(string normalizedText);

    /// <summary>
    /// Row keys of the texts that contain a displayed Talk page, normalized with <see cref="DialogueText.Normalize"/>.
    /// The game splits a row longer than four wrapped lines over several pages; call <see cref="FindRowKeys"/>
    /// first and this only on a miss. A short page matches many rows. It scans every text of the index
    /// (measured 4-10 ms per call over a full language in a Debug test run).
    /// </summary>
    /// <param name="displayedPage">The text of one page as the Talk addon shows it.</param>
    /// <param name="name">The local player's name.</param>
    /// <returns>Row keys in ordinal sheet name then row id order, without duplicates; empty when none.</returns>
    IReadOnlyList<string> FindRowKeysForPage(string displayedPage, PlayerName name);

    /// <summary>
    /// Row keys of the texts that equal, start with, end with or contain an already normalized page.
    /// Outside <see cref="Language.Japanese"/> the page must touch the text start or a space on its left
    /// and the text end or a space on its right; Japanese matches at any position.
    /// </summary>
    /// <param name="normalizedPage">Page text as <see cref="DialogueText.Normalize"/> returns it.</param>
    /// <returns>Row keys in ordinal sheet name then row id order, without duplicates; empty for empty or whitespace input.</returns>
    IReadOnlyList<string> FindRowKeysForPageNormalized(string normalizedPage);

    /// <summary>
    /// The speakers the game shows for a row, taken from the leading <c>(-Name-)</c> of its text: distinct,
    /// female form first, the player as <see cref="DialogueText.PlayerPlaceholder"/> (compare with the
    /// normalized speaker name). May be a placeholder such as <c>???</c>; see <see cref="KeySpeaker"/>.
    /// </summary>
    /// <param name="rowKey">Row key, e.g. <c>quest/005/ManWil005_00550/62</c>.</param>
    /// <returns>The speakers; empty for a row without a prefix or an unknown key.</returns>
    IReadOnlyList<string> DisplayedSpeakers(string rowKey);

    /// <summary>The speaker named in the row's sheet key (see <see cref="CutsceneRowKeys.KeySpeaker"/>).</summary>
    /// <param name="rowKey">Row key, e.g. <c>quest/005/ManWil005_00550/62</c>.</param>
    /// <returns>The speaker token, e.g. <c>THANCRED</c>; null when the key names none or the row is not indexed.</returns>
    string? KeySpeaker(string rowKey);
}

/// <summary>A plugin's hold on the shared cutscene text index of one language.</summary>
public interface ICutsceneTextLookupHandle : IDisposable
{
    /// <summary>Completes with the index once built; faults or is cancelled when the build does.</summary>
    Task<ICutsceneTextLookup> Ready { get; }
}
